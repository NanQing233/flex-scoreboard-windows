using System.Runtime.InteropServices;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Pages;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using FlexScoreboard.Services;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace FlexScoreboard;

public sealed partial class MainWindow : Window
{
    private TrayIcon? _trayIcon;
    private bool _exiting;
    private bool _startupPending;
    private DispatcherTimer? _syncTimer;
    private bool _syncBusy;
    private bool _accountSwitching;
    private int _accountMenuRequest;
    private DateTimeOffset _lastAutoSyncAt = DateTimeOffset.Now;

    private static readonly (string Tag, string Label, string Glyph)[] MaimaiItems =
    {
        ("overview", "概览", "\uE80F"),
        ("best15", "Best 15", "\uE735"),
        ("best35", "Best 35", "\uE734"),
        ("scores", "全部成绩", "\uE721"),
        ("ap", "AP 谱面", "\uE930"),
        ("fc", "FC 谱面", "\uE8FB"),
        ("selection", "Selection 10", "\uE8A9"),
        ("trend", "Rating 趋势", "\uE9D9"),
        ("heatmap", "上传热力", "\uE9D2"),
          ("song", "单曲聚焦", "\uE8B9"),
          ("collections", "收藏品", "\uE734"),
          ("plugins", "插件", "\uEA86"),
    };

    private static readonly (string Tag, string Label, string Glyph)[] ChunithmItems =
    {
        ("overview", "概览", "\uE80F"),
        ("new20", "New 20", "\uE735"),
        ("best30", "Best 30", "\uE734"),
        ("scores", "全部成绩", "\uE721"),
        ("aj", "AJ 谱面", "\uE930"),
        ("fc", "FC 谱面", "\uE8FB"),
        ("selection", "Selection 10", "\uE8A9"),
        ("trend", "Rating 趋势", "\uE9D9"),
        ("heatmap", "上传热力", "\uE9D2"),
          ("song", "单曲聚焦", "\uE8B9"),
          ("collections", "收藏品", "\uE734"),
          ("plugins", "插件", "\uEA86"),
    };

    private string _currentTag = string.Empty;
    private bool _songPreviewActive;
    private bool _rebuildingNav;
    private UISettings? _uiSettings;

    // ---- adaptive shell: window size memory, minimum size, collapsible pane ----
    private const double DefaultWindowWidth = 1320d;
    private const double DefaultWindowHeight = 860d;
    private const double MinWindowWidth = 1000d;
    private const double MinWindowHeight = 640d;
    // Must stay above MinWindowWidth, otherwise the pane could never collapse (the window can
    // not get narrower than the minimum). 1000–1180 wide windows get the collapsible pane.
    private const double CompactPaneThreshold = 1180d;

    private const int GWL_WNDPROC = -4;
    private const uint WM_GETMINMAXINFO = 0x0024;

    // The delegate must stay referenced for as long as the window lives, otherwise the GC
    // collects it and the subclassed window procedure calls into freed memory.
    private WndProcDelegate? _wndProcDelegate;
    private IntPtr _originalWndProc;
    private bool? _compactPaneApplied;

    public MainWindow()
    {
        InitializeComponent();
        AppTitleText.Text = AppBrand.Name;
        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppMark.ico");
            if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
        }
        catch
        {
        }

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Closing += OnAppWindowClosing;
        AppWindow.Changed += OnAppWindowChanged;
        Closed += OnWindowClosed;
        _trayIcon = new TrayIcon(
            () => DispatcherQueue.TryEnqueue(() => ShowFromTray("overview")),
            () => DispatcherQueue.TryEnqueue(() => ShowFromTray("settings")),
            () => DispatcherQueue.TryEnqueue(ExitApplication));
        _trayIcon.Show();
        ThemeService.RefreshAccent();
        ApplyTheme(ThemeService.Current);
        ApplyAppFont();
        WatchSystemTheme();
        StartAutoSync();

        InstallMinimumSizeHook();
        ConfigureWindowBounds();
        UpdatePaneModeForCurrentWidth();
        if (App.IsInitializing)
        {
            _startupPending = true;
            StartupSplash.Visibility = Visibility.Visible;
            TitleBrandPanel.Visibility = Visibility.Collapsed;
            Nav.Visibility = Visibility.Collapsed;
            return;
        }

        TitleBrandPanel.Visibility = Visibility.Visible;

        BuildNavigationForCurrentGame();
        UpdateGameSwitchVisuals();
        UpdateProfileChrome();
        SelectInitialNavigation();
    }

    public void ApplyAppFont()
    {
        var name = ShellPreferences.AppFontFamily;
        if (string.IsNullOrWhiteSpace(name))
        {
            Nav.ClearValue(Control.FontFamilyProperty);
            AppTitleText.ClearValue(TextBlock.FontFamilyProperty);
            return;
        }

        var family = new FontFamily(name);
        Nav.FontFamily = family;
        AppTitleText.FontFamily = family;
    }

    /// <summary>Hides the window when the user asked new launches to stay in the tray.</summary>
    public void ApplyLaunchVisibility()
    {
        if (ShellPreferences.HideToTrayOnLaunch)
        {
            HideToTray();
        }
    }

    /// <summary>Called once by App after backend startup + auth check + first snapshot finish.</summary>
    public void OnStartupCompleted()
    {
        if (!_startupPending) return;
        _startupPending = false;
        Nav.Visibility = Visibility.Visible;
        TitleBrandPanel.Visibility = Visibility.Visible;
        BuildNavigationForCurrentGame();
        UpdateGameSwitchVisuals();
        UpdateProfileChrome();
        SelectInitialNavigation();
        StartSplashFadeOut();
    }

    /// <summary>Fades the loading splash out over the freshly built page instead of cutting abruptly.</summary>
    private void StartSplashFadeOut()
    {
        try
        {
            StartupSplash.IsHitTestVisible = false;
            var fade = new DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = new Duration(TimeSpan.FromMilliseconds(340)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            Storyboard.SetTarget(fade, StartupSplash);
            Storyboard.SetTargetProperty(fade, "Opacity");
            var storyboard = new Storyboard();
            storyboard.Children.Add(fade);
            storyboard.Completed += (_, _) =>
            {
                StartupSplash.Visibility = Visibility.Collapsed;
                StartupSplash.Opacity = 1;
                StartupSplash.IsHitTestVisible = true;
            };
            storyboard.Begin();
        }
        catch
        {
            StartupSplash.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Brings the main window back from the tray and navigates to the requested page.</summary>
    public void ShowFromTray(string tag = "overview")
    {
        try
        {
            AppWindow.Show();
        }
        catch
        {
            ShowWindow(WinRT.Interop.WindowNative.GetWindowHandle(this), 9);
        }

        try
        {
            Activate();
        }
        catch
        {
        }

        NavigateTo(tag);
    }

    private void HideToTray()
    {
        try
        {
            AppWindow.Hide();
        }
        catch
        {
            ShowWindow(WinRT.Interop.WindowNative.GetWindowHandle(this), 0);
        }
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_exiting) return;
        if (ShellPreferences.HideToTrayOnClose)
        {
            args.Cancel = true;
            HideToTray();
            return;
        }

        _exiting = true;
        CleanupShell();
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (_exiting) return;
        _exiting = true;
        CleanupShell();
    }

    /// <summary>Tray menu 退出: stop the local service, remove the tray icon and close the app.</summary>
    public void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        CleanupShell();
        try
        {
            Close();
        }
        catch
        {
        }

        Application.Current.Exit();
    }

    private void CleanupShell()
    {
        try
        {
            _trayIcon?.Dispose();
        }
        catch
        {
        }

        _trayIcon = null;
        _syncTimer?.Stop();
        _syncTimer = null;
        LocalBackendHost.Stop();
    }

    private void StartAutoSync()
    {
        _syncTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _syncTimer.Tick += async (_, _) =>
        {
            if (_syncBusy || _exiting || App.IsInitializing || !App.IsAuthenticated || App.IsAccountChanging) return;
            var interval = TimeSpan.FromMinutes(ShellPreferences.SyncIntervalMinutes);
            if (DateTimeOffset.Now - _lastAutoSyncAt < interval) return;
            _syncBusy = true;
            try
            {
                var result = await App.LoadOAuthDataAsync();
                if (result.AccountChanged || result.Superseded) return;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                App.LogError("AutoSync", ex);
            }
            finally
            {
                _lastAutoSyncAt = DateTimeOffset.Now;
                _syncBusy = false;
            }
        };
        _syncTimer.Start();
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private void WatchSystemTheme()
    {
        try
        {
            _uiSettings = new UISettings();
            _uiSettings.ColorValuesChanged += (_, _) =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (ThemeService.Current == ThemePreference.System)
                    {
                        ThemeService.RefreshSystemTheme();
                        ApplyTheme(ThemePreference.System);
                        if (_currentTag is "overview" or "best15" or "best35" or "ap" or "fc"
                            or "selection" or "trend" or "heatmap" or "song" or "best30" or "new20" or "aj"
                            or "scores" or "collections")
                        {
                            ReloadCurrentPage();
                        }
                    }
                    else
                    {
                        ThemeService.RefreshAccent();
                        ApplyTheme(ThemeService.Current);
                    }
                });
            };
        }
        catch
        {
            // Following the system theme still works at startup if the change watcher is unavailable.
        }
    }

    public void ApplyTheme(ThemePreference preference)
    {
        Root.RequestedTheme = ThemeService.ToElementTheme(preference);
        try
        {
            Nav.Resources["NavigationViewSelectionIndicatorForeground"] = new SolidColorBrush(ThemeService.AccentColor);
        }
        catch
        {
        }
        ThemeService.ApplyBackdrop(this, Root);
        UpdateGameSwitchVisuals();
        try
        {
            var bar = AppWindow.TitleBar;
            if (preference == ThemePreference.System)
            {
                bar.ButtonForegroundColor = null;
                bar.ButtonBackgroundColor = null;
                bar.ButtonHoverBackgroundColor = null;
                bar.ButtonPressedBackgroundColor = null;
            }
            else
            {
                var dark = preference == ThemePreference.Dark;
                bar.ButtonForegroundColor = dark ? Color.FromArgb(0xFF, 0xF7, 0xF9, 0xFC) : Color.FromArgb(0xFF, 0x17, 0x1B, 0x24);
                bar.ButtonBackgroundColor = Colors.Transparent;
                bar.ButtonHoverBackgroundColor = dark ? Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x14, 0x00, 0x00, 0x00);
                bar.ButtonPressedBackgroundColor = dark ? Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x22, 0x00, 0x00, 0x00);
            }
        }
        catch
        {
            // Caption buttons keep the host theme colours if the title bar is not ready yet.
        }
    }

    private static bool IsChunithm => App.CurrentGame == GameKind.Chunithm;

    private static readonly (string Tag, string Label, string Glyph)[] LoggedOutItems =
    {
        ("account", "登录", "\uE77B"),
        ("plugins", "插件", "\uEA86"),
        ("settings", "设置", "\uE713"),
    };

    private void BuildNavigationForCurrentGame()
    {
        _rebuildingNav = true;
        try
        {
            Nav.MenuItems.Clear();
            PluginManager.Refresh();
            var items = App.IsAuthenticated ? (IsChunithm ? ChunithmItems : MaimaiItems) : LoggedOutItems;
            foreach (var (tag, label, glyph) in items)
            {
                Nav.MenuItems.Add(new NavigationViewItem
                {
                    Content = label,
                    Tag = tag,
                    Icon = new FontIcon { Glyph = glyph },
                });
            }
            foreach (var plugin in PluginManager.Installed)
            {
                foreach (var page in plugin.Manifest.Contributions.Pages)
                {
                    Nav.MenuItems.Add(new NavigationViewItem
                    {
                        Content = page.Title,
                        Tag = $"pluginpage:{plugin.Id}:{page.Id}",
                        Icon = new FontIcon { Glyph = "\uEA86" },
                    });
                }
            }
        }
        finally
        {
            _rebuildingNav = false;
        }
    }

    private void SelectInitialNavigation()
    {
        var target = App.IsAuthenticated ? "overview" : "account";
        var item = FindNavigationItem(target);
        if (item is not null)
        {
            _rebuildingNav = true;
            Nav.SelectedItem = item;
            _rebuildingNav = false;
        }

        Navigate(target);
    }

    public void NavigateTo(string tag)
    {
        if (tag == "settings")
        {
            var settingsItem = Nav.SettingsItem;
            if (settingsItem is not null && !ReferenceEquals(Nav.SelectedItem, settingsItem))
            {
                Nav.SelectedItem = settingsItem;
                return;
            }

            Navigate("settings");
            return;
        }

        if (tag == "account")
        {
            OpenAccount();
            return;
        }

        var item = FindNavigationItem(tag);
        if (item is not null && !ReferenceEquals(Nav.SelectedItem, item))
        {
            Nav.SelectedItem = item;
            return;
        }

        Navigate(tag);
    }

    public void OpenPluginPage(string pluginId, string pageId)
    {
        var tag = $"pluginpage:{pluginId}:{pageId}";
        var item = FindNavigationItem(tag);
        if (item is not null && !ReferenceEquals(Nav.SelectedItem, item))
        {
            _rebuildingNav = true;
            Nav.SelectedItem = item;
            _rebuildingNav = false;
        }
        Navigate(tag);
    }

    public void RefreshPluginNavigation()
    {
        if (_startupPending) return;
        var current = _currentTag;
        BuildNavigationForCurrentGame();
        UpdateGameSwitchVisuals();
        var item = FindNavigationItem(current);
        if (item is not null)
        {
            _rebuildingNav = true;
            Nav.SelectedItem = item;
            _rebuildingNav = false;
        }
    }

    private void OpenAccount()
    {
        _rebuildingNav = true;
        try
        {
            Nav.SelectedItem = null;
        }
        finally
        {
            _rebuildingNav = false;
        }

        Navigate("account");
    }

    private void OnPlayerCardClick(object sender, RoutedEventArgs e) => OpenAccount();

    private async void OnAccountMenuOpening(object sender, object e)
    {
        var request = ++_accountMenuRequest;
        FillAccountMenu();
        try
        {
            var payload = await App.Backend.GetOAuthAccountsAsync();
            if (request != _accountMenuRequest) return;
            App.RememberAccounts(payload);
            FillAccountMenu();
        }
        catch (Exception ex)
        {
            App.LogError("AccountMenu", ex);
            if (request != _accountMenuRequest) return;
            if (App.Accounts.Count == 0) FillAccountMenu();
        }
    }

    private void FillAccountMenu()
    {
        AccountMenu.Items.Clear();
        var accounts = App.Accounts;
        if (accounts.Count == 0)
        {
            var login = new MenuFlyoutItem { Text = "去登录" };
            login.Click += (_, _) => OpenAccount();
            AccountMenu.Items.Add(login);
            return;
        }

        foreach (var account in accounts)
        {
            var current = account.Active || string.Equals(account.Id, App.ActiveAccountId, StringComparison.Ordinal);
            var item = new MenuFlyoutItem
            {
                Text = current ? $"{account.Name}（当前）" : account.Name,
                IsEnabled = !current,
            };
            if (!current)
            {
                var id = account.Id;
                item.Click += async (_, _) => await OnAccountMenuSwitchAsync(id);
            }

            AccountMenu.Items.Add(item);
        }

        var pluginMenus = PluginManager.Menus("player").ToList();
        if (pluginMenus.Count > 0)
        {
            AccountMenu.Items.Add(new MenuFlyoutSeparator());
            foreach (var (plugin, menu) in pluginMenus)
            {
                var menuItem = new MenuFlyoutItem { Text = menu.Label };
                var pluginId = plugin.Id;
                var action = menu.Action;
                menuItem.Click += (_, _) => ExecutePluginMenuAction(pluginId, action);
                AccountMenu.Items.Add(menuItem);
            }
        }
    }

    private void ExecutePluginMenuAction(string pluginId, string action)
    {
        if (action.StartsWith("open-page:", StringComparison.OrdinalIgnoreCase))
        {
            var pageId = action[10..];
            var page = PluginManager.Find(pluginId)?.Manifest.Contributions.Pages.FirstOrDefault(p =>
                string.Equals(p.Id, pageId, StringComparison.OrdinalIgnoreCase));
            if (page is not null) OpenPluginPage(pluginId, page.Id);
        }
        else if (action.StartsWith("open-url:", StringComparison.OrdinalIgnoreCase))
        {
            var url = action[9..];
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                _ = Launcher.LaunchUriAsync(uri);
        }
    }

    private async Task OnAccountMenuSwitchAsync(string accountId)
    {
        if (_accountSwitching) return;
        if (string.IsNullOrWhiteSpace(accountId)) return;
        if (string.Equals(accountId, App.ActiveAccountId, StringComparison.Ordinal)) return;
        _accountSwitching = true;
        try
        {
            await App.SwitchAccountAsync(accountId);
        }
        catch (Exception ex)
        {
            App.LogError("SwitchAccount", ex);
        }
        finally
        {
            _accountSwitching = false;
        }
    }

    private void OnGameSwitchClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        var next = string.Equals(tag, "chunithm", StringComparison.OrdinalIgnoreCase) ? GameKind.Chunithm : GameKind.Maimai;
        if (App.CurrentGame == next) return;
        App.CurrentGame = next;
        _currentTag = string.Empty;
        BuildNavigationForCurrentGame();
        UpdateGameSwitchVisuals();
        UpdateProfileChrome();
        if (!App.IsAuthenticated)
        {
            var login = FindNavigationItem("account");
            if (login is not null)
            {
                _rebuildingNav = true;
                Nav.SelectedItem = login;
                _rebuildingNav = false;
            }

            Navigate("account");
            return;
        }

        var overview = FindNavigationItem("overview");
        if (overview is not null)
        {
            _rebuildingNav = true;
            Nav.SelectedItem = overview;
            _rebuildingNav = false;
        }

        Navigate("overview");
    }

    public void OnDataChanged()
    {
        if (_startupPending) return;
        UpdateProfileChrome();
    }

    /// <summary>Previous scores were dropped. Stay signed in, but do not keep the old page on screen.</summary>
    public void OnAccountDataCleared()
    {
        if (_startupPending) return;
        UpdateProfileChrome();
        if (_currentTag is "account" or "settings") return;
        ReloadCurrentPage();
    }

    /// <summary>Rebuilds the shell after sign-in, sign-out, or startup auth detection.</summary>
    public void OnAuthStateChanged()
    {
        if (_startupPending) return;
        BuildNavigationForCurrentGame();
        UpdateGameSwitchVisuals();
        UpdateProfileChrome();
        var target = App.IsAuthenticated ? "overview" : "account";
        var current = string.IsNullOrWhiteSpace(_currentTag) ? target : _currentTag;
        if (FindNavigationItem(current) is null)
        {
            _currentTag = string.Empty;
            current = target;
        }

        var item = FindNavigationItem(current);
        if (item is not null)
        {
            _rebuildingNav = true;
            Nav.SelectedItem = item;
            _rebuildingNav = false;
        }

        if (string.IsNullOrWhiteSpace(_currentTag) || !string.Equals(_currentTag, current, StringComparison.Ordinal))
        {
            _currentTag = string.Empty;
            Navigate(current);
        }
    }

    public void ReloadCurrentPage()
    {
        var tag = _currentTag.Length == 0 ? "overview" : _currentTag;
        _currentTag = string.Empty;
        Navigate(tag);
    }

    private void UpdateGameSwitchVisuals()
    {
        // 舞萌 DX 2027（CiRCLE）主题粉色 / 中二节奏 2027（X-VERSE-X）主题水绿色。
        // Text follows the effective theme: dark ink on light, white on dark, for both tabs.
        var light = ThemeService.IsLight;
        var maimaiBg = new SolidColorBrush(Color.FromArgb(0xFF, 0xF2, 0x4C, 0x9B));
        var chuniBg = ChuniSwitchBrush(light);
        var selectedFg = new SolidColorBrush(light ? Color.FromArgb(0xFF, 0x10, 0x17, 0x20) : Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF));
        var normalFg = Color.FromArgb(0xFF,
            light ? (byte)0x3F : (byte)0xE6,
            light ? (byte)0x48 : (byte)0xEC,
            light ? (byte)0x57 : (byte)0xF5);
        var maimaiSelected = !IsChunithm;
        MaimaiGameButton.Background = maimaiSelected ? maimaiBg : new SolidColorBrush(Colors.Transparent);
        MaimaiGameButton.Foreground = maimaiSelected ? selectedFg : new SolidColorBrush(normalFg);
        MaimaiGameButton.FontWeight = maimaiSelected ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        ChuniGameButton.Background = !maimaiSelected ? chuniBg : new SolidColorBrush(Colors.Transparent);
        ChuniGameButton.Foreground = !maimaiSelected ? selectedFg : new SolidColorBrush(normalFg);
        ChuniGameButton.FontWeight = !maimaiSelected ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
    }

    private static Brush ChuniSwitchBrush(bool light)
    {
        // Brighter, more vivid mint/cyan than the old #19C7B5. The dark-theme gradient is a
        // touch deeper so the requested white label keeps enough contrast.
        var brush = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(1, 1),
        };
        if (light)
        {
            brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0x54, 0xFA, 0xDD), Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0x0F, 0xE3, 0xC4), Offset = 1 });
        }
        else
        {
            brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0x2C, 0xF5, 0xD5), Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0x00, 0xD2, 0xBC), Offset = 1 });
        }
        return brush;
    }

    private void UpdateProfileChrome()
    {
        if (!App.IsAuthenticated)
        {
            PaneName.Text = "未登录";
            PaneRating.Text = "——";
            PaneRatingPanel.Visibility = Visibility.Collapsed;
            PaneRating.Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0x8A, 0x94, 0xA6));
            PaneAvatar.Source = RemoteImages.Load("ms-appx:///Assets/AppMark.png", 96);
            Title = AppBrand.Name;
            UpdatePlayerCardVisuals();
            return;
        }

        if (!App.IsGameAvailable(App.CurrentGame))
        {
            PaneName.Text = "未绑定";
            PaneRating.Text = "——";
            PaneRatingPanel.Visibility = Visibility.Collapsed;
            PaneRating.Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0x8A, 0x94, 0xA6));
            var fallbackAvatar = IsChunithm
                ? "ms-appx:///ProviderAssets/Widgets/Game_Chunithm.png"
                : "ms-appx:///Assets/AppMark.png";
            PaneAvatar.Source = RemoteImages.Load(fallbackAvatar, 96);
            Title = AppBrand.Name;
            UpdatePlayerCardVisuals();
            return;
        }

        PaneRatingPanel.Visibility = Visibility.Visible;
        if (IsChunithm)
        {
            var state = App.ChuniState;
            var profile = state.Profile;
            PaneName.Text = profile?.Name ?? state.PlayerName;
            PaneRating.Text = state.Rating.ToString("0.00");
            PaneRating.Foreground = GameColors.ChuniRatingBrush(state.Rating);
            PaneAvatar.Source = RemoteImages.Load(
                profile?.AvatarUrl,
                96,
                "ms-appx:///ProviderAssets/Widgets/Game_Chunithm.png");
            Title = AppBrand.Name;
        }
        else
        {
            var store = App.Store;
            var player = store.Player;
            PaneName.Text = player.Name;
            PaneRating.Text = player.Rating.ToString();
            PaneRating.Foreground = GameColors.MaimaiRatingBrush(player.Rating);
            PaneAvatar.Source = RemoteImages.Load(
                player.AvatarUrl,
                96,
                $"ms-appx:///Assets/{player.AvatarAssetName}");
            Title = AppBrand.Name;
        }

        UpdatePlayerCardVisuals();
    }

    private void UpdatePlayerCardVisuals()
    {
        var selected = string.Equals(_currentTag, "account", StringComparison.Ordinal);
        PlayerCardSurface.Background = selected
            ? new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0x8A, 0x4C))
            : new SolidColorBrush(Colors.Transparent);
    }

    private NavigationViewItem? FindNavigationItem(string tag)
    {
        foreach (var item in Nav.MenuItems.OfType<NavigationViewItem>())
        {
            if (Equals(item.Tag, tag)) return item;
        }

        foreach (var item in Nav.FooterMenuItems.OfType<NavigationViewItem>())
        {
            if (Equals(item.Tag, tag)) return item;
        }

        return null;
    }

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_rebuildingNav) return;
        if (args.IsSettingsSelected)
        {
            Navigate("settings");
            return;
        }

        if (args.SelectedItem is NavigationViewItem { Tag: string tag })
        {
            Navigate(tag);
        }
    }

    private void OnNavItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        // Selecting the already-selected Song Focus item does not raise SelectionChanged.
        // ItemInvoked still fires, so use it to leave a temporary preview and show the pinned song.
        if (_songPreviewActive && args.InvokedItemContainer is NavigationViewItem { Tag: "song" })
        {
            Navigate("song");
        }
    }

    private void Navigate(string tag)
    {
        if (string.Equals(_currentTag, tag, StringComparison.Ordinal)
            && !(tag == "song" && _songPreviewActive))
        {
            UpdatePlayerCardVisuals();
            return;
        }

        Type pageType;
        object? parameter = null;
        if (tag == "settings")
        {
            pageType = typeof(SettingsPage);
        }
        else if (tag == "plugins")
        {
            pageType = typeof(PluginPage);
        }
        else if (tag.StartsWith("pluginpage:", StringComparison.Ordinal))
        {
            var parts = tag.Split(':', 3);
            if (parts.Length == 3)
            {
                pageType = typeof(PluginHostPage);
                parameter = new PluginPageRequest(parts[1], parts[2]);
            }
            else
            {
                pageType = typeof(PluginPage);
            }
        }
        else if (tag == "account")
        {
            pageType = typeof(AccountPage);
        }
        else if (!App.IsAuthenticated)
        {
            pageType = typeof(AccountPage);
        }
        else if (!App.IsGameAvailable(App.CurrentGame))
        {
            pageType = typeof(UnboundPage);
        }
        else if (IsChunithm)
        {
            pageType = tag switch
            {
                "best30" or "new20" or "aj" or "fc" => typeof(ChuniListPage),
                "selection" => typeof(SelectionPage),
                "trend" => typeof(TrendPage),
                "heatmap" => typeof(HeatmapPage),
                "song" => typeof(SongFocusPage),
                "scores" => typeof(FullScoresPage),
                "collections" => typeof(CollectionsPage),
                _ => typeof(ChuniOverviewPage),
            };
            if (tag is "best30" or "new20" or "aj" or "fc") parameter = tag;
        }
        else
        {
            pageType = tag switch
            {
                "best15" => typeof(Best15Page),
                "best35" => typeof(Best35Page),
                "ap" => typeof(ApPage),
                "fc" => typeof(FcPage),
                "selection" => typeof(SelectionPage),
                "trend" => typeof(TrendPage),
                "heatmap" => typeof(HeatmapPage),
                "song" => typeof(SongFocusPage),
                "scores" => typeof(FullScoresPage),
                "collections" => typeof(CollectionsPage),
                _ => typeof(OverviewPage),
            };
        }

        try
        {
            if (ContentFrame.Navigate(pageType, parameter))
            {
                ContentFrame.BackStack.Clear();
            }
            _currentTag = tag;
            _songPreviewActive = false;
            UpdatePlayerCardVisuals();
        }
        catch (Exception ex)
        {
            App.LogError($"Navigate({tag})", ex);
            throw;
        }
    }

    /// <summary>Open a temporary song preview without replacing the pinned focus song.</summary>
    public void ShowSongPreview(SongPreviewRequest request)
    {
        try
        {
            if (ContentFrame.Navigate(typeof(SongFocusPage), request))
            {
                ContentFrame.BackStack.Clear();
                _currentTag = "song";
                _songPreviewActive = true;
                _rebuildingNav = true;
                Nav.SelectedItem = FindNavigationItem("song");
                _rebuildingNav = false;
                UpdatePlayerCardVisuals();
            }
        }
        catch (Exception ex)
        {
            App.LogError("ShowSongPreview", ex);
            throw;
        }
    }

    /// <summary>Navigate from a temporary preview to the pinned Single Song Focus page.</summary>
    public void ShowPinnedSong()
    {
        try
        {
            if (ContentFrame.Navigate(typeof(SongFocusPage), null))
            {
                ContentFrame.BackStack.Clear();
                _currentTag = "song";
                _songPreviewActive = false;
                _rebuildingNav = true;
                Nav.SelectedItem = FindNavigationItem("song");
                _rebuildingNav = false;
                UpdatePlayerCardVisuals();
            }
        }
        catch (Exception ex)
        {
            App.LogError("ShowPinnedSong", ex);
            throw;
        }
    }

    private void ConfigureWindowBounds()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = WindowScale(hwnd);
        var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        var work = display.WorkArea;

        // Restore the last size when one was saved and it is at least the minimum size;
        // otherwise fall back to the original 1320x860 default.
        var savedWidth = ShellPreferences.WindowWidth;
        var savedHeight = ShellPreferences.WindowHeight;
        var hasSavedSize = savedWidth >= MinWindowWidth && savedHeight >= MinWindowHeight;
        var logicalWidth = hasSavedSize ? savedWidth : DefaultWindowWidth;
        var logicalHeight = hasSavedSize ? savedHeight : DefaultWindowHeight;

        // Never exceed the work area of the current display.
        var targetWidth = Math.Min((int)(logicalWidth * scale), work.Width);
        var targetHeight = Math.Min((int)(logicalHeight * scale), work.Height);
        AppWindow.Resize(new SizeInt32(targetWidth, targetHeight));
        AppWindow.Move(new PointInt32(
            work.X + Math.Max(0, (work.Width - targetWidth) / 2),
            work.Y + Math.Max(0, (work.Height - targetHeight) / 2)));
    }

    /// <summary>Window DPI as a scale factor; falls back to 100% when the DPI cannot be read.</summary>
    private static double WindowScale(IntPtr hwnd)
    {
        var dpi = GetDpiForWindow(hwnd);
        return dpi > 0 ? dpi / 96.0 : 1.0;
    }

    /// <summary>Remembers the window size and re-evaluates the pane mode whenever the window is resized.</summary>
    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidSizeChange) return;
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var scale = WindowScale(hwnd);
            var size = sender.Size;
            var width = (int)Math.Round(size.Width / scale);
            var height = (int)Math.Round(size.Height / scale);
            if (width > 0 && height > 0)
            {
                ShellPreferences.WindowWidth = width;
                ShellPreferences.WindowHeight = height;
            }

            var compact = width < CompactPaneThreshold;
            DispatcherQueue.TryEnqueue(() => ApplyPaneMode(compact));
        }
        catch
        {
            // Losing the size memory or the pane switch must never break the shell.
        }
    }

    /// <summary>Applies the initial pane mode from the window width the shell started with.</summary>
    private void UpdatePaneModeForCurrentWidth()
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var scale = WindowScale(hwnd);
            ApplyPaneMode(AppWindow.Size.Width / scale < CompactPaneThreshold);
        }
        catch
        {
        }
    }

    /// <summary>Narrow windows get a collapsible pane; wide windows keep the fixed expanded pane.</summary>
    private void ApplyPaneMode(bool compact)
    {
        if (_compactPaneApplied == compact) return;
        _compactPaneApplied = compact;
        try
        {
            Nav.PaneDisplayMode = compact ? NavigationViewPaneDisplayMode.LeftMinimal : NavigationViewPaneDisplayMode.Left;
            Nav.IsPaneToggleButtonVisible = compact;
            Nav.IsPaneOpen = !compact;
        }
        catch
        {
            // Retry on the next size change instead of leaving the state half applied.
            _compactPaneApplied = null;
        }
    }

    /// <summary>Subclasses the window so WM_GETMINMAXINFO enforces a minimum track size.</summary>
    private void InstallMinimumSizeHook()
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            if (hwnd == IntPtr.Zero) return;

            var callback = new WndProcDelegate(WndProc);
            var previous = SetWindowLongPtr(hwnd, GWL_WNDPROC, Marshal.GetFunctionPointerForDelegate(callback));
            if (previous == IntPtr.Zero)
            {
                // Subclassing failed: give up silently, the window simply keeps no minimum size.
                return;
            }

            // Keep both alive: the delegate is owned by the window procedure from here on.
            _wndProcDelegate = callback;
            _originalWndProc = previous;
        }
        catch
        {
            _wndProcDelegate = null;
            _originalWndProc = IntPtr.Zero;
        }
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_GETMINMAXINFO && _originalWndProc != IntPtr.Zero)
        {
            try
            {
                var scale = WindowScale(hWnd);
                var info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                var minWidth = (int)Math.Ceiling(MinWindowWidth * scale);
                var minHeight = (int)Math.Ceiling(MinWindowHeight * scale);
                if (info.ptMinTrackSize.X < minWidth) info.ptMinTrackSize.X = minWidth;
                if (info.ptMinTrackSize.Y < minHeight) info.ptMinTrackSize.Y = minHeight;
                Marshal.StructureToPtr(info, lParam, false);
            }
            catch
            {
                // Keep the structure untouched and let the original procedure decide.
            }
        }

        return _originalWndProc == IntPtr.Zero
            ? IntPtr.Zero
            : CallWindowProc(_originalWndProc, hWnd, msg, wParam, lParam);
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
