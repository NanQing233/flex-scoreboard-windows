using System.Globalization;
using System.Text.Json;
using FlexScoreboard.Controls;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using FlexScoreboard.Services;
using FlexScoreboard.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
using Windows.System;

namespace FlexScoreboard.Pages;

public sealed partial class PluginPage : Page
{
    private bool _busyInstall;
    private bool _loadingMarket;
    private CancellationTokenSource? _marketCts;
    private IReadOnlyList<MarketplacePlugin> _marketItems = Array.Empty<MarketplacePlugin>();

    public PluginPage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            PluginManager.Refresh();
            RenderInstalled();
            RenderUiSlot();
            await RefreshMarketplaceAsync();
        };
        Unloaded += (_, _) =>
        {
            _marketCts?.Cancel();
            _marketCts?.Dispose();
            _marketCts = null;
        };
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        PluginManager.Refresh();
        RenderInstalled();
        RenderUiSlot();
        _ = RefreshMarketplaceAsync();
    }

    private async void OnRefreshMarketplaceClick(object sender, RoutedEventArgs e) => await RefreshMarketplaceAsync();

    private void RenderUiSlot()
    {
        var items = PluginManager.Ui("plugins").ToList();
        if (items.Count == 0)
        {
            PluginsUiSlotHost.Child = null;
            PluginsUiSlotHost.Visibility = Visibility.Collapsed;
            return;
        }
        var panel = new StackPanel { Spacing = 8 };
        foreach (var (plugin, ui) in items)
            panel.Children.Add(new PluginWebBanner(plugin.Id, ui) { Height = 72 });
        PluginsUiSlotHost.Child = panel;
        PluginsUiSlotHost.Visibility = Visibility.Visible;
    }

    // ------------------------------------------------------------------ install

    private async void OnInstallClick(object sender, RoutedEventArgs e)
    {
        var value = InstallBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            ShowInfo(InstallInfoBar, InfoBarSeverity.Warning, "请输入插件的包名、GitHub 仓库地址或本地目录路径。");
            return;
        }
        PluginInstallInput input;
        try
        {
            input = PluginInstaller.ResolveInstallInput(value);
        }
        catch (PluginInstallException ex)
        {
            ShowInfo(InstallInfoBar, InfoBarSeverity.Warning, ex.Message);
            return;
        }

        Func<Func<PluginManifest, Task<bool>>, Task<InstalledPlugin>> install;
        string source;
        switch (input.Source)
        {
            case PluginInstallSource.Npm:
                install = confirm => PluginInstaller.InstallFromNpmAsync(input.Value, confirmInstall: confirm);
                source = "npm";
                break;
            case PluginInstallSource.GitHub:
                install = confirm => PluginInstaller.InstallFromGitHubAsync(input.Value, confirmInstall: confirm);
                source = "GitHub";
                break;
            case PluginInstallSource.LocalFolder:
                install = confirm => PluginInstaller.InstallFromLocalFolderAsync(input.Value, confirmInstall: confirm);
                source = "本地目录";
                break;
            default:
                return;
        }
        await RunInstallAsync(install, source);
    }

    private async Task RunInstallAsync(Func<Func<PluginManifest, Task<bool>>, Task<InstalledPlugin>> install, string source, MarketplacePlugin? marketItem = null)
    {
        if (_busyInstall) return;
        _busyInstall = true;
        InstallProgress.Visibility = Visibility.Visible;
        InstallProgress.IsActive = true;
        InstallButton.IsEnabled = false;
        InstallInfoBar.IsOpen = false;
        try
        {
            var plugin = await install(manifest => ConfirmInstallAsync(manifest, source, PluginManager.HighTrustLabel(manifest)));
            PluginManager.Refresh();
            await WidgetSyncService.PublishAllAsync();
            App.Window?.RefreshPluginNavigation();
            RenderInstalled();
            RenderUiSlot();
            ShowInfo(InstallInfoBar, InfoBarSeverity.Success, $"已安装「{plugin.Manifest.DisplayName}」{plugin.Manifest.Version}。");
            if (marketItem is not null)
            {
                marketItem.Installed = true;
                RenderMarketplace();
            }
        }
        catch (PluginInstallDeclinedException)
        {
            ShowInfo(InstallInfoBar, InfoBarSeverity.Informational, "已取消安装。");
        }
        catch (Exception ex)
        {
            ShowInfo(InstallInfoBar, InfoBarSeverity.Error, ex is PluginInstallException ? ex.Message : "安装失败，请稍后重试。");
        }
        finally
        {
            _busyInstall = false;
            InstallProgress.IsActive = false;
            InstallProgress.Visibility = Visibility.Collapsed;
            InstallButton.IsEnabled = true;
        }
    }

    private async Task<bool> ConfirmInstallAsync(PluginManifest manifest, string source, string? riskLabel)
    {
        var displayName = manifest.DisplayName;
        var message = $"将从「{source}」安装「{displayName}」\nID：{manifest.Id}\n版本：{manifest.Version}\n\n";
        var existing = PluginManager.Find(manifest.Id);
        if (existing is not null)
        {
            var oldSource = string.IsNullOrWhiteSpace(existing.InstallSource)
                ? "未记录"
                : DescribeInstallSource(existing.InstallSource);
            message += $"已安装同 ID 插件：「{existing.Manifest.DisplayName}」{existing.Manifest.Version}\n"
                + $"ID：{existing.Id}\n旧来源：{oldSource}\n\n"
                + "继续将替换该插件的文件；如果来源不同或旧来源未记录，旧设置会先备份到插件数据目录，再被清除，避免旧规则在重装后重新生效。\n\n";
        }
        message += "插件由第三方提供，安装后会运行本机代码并可能访问网络；请只安装你信任的插件。";
        if (!string.IsNullOrWhiteSpace(riskLabel))
            message += $"\n\n该插件声明：{riskLabel}。启用后可能获得当前用户权限，风险由你自行判断。";
        var dialog = new ContentDialog
        {
            Title = "安装前确认",
            Content = message,
            PrimaryButtonText = "继续安装",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static string DescribeInstallSource(string source)
    {
        if (source.StartsWith("npm:", StringComparison.OrdinalIgnoreCase)) return "npm（" + source[4..] + "）";
        if (source.StartsWith("GitHub:", StringComparison.OrdinalIgnoreCase)) return "GitHub（" + source[7..] + "）";
        if (source.StartsWith("local:", StringComparison.OrdinalIgnoreCase)) return "本地目录（" + source[6..] + "）";
        return source;
    }

    // ------------------------------------------------------------------ installed

    private void RenderInstalled()
    {
        InstalledPanel.Children.Clear();
        var plugins = PluginManager.Installed;
        InstalledCountText.Text = plugins.Count == 0 ? "" : $"{plugins.Count} 个插件";
        InstalledEmptyText.Visibility = plugins.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var errors = PluginManager.LoadErrors;
        LoadErrorsText.Text = errors.Count == 0 ? "" : "以下插件目录无法加载：" + string.Join("；", errors);
        LoadErrorsText.Visibility = errors.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        foreach (var plugin in plugins)
            InstalledPanel.Children.Add(BuildInstalledCard(plugin));
    }

    private Border BuildInstalledCard(InstalledPlugin plugin)
    {
        var manifest = plugin.Manifest;
        var content = new StackPanel { Spacing = 10 };

        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = new Border
        {
            Width = 46,
            Height = 46,
            CornerRadius = new CornerRadius(12),
            Background = PageUi.Subtle,
            Child = new FontIcon { Glyph = "\uEA86", FontSize = 22, Foreground = PageUi.AccentText },
        };
        header.Children.Add(icon);
        var titleStack = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(PageUi.Text(manifest.DisplayName, "AppSectionTitleStyle", 18, Microsoft.UI.Text.FontWeights.SemiBold));
        titleStack.Children.Add(PageUi.Text(
            $"v{manifest.Version}" + (string.IsNullOrWhiteSpace(manifest.Author) ? "" : $" · {manifest.Author}"),
            "AppCaptionTextStyle"));
        Grid.SetColumn(titleStack, 1);
        header.Children.Add(titleStack);
        var remove = new Button { Content = "卸载", Height = 34, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(remove, $"卸载 {manifest.DisplayName}");
        remove.Click += async (_, _) => await ConfirmUninstallAsync(plugin);
        Grid.SetColumn(remove, 2);
        header.Children.Add(remove);
        content.Children.Add(header);

        if (!string.IsNullOrWhiteSpace(manifest.Description))
            content.Children.Add(PageUi.Text(manifest.Description, "AppSecondaryTextStyle"));
        var riskBadge = PluginManager.HighTrustLabel(manifest);
        if (!string.IsNullOrWhiteSpace(riskBadge))
            content.Children.Add(PageUi.Badge(riskBadge));

        var badges = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var counts = new List<string>();
        if (manifest.Contributions.Pages.Count > 0) counts.Add($"页面 {manifest.Contributions.Pages.Count}");
        if (manifest.Contributions.OverviewCards.Count > 0) counts.Add($"概览卡片 {manifest.Contributions.OverviewCards.Count}");
        if (manifest.Contributions.Settings.Count > 0) counts.Add($"设置项 {manifest.Contributions.Settings.Count}");
        if (manifest.Contributions.Menus.Count > 0) counts.Add($"菜单 {manifest.Contributions.Menus.Count}");
        if (manifest.Contributions.Ui.Count > 0) counts.Add($"UI {manifest.Contributions.Ui.Count}");
        if (counts.Count == 0) counts.Add("基础插件");
        foreach (var count in counts) badges.Children.Add(PageUi.Badge(count));
        content.Children.Add(badges);

        if (manifest.Contributions.Pages.Count > 0)
        {
            var pages = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            foreach (var page in manifest.Contributions.Pages)
            {
                var pageId = page.Id;
                var button = new Button { Content = $"打开 {page.Title}", Height = 34 };
                button.Click += (_, _) => App.Window?.OpenPluginPage(plugin.Id, pageId);
                pages.Children.Add(button);
            }
            content.Children.Add(pages);
        }

        if (manifest.Contributions.OverviewCards.Count > 0)
        {
            var cardNames = string.Join("、", manifest.Contributions.OverviewCards.Select(c => c.Title));
            content.Children.Add(PageUi.Text($"概览卡片：{cardNames}。到对应游戏的「概览」页即可看到；点击右上角「自定义」可以调整位置、大小或隐藏。",
                "AppCaptionTextStyle"));
        }

        if (manifest.Contributions.Settings.Count > 0)
        {
            content.Children.Add(PageUi.Divider());
            content.Children.Add(PageUi.Text("插件设置", "AppSectionTitleStyle", 15, Microsoft.UI.Text.FontWeights.SemiBold));
            var settingsPanel = new StackPanel { Spacing = 10 };
            foreach (var setting in manifest.Contributions.Settings)
                settingsPanel.Children.Add(BuildSettingControl(plugin, setting));
            content.Children.Add(settingsPanel);
        }

        return PageUi.Card(content, 16, 14);
    }

    private FrameworkElement BuildSettingControl(InstalledPlugin plugin, PluginSettingContribution definition)
    {
        var current = PluginManager.GetEffectiveSetting(plugin.Id, definition);
        var stack = new StackPanel { Spacing = 4 };
        stack.Children.Add(PageUi.Text(definition.Title, "AppBodyTextStyle", 13, Microsoft.UI.Text.FontWeights.SemiBold));
        if (!string.IsNullOrWhiteSpace(definition.Description))
            stack.Children.Add(PageUi.Text(definition.Description, "AppCaptionTextStyle"));

        switch (definition.Type.ToLowerInvariant())
        {
            case "toggle":
            {
                var toggle = new ToggleSwitch
                {
                    IsOn = current is { ValueKind: JsonValueKind.True } ||
                           (current is { ValueKind: JsonValueKind.String } && bool.TryParse(current.Value.GetString(), out var b) && b),
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                toggle.Toggled += (_, _) => SaveSetting(plugin.Id, definition.Key, toggle.IsOn);
                stack.Children.Add(toggle);
                break;
            }
            case "number":
            {
                var box = new NumberBox
                {
                    Width = 160,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Value = ReadNumber(current),
                };
                box.ValueChanged += (_, _) =>
                {
                    if (!double.IsNaN(box.Value) && !double.IsInfinity(box.Value))
                        SaveSetting(plugin.Id, definition.Key, box.Value);
                };
                stack.Children.Add(box);
                break;
            }
            case "select":
            {
                var combo = new ComboBox { Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
                var selected = 0;
                for (var i = 0; i < definition.Options.Count; i++)
                {
                    var option = definition.Options[i];
                    combo.Items.Add(new ComboBoxItem { Content = string.IsNullOrWhiteSpace(option.Label) ? option.Value : option.Label, Tag = option.Value });
                    if (string.Equals(ReadString(current), option.Value, StringComparison.OrdinalIgnoreCase)) selected = i;
                }
                combo.SelectedIndex = selected;
                combo.SelectionChanged += (_, _) =>
                {
                    if (combo.SelectedItem is ComboBoxItem { Tag: string value })
                        SaveSetting(plugin.Id, definition.Key, value);
                };
                stack.Children.Add(combo);
                break;
            }
            default:
            {
                var box = new TextBox
                {
                    PlaceholderText = definition.Placeholder,
                    Text = ReadString(current),
                    MaxWidth = 420,
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                box.TextChanged += (_, _) => SaveSetting(plugin.Id, definition.Key, box.Text);
                stack.Children.Add(box);
                break;
            }
        }
        return stack;
    }

    private void SaveSetting(string pluginId, string key, object value)
    {
        try
        {
            PluginManager.SetSetting(pluginId, key, JsonSerializer.SerializeToElement(value));
        }
        catch (Exception ex)
        {
            ShowInfo(InstallInfoBar, InfoBarSeverity.Error, ex.Message);
        }
    }

    private static string ReadString(JsonElement? value) => value switch
    {
        { ValueKind: JsonValueKind.String } => value.Value.GetString() ?? "",
        { ValueKind: JsonValueKind.True } => "true",
        { ValueKind: JsonValueKind.False } => "false",
        { ValueKind: JsonValueKind.Number } => value.Value.GetRawText(),
        _ => "",
    };

    private static double ReadNumber(JsonElement? value)
    {
        if (value is { ValueKind: JsonValueKind.Number } && value.Value.TryGetDouble(out var number)) return number;
        if (value is { ValueKind: JsonValueKind.String } && double.TryParse(value.Value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return parsed;
        return 0;
    }

    private async Task ConfirmUninstallAsync(InstalledPlugin plugin)
    {
        var dialog = new ContentDialog
        {
            Title = $"卸载 {plugin.Manifest.DisplayName}",
            Content = "插件文件和该插件的设置将被删除；宿主应用和其他插件不受影响。",
            PrimaryButtonText = "卸载",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        try
        {
            PluginManager.Uninstall(plugin.Id);
            await WidgetSyncService.PublishAllAsync();
            App.Window?.RefreshPluginNavigation();
            RenderInstalled();
            RenderUiSlot();
            ShowInfo(InstallInfoBar, InfoBarSeverity.Success, $"已卸载「{plugin.Manifest.DisplayName}」。");
        }
        catch (Exception ex)
        {
            ShowInfo(InstallInfoBar, InfoBarSeverity.Error, ex.Message);
        }
    }

    // ------------------------------------------------------------------ marketplace

    private async Task RefreshMarketplaceAsync()
    {
        if (_loadingMarket) return;
        _loadingMarket = true;
        _marketCts?.Cancel();
        _marketCts?.Dispose();
        _marketCts = new CancellationTokenSource(TimeSpan.FromSeconds(50));
        MarketProgress.Visibility = Visibility.Visible;
        MarketProgress.IsActive = true;
        RefreshMarketButton.IsEnabled = false;
        MarketStatusText.Text = "正在实时读取 GitHub 和 npm…";
        MarketInfoBar.IsOpen = false;
        try
        {
            var items = await PluginMarketplace.SearchAsync(_marketCts.Token);
            _marketItems = items;
            RenderMarketplace();
            MarketStatusText.Text = items.Count == 0 ? "暂未发现插件" : $"已发现 {items.Count} 个插件";
            MarketEmptyText.Text = "暂未发现插件。GitHub 和 npm 上带有 fsw-plugin topic 的仓库会出现在这里。";
            MarketEmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
            MarketStatusText.Text = "读取超时，请重试";
        }
        catch (Exception ex)
        {
            MarketStatusText.Text = "读取失败";
            ShowInfo(MarketInfoBar, InfoBarSeverity.Warning, ex.Message);
        }
        finally
        {
            _loadingMarket = false;
            MarketProgress.IsActive = false;
            MarketProgress.Visibility = Visibility.Collapsed;
            RefreshMarketButton.IsEnabled = true;
        }
    }

    private void RenderMarketplace()
    {
        MarketPanel.Children.Clear();
        foreach (var item in _marketItems)
            MarketPanel.Children.Add(BuildMarketCard(item));
    }

    private Border BuildMarketCard(MarketplacePlugin item)
    {
        var isNpm = string.Equals(item.Source, "npm", StringComparison.OrdinalIgnoreCase);
        var displayName = isNpm ? item.PackageName : item.FullName;
        var sourceLabel = isNpm ? "npm" : "GitHub";
        var content = new StackPanel { Spacing = 8 };
        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = new Image { Width = 48, Height = 48, Stretch = Stretch.Uniform };
        void SetDefaultIcon() => icon.Source = new SvgImageSource(new Uri(
            ActualTheme == ElementTheme.Dark ? "ms-appx:///Assets/market-default-dark.svg" : "ms-appx:///Assets/market-default-light.svg"));
        SetDefaultIcon();
        header.Children.Add(icon);
        _ = LoadMarketIconAsync(icon, item, SetDefaultIcon, _marketCts?.Token ?? CancellationToken.None);
        var title = new StackPanel { Spacing = 3 };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        titleRow.Children.Add(PageUi.Text(displayName, "AppSectionTitleStyle", 17, Microsoft.UI.Text.FontWeights.SemiBold));
        if (item.IsOfficial)
            titleRow.Children.Add(new Border
            {
                Background = PageUi.Subtle,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = PageUi.Text("官方", "AppCaptionTextStyle"),
            });
        title.Children.Add(titleRow);
        title.Children.Add(PageUi.Text(
            (isNpm ? "npm 包" : $"★ {item.Stars}") + $" · 最近更新 {FormatDate(item.UpdatedAt)}" + (item.Installed ? " · 已安装" : ""),
            "AppCaptionTextStyle"));
        if (!string.IsNullOrWhiteSpace(item.RiskLabel))
            title.Children.Add(PageUi.Badge(item.RiskLabel));
        Grid.SetColumn(title, 1);
        header.Children.Add(title);

        var install = new Button
        {
            Content = item.Installed ? "重新安装" : "安装",
            Height = 34,
            VerticalAlignment = VerticalAlignment.Top,
        };
        AutomationProperties.SetName(install, $"从 {sourceLabel} 安装 {displayName}");
        install.Click += async (_, _) =>
        {
            InstallBox.Text = displayName;
            await RunInstallAsync(
                confirm => isNpm ? PluginInstaller.InstallFromNpmAsync(item.PackageName, confirmInstall: confirm) : PluginInstaller.InstallFromGitHubAsync(item.FullName, confirmInstall: confirm),
                sourceLabel,
                item);
        };
        Grid.SetColumn(install, 2);
        header.Children.Add(install);
        content.Children.Add(header);

        content.Children.Add(PageUi.Text(
            string.IsNullOrWhiteSpace(item.Description) ? "这个仓库还没有填写描述。" : item.Description,
            "AppSecondaryTextStyle"));

        if (item.Images.Count > 0)
        {
            var scroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollMode = ScrollMode.Enabled,
                VerticalScrollMode = ScrollMode.Disabled,
            };
            var images = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            foreach (var imageUrl in item.Images.Take(4))
            {
                var image = new Image { Width = 220, Height = 124, Stretch = Stretch.UniformToFill };
                image.Source = RemoteImages.Load(
                    imageUrl,
                    440,
                    onFailure: () => image.Visibility = Visibility.Collapsed,
                    route: RemoteImageRoute.PluginDownload);
                AutomationProperties.SetName(image, $"{displayName} 图片");
                images.Children.Add(new Border
                {
                    Width = 220,
                    Height = 124,
                    CornerRadius = new CornerRadius(10),
                    Background = PageUi.Subtle,
                    Child = image,
                });
            }
            scroll.Content = images;
            content.Children.Add(scroll);
        }
        else
        {
            content.Children.Add(PageUi.Text("没有找到可展示的图片。", "AppCaptionTextStyle"));
        }

        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var open = new Button { Content = isNpm ? "打开 npm 包" : "打开 GitHub 仓库", Height = 32 };
        open.Click += (_, _) => { if (Uri.TryCreate(item.Url, UriKind.Absolute, out var uri)) _ = Launcher.LaunchUriAsync(uri); };
        footer.Children.Add(open);
        content.Children.Add(footer);
        return PageUi.Card(content, 16, 14);
    }

    private async Task LoadMarketIconAsync(Image image, MarketplacePlugin item, Action setDefault, CancellationToken cancellationToken)
    {
        var customLoaded = false;
        void OnThemeChanged(FrameworkElement sender, object args)
        {
            if (!customLoaded) setDefault();
        }
        image.ActualThemeChanged += OnThemeChanged;
        image.Unloaded += (_, _) => image.ActualThemeChanged -= OnThemeChanged;
        try
        {
            var bytes = item.IconBytes ?? await PluginMarketplace.GetIconAsync(item, cancellationToken);
            if (bytes is null || cancellationToken.IsCancellationRequested) return;
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
            }
            stream.Seek(0);
            var bitmap = new BitmapImage { DecodePixelWidth = 96 };
            await bitmap.SetSourceAsync(stream);
            if (cancellationToken.IsCancellationRequested) return;
            customLoaded = true;
            image.Source = bitmap;
        }
        catch (Exception) { if (!cancellationToken.IsCancellationRequested) setDefault(); }
    }

    private static string FormatDate(string? value)
    {
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            return date.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return "未知";
    }

    private static void ShowInfo(InfoBar bar, InfoBarSeverity severity, string message)
    {
        bar.Severity = severity;
        bar.Message = message;
        bar.IsOpen = true;
    }
}
