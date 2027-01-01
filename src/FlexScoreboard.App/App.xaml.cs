using System.Text;
using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Pages;
using FlexScoreboard.Core.Services;
using FlexScoreboard.Presentation;
using FlexScoreboard.Services;
using FlexScoreboard.Widgets;
using Microsoft.UI.Xaml;

namespace FlexScoreboard;

public enum GameKind
{
    Maimai,
    Chunithm,
}

public sealed class OAuthLoadResult
{
    public bool MaimaiLoaded { get; set; }
    public bool ChuniLoaded { get; set; }
    public string? MaimaiError { get; set; }
    public string? ChuniError { get; set; }

    /// <summary>HTTP 409 account_changed: this pass applied nothing.</summary>
    public bool AccountChanged { get; set; }

    /// <summary>A newer switch or logout superseded this pass before it could apply.</summary>
    public bool Superseded { get; set; }
}

public readonly record struct AuthorizedAccount(string Id, string Name, bool Active);

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    /// <summary>Shared data source; starts with the bundled sample and can switch to a real snapshot.</summary>
    public static FlexScoreboardStore Store { get; } = FlexScoreboardStore.CreateSample();

    public static BackendClient Backend { get; } = new(GetBackendBaseAddress());

    /// <summary>Current Chunithm widget state (the main window pages stay maimai-focused).</summary>
    public static ChuniWidgetState ChuniState { get; private set; } = ChuniWidgetStateFactory.CreateSample();

    /// <summary>
    /// Signed-in CHUNITHM friend code for the main window only. The shared widget state strips the
    /// friend code on purpose, so pages must not read it from <see cref="ChuniState"/>.
    /// </summary>
    public static long ChuniFriendCode { get; private set; }

    public static GameKind CurrentGame { get; set; } = GameKind.Maimai;

    public static MainWindow? Window { get; private set; }

    /// <summary>Open a temporary single-song preview from any score-query page.</summary>
    public static void ShowSongPreview(
        GameKind game,
        int songId,
        int chartType,
        int difficulty,
        ChartScore? maimaiChart = null,
        ChuniChartScore? chuniChart = null)
    {
        var key = new SongKey(game, songId, chartType, difficulty);
        Window?.ShowSongPreview(new SongPreviewRequest(key, maimaiChart, chuniChart));
    }

    /// <summary>Convenience overload for card view models and raw chart models.</summary>
    public static void ShowSongPreview(object item)
    {
        switch (item)
        {
            case ScoreCardView view:
                ShowSongPreview(GameKind.Maimai, view.Model.SongId, (int)view.Model.Type, (int)view.Model.Difficulty, view.Model, null);
                break;
            case ChuniScoreCardView view:
                ShowSongPreview(GameKind.Chunithm, view.Model.SongId, 0, view.Model.DifficultyIndex, null, view.Model);
                break;
            case ChartScore chart:
                ShowSongPreview(GameKind.Maimai, chart.SongId, (int)chart.Type, (int)chart.Difficulty, chart, null);
                break;
            case ChuniChartScore chart:
                ShowSongPreview(GameKind.Chunithm, chart.SongId, 0, chart.DifficultyIndex, null, chart);
                break;
            case SongPreviewRequest request:
                Window?.ShowSongPreview(request);
                break;
        }
    }

    /// <summary>Leave a temporary preview and show the pinned focus song (or the empty state).</summary>
    public static void ShowPinnedSong() => Window?.ShowPinnedSong();

    /// <summary>True only after a real OAuth session has been confirmed (or an explicit dev sample session).</summary>
    public static bool IsAuthenticated { get; private set; }

    /// <summary>True while an account switch or logout is clearing the previous player. Auto-sync must not apply.</summary>
    public static bool IsAccountChanging => Volatile.Read(ref _accountChangeDepth) > 0;

    public static IReadOnlyList<AuthorizedAccount> Accounts => _accounts;

    public static string? ActiveAccountId { get; private set; }

    private static readonly SemaphoreSlim AccountChangeLock = new(1, 1);
    private static AuthorizedAccount[] _accounts = [];
    private static int _accountChangeDepth;
    private static int _dataEpoch;
    private static CancellationTokenSource? _activeLoad;

    /// <summary>True while the splash is shown during backend startup and the first data load.</summary>
    public static bool IsInitializing { get; private set; } = true;

    public static bool MaimaiAvailable { get; private set; }

    public static bool ChuniAvailable { get; private set; }

    public static bool IsGameAvailable(GameKind game) =>
        IsAuthenticated && (game == GameKind.Chunithm ? ChuniAvailable : MaimaiAvailable);

    public static async Task<PlayerSnapshot> LoadPlayerAsync(
        string mode,
        string value,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await Backend.GetSnapshotAsync(mode, value, cancellationToken);
        Store.ApplySnapshot(snapshot);
        Window?.OnDataChanged();
        await WidgetSyncService.PublishAndRefreshAsync();
        return snapshot;
    }

    public static void ResetToSample()
    {
        Store.ResetToSample();
        Window?.OnDataChanged();
        _ = WidgetSyncService.PublishAndRefreshAsync();
    }

    public static async Task<ChuniSnapshot> LoadChuniPlayerAsync(
        string mode,
        string value,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await Backend.GetChuniSnapshotAsync(mode, value, cancellationToken);
        ChuniState = ChuniWidgetStateFactory.FromSnapshot(snapshot);
        ChuniFriendCode = snapshot.Player.FriendCode;
        Window?.OnDataChanged();
        await WidgetSyncService.PublishChuniAndRefreshAsync();
        return snapshot;
    }

    public static void ResetChuniToSample()
    {
        ChuniState = ChuniWidgetStateFactory.CreateSample();
        ChuniFriendCode = 0;
        Window?.OnDataChanged();
        _ = WidgetSyncService.PublishChuniAndRefreshAsync();
    }

    /// <summary>
    /// Loads the signed-in user's own maimai DX and CHUNITHM data through the OAuth API.
    /// A game that is not bound on the lxns account is reported per-game instead of failing the whole load.
    /// HTTP 409 account_changed is never written into the store, Chunithm state, or widgets.
    /// </summary>
    public static async Task<OAuthLoadResult> LoadOAuthDataAsync(
        CancellationToken cancellationToken = default,
        bool accountChangeOwner = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!accountChangeOwner && IsAccountChanging)
            return new OAuthLoadResult { Superseded = true };

        var epoch = Volatile.Read(ref _dataEpoch);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var replaced = Interlocked.Exchange(ref _activeLoad, linked);
        _ = replaced;
        try
        {
            await LocalBackendHost.EnsureStartedAsync(linked.Token);
            if (IsLoadSuperseded(accountChangeOwner, cancellationToken, linked.Token, epoch))
                return new OAuthLoadResult { Superseded = true };

            var result = new OAuthLoadResult();
            PlayerSnapshot? maimai = null;
            ChuniSnapshot? chuni = null;
            try
            {
                maimai = await Backend.GetOAuthMaimaiSnapshotAsync(linked.Token);
            }
            catch (BackendException ex) when (ex.IsAccountChanged)
            {
                result.AccountChanged = true;
                return result;
            }
            catch (BackendException ex)
            {
                result.MaimaiError = ex.Message;
                if (ex.StatusCode is 401 or 400 or 502 or 504) throw;
            }

            if (IsLoadSuperseded(accountChangeOwner, cancellationToken, linked.Token, epoch))
                return new OAuthLoadResult { Superseded = true };

            try
            {
                chuni = await Backend.GetOAuthChuniSnapshotAsync(linked.Token);
            }
            catch (BackendException ex) when (ex.IsAccountChanged)
            {
                result.AccountChanged = true;
                return result;
            }
            catch (BackendException ex)
            {
                result.ChuniError = ex.Message;
                if (ex.StatusCode is 401 or 400 or 502 or 504) throw;
            }

            if (IsLoadSuperseded(accountChangeOwner, cancellationToken, linked.Token, epoch))
                return new OAuthLoadResult { Superseded = true };

            if (maimai is not null)
            {
                Store.ApplySnapshot(maimai);
                result.MaimaiLoaded = true;
            }
            else
            {
                // The store starts with bundled sample data. Never leave sample rows or the
                // previous account's rows visible to pages/plugins when the active account has
                // no bound maimai profile (including a first load, not only account switches).
                Store.Clear();
            }

            if (chuni is not null)
            {
                ChuniState = ChuniWidgetStateFactory.FromSnapshot(chuni);
                ChuniFriendCode = chuni.Player.FriendCode;
                result.ChuniLoaded = true;
            }
            else
            {
                // Same rule for chunithm: an unbound game must never keep sample/old scores.
                ChuniState = ChuniWidgetStateFactory.CreateLoggedOut();
                ChuniFriendCode = 0;
            }

            IsAuthenticated = true;
            MaimaiAvailable = result.MaimaiLoaded;
            ChuniAvailable = result.ChuniLoaded;
            Window?.OnDataChanged();
            if (IsLoadSuperseded(accountChangeOwner, cancellationToken, linked.Token, epoch))
                return new OAuthLoadResult { Superseded = true };

            if (result.MaimaiLoaded) await WidgetSyncService.PublishAndRefreshAsync();
            else await WidgetSyncService.PublishMaimaiLoggedOutAsync();
            if (IsLoadSuperseded(accountChangeOwner, cancellationToken, linked.Token, epoch))
                return new OAuthLoadResult { Superseded = true };

            if (result.ChuniLoaded) await WidgetSyncService.PublishChuniAndRefreshAsync();
            else await WidgetSyncService.PublishChuniLoggedOutAsync();
            if (IsLoadSuperseded(accountChangeOwner, cancellationToken, linked.Token, epoch))
                return new OAuthLoadResult { Superseded = true };

            Window?.OnAuthStateChanged();
            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new OAuthLoadResult { Superseded = true };
        }
        finally
        {
            if (ReferenceEquals(Volatile.Read(ref _activeLoad), linked))
                Interlocked.CompareExchange(ref _activeLoad, null, linked);
        }
    }

    /// <summary>
    /// Selects an already authorized account. Scores are cleared before the server responds,
    /// while <see cref="IsAuthenticated"/> stays true so the shell does not flash the login page.
    /// </summary>
    public static async Task<OAuthLoadResult> SwitchAccountAsync(string accountId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            return new OAuthLoadResult { Superseded = true };
        if (IsAuthenticated && string.Equals(accountId, ActiveAccountId, StringComparison.Ordinal))
            return new OAuthLoadResult { Superseded = true };

        await AccountChangeLock.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            return await ChangeActiveAccountAsync(
                async () =>
                {
                    var switched = await Backend.SwitchOAuthAccountAsync(accountId, cancellationToken).ConfigureAwait(true);
                    RememberAccounts(switched);
                },
                restoreIfSwitchFails: true,
                cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            AccountChangeLock.Release();
        }
    }

    /// <summary>Reloads whichever account the backend left active after logout removed the previous one.</summary>
    public static async Task<OAuthLoadResult> LoadRemainingAccountAsync(CancellationToken cancellationToken = default)
    {
        await AccountChangeLock.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            return await ChangeActiveAccountAsync(switchOnServer: null, restoreIfSwitchFails: false, cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            AccountChangeLock.Release();
        }
    }

    public static void RememberAccounts(JsonElement payload)
    {
        if (OAuthJson.TryGet(payload, "activeAccountId", out _))
            ActiveAccountId = OAuthJson.GetString(payload, "activeAccountId");
        if (!OAuthJson.TryGet(payload, "accounts", out var accounts) || accounts.ValueKind != JsonValueKind.Array)
            return;

        var list = new List<AuthorizedAccount>();
        foreach (var item in accounts.EnumerateArray())
        {
            var id = OAuthJson.GetString(item, "id");
            if (string.IsNullOrWhiteSpace(id)) continue;
            var name = OAuthJson.GetString(item, "name");
            list.Add(new AuthorizedAccount(
                id,
                string.IsNullOrWhiteSpace(name) ? "落雪账号" : name.Trim(),
                OAuthJson.GetBool(item, "active")));
        }

        _accounts = list.ToArray();
        var active = _accounts.FirstOrDefault(account => account.Active);
        if (!string.IsNullOrWhiteSpace(active.Id)) ActiveAccountId = active.Id;
    }

    public static string AccountName(string? accountId)
    {
        if (string.IsNullOrWhiteSpace(accountId)) return "落雪账号";
        foreach (var account in _accounts)
        {
            if (string.Equals(account.Id, accountId, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(account.Name))
                return account.Name;
        }

        return "落雪账号";
    }

    /// <summary>Clears the visible player state and replaces pinned widgets with neutral logged-out cards.</summary>
    public static async Task SetLoggedOutAsync()
    {
        CancelOngoingSync();
        Interlocked.Increment(ref _dataEpoch);
        IsAuthenticated = false;
        MaimaiAvailable = false;
        ChuniAvailable = false;
        ChuniState = ChuniWidgetStateFactory.CreateLoggedOut();
        ChuniFriendCode = 0;
        _accounts = [];
        ActiveAccountId = null;
        Store.Clear();
        Window?.OnAuthStateChanged();
        await WidgetSyncService.PublishLoggedOutAsync();
    }

    /// <summary>Called after the account page has already cleared the OAuth session.</summary>
    public static async Task HandleLoggedOutAsync() => await SetLoggedOutAsync();

    private static async Task<OAuthLoadResult> ChangeActiveAccountAsync(
        Func<Task>? switchOnServer,
        bool restoreIfSwitchFails,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _accountChangeDepth);
        try
        {
            CancelOngoingSync();
            Interlocked.Increment(ref _dataEpoch);
            await ClearVisibleDataKeepingSessionAsync().ConfigureAwait(true);
            if (switchOnServer is not null)
            {
                try
                {
                    await switchOnServer().ConfigureAwait(true);
                }
                catch (BackendException ex) when (ex.IsAccountChanged)
                {
                    return new OAuthLoadResult { AccountChanged = true };
                }
                catch (BackendException) when (restoreIfSwitchFails)
                {
                    try
                    {
                        var restored = await LoadOAuthDataAsync(cancellationToken, accountChangeOwner: true).ConfigureAwait(true);
                        if (!restored.AccountChanged && !restored.Superseded)
                            Window?.ReloadCurrentPage();
                    }
                    catch (Exception restoreError)
                    {
                        LogError("SwitchAccountRestore", restoreError);
                    }

                    throw;
                }
            }

            var result = await LoadOAuthDataAsync(cancellationToken, accountChangeOwner: true).ConfigureAwait(true);
            if (result.AccountChanged || result.Superseded)
                return result;

            Window?.ReloadCurrentPage();
            if (!result.MaimaiLoaded && !result.ChuniLoaded)
                Window?.OnAccountDataCleared();
            return result;
        }
        finally
        {
            Interlocked.Decrement(ref _accountChangeDepth);
        }
    }

    /// <summary>
    /// Drops the previous player's scores and widgets without clearing <see cref="IsAuthenticated"/>.
    /// </summary>
    private static async Task ClearVisibleDataKeepingSessionAsync()
    {
        IsAuthenticated = true;
        MaimaiAvailable = false;
        ChuniAvailable = false;
        ChuniFriendCode = 0;
        ChuniState = ChuniWidgetStateFactory.CreateLoggedOut();
        Store.Clear();
        Window?.OnAccountDataCleared();
        await WidgetSyncService.PublishLoggedOutAsync().ConfigureAwait(true);
    }

    private static void CancelOngoingSync()
    {
        try
        {
            _activeLoad?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static bool IsLoadSuperseded(
        bool accountChangeOwner,
        CancellationToken caller,
        CancellationToken linked,
        int epoch)
    {
        caller.ThrowIfCancellationRequested();
        if (linked.IsCancellationRequested) return true;
        if (!accountChangeOwner && Volatile.Read(ref _accountChangeDepth) > 0) return true;
        return Volatile.Read(ref _dataEpoch) != epoch;
    }

    private static bool StatusIsAuthenticated(JsonElement status)
    {
        if (status.ValueKind != JsonValueKind.Object) return false;
        foreach (var property in status.EnumerateObject())
        {
            if (!string.Equals(property.Name, "authenticated", StringComparison.OrdinalIgnoreCase)) continue;
            return property.Value.ValueKind == JsonValueKind.True ||
                   (property.Value.ValueKind == JsonValueKind.String &&
                    bool.TryParse(property.Value.GetString(), out var parsed) && parsed);
        }

        return false;
    }

    private static async Task InitializeAsync()
    {
        try
        {
            // Explicit opt-in for local UI development only; normal builds never show sample scores.
            if (string.Equals(Environment.GetEnvironmentVariable("FLEXSCOREBOARD_SAMPLE_MODE"), "1", StringComparison.Ordinal))
            {
                IsAuthenticated = true;
                MaimaiAvailable = true;
                ChuniAvailable = true;
                await WidgetSyncService.PublishAllAsync();
                return;
            }

            try
            {
                await LocalBackendHost.EnsureStartedAsync();
                var status = await Backend.GetOAuthStatusAsync();
                RememberAccounts(status);
                if (StatusIsAuthenticated(status))
                {
                    IsAuthenticated = true;
                    var result = await LoadOAuthDataAsync();
                    if (result.Superseded || result.AccountChanged || (!result.MaimaiLoaded && !result.ChuniLoaded))
                        await SetLoggedOutAsync();
                }
                else
                {
                    await SetLoggedOutAsync();
                }
            }
            catch (Exception ex)
            {
                LogError("InitializeAuth", ex);
                await SetLoggedOutAsync();
            }
        }
        finally
        {
            IsInitializing = false;
            try
            {
                Window?.OnStartupCompleted();
            }
            catch (Exception ex)
            {
                LogError("StartupSplash", ex);
            }
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Window = new MainWindow();
        Window.Activate();
        Window.ApplyLaunchVisibility();
        _ = InitializeAsync();
    }

    private static Uri GetBackendBaseAddress()
    {
        var configured = Environment.GetEnvironmentVariable("FLEXSCOREBOARD_BACKEND_URL");
        var value = string.IsNullOrWhiteSpace(configured) ? "http://127.0.0.1:5188/" : configured.Trim();
        if (!value.EndsWith('/')) value += "/";
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            ? uri
            : new Uri("http://127.0.0.1:5188/");
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        LogError("UnhandledException", e.Exception);
    }

    internal static void LogError(string context, Exception exception)
    {
        try
        {
            var folder = Path.Combine(
                Windows.Storage.ApplicationData.Current.LocalFolder.Path,
                "logs");
            Directory.CreateDirectory(folder);
            File.AppendAllText(
                Path.Combine(folder, "prototype-errors.log"),
                $"[{DateTimeOffset.Now:O}] {context}: {exception}\n\n",
                Encoding.UTF8);
        }
        catch
        {
            // Error logging must never replace the original failure.
        }
    }
}
