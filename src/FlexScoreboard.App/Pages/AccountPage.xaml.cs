using System.Text.Json;
using FlexScoreboard.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace FlexScoreboard.Pages;

public sealed partial class AccountPage : Page
{
    private bool _busy;
    private bool _addingAccount;
    private bool _syncingSyncInterval;
    private string? _addedAccountId;
    private CancellationTokenSource? _pollCts;

    public AccountPage()
    {
        InitializeComponent();
        _syncingSyncInterval = true;
        SyncIntervalBox.Value = ShellPreferences.SyncIntervalMinutes;
        _syncingSyncInterval = false;
        Loaded += async (_, _) => await RefreshStatusAsync();
        Unloaded += (_, _) => CancelPolling();
    }

    private void CancelPolling()
    {
        try
        {
            _pollCts?.Cancel();
            _pollCts?.Dispose();
        }
        catch
        {
        }

        _pollCts = null;
    }

    private async Task RefreshStatusAsync(JsonElement? knownStatus = null)
    {
        try
        {
            if (knownStatus is null) await LocalBackendHost.EnsureStartedAsync();
            var status = knownStatus ?? await App.Backend.GetOAuthStatusAsync();
            ApplyStatus(status);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, ex is BackendException ? ex.Message : "无法获取登录状态，请稍后重试。");
        }
    }

    private void ApplyStatus(JsonElement status)
    {
        var configured = OAuthJson.GetBool(status, "configured");
        var authenticated = OAuthJson.GetBool(status, "authenticated");
        var userName = OAuthJson.GetString(status, "name");
        if (string.IsNullOrWhiteSpace(userName))
        {
            var user = OAuthJson.GetObject(status, "user");
            if (user is { } u)
            {
                userName = OAuthJson.GetString(u, "name") ?? OAuthJson.GetString(u, "username");
                var email = OAuthJson.GetString(u, "email");
                if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(userName))
                {
                    userName = $"{userName} · {email}";
                }
            }
        }

        var expiresAt = OAuthJson.GetString(status, "expiresAt");
        var redirectUri = OAuthJson.GetString(status, "redirectUri") ?? "http://127.0.0.1:5188/oauth/callback";
        var configFile = OAuthJson.GetString(status, "configFile") ?? @"C:\secrets\lxns-oauth.json";

        OAuthUserPanel.Visibility = authenticated ? Visibility.Visible : Visibility.Collapsed;
        SyncIntervalPanel.Visibility = authenticated ? Visibility.Visible : Visibility.Collapsed;
        RefreshButton.Visibility = authenticated ? Visibility.Visible : Visibility.Collapsed;
        LogoutButton.Visibility = authenticated ? Visibility.Visible : Visibility.Collapsed;
        LoginButton.Visibility = configured ? Visibility.Visible : Visibility.Collapsed;
        LoginButton.Content = authenticated ? "添加账号" : "登录落雪账号";
        AutomationProperties.SetName(LoginButton, authenticated ? "添加账号" : "登录落雪账号");
        LoginButton.IsEnabled = configured && !_busy;
        ManualCodePanel.Visibility = configured && (!authenticated || _addingAccount) ? Visibility.Visible : Visibility.Collapsed;
        SetupPanel.Visibility = configured ? Visibility.Collapsed : Visibility.Visible;

        if (authenticated)
        {
            OAuthTitleText.Text = "已登录账号";
            OAuthUserText.Text = string.IsNullOrWhiteSpace(userName) ? "已登录" : $"当前账号：{userName}";
            OAuthExpiryText.Text = string.IsNullOrWhiteSpace(expiresAt)
                ? "授权有效期由系统自动维护"
                : $"本次授权有效至：{expiresAt}";
        }
        else
        {
            OAuthTitleText.Text = configured ? "登录账号" : "连接账号";
            OAuthSetupText.Text =
                $"请在落雪开发者面板创建 OAuth 应用，回调地址填 {redirectUri}，权限选 read_player、read_user_profile、openid、profile；" +
                $"把 client_id、client_secret 写入 {configFile}（JSON）后重新打开本页。";
        }
    }

    private void OnSyncIntervalChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_syncingSyncInterval) return;
        if (double.IsNaN(args.NewValue)) return;
        var minutes = Math.Clamp((int)Math.Round(args.NewValue), 1, 1440);
        ShellPreferences.SyncIntervalMinutes = minutes;
        if (Math.Abs(sender.Value - minutes) > 0.01)
        {
            _syncingSyncInterval = true;
            sender.Value = minutes;
            _syncingSyncInterval = false;
        }
    }

    private async void OnLoginClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        LoginButton.IsEnabled = false;
        var wasAuthenticated = App.IsAuthenticated;
        if (wasAuthenticated) _addingAccount = true;
        try
        {
            var before = await App.Backend.GetOAuthStatusAsync();
            wasAuthenticated = OAuthJson.GetBool(before, "authenticated");
            _addingAccount = wasAuthenticated;
            if (_addingAccount) ManualCodePanel.Visibility = Visibility.Visible;
            var baselineRevision = OAuthJson.GetString(before, "sessionRevision");
            var baselineLast = OAuthJson.GetString(before, "lastAuthorizedAccountId");
            var started = await App.Backend.StartOAuthAsync();
            baselineRevision = OAuthJson.GetString(started, "sessionRevision") ?? baselineRevision;
            var authorizeUrl = OAuthJson.GetString(started, "authorizeUrl");
            if (string.IsNullOrWhiteSpace(authorizeUrl) || !Uri.TryCreate(authorizeUrl, UriKind.Absolute, out var uri))
            {
                ShowInfo(InfoBarSeverity.Error, "无法生成登录授权链接，请检查应用配置。");
                return;
            }

            var launched = await Launcher.LaunchUriAsync(uri);
            if (!launched)
            {
                try
                {
                    var package = new DataPackage();
                    package.SetText(authorizeUrl);
                    Clipboard.SetContent(package);
                    ShowInfo(InfoBarSeverity.Informational, "未能自动打开浏览器，授权链接已复制到剪贴板，请手动打开并完成授权。");
                }
                catch
                {
                    ShowInfo(InfoBarSeverity.Informational, $"请手动在浏览器打开授权链接完成登录：{authorizeUrl}");
                }
            }
            else
            {
                ShowInfo(InfoBarSeverity.Informational, "已在浏览器打开授权页面。请完成登录与授权，本页会自动继续。");
            }

            await WaitForAuthorizationAsync(wasAuthenticated, baselineRevision, baselineLast);
        }
        catch (BackendException ex)
        {
            ShowInfo(InfoBarSeverity.Error, ex.Message);
        }
        catch (Exception ex)
        {
            App.LogError("OAuthLogin", ex);
            ShowInfo(InfoBarSeverity.Error, "登录过程出现问题，请稍后重试。");
        }
        finally
        {
            _addingAccount = false;
            _busy = false;
            LoginButton.IsEnabled = true;
        }
    }

    private async Task WaitForAuthorizationAsync(bool wasAuthenticated, string? baselineRevision, string? baselineLast)
    {
        CancelPolling();
        _pollCts = new CancellationTokenSource();
        var token = _pollCts.Token;
        try
        {
            for (var i = 0; i < 150; i++)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), token);
                var status = await App.Backend.GetOAuthStatusAsync(token);
                if (!AuthorizationFinished(status, wasAuthenticated, baselineRevision, baselineLast)) continue;
                await FinishAuthorizationAsync(status, wasAuthenticated);
                return;
            }

            ShowInfo(InfoBarSeverity.Warning, "还没有收到授权完成的结果。可以再等待一会儿，或重新点击登录。");
        }
        catch (OperationCanceledException)
        {
        }
        catch (BackendException ex)
        {
            ShowInfo(InfoBarSeverity.Error, ex.Message);
        }
        catch (Exception ex)
        {
            App.LogError("OAuthWait", ex);
            ShowInfo(InfoBarSeverity.Error, "等待登录结果时出现问题，请稍后重试。");
        }
    }

    private static bool AuthorizationFinished(
        JsonElement status,
        bool wasAuthenticated,
        string? baselineRevision,
        string? baselineLast)
    {
        var revision = OAuthJson.GetString(status, "sessionRevision");
        if (!string.IsNullOrWhiteSpace(revision) && !string.Equals(revision, baselineRevision, StringComparison.Ordinal))
            return true;
        var last = OAuthJson.GetString(status, "lastAuthorizedAccountId");
        if (!string.IsNullOrWhiteSpace(last) && !string.Equals(last, baselineLast, StringComparison.Ordinal))
            return true;
        return !wasAuthenticated && OAuthJson.GetBool(status, "authenticated") && string.IsNullOrWhiteSpace(baselineRevision);
    }

    private async Task FinishAuthorizationAsync(JsonElement status, bool wasAuthenticated)
    {
        _addingAccount = false;
        App.RememberAccounts(status);
        ApplyStatus(status);
        var last = OAuthJson.GetString(status, "lastAuthorizedAccountId");
        var active = OAuthJson.GetString(status, "activeAccountId") ?? App.ActiveAccountId;
        var addedAnother = wasAuthenticated
            && !string.IsNullOrWhiteSpace(last)
            && !string.Equals(last, active, StringComparison.Ordinal);
        if (addedAnother)
        {
            _addedAccountId = last;
            ShowInfo(InfoBarSeverity.Success, $"已添加账号「{App.AccountName(last)}」。当前仍使用原来的账号。", offerSwitch: true);
            return;
        }

        _addedAccountId = null;
        await CompleteAuthorizationAsync();
    }

    private async Task CompleteAuthorizationAsync()
    {
        ShowInfo(InfoBarSeverity.Informational, "登录成功，正在同步你的舞萌 DX 与中二节奏数据…");
        try
        {
            var result = await App.LoadOAuthDataAsync();
            await RefreshStatusAsync();
            if (result.AccountChanged)
            {
                ShowInfo(InfoBarSeverity.Warning, "账号已切换，未应用这次同步。");
                return;
            }

            if (result.Superseded) return;
            if (result.MaimaiLoaded || result.ChuniLoaded)
            {
                var loaded = new List<string>();
                if (result.MaimaiLoaded) loaded.Add("舞萌 DX");
                if (result.ChuniLoaded) loaded.Add("中二节奏");
                var message = $"已同步 {string.Join("、", loaded)} 数据。";
                if (!string.IsNullOrWhiteSpace(result.MaimaiError)) message += $" 舞萌 DX：{result.MaimaiError}";
                if (!string.IsNullOrWhiteSpace(result.ChuniError)) message += $" 中二节奏：{result.ChuniError}";
                ShowInfo(InfoBarSeverity.Success, message);
                if ((App.CurrentGame == GameKind.Maimai && result.MaimaiLoaded) ||
                    (App.CurrentGame == GameKind.Chunithm && result.ChuniLoaded))
                {
                    App.Window?.NavigateTo("overview");
                }
            }
            else
            {
                var errors = string.Join(" ", new[] { result.MaimaiError, result.ChuniError }.Where(x => !string.IsNullOrWhiteSpace(x)));
                ShowInfo(InfoBarSeverity.Warning, string.IsNullOrWhiteSpace(errors) ? "登录成功，但还没有可展示的游戏数据。" : errors);
            }
        }
        catch (BackendException ex)
        {
            ShowInfo(InfoBarSeverity.Error, ex.Message);
        }
        catch (Exception ex)
        {
            App.LogError("OAuthLoadData", ex);
            ShowInfo(InfoBarSeverity.Error, "同步数据时出现问题，请稍后点击「刷新数据」重试。");
        }
    }

    private async void OnSubmitCodeClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var code = ManualCodeBox.Text.Trim();
        if (code.Length == 0)
        {
            ShowInfo(InfoBarSeverity.Warning, "请粘贴授权码。");
            return;
        }

        CancelPolling();
        _busy = true;
        SubmitCodeButton.IsEnabled = false;
        var wasAuthenticated = App.IsAuthenticated;
        try
        {
            var status = await App.Backend.ExchangeOAuthCodeAsync(code);
            if (OAuthJson.GetBool(status, "authenticated") || !string.IsNullOrWhiteSpace(OAuthJson.GetString(status, "lastAuthorizedAccountId")))
            {
                ManualCodeBox.Text = string.Empty;
                await FinishAuthorizationAsync(status, wasAuthenticated);
            }
            else
            {
                ShowInfo(InfoBarSeverity.Error, "授权码未通过验证，请重新登录获取新的授权码。");
            }
        }
        catch (BackendException ex)
        {
            ShowInfo(InfoBarSeverity.Error, ex.Message);
        }
        catch (Exception ex)
        {
            App.LogError("OAuthExchange", ex);
            ShowInfo(InfoBarSeverity.Error, "提交授权码时出现问题，请稍后重试。");
        }
        finally
        {
            _busy = false;
            SubmitCodeButton.IsEnabled = true;
        }
    }

    private async void OnRefreshDataClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        RefreshButton.IsEnabled = false;
        try
        {
            ShowInfo(InfoBarSeverity.Informational, "正在刷新你的舞萌 DX 与中二节奏数据…");
            var result = await App.LoadOAuthDataAsync();
            if (result.AccountChanged)
            {
                ShowInfo(InfoBarSeverity.Warning, "账号已切换，这次刷新已取消。");
                return;
            }

            if (result.Superseded) return;
            if (result.MaimaiLoaded || result.ChuniLoaded)
            {
                var loaded = new List<string>();
                if (result.MaimaiLoaded) loaded.Add("舞萌 DX");
                if (result.ChuniLoaded) loaded.Add("中二节奏");
                var message = $"已刷新 {string.Join("、", loaded)} 数据。";
                if (!string.IsNullOrWhiteSpace(result.MaimaiError)) message += $" 舞萌 DX：{result.MaimaiError}";
                if (!string.IsNullOrWhiteSpace(result.ChuniError)) message += $" 中二节奏：{result.ChuniError}";
                ShowInfo(InfoBarSeverity.Success, message);
            }
            else
            {
                var errors = string.Join(" ", new[] { result.MaimaiError, result.ChuniError }.Where(x => !string.IsNullOrWhiteSpace(x)));
                ShowInfo(InfoBarSeverity.Warning, string.IsNullOrWhiteSpace(errors) ? "还没有可展示的游戏数据。" : errors);
            }
        }
        catch (BackendException ex)
        {
            ShowInfo(InfoBarSeverity.Error, ex.Message);
        }
        catch (Exception ex)
        {
            App.LogError("OAuthRefreshData", ex);
            ShowInfo(InfoBarSeverity.Error, "刷新数据失败，请稍后重试。");
        }
        finally
        {
            _busy = false;
            RefreshButton.IsEnabled = true;
        }
    }

    private async void OnLogoutClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        LogoutButton.IsEnabled = false;
        CancelPolling();
        try
        {
            await App.Backend.LogoutOAuthAsync();
            var status = await App.Backend.GetOAuthStatusAsync();
            App.RememberAccounts(status);
            if (OAuthJson.GetBool(status, "authenticated"))
            {
                ShowInfo(InfoBarSeverity.Informational, "正在切换到剩余账号…");
                var result = await App.LoadRemainingAccountAsync();
                await RefreshStatusAsync();
                if (result.AccountChanged || result.Superseded)
                {
                    ShowInfo(InfoBarSeverity.Warning, "账号状态已变化，未保留上一个账号的数据。");
                }
                else if (result.MaimaiLoaded || result.ChuniLoaded)
                {
                    var loaded = new List<string>();
                    if (result.MaimaiLoaded) loaded.Add("舞萌 DX");
                    if (result.ChuniLoaded) loaded.Add("中二节奏");
                    ShowInfo(InfoBarSeverity.Success, $"已退出当前账号，并切换到「{App.AccountName(App.ActiveAccountId)}」。已同步 {string.Join("、", loaded)} 数据。");
                    if ((App.CurrentGame == GameKind.Maimai && result.MaimaiLoaded) ||
                        (App.CurrentGame == GameKind.Chunithm && result.ChuniLoaded))
                    {
                        App.Window?.NavigateTo("overview");
                    }
                }
                else
                {
                    ShowInfo(InfoBarSeverity.Warning, "已切换到剩余账号，但还没有可展示的游戏数据。");
                }
            }
            else
            {
                await App.HandleLoggedOutAsync();
                ApplyStatus(status);
                ShowInfo(InfoBarSeverity.Informational, "已退出登录。");
            }
        }
        catch (BackendException ex)
        {
            ShowInfo(InfoBarSeverity.Error, ex.Message);
        }
        catch (Exception ex)
        {
            App.LogError("OAuthLogout", ex);
            ShowInfo(InfoBarSeverity.Error, "退出登录时出现问题，请稍后重试。");
        }
        finally
        {
            _busy = false;
            LogoutButton.IsEnabled = true;
        }
    }

    private async void OnSwitchAddedAccountClick(object sender, RoutedEventArgs e)
    {
        var id = _addedAccountId;
        if (_busy || string.IsNullOrWhiteSpace(id)) return;
        if (string.Equals(id, App.ActiveAccountId, StringComparison.Ordinal)) return;
        _busy = true;
        SwitchAddedAccountButton.IsEnabled = false;
        try
        {
            ShowInfo(InfoBarSeverity.Informational, "正在切换账号…");
            var result = await App.SwitchAccountAsync(id);
            _addedAccountId = null;
            await RefreshStatusAsync();
            if (result.AccountChanged || result.Superseded)
            {
                ShowInfo(InfoBarSeverity.Warning, "账号状态已变化，未应用这次数据。");
                return;
            }

            if (result.MaimaiLoaded || result.ChuniLoaded)
            {
                var loaded = new List<string>();
                if (result.MaimaiLoaded) loaded.Add("舞萌 DX");
                if (result.ChuniLoaded) loaded.Add("中二节奏");
                var message = $"已切换到「{App.AccountName(id)}」。已同步 {string.Join("、", loaded)} 数据。";
                if (!string.IsNullOrWhiteSpace(result.MaimaiError)) message += $" 舞萌 DX：{result.MaimaiError}";
                if (!string.IsNullOrWhiteSpace(result.ChuniError)) message += $" 中二节奏：{result.ChuniError}";
                ShowInfo(InfoBarSeverity.Success, message);
                if ((App.CurrentGame == GameKind.Maimai && result.MaimaiLoaded) ||
                    (App.CurrentGame == GameKind.Chunithm && result.ChuniLoaded))
                {
                    App.Window?.NavigateTo("overview");
                }
            }
            else
            {
                var errors = string.Join(" ", new[] { result.MaimaiError, result.ChuniError }.Where(x => !string.IsNullOrWhiteSpace(x)));
                ShowInfo(InfoBarSeverity.Warning, string.IsNullOrWhiteSpace(errors) ? "已切换账号，但还没有可展示的游戏数据。" : errors);
            }
        }
        catch (BackendException ex)
        {
            ShowInfo(InfoBarSeverity.Error, ex.Message);
        }
        catch (Exception ex)
        {
            App.LogError("SwitchAddedAccount", ex);
            ShowInfo(InfoBarSeverity.Error, "切换账号时出现问题，请稍后重试。");
        }
        finally
        {
            _busy = false;
            SwitchAddedAccountButton.IsEnabled = true;
        }
    }

    private void ShowInfo(InfoBarSeverity severity, string message, bool offerSwitch = false)
    {
        LoginInfoBar.Severity = severity;
        LoginInfoBar.Message = message;
        SwitchAddedAccountButton.Visibility = offerSwitch ? Visibility.Visible : Visibility.Collapsed;
        if (!offerSwitch) _addedAccountId = null;
        LoginInfoBar.IsOpen = true;
    }
}

internal static class OAuthJson
{
    public static bool TryGet(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    public static string? GetString(JsonElement element, string name)
    {
        if (!TryGet(element, name, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
    }

    public static bool GetBool(JsonElement element, string name)
    {
        if (!TryGet(element, name, out var value)) return false;
        return value.ValueKind == JsonValueKind.True ||
               (value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out var parsed) && parsed);
    }

    public static JsonElement? GetObject(JsonElement element, string name) =>
        TryGet(element, name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;
}
