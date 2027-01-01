using System.Globalization;
using System.Text.Json;
using FlexScoreboard.Controls;
using FlexScoreboard.Presentation;
using FlexScoreboard.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FlexScoreboard.Pages;

/// <summary>
/// "收藏品" (tag "collections"), shared by maimai DX and CHUNITHM. All five collection types are
/// loaded once; the type selector only filters locally. Trophies are grouped by rarity (colour),
/// the other types by their genre/series. The list is a responsive 1–3 column grid rendered in
/// 40-item batches while scrolling, and long names run a marquee instead of being truncated.
/// </summary>
public sealed partial class CollectionsPage : Page
{
    private const int PageSize = 40;
    private const double NearBottomPixels = 240;
    private const double HorizontalContentPadding = 64d; // StackPanel Padding="32,22,32,36" left + right
    private const double ScrollbarAllowance = 14d;
    private const double TwoColumnMinWidth = 820d;
    private const double ThreeColumnMinWidth = 1220d;
    private const double FourColumnMinWidth = 1620d;
    private const string OtherGenreKey = "\u0000other";

    private static readonly (string Type, string Label)[] MaimaiTypes =
    {
        ("trophies", "称号"),
        ("icons", "头像"),
        ("plates", "名牌"),
        ("frames", "头像框"),
    };

    private static readonly (string Type, string Label)[] ChuniTypes =
    {
        ("trophies", "称号"),
        ("icons", "地图头像"),
        ("plates", "名牌"),
        ("characters", "角色"),
    };

    private static (string Type, string Label)[] ActiveTypes(bool isChuni) => isChuni ? ChuniTypes : MaimaiTypes;

    // Rarity order in the category selector: gold → silver → rainbow → copper → normal → platinum → ultima → special → image → other.
    private static readonly string[] TrophyGroupOrder =
    {
        "gold", "silver", "rainbow", "copper", "normal", "platinum", "ultima", "special", "image", "other",
    };

    private bool _loaded;
    private bool _unloaded;
    private bool _loading;
    private bool _resetting;
    private bool _suppressSelectionEvent = true;
    private bool _isChuni;
    private string _game = "maimai";
    private string _selectedType = "trophies";
    private string _selectedCategory = string.Empty;
    private List<CollectionItem> _items = new();
    private List<CollectionItem> _filtered = new();
    private int _renderedCount;
    private int _columns = 1;
    private CancellationTokenSource? _pageCts;

    public CollectionsPage()
    {
        InitializeComponent();
        TypeCombo.SelectedIndex = 0;
        _suppressSelectionEvent = false;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _unloaded = true;
        _loading = false;
        _pageCts?.Cancel();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;
        _pageCts = new CancellationTokenSource();
        await LoadAsync(_pageCts.Token);
    }

    // ------------------------------------------------------------------- loading

    private async Task LoadAsync(CancellationToken token)
    {
        _isChuni = App.CurrentGame == GameKind.Chunithm;
        _game = _isChuni ? "chunithm" : "maimai";
        var types = ActiveTypes(_isChuni);
        _loading = true;
        _items = new List<CollectionItem>();
        _filtered = new List<CollectionItem>();
        _renderedCount = 0;
        _selectedCategory = string.Empty;

        _suppressSelectionEvent = true;
        try
        {
            TypeCombo.Items.Clear();
            foreach (var item in types)
            {
                TypeCombo.Items.Add(new ComboBoxItem { Content = item.Label, Tag = item.Type });
            }
            TypeCombo.SelectedIndex = 0;
            _selectedType = types[0].Type;
            CategoryCombo.Items.Clear();
        }
        finally
        {
            _suppressSelectionEvent = false;
        }

        TypeCombo.IsEnabled = false;
        CategoryCombo.IsEnabled = false;
        SearchBox.IsEnabled = false;
        ItemsGrid.Children.Clear();
        ItemsGrid.RowDefinitions.Clear();
        StatePanel.Children.Clear();
        StatusText.Text = string.Empty;
        BadgeText.Text = "加载中…";
        ShowLoading("正在加载收藏品…");

        (bool Unauthorized, List<CollectionItem> Items)[] results;
        try
        {
            var tasks = new Task<(bool Unauthorized, List<CollectionItem> Items)>[types.Length];
            for (var i = 0; i < types.Length; i++)
            {
                tasks[i] = FetchTypeAsync(_game, types[i].Type, _isChuni, token);
            }

            results = await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            App.LogError("CollectionsPage.Load", ex);
            _loading = false;
            BadgeText.Text = "加载失败";
            StatePanel.Children.Clear();
            StatePanel.Children.Add(PageUi.EmptyState("无法加载收藏品", "请稍后重试。"));
            return;
        }

        if (token.IsCancellationRequested || _unloaded) return;

        if (AnyUnauthorized(results))
        {
            _loading = false;
            BadgeText.Text = "未登录";
            StatePanel.Children.Clear();
            StatePanel.Children.Add(PageUi.EmptyState("请先登录账号", "请先在「用户与凭据」登录账号。"));
            return;
        }

        // A type that is missing or fails on the service side simply contributes no items.
        var items = new List<CollectionItem>();
        foreach (var result in results)
        {
            if (result.Items is { Count: > 0 }) items.AddRange(result.Items);
        }

        _items = items;
        _loading = false;

        if (_items.Count == 0)
        {
            BadgeText.Text = "共 0 件";
            StatePanel.Children.Clear();
            StatePanel.Children.Add(PageUi.EmptyState("暂无收藏品", "已拥有的收藏品会显示在这里。"));
            return;
        }

        TypeCombo.IsEnabled = true;
        CategoryCombo.IsEnabled = true;
        SearchBox.IsEnabled = true;
        BuildCategoryOptions();
        ApplyFilter(resetScroll: true);
    }

    private static bool AnyUnauthorized((bool Unauthorized, List<CollectionItem> Items)[] results)
    {
        foreach (var result in results)
        {
            if (result.Unauthorized) return true;
        }

        return false;
    }

    /// <summary>One collection type. Missing / failed types degrade to an empty category; 401/400 means signed out.</summary>
    private static async Task<(bool Unauthorized, List<CollectionItem> Items)> FetchTypeAsync(string game, string type, bool isChuni, CancellationToken token)
    {
        try
        {
            var root = await App.Backend.GetOAuthCollectionsAsync(game, type, token);
            if (token.IsCancellationRequested) return (false, new List<CollectionItem>());
            return (false, ParseItems(root, type, isChuni));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (BackendException ex) when (ex.StatusCode is 401 or 400)
        {
            return (true, new List<CollectionItem>());
        }
        catch (BackendException)
        {
            return (false, new List<CollectionItem>());
        }
        catch (Exception ex)
        {
            App.LogError($"CollectionsPage.Load({type})", ex);
            return (false, new List<CollectionItem>());
        }
    }

    private static List<CollectionItem> ParseItems(JsonElement rawRoot, string type, bool isChuni)
    {
        var root = OAuthPageJson.Unwrap(rawRoot, "items");
        var elements = OAuthPageJson.GetArray(root, "items", "list", "collections");
        var items = new List<CollectionItem>(elements.Count);
        foreach (var element in elements)
        {
            if (element.ValueKind != JsonValueKind.Object) continue;
            var id = OAuthPageJson.Str(element, "id", "itemId", "item_id") ?? string.Empty;
            var name = OAuthPageJson.Str(element, "name", "title") ?? string.Empty;
            var color = OAuthPageJson.Str(element, "color", "colour") ?? string.Empty;
            var genre = OAuthPageJson.Str(element, "genre", "series", "category") ?? string.Empty;
            var genreTrimmed = genre.Trim();
            // "随机" is a player-selected random collection category; never show it as a
            // category or list its items (the player only has a random placeholder, not a
            // concrete owned collectible).
            if (string.Equals(genreTrimmed, "随机", StringComparison.OrdinalIgnoreCase)
                || string.Equals(genreTrimmed, "random", StringComparison.OrdinalIgnoreCase)
                || string.Equals(genreTrimmed, "ランダム", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var level = OAuthPageJson.Str(element, "level", "rank") ?? string.Empty;
            var description = OAuthPageJson.Str(element, "description", "desc", "detail") ?? string.Empty;

            string categoryKey;
            string filterLabel;
            string cardLabel;
            if (string.Equals(type, "trophies", StringComparison.Ordinal))
            {
                // Trophies are classified by rarity, which comes from their colour.
                var group = TrophyColorGroup(color);
                categoryKey = group;
                filterLabel = TrophyGroupLabel(group);
                cardLabel = "称号 · " + filterLabel;
            }
            else
            {
                // Other collectibles are classified by series. Group case-insensitively, display the original value.
                var trimmed = genre.Trim();
                if (trimmed.Length == 0 || string.Equals(trimmed, "其他", StringComparison.Ordinal))
                {
                    categoryKey = OtherGenreKey;
                    filterLabel = "其他";
                }
                else
                {
                    categoryKey = trimmed.ToLowerInvariant();
                    filterLabel = trimmed;
                }

                cardLabel = TypeLabel(type, isChuni) + " · " + filterLabel;
            }

            items.Add(new CollectionItem(type, id, name, color, genre, level, description, categoryKey, filterLabel, cardLabel));
        }

        return items;
    }

    private void ShowLoading(string text)
    {
        StatePanel.Children.Clear();
        var loading = PageUi.Text(text, "AppSecondaryTextStyle", 14, FontWeights.SemiBold, PageUi.Secondary);
        loading.HorizontalAlignment = HorizontalAlignment.Center;
        loading.Margin = new Thickness(0, 24, 0, 24);
        StatePanel.Children.Add(loading);
    }

    // ---------------------------------------------------------------- classification

    private static string TypeLabel(string type, bool isChuni) => type switch
    {
        "trophies" => "称号",
        "icons" => isChuni ? "地图头像" : "头像",
        "plates" => "名牌",
        "frames" => "头像框",
        "characters" => "角色",
        _ => type,
    };

    private static string TrophyColorGroup(string color) => (color ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "gold" => "gold",
        "silver" => "silver",
        "rainbow" => "rainbow",
        "bronze" or "copper" => "copper",
        "normal" => "normal",
        "platina" or "platinum" => "platinum",
        "ultima" => "ultima",
        "special" => "special",
        "image" => "image",
        _ => "other",
    };

    private static string TrophyGroupLabel(string group) => group switch
    {
        "gold" => "金",
        "silver" => "银",
        "rainbow" => "彩虹",
        "copper" => "铜",
        "normal" => "普通",
        "platinum" => "白金",
        "ultima" => "究极",
        "special" => "特别",
        "image" => "图片",
        _ => "其他",
    };

    // ------------------------------------------------------------ type / category selects

    /// <summary>Rebuilds the second selector for the current type and selects its "all" entry.</summary>
    private void BuildCategoryOptions()
    {
        var typeItems = new List<CollectionItem>();
        foreach (var item in _items)
        {
            if (string.Equals(item.Type, _selectedType, StringComparison.Ordinal)) typeItems.Add(item);
        }

        var isTrophy = string.Equals(_selectedType, "trophies", StringComparison.Ordinal);
        var culture = CultureInfo.InvariantCulture;

        _suppressSelectionEvent = true;
        try
        {
            CategoryCombo.Items.Clear();
            CategoryCombo.Items.Add(new ComboBoxItem
            {
                Content = isTrophy ? "全部稀有度" : "全部系列",
                Tag = string.Empty,
            });

            if (isTrophy)
            {
                foreach (var group in TrophyGroupOrder)
                {
                    var count = 0;
                    foreach (var item in typeItems)
                    {
                        if (string.Equals(item.CategoryKey, group, StringComparison.Ordinal)) count++;
                    }

                    if (count == 0) continue;
                    CategoryCombo.Items.Add(new ComboBoxItem
                    {
                        Content = $"{TrophyGroupLabel(group)} ({count.ToString("N0", culture)})",
                        Tag = group,
                    });
                }
            }
            else
            {
                // Series keep their first-seen order; items without a series are collected under "其他" at the end.
                var order = new List<string>();
                var counts = new Dictionary<string, int>(StringComparer.Ordinal);
                var labels = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var item in typeItems)
                {
                    if (!counts.ContainsKey(item.CategoryKey))
                    {
                        counts[item.CategoryKey] = 0;
                        labels[item.CategoryKey] = item.FilterLabel;
                        order.Add(item.CategoryKey);
                    }

                    counts[item.CategoryKey]++;
                }

                foreach (var key in order)
                {
                    if (string.Equals(key, OtherGenreKey, StringComparison.Ordinal)) continue;
                    CategoryCombo.Items.Add(new ComboBoxItem
                    {
                        Content = $"{labels[key]} ({counts[key].ToString("N0", culture)})",
                        Tag = key,
                    });
                }

                if (counts.TryGetValue(OtherGenreKey, out var otherCount) && otherCount > 0)
                {
                    CategoryCombo.Items.Add(new ComboBoxItem
                    {
                        Content = $"其他 ({otherCount.ToString("N0", culture)})",
                        Tag = OtherGenreKey,
                    });
                }
            }

            CategoryCombo.SelectedIndex = 0;
        }
        finally
        {
            _suppressSelectionEvent = false;
        }

        _selectedCategory = string.Empty;
        AutomationProperties.SetName(CategoryCombo, isTrophy ? "称号稀有度" : "收藏品系列");
    }

    private void OnTypeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvent) return;
        var type = (TypeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (string.IsNullOrEmpty(type) || string.Equals(type, _selectedType, StringComparison.Ordinal)) return;

        // Switching type is local only: all five types were fetched together when the page opened.
        _selectedType = type;
        if (_loading || _items.Count == 0) return;

        BuildCategoryOptions();
        ApplyFilter(resetScroll: true);
    }

    private void OnCategorySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvent) return;
        _selectedCategory = (CategoryCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? string.Empty;
        if (_loading || _items.Count == 0) return;
        ApplyFilter(resetScroll: true);
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || _items.Count == 0) return;
        ApplyFilter(resetScroll: true);
    }

    // ---------------------------------------------------------------- filtering

    private static bool Matches(CollectionItem item, string[] tokens)
    {
        if (tokens.Length == 0) return true;
        var haystack = string.Concat(item.Name, "\n", item.CardLabel, "\n", item.Level, "\n", item.Description, "\n", item.Id);
        foreach (var token in tokens)
        {
            if (!haystack.Contains(token, StringComparison.OrdinalIgnoreCase)) return false;
        }

        return true;
    }

    private void ApplyFilter(bool resetScroll)
    {
        if (_loading || _items.Count == 0) return;

        var typeHasItems = false;
        var query = (SearchBox.Text ?? string.Empty).Trim();
        var tokens = query.Length == 0
            ? Array.Empty<string>()
            : query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var matched = new List<CollectionItem>();
        foreach (var item in _items)
        {
            if (!string.Equals(item.Type, _selectedType, StringComparison.Ordinal)) continue;
            typeHasItems = true;
            if (_selectedCategory.Length > 0 && !string.Equals(item.CategoryKey, _selectedCategory, StringComparison.Ordinal)) continue;
            if (!Matches(item, tokens)) continue;
            matched.Add(item);
        }

        var columns = ColumnsForWidth(AvailableContentWidth());
        if (columns != _columns) _columns = columns;

        _resetting = true;
        try
        {
            _filtered = matched;
            _renderedCount = 0;

            // Rebuild the grid tracks for the current column count; rows are added as items are rendered.
            ItemsGrid.Children.Clear();
            ItemsGrid.RowDefinitions.Clear();
            ItemsGrid.ColumnDefinitions.Clear();
            for (var c = 0; c < _columns; c++)
            {
                ItemsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            StatePanel.Children.Clear();

            if (_filtered.Count == 0)
            {
                StatusText.Text = "显示 0 / 共 0 件";
                StatePanel.Children.Add(typeHasItems
                    ? PageUi.EmptyState("没有匹配的收藏品", "换个分类或关键词试试。")
                    : PageUi.EmptyState("暂无该类收藏品", "切换其他类型看看。"));
            }
            else
            {
                AppendNextPage();
            }

            if (resetScroll)
            {
                PageScroller.ChangeView(null, 0, null, true);
            }
        }
        finally
        {
            _resetting = false;
        }

        BadgeText.Text = $"共 {_items.Count.ToString("N0", CultureInfo.InvariantCulture)} 件";
    }

    // ------------------------------------------------------------ responsive columns

    private static int ColumnsForWidth(double contentWidth) =>
        contentWidth >= FourColumnMinWidth ? 4
        : contentWidth >= ThreeColumnMinWidth ? 3
        : contentWidth >= TwoColumnMinWidth ? 2
        : 1;

    private double AvailableContentWidth()
    {
        var scrollerWidth = PageScroller.ActualWidth;
        if (scrollerWidth <= 1) scrollerWidth = ActualWidth;
        if (scrollerWidth <= 1) return 0;
        return Math.Max(0, scrollerWidth - HorizontalContentPadding - ScrollbarAllowance);
    }

    private void OnPageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var columns = ColumnsForWidth(AvailableContentWidth());
        if (columns == _columns) return;
        _columns = columns;
        if (_loading || _unloaded || _items.Count == 0) return;

        // Column count changed: re-render the same type/category/search, keeping it simple and fresh from the top.
        ApplyFilter(resetScroll: true);
    }

    // ------------------------------------------------------------ incremental rendering

    private void OnScrollerViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        if (_unloaded || _loading || _resetting || _items.Count == 0) return;
        if (_renderedCount >= _filtered.Count) return;
        var remaining = PageScroller.ScrollableHeight - (PageScroller.VerticalOffset + PageScroller.ViewportHeight);
        if (remaining <= NearBottomPixels) AppendNextPage();
    }

    private void AppendNextPage()
    {
        if (_unloaded || _loading || _renderedCount >= _filtered.Count) return;

        var end = Math.Min(_renderedCount + PageSize, _filtered.Count);
        for (var i = _renderedCount; i < end; i++)
        {
            var row = i / _columns;
            while (ItemsGrid.RowDefinitions.Count <= row)
            {
                ItemsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            var card = BuildCard(_filtered[i], _isChuni, _game);
            Grid.SetRow(card, row);
            Grid.SetColumn(card, i % _columns);
            ItemsGrid.Children.Add(card);
        }

        _renderedCount = end;
        var culture = CultureInfo.InvariantCulture;
        StatusText.Text = $"显示 {_renderedCount.ToString("N0", culture)} / 共 {_filtered.Count.ToString("N0", culture)} 件";

        if (_renderedCount < _filtered.Count)
        {
            DispatcherQueue.TryEnqueue(FillViewportIfNeeded);
        }
    }

    /// <summary>Keeps filling when the viewport is taller than the rows rendered so far.</summary>
    private void FillViewportIfNeeded()
    {
        if (_unloaded || _loading || _resetting || _renderedCount >= _filtered.Count) return;
        PageScroller.UpdateLayout();
        var remaining = PageScroller.ScrollableHeight - (PageScroller.VerticalOffset + PageScroller.ViewportHeight);
        if (remaining <= NearBottomPixels)
        {
            AppendNextPage();
        }
    }

    // -------------------------------------------------------------------- cards

    private static Border BuildCard(CollectionItem item, bool isChuni, string game)
    {
        var grid = new Grid { ColumnSpacing = 14 };
        var column = 0;

        var thumbnail = BuildThumbnail(item, isChuni, game);
        if (thumbnail is not null)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(thumbnail, column++);
            grid.Children.Add(thumbnail);
        }

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 4 };

        // Trophies without a banner image carry their rarity colour on the name itself.
        Brush nameBrush = PageUi.Primary;
        if (string.Equals(item.Type, "trophies", StringComparison.Ordinal) && TrophyColorGroup(item.Color) != "image")
        {
            nameBrush = isChuni ? GameColors.ChuniTrophyBrush(item.Color) : GameColors.MaimaiTrophyBrush(item.Color);
        }

        // The full name stays intact; MarqueeTextBlock scrolls it back and forth only when it does not fit.
        var name = string.IsNullOrWhiteSpace(item.Name) ? "未命名" : item.Name;
        content.Children.Add(new MarqueeTextBlock(name, nameBrush, 15, FontWeights.SemiBold));

        // Category badge ("称号 · 金", "头像 · 10周年記念ちほー2", …); trimmed instead of overflowing narrow columns.
        var badgeRow = new Grid { ColumnSpacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        badgeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        badgeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        badgeRow.Children.Add(BuildCategoryBadge(item));
        if (!string.IsNullOrWhiteSpace(item.Level))
        {
            var levelBadge = PageUi.Badge($"等级 {item.Level.Trim()}", PageUi.Subtle, PageUi.Primary, 10);
            Grid.SetColumn(levelBadge, 1);
            badgeRow.Children.Add(levelBadge);
        }

        content.Children.Add(badgeRow);

        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            var description = PageUi.Text(item.Description.Trim(), "AppSecondaryTextStyle", 12, foreground: PageUi.Secondary);
            description.TextWrapping = TextWrapping.Wrap;
            description.MaxLines = 2;
            description.TextTrimming = TextTrimming.CharacterEllipsis;
            content.Children.Add(description);
        }

        Grid.SetColumn(content, column);
        grid.Children.Add(content);

        return PageUi.ListRow(grid);
    }

    private static Border BuildCategoryBadge(CollectionItem item)
    {
        var label = new TextBlock
        {
            Text = item.CardLabel,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = PageUi.Secondary,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var badge = new Border
        {
            Style = PageUi.Style("AppBadgeBorderStyle"),
            Background = PageUi.Subtle,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(7, 3, 7, 3),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = label,
        };
        if (badge.Style is null)
        {
            badge.BorderThickness = new Thickness(0);
        }

        AutomationProperties.SetName(badge, item.CardLabel);
        return badge;
    }

    /// <summary>Returns the fixed-size thumbnail area, or null when this item must not show an image.</summary>
    private static Border? BuildThumbnail(CollectionItem item, bool isChuni, string game)
    {
        var rawId = (item.Id ?? string.Empty).Trim();
        if (rawId.Length == 0) return null;

        double width;
        double height;
        double cornerRadius;
        int decodeWidth;
        switch (item.Type)
        {
            case "trophies":
                // Only "image" trophies have banner art; every other rarity is text-only.
                if (TrophyColorGroup(item.Color) != "image") return null;
                width = 260;
                height = 32;
                cornerRadius = 4;
                decodeWidth = 520;
                break;
            case "icons":
            case "characters":
                width = 56;
                height = 56;
                cornerRadius = 12;
                decodeWidth = 112;
                break;
            case "plates":
                width = 190;
                height = isChuni ? 75 : 31;
                cornerRadius = 6;
                decodeWidth = 380;
                break;
            case "frames":
                // The default frame (id 1) is never rendered as an image.
                if (IsDefaultFrame(rawId)) return null;
                width = 150;
                height = 63;
                cornerRadius = 8;
                decodeWidth = 300;
                break;
            default:
                return null;
        }

        var segment = item.Type switch
        {
            "trophies" => "trophy",
            "icons" => "icon",
            "plates" => "plate",
            "frames" => "frame",
            "characters" => "character",
            _ => string.Empty,
        };
        if (segment.Length == 0) return null;

        // Use the raw id string from the response: https://assets2.lxns.net/{game}/{kind}/{id}.png
        var url = $"https://assets2.lxns.net/{game}/{segment}/{Uri.EscapeDataString(rawId)}.png";
        var image = new Image
        {
            Width = width,
            Height = height,
            Stretch = Stretch.Uniform,
        };

        var container = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(cornerRadius),
            Background = PageUi.Subtle,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = image,
        };

        // Broken or missing art collapses completely: no broken-image placeholder, no reserved gap.
        image.Source = RemoteImages.Load(url, decodeWidth, onFailure: () =>
        {
            image.Visibility = Visibility.Collapsed;
            container.Visibility = Visibility.Collapsed;
        });

        return container;
    }

    private static bool IsDefaultFrame(string id) =>
        long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number == 1L;

    private sealed record CollectionItem(
        string Type,
        string Id,
        string Name,
        string Color,
        string Genre,
        string Level,
        string Description,
        string CategoryKey,
        string FilterLabel,
        string CardLabel);
}
