using System.Diagnostics;
using FlexScoreboard.Core.Services;
using FlexScoreboard.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.System;

namespace FlexScoreboard.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _syncingTheme = true;
    private bool _syncingShell = true;
    private readonly DispatcherTimer _memoryTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _fontsLoaded;
    private int _memoryWatch;
    private bool _proxyReady;
    private int _serviceRestart;

    public SettingsPage()
    {
        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            App.LogError("SettingsPage.InitializeComponent", ex);
            throw;
        }
        AboutAppNameText.Text = AppBrand.Name;
        _syncingTheme = true;
        ThemeModeBox.SelectedIndex = ThemeService.Current switch
        {
            ThemePreference.Light => 1,
            ThemePreference.Dark => 2,
            _ => 0,
        };
        _syncingTheme = false;
        _syncingShell = true;
        CloseBehaviorBox.SelectedIndex = ShellPreferences.HideToTrayOnClose ? 1 : 0;
        HideOnLaunchToggle.IsOn = ShellPreferences.HideToTrayOnLaunch;
        try
        {
            LoadFontChoices();
        }
        catch (Exception ex)
        {
            App.LogError("SettingsPage.LoadFontChoices", ex);
        }
        ScoreDisplayCountBox.SelectedIndex = ShellPreferences.ScoreDisplayCount switch
        {
            50 => 0,
            200 => 2,
            500 => 3,
            1000 => 4,
            1500 => 5,
            0 => 6,
            _ => 1,
        };
        _syncingShell = false;
        _memoryTimer.Tick += (_, _) => RefreshMemory();
        Loaded += async (_, _) =>
        {
            var watch = ++_memoryWatch;
            try
            {
                await LoadStartupStateAsync();
                if (watch != _memoryWatch)
                {
                    return;
                }

                RefreshMemory();
                _memoryTimer.Start();
            }
            catch (Exception ex)
            {
                App.LogError("SettingsPage.Loaded", ex);
            }
        };
        Unloaded += (_, _) =>
        {
            _memoryWatch++;
            _memoryTimer.Stop();
        };
        // SelectedIndex / Text 会同步触发事件。此时 _proxyReady 仍为 false，处理函数直接返回，
        // 不会写入设置，也不会重置图片或重启本地服务。
        try
        {
            ConfigureProxyControls();
        }
        catch (Exception ex)
        {
            App.LogError("SettingsPage.ConfigureProxyControls", ex);
            throw;
        }
        _proxyReady = true;
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingTheme || ThemeModeBox?.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (!Enum.TryParse<ThemePreference>(tag, ignoreCase: true, out var preference)) return;
        ThemeService.Set(preference, App.Window);
    }

    private async Task LoadStartupStateAsync()
    {
        try
        {
            var state = await StartupManager.GetStateAsync();
            _syncingShell = true;
            StartupToggle.IsOn = StartupManager.IsEnabled(state);
            StartupToggle.IsEnabled = state is not (AppStartupState.Unavailable or AppStartupState.DisabledByPolicy);
            _syncingShell = false;
        }
        catch
        {
            _syncingShell = false;
        }
    }

    private async void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_syncingShell) return;
        var wantEnabled = StartupToggle.IsOn;
        _syncingShell = true;
        StartupToggle.IsEnabled = false;
        try
        {
            var state = await StartupManager.SetEnabledAsync(wantEnabled);
            StartupToggle.IsOn = StartupManager.IsEnabled(state);
            StartupToggle.IsEnabled = state is not (AppStartupState.Unavailable or AppStartupState.DisabledByPolicy);
        }
        finally
        {
            _syncingShell = false;
        }
    }

    private void OnFontDropDownOpened(object sender, object e)
    {
        if (_fontsLoaded)
        {
            return;
        }

        _fontsLoaded = true;
        IReadOnlyList<string> families;
        try
        {
            families = FontService.InstalledFamilies();
        }
        catch
        {
            families = Array.Empty<string>();
        }

        var current = ShellPreferences.AppFontFamily;
        _syncingShell = true;
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in FontFamilyBox.Items)
        {
            if (existing is ComboBoxItem item && item.Tag is string tag)
            {
                present.Add(tag);
            }
        }

        foreach (var name in families)
        {
            if (present.Add(name))
            {
                FontFamilyBox.Items.Add(new ComboBoxItem { Content = name, Tag = name });
            }
        }

        for (var i = 0; i < FontFamilyBox.Items.Count; i++)
        {
            if (FontFamilyBox.Items[i] is ComboBoxItem item
                && string.Equals(item.Tag as string, current, StringComparison.OrdinalIgnoreCase))
            {
                FontFamilyBox.SelectedIndex = i;
                break;
            }
        }

        _syncingShell = false;
    }

    private void LoadFontChoices()
    {
        FontFamilyBox.Items.Clear();
        FontFamilyBox.Items.Add(new ComboBoxItem { Content = "跟随系统", Tag = string.Empty });
        _fontsLoaded = false;

        var current = ShellPreferences.AppFontFamily;
        if (current.Length > 0)
        {
            FontFamilyBox.Items.Add(new ComboBoxItem { Content = current, Tag = current });
            FontFamilyBox.SelectedIndex = 1;
        }
        else
        {
            FontFamilyBox.SelectedIndex = 0;
        }
    }

    private void OnFontFamilyChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingShell) return;
        if (FontFamilyBox.SelectedItem is not ComboBoxItem item) return;
        ShellPreferences.AppFontFamily = item.Tag as string ?? string.Empty;
        App.Window?.ApplyAppFont();
    }

    private void OnHideOnLaunchToggled(object sender, RoutedEventArgs e)
    {
        if (_syncingShell) return;
        ShellPreferences.HideToTrayOnLaunch = HideOnLaunchToggle.IsOn;
    }

    private void RefreshMemory()
    {
        try
        {
            var appBytes = Process.GetCurrentProcess().WorkingSet64;
            long serviceBytes = 0;
            var serviceRunning = false;
            foreach (var process in Process.GetProcessesByName("FlexScoreboard.Backend")
                .Concat(Process.GetProcessesByName("FlexScoreboard.Backend")))
            {
                try
                {
                    serviceBytes += process.WorkingSet64;
                    serviceRunning = true;
                }
                catch
                {
                }
                finally
                {
                    process.Dispose();
                }
            }

            var serviceText = serviceRunning ? FormatMegabytes(serviceBytes) : "未运行";
            MemoryText.Text = $"应用 {FormatMegabytes(appBytes)}  ·  服务 {serviceText}";
        }
        catch
        {
            MemoryText.Text = "暂时读不到内存占用";
        }
    }

    private static string FormatMegabytes(long bytes)
    {
        var megabytes = bytes / (1024d * 1024d);
        return megabytes.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
    }

    private async void OnAuthorClick(object sender, RoutedEventArgs e)
    {
        await Launcher.LaunchUriAsync(new Uri("https://github.com/NanQing233/flex-scoreboard-windows"));
    }

    private async void OnLicenseClick(object sender, RoutedEventArgs e)
    {
        await Launcher.LaunchUriAsync(new Uri("https://github.com/NanQing233/flex-scoreboard-windows/blob/main/LICENSE"));
    }

    private void OnCloseBehaviorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingShell) return;
        if (CloseBehaviorBox.SelectedItem is ComboBoxItem { Tag: string tag })
        {
            ShellPreferences.HideToTrayOnClose = string.Equals(tag, "tray", StringComparison.OrdinalIgnoreCase);
        }
    }

    private void OnScoreDisplayCountChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingShell) return;
        if (ScoreDisplayCountBox.SelectedItem is ComboBoxItem { Tag: string tag }
            && int.TryParse(tag, out var count))
        {
            ShellPreferences.ScoreDisplayCount = count;
        }
    }

    private void ConfigureProxyControls()
    {
        var settings = ProxySettings.Current;
        SelectProxyMode(AppProxyModeBox, settings.Application.Mode);
        AppProxyAddressBox.Text = settings.ApplicationCustomAddress ?? string.Empty;
        ApplyAppProxyEditor();
        SelectProxyMode(PluginProxyModeBox, settings.PluginDownload.Mode);
        PluginProxyAddressBox.Text = settings.PluginDownloadCustomAddress ?? string.Empty;
        ApplyPluginProxyEditor();
    }

    private void OnAppProxyModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_proxyReady) return;
        ApplyAppProxyEditor();
        CommitApplicationProxy();
    }

    private void OnAppProxyAddressChanged(object sender, TextChangedEventArgs e)
    {
        if (!_proxyReady || !IsCustomMode(AppProxyModeBox)) return;
        CommitApplicationProxy();
    }

    private void OnPluginProxyModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_proxyReady) return;
        ApplyPluginProxyEditor();
        CommitPluginProxy();
    }

    private void OnPluginProxyAddressChanged(object sender, TextChangedEventArgs e)
    {
        if (!_proxyReady || !IsCustomMode(PluginProxyModeBox)) return;
        CommitPluginProxy();
    }

    private void ApplyAppProxyEditor()
    {
        var custom = IsCustomMode(AppProxyModeBox);
        AppProxyAddressBox.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        if (!custom) AppProxyErrorText.Visibility = Visibility.Collapsed;
    }

    private void ApplyPluginProxyEditor()
    {
        var custom = IsCustomMode(PluginProxyModeBox);
        PluginProxyAddressBox.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        if (!custom) PluginProxyErrorText.Visibility = Visibility.Collapsed;
    }

    private void CommitApplicationProxy()
    {
        var mode = SelectedProxyMode(AppProxyModeBox);
        if (IsCustomMode(AppProxyModeBox)
            && !ProxySettings.Choice.TryParseAddress(AppProxyAddressBox.Text, out _))
        {
            AppProxyErrorText.Visibility = Visibility.Visible;
            return;
        }

        AppProxyErrorText.Visibility = Visibility.Collapsed;
        if (!ProxySettings.Current.TryUpdateApplication(mode, AppProxyAddressBox.Text)) return;
        RemoteImages.Reset();
        _ = RestartOwnedServiceAsync();
    }

    private void CommitPluginProxy()
    {
        var mode = SelectedProxyMode(PluginProxyModeBox);
        if (IsCustomMode(PluginProxyModeBox)
            && !ProxySettings.Choice.TryParseAddress(PluginProxyAddressBox.Text, out _))
        {
            PluginProxyErrorText.Visibility = Visibility.Visible;
            return;
        }

        PluginProxyErrorText.Visibility = Visibility.Collapsed;
        ProxySettings.Current.TryUpdatePluginDownload(mode, PluginProxyAddressBox.Text);
    }

    private async Task RestartOwnedServiceAsync()
    {
        var generation = ++_serviceRestart;
        try
        {
            await LocalBackendHost.EnsureStartedAsync();
        }
        catch (Exception)
        {
            if (generation != _serviceRestart) return;
            try
            {
                AppProxyRestartText.Visibility = Visibility.Visible;
            }
            catch
            {
                // 页面已经离开时不再改界面。
            }

            return;
        }

        if (generation != _serviceRestart) return;
        try
        {
            AppProxyRestartText.Visibility = Visibility.Collapsed;
        }
        catch
        {
        }
    }

    private static bool IsCustomMode(ComboBox box)
        => string.Equals(SelectedProxyMode(box), ProxySettings.Choice.CustomMode, StringComparison.Ordinal);

    private static string SelectedProxyMode(ComboBox box)
        => box.SelectedItem is ComboBoxItem { Tag: string tag } && tag.Length > 0
            ? tag
            : ProxySettings.Choice.SystemMode;

    private static void SelectProxyMode(ComboBox box, string mode)
    {
        for (var i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is ComboBoxItem item
                && string.Equals(item.Tag as string, mode, StringComparison.Ordinal))
            {
                box.SelectedIndex = i;
                return;
            }
        }

        box.SelectedIndex = 0;
    }

}
