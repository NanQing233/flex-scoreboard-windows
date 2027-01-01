using System.Globalization;
using System.Text;
using System.Text.Json;
using FlexScoreboard.Controls;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using FlexScoreboard.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FlexScoreboard.Pages;

/// <summary>
/// "全部成绩" (tag "scores"), shared by maimai DX and CHUNITHM. Loads the signed-in player's
/// complete best-score list, shows four summary cards and renders the configured number of rows
/// so lists with 1000+ entries stay responsive. Search narrows by title, artist or difficulty.
/// </summary>
public sealed partial class FullScoresPage : Page
{
    private bool _loaded;
    private bool _hasData;
    private bool _ready;
    private bool _isChuni;
    private string _sortMode = "rating";
    private bool _syncingSort = true;
    private long _total;
    private List<ScoreRow> _rows = new();
    private List<ScoreRow> _sourceRows = new();
    private IReadOnlyList<NativeScoreRule> _nativeRules = Array.Empty<NativeScoreRule>();
    private CancellationTokenSource? _cts;

    public FullScoresPage()
    {
        InitializeComponent();
        SortCombo.SelectedIndex = 0;
        _syncingSort = false;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _cts?.Cancel();
        PluginManager.Changed -= OnPluginsChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        PluginManager.Changed -= OnPluginsChanged;
        PluginManager.Changed += OnPluginsChanged;
        if (_loaded) return;
        _loaded = true;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _cts?.Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;
        var token = cts.Token;

        _isChuni = App.CurrentGame == GameKind.Chunithm;
        var game = _isChuni ? "chunithm" : "maimai";

        _hasData = false;
        _ready = false;
        _rows = new List<ScoreRow>();
        _sourceRows = new List<ScoreRow>();
        _total = 0;
        PlayerText.Text = "玩家：—";
        BadgeText.Text = "加载中…";
        MetricsGrid.Children.Clear();
        MetricsGrid.Visibility = Visibility.Collapsed;
        SearchHost.Visibility = Visibility.Collapsed;
        RowsRepeater.ItemsSource = new List<UIElement>();
        FooterHost.Children.Clear();
        StatePanel.Children.Clear();
        ShowLoading("正在加载成绩…");

        try
        {
            if (string.Equals(Environment.GetEnvironmentVariable("FLEXSCOREBOARD_SAMPLE_MODE"), "1", StringComparison.Ordinal))
            {
                ApplySample();
                return;
            }

            var root = await App.Backend.GetOAuthScoresAsync(game, token);
            if (token.IsCancellationRequested) return;
            Apply(root, _isChuni);
        }
        catch (OperationCanceledException)
        {
        }
        catch (BackendException ex)
        {
            if (token.IsCancellationRequested) return;
            ShowLoadError(ex);
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            App.LogError("FullScoresPage.Load", ex);
            BadgeText.Text = "加载失败";
            ShowMessage("无法加载成绩", "请稍后重试。");
        }
    }

    private void ShowLoading(string text)
    {
        StatePanel.Children.Clear();
        var loading = PageUi.Text(text, "AppSecondaryTextStyle", 14, FontWeights.SemiBold, PageUi.Secondary);
        loading.HorizontalAlignment = HorizontalAlignment.Center;
        loading.Margin = new Thickness(0, 24, 0, 24);
        StatePanel.Children.Add(loading);
    }

    private void ShowMessage(string title, string hint)
    {
        StatePanel.Children.Clear();
        StatePanel.Children.Add(PageUi.EmptyState(title, hint));
    }

    private void ShowLoadError(BackendException ex)
    {
        MetricsGrid.Visibility = Visibility.Collapsed;
        SearchHost.Visibility = Visibility.Collapsed;
        RowsRepeater.ItemsSource = new List<UIElement>();
        if (ex.StatusCode is 401 or 400)
        {
            BadgeText.Text = "未登录";
            ShowMessage("请先登录账号", "请先在「用户与凭据」登录账号。");
        }
        else
        {
            BadgeText.Text = "加载失败";
            ShowMessage("无法加载成绩", string.IsNullOrWhiteSpace(ex.Message) ? "请稍后重试。" : ex.Message);
        }
    }

    private void Apply(JsonElement rawRoot, bool isChuni)
    {
        var root = OAuthPageJson.Unwrap(rawRoot, "scores");
        var summary = OAuthPageJson.TryProp(root, "summary", out var summaryValue) && summaryValue.ValueKind == JsonValueKind.Object
            ? summaryValue
            : default;

        var playerName = OAuthPageJson.Str(root, "playerName", "player_name");
        if (string.IsNullOrEmpty(playerName)
            && OAuthPageJson.TryProp(root, "player", out var player)
            && player.ValueKind == JsonValueKind.Object)
        {
            playerName = OAuthPageJson.Str(player, "name", "playerName", "player_name");
        }

        if (string.IsNullOrEmpty(playerName) && summary.ValueKind == JsonValueKind.Object)
        {
            playerName = OAuthPageJson.Str(summary, "playerName", "player_name", "name");
        }

        PlayerText.Text = string.IsNullOrWhiteSpace(playerName) ? "玩家：—" : $"玩家：{playerName}";

        var elements = OAuthPageJson.GetArray(root, "scores", "items", "list");
        var rows = new List<ScoreRow>(elements.Count);
        foreach (var element in elements)
        {
            if (element.ValueKind != JsonValueKind.Object) continue;
            rows.Add(ParseScore(element, isChuni));
        }

        // Default order: single-chart rating first, then achievement / score as the tie breaker.
        _sourceRows = rows;
        RefreshNativeRows();

        var total = OAuthPageJson.Lng(root, "total", "totalCount", "total_count");
        if (summary.ValueKind == JsonValueKind.Object)
        {
            var summaryTotal = OAuthPageJson.Lng(summary, "total", "totalCount", "total_count", "count");
            if (summaryTotal is > 0 && (total is null or <= 0)) total = summaryTotal;
        }

        _total = Math.Max(total ?? 0L, rows.Count);
        if (_total < rows.Count) _total = rows.Count;

        if (_rows.Count == 0)
        {
            _hasData = false;
            _ready = false;
            BadgeText.Text = "共 0 条";
            MetricsGrid.Visibility = Visibility.Collapsed;
            SearchHost.Visibility = Visibility.Collapsed;
            RowsRepeater.ItemsSource = new List<UIElement>();
            FooterHost.Children.Clear();
            ShowMessage("暂无成绩记录。", "完成游玩后，成绩会显示在这里。");
            return;
        }

        _ready = false;
        SearchBox.Text = string.Empty;
        _syncingSort = true;
        SortCombo.SelectedIndex = 0;
        _sortMode = "rating";
        _syncingSort = false;
        RenderMetrics(_rows, isChuni, _total);
        MetricsGrid.Visibility = Visibility.Visible;
        SearchHost.Visibility = Visibility.Visible;
        _hasData = true;
        _ready = true;
        ApplyFilter();

        UpdateFooter();
    }

    private void ApplySample()
    {
        if (_isChuni)
        {
            ShowMessage("请先登录账号", "请先在「用户与凭据」登录账号。");
            return;
        }

        var store = App.Store;
        PlayerText.Text = $"玩家：{store.Player.Name}";
        _sourceRows = store.AllScores.Select(score =>
        {
            var badge = score.Fc.ToBadgeText();
            return new ScoreRow(
                score.SongId,
                score.Title,
                score.Artist,
                score.Type.ToDisplayName(),
                (int)score.Difficulty,
                score.Difficulty.ToShortCode(),
                score.Level,
                score.Constant,
                score.Achievements,
                score.DxScore,
                score.DxStar,
                score.DxRating,
                null,
                null,
                null,
                new FcBadge(badge, badge, score.Fc, score.Fc.IsFullCombo(), score.Fc == FcType.ApPlus, score.Fc.IsAllPerfect()),
                score.Fs.ToBadgeText(),
                string.Empty,
                score.Rate,
                score.CoverUrl,
                string.Empty)
            {
                MetricsAvailable = score.MetricsAvailable,
                OriginalRating = score.DxRating,
            };
        }).ToList();
        RefreshNativeRows();
        _total = _rows.Count;
        if (_rows.Count == 0)
        {
            ShowMessage("暂无成绩记录。", "完成游玩后，成绩会显示在这里。");
            return;
        }

        SearchBox.Text = string.Empty;
        _syncingSort = true;
        SortCombo.SelectedIndex = 0;
        _sortMode = "rating";
        _syncingSort = false;
        RenderMetrics(_rows, false, _total);
        MetricsGrid.Visibility = Visibility.Visible;
        SearchHost.Visibility = Visibility.Visible;
        _hasData = true;
        _ready = true;
        ApplyFilter();
        UpdateFooter();
    }

    private void RefreshNativeRows()
    {
        var isChuni = _isChuni;
        _nativeRules = NativeScoreRules.Active(isChuni ? "chunithm" : "maimai");
        _rows = _sourceRows.Select(row =>
        {
            // MetricsAvailable is the single gate for native-score rules and plugin styles on
            // this page, matching ChartScore.MetricsAvailable on the other pages. Rows without
            // cached achievements/score and rating keep their raw values untouched.
            if (!row.MetricsAvailable) return row;
            var rating = isChuni ? row.Rating : row.DxRating;
            if (rating is null) return row;
            var score = isChuni ? (double?)row.Score : row.Achievements;
            var level = NativeScoreProjection.ParseLevel(row.Level);
            var original = rating.Value;
            var projected = NativeScoreProjection.ApplyRules(original, row.Constant, score, level, _nativeRules);
            return isChuni ? row with { Rating = projected, OriginalRating = original }
                : row with { DxRating = projected, OriginalRating = original };
        })
            .OrderByDescending(row => isChuni ? (row.Rating ?? 0d) : (row.DxRating ?? 0d))
            .ThenByDescending(row => isChuni ? (double)(row.Score ?? 0L) : (row.Achievements ?? 0d))
            .ThenBy(row => row.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void OnPluginsChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        if (!_hasData) return;
        RefreshNativeRows();
        RenderMetrics(_rows, _isChuni, _total);
        ApplyFilter();
    });

    private void RenderMetrics(List<ScoreRow> rows, bool isChuni, long total)
    {
        var apPlus = 0;
        var ap = 0;
        var fcOnly = 0;
        var fcPlus = 0;
        var maxRating = 0d;
        foreach (var row in rows)
        {
            if (row.IsAllPerfectPlus) apPlus++;
            if (row.IsAllPerfect) ap++;
            if (row.Fc.Kind == FcType.Fc) fcOnly++;
            if (row.Fc.Kind == FcType.FcPlus) fcPlus++;
            var rating = isChuni ? (row.Rating ?? 0d) : (row.DxRating ?? 0d);
            if (rating > maxRating) maxRating = rating;
        }

        var culture = CultureInfo.InvariantCulture;
        BadgeText.Text = $"共 {total.ToString("N0", culture)} 条";

        var maxText = "—";
        Brush maxBrush = GameColors.FlatBrush;
        if (maxRating > 0)
        {
            if (isChuni)
            {
                maxText = maxRating.ToString("0.00", culture);
                maxBrush = GameColors.ChuniRatingBrush(maxRating);
            }
            else
            {
                var rounded = (int)Math.Round(maxRating, MidpointRounding.AwayFromZero);
                maxText = rounded.ToString("N0", culture);
                maxBrush = GameColors.MaimaiRatingBrush(rounded);
            }
            if (_nativeRules.Count > 0 && NativeScoreStyle.Resolve(_nativeRules, hasScore: true, hasRating: true).RatingColor is string ratingColor)
            {
                maxBrush = Palette.Brush(ratingColor);
            }
        }

        var apPlusText = apPlus.ToString("N0", culture);
        var apText = ap.ToString("N0", culture);
        var fcMetric = isChuni
            ? PageUi.MetricCard(fcOnly.ToString("N0", culture), "FC", GameColors.CountAccent(fcOnly, GameColors.FcGreenBrush), 24)
            : PageUi.MetricCard(
                new (string Text, Brush Foreground)[]
                {
                    (fcPlus.ToString("N0", culture), GameColors.CountAccent(fcPlus, GameColors.FcPlusGradientBrush)),
                    (" / ", PageUi.Primary),
                    (fcOnly.ToString("N0", culture), GameColors.CountAccent(fcOnly, GameColors.FcGreenBrush)),
                },
                "FC+ / FC",
                24);
        var metrics = new List<Border>
        {
            PageUi.MetricCard(total.ToString("N0", culture), "总成绩数", PageUi.Primary, 24),
            PageUi.MetricCard(
                new (string Text, Brush Foreground)[]
                {
                    (apPlusText, GameColors.CountAccent(apPlus, GameColors.ApPlusGradientBrush)),
                    (" / ", PageUi.Primary),
                    (apText, GameColors.CountAccent(ap, GameColors.YellowDeepBrush)),
                },
                isChuni ? "AJC / AJ" : "AP+ / AP",
                24),
            fcMetric,
            PageUi.MetricCard(maxText, _nativeRules.Count > 0 ? "最高单曲 Rating（插件计算）" : "最高单曲 Rating", maxBrush, 24),
        };

        MetricsGrid.Children.Clear();
        MetricsGrid.ColumnDefinitions.Clear();
        for (var i = 0; i < metrics.Count; i++)
        {
            MetricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(metrics[i], i);
            MetricsGrid.Children.Add(metrics[i]);
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_ready && _hasData) ApplyFilter();
    }

    private void OnSortSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSort) return;
        _sortMode = (SortCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "rating";
        if (_ready && _hasData) ApplyFilter();
        UpdateFooter();
    }

    private string SortLabel => _sortMode switch
    {
        "score" => "得分 / 达成率从高到低",
        "constant" => "定数从高到低",
        "difficulty" => "难度从高到低",
        _ => "单曲 Rating 从高到低",
    };

    private void UpdateFooter()
    {
        FooterHost.Children.Clear();
        FooterHost.Children.Add(PageUi.Footer(_isChuni
            ? $"当前排序：{SortLabel}；AJC / AJ 与 FC 按成绩记录中的标记统计，FC 不含 AJC / AJ。"
            : $"当前排序：{SortLabel}；AP+ / AP 按达成率与全连标记统计，FC+ / FC 不含 AP / AP+。"));
    }

    private static List<ScoreRow> SortRows(IEnumerable<ScoreRow> rows, string mode, bool isChuni)
    {
        double Rating(ScoreRow row) => isChuni ? (row.Rating ?? 0d) : (row.DxRating ?? 0d);
        double Achievement(ScoreRow row) => isChuni ? (double)(row.Score ?? 0L) : (row.Achievements ?? 0d);
        return mode switch
        {
            "score" => rows.OrderByDescending(Achievement).ThenByDescending(Rating)
                .ThenBy(row => row.Title, StringComparer.OrdinalIgnoreCase).ToList(),
            "constant" => rows.OrderByDescending(row => row.Constant).ThenByDescending(Rating)
                .ThenBy(row => row.Title, StringComparer.OrdinalIgnoreCase).ToList(),
            "difficulty" => rows.OrderByDescending(row => row.DifficultyIndex).ThenByDescending(row => row.Constant)
                .ThenByDescending(Rating).ThenBy(row => row.Title, StringComparer.OrdinalIgnoreCase).ToList(),
            _ => rows.OrderByDescending(Rating).ThenByDescending(Achievement)
                .ThenBy(row => row.Title, StringComparer.OrdinalIgnoreCase).ToList(),
        };
    }

    private void ApplyFilter()
    {
        if (!_hasData) return;

        var query = (SearchBox.Text ?? string.Empty).Trim();
        var tokens = query.Length == 0
            ? Array.Empty<string>()
            : query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        List<ScoreRow> matched;
        if (tokens.Length == 0)
        {
            matched = _rows;
        }
        else
        {
            matched = new List<ScoreRow>();
            foreach (var row in _rows)
            {
                if (Matches(row, tokens)) matched.Add(row);
            }
        }

        matched = SortRows(matched, _sortMode, _isChuni);

        var limit = ShellPreferences.ScoreDisplayCount;
        var shown = limit > 0 && matched.Count > limit ? matched.GetRange(0, limit) : matched;
        var culture = CultureInfo.InvariantCulture;
        var totalText = _total.ToString("N0", culture);

        RowsRepeater.ItemsSource = new List<UIElement>();
        if (matched.Count == 0)
        {
            StatusText.Text = $"显示 0 / 共 {totalText} 条";
            ShowMessage("没有匹配的成绩", "换一个关键词再试。");
            return;
        }

        StatePanel.Children.Clear();
        var rowElements = new List<UIElement>(shown.Count);
        foreach (var row in shown)
        {
            var style = NativeScoreStyle.Resolve(_nativeRules,
                row.MetricsAvailable,
                row.MetricsAvailable);
            rowElements.Add(BuildRow(row, _isChuni, style, _nativeRules.Count > 0 && row.MetricsAvailable));
        }

        RowsRepeater.ItemsSource = rowElements;

        var status = new StringBuilder();
        status.Append("显示 ").Append(shown.Count.ToString("N0", culture)).Append(" / 共 ").Append(totalText).Append(" 条");
        if (matched.Count < _rows.Count)
        {
            status.Append(" · 匹配 ").Append(matched.Count.ToString("N0", culture)).Append(" 条");
        }

        StatusText.Text = status.ToString();
    }

    private static bool Matches(ScoreRow row, string[] tokens)
    {
        foreach (var token in tokens)
        {
            var hit = row.Title.Contains(token, StringComparison.OrdinalIgnoreCase)
                || row.Artist.Contains(token, StringComparison.OrdinalIgnoreCase)
                || row.DifficultyName.Contains(token, StringComparison.OrdinalIgnoreCase)
                || row.Level.Contains(token, StringComparison.OrdinalIgnoreCase)
                || row.ChartType.Contains(token, StringComparison.OrdinalIgnoreCase);
            if (!hit) return false;
        }

        return true;
    }

    private static Button BuildRow(ScoreRow score, bool isChuni, NativeScoreStyle style, bool customRating)
    {
        var culture = CultureInfo.InvariantCulture;
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Cover: remote art when present, otherwise the bundled per-song asset / game placeholder.
        var fallback = isChuni
            ? PageUi.ChuniPlaceholder
            : $"ms-appx:///Assets/Covers/cover_{score.SongId}.png";
        var cover = PageUi.Cover(score.CoverUrl, 64, fallback, 12, 160, $"{score.Title} 曲绘");
        Grid.SetColumn(cover, 0);
        grid.Children.Add(cover);

        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3, MinHeight = 90 };
        middle.Children.Add(PageUi.RowTitle(score.Title, 15));
        if (score.Artist.Length > 0)
        {
            middle.Children.Add(PageUi.RowSubtitle(score.Artist, 12));
        }

        var badges = new BadgeWrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        (Brush Background, Brush Foreground) difficulty = isChuni
            ? GameColors.ChuniDifficultyColors(score.DifficultyIndex)
            : score.DifficultyIndex is >= 0 and <= 4
                ? Palette.DifficultyColors((ChartDifficulty)score.DifficultyIndex)
                : (GameColors.FlatBrush, GameColors.WhiteBrush);
        badges.Children.Add(PageUi.Badge(
            score.DifficultyName,
            difficulty.Background,
            difficulty.Foreground,
            10));
        if (score.Level.Length > 0)
        {
            badges.Children.Add(PageUi.Badge($"Lv.{score.Level}", PageUi.Subtle, PageUi.Primary, 10));
        }

        if (score.Constant > 0)
        {
            badges.Children.Add(PageUi.Badge($"定数 {score.Constant.ToString("0.0", culture)}", PageUi.Subtle, PageUi.Primary, 10));
        }

        if (!isChuni && score.ChartType.Length > 0)
        {
            badges.Children.Add(PageUi.Badge(ChartTypeLabel(score.ChartType), PageUi.Subtle, PageUi.Secondary, 10));
        }

        if (score.Fc.Label.Length > 0)
        {
            if (isChuni)
            {
                badges.Children.Add(PageUi.Badge(
                    score.Fc.Label,
                    GameColors.ChuniFullComboBrush(score.Fc.Raw),
                    GameColors.ChuniFullComboForeground(score.Fc.Raw),
                    10));
            }
            else if (score.Fc.Kind != FcType.None)
            {
                var colors = Palette.FcColors(score.Fc.Kind);
                badges.Children.Add(PageUi.Badge(score.Fc.Label, colors.Background, colors.Foreground, 10));
            }
            else
            {
                badges.Children.Add(PageUi.Badge(score.Fc.Label, PageUi.Subtle, PageUi.Secondary, 10));
            }
        }

        if (score.FsLabel.Length > 0)
        {
            badges.Children.Add(PageUi.Badge(score.FsLabel, GameColors.CyanSoftBrush, GameColors.CyanBrush, 10));
        }

        if (isChuni && score.FullChainLabel.Length > 0)
        {
            badges.Children.Add(PageUi.Badge(score.FullChainLabel, GameColors.CyanSoftBrush, GameColors.CyanBrush, 10));
        }

        foreach (UIElement badge in badges.Children)
        {
            ((Border)badge).Margin = new Thickness(0, 0, 6, 4);
        }

        middle.Children.Add(badges);
        Grid.SetColumn(middle, 1);
        grid.Children.Add(middle);

        var right = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 1,
            MinWidth = 118,
        };

        // Primary score: achievement rate for maimai, score for CHUNITHM.
        string mainText;
        if (isChuni)
        {
            mainText = score.Score is long chuniScore
                ? chuniScore.ToString("N0", culture)
                : "—";
        }
        else
        {
            mainText = score.Achievements is double achievements
                ? achievements.ToString("0.0000", culture) + "%"
                : "—";
        }

        Brush mainBrush = PageUi.Tertiary;
        if (mainText != "—")
        {
            mainBrush = isChuni && score.Score is long chuniScore
                ? GameColors.ChuniRankBrush(chuniScore)
                : !isChuni && score.Achievements is double maimaiAchievement
                    ? GameColors.MaimaiRankBrush(maimaiAchievement)
                    : PageUi.Primary;
        }
        if (style.AchievementColor is string achievementColor) mainBrush = Palette.Brush(achievementColor);

        var mainBlock = PageUi.Text(
            mainText,
            "AppBodyTextStyle",
            19,
            FontWeights.Bold,
            mainBrush);
        mainBlock.HorizontalAlignment = HorizontalAlignment.Right;
        mainBlock.TextWrapping = TextWrapping.NoWrap;
        right.Children.Add(mainBlock);

        // Secondary score: the game's own rating, coloured with the matching rating palette.
        var ratingLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        var ratingCaption = PageUi.Text(customRating ? "插件计算" : "RATING", "AppCaptionTextStyle", 9, FontWeights.SemiBold, PageUi.Tertiary);
        ratingCaption.CharacterSpacing = 80;
        ratingCaption.VerticalAlignment = VerticalAlignment.Center;
        ratingLine.Children.Add(ratingCaption);

        double? ratingValue = isChuni ? score.Rating : score.DxRating;
        Brush ratingBrush = GameColors.FlatBrush;
        string ratingText = "—";
        if (ratingValue is double value)
        {
            if (isChuni)
            {
                ratingText = value.ToString("0.00", culture);
                ratingBrush = value > 0 ? GameColors.ChuniRatingBrush(value) : GameColors.FlatBrush;
            }
            else
            {
                var rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
                ratingText = rounded.ToString("N0", culture);
                ratingBrush = rounded > 0 ? GameColors.MaimaiRatingBrush(rounded) : GameColors.FlatBrush;
            }
        }

        if (style.RatingColor is string ratingColor) ratingBrush = Palette.Brush(ratingColor);

        var ratingBlock = PageUi.Text(ratingText, "AppBodyTextStyle", 15, FontWeights.Bold, ratingBrush);
        ratingBlock.TextWrapping = TextWrapping.NoWrap;
        ratingBlock.VerticalAlignment = VerticalAlignment.Center;
        ratingLine.Children.Add(ratingBlock);
        if (style.RatingBackground is string background)
            right.Children.Add(new Border { Background = Palette.Brush(background), CornerRadius = new CornerRadius(6), Padding = new Thickness(4, 2, 4, 2), HorizontalAlignment = HorizontalAlignment.Right, Child = ratingLine });
        else
            right.Children.Add(ratingLine);

        var captionParts = new List<string>();
        var rankText = ChuniUi.RankLabel(score.Rank);
        if (rankText.Length > 0) captionParts.Add(rankText);
        if (isChuni)
        {
            if (score.OverPower is double op && op > 0) captionParts.Add($"OP {op.ToString("0.0", culture)}");
        }
        else
        {
            if (score.DxScore is long dxScore) captionParts.Add($"DX 分数 {dxScore.ToString("N0", culture)}");
            if (score.DxStar is int dxStar && dxStar > 0) captionParts.Add($"★ {dxStar}");
        }

        if (captionParts.Count > 0)
        {
            var caption = PageUi.Text(string.Join(" · ", captionParts), "AppCaptionTextStyle", 10, foreground: PageUi.Tertiary);
            caption.HorizontalAlignment = HorizontalAlignment.Right;
            caption.TextWrapping = TextWrapping.NoWrap;
            right.Children.Add(caption);
        }

        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

        var button = new Button
        {
            Content = PageUi.ListRow(grid),
            Style = (Style)Application.Current.Resources["ScoreCardButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        button.Click += (_, _) =>
        {
            if (isChuni)
            {
                App.ShowSongPreview(GameKind.Chunithm, score.SongId, 0, score.DifficultyIndex,
                    null, ToChuniChart(score));
            }
            else
            {
                App.ShowSongPreview(GameKind.Maimai, score.SongId, (int)ParseChartType(score.ChartType),
                    score.DifficultyIndex, ToMaimaiChart(score), null);
            }
        };
        if (score.UploadTime.Length > 0)
        {
            ToolTipService.SetToolTip(button, $"上传时间：{score.UploadTime}");
        }

        return button;
    }

    private static ChartType ParseChartType(string value) => value.Trim().ToLowerInvariant() switch
    {
        "dx" => ChartType.Dx,
        "utage" => ChartType.Utage,
        _ => ChartType.Standard,
    };

    private static FsType ParseFsType(string value) => value.Trim().ToUpperInvariant() switch
    {
        "SYNC" => FsType.Sync,
        "FS" => FsType.Fs,
        "FS+" => FsType.FsPlus,
        "FDX" => FsType.Fdx,
        "FDX+" => FsType.FdxPlus,
        _ => FsType.None,
    };

    private static ChartScore ToMaimaiChart(ScoreRow score) => new(
        score.SongId,
        score.Title,
        score.Artist,
        ParseChartType(score.ChartType),
        (ChartDifficulty)score.DifficultyIndex,
        score.Level,
        score.Constant,
        score.Achievements ?? 0d,
        Convert.ToInt32(score.DxScore ?? 0),
        score.DxStar ?? 0,
        Convert.ToInt32(score.OriginalRating ?? score.DxRating ?? 0d),
        score.Fc.Kind,
        ParseFsType(score.FsLabel),
        score.CoverUrl,
        score.MetricsAvailable);

    private static ChuniChartScore ToChuniChart(ScoreRow score) => new(
        score.SongId,
        score.Title,
        score.Artist,
        score.DifficultyIndex,
        score.DifficultyName,
        score.Level,
        score.Constant,
        Convert.ToInt32(score.Score ?? 0),
        score.OriginalRating ?? score.Rating ?? 0d,
        score.OverPower ?? 0d,
        string.Empty,
        score.Fc.Raw,
        score.FullChainLabel,
        score.Rank,
        score.CoverUrl,
        score.MetricsAvailable);

    private static Brush DifficultyBrush(int index) => index is >= 0 and <= 4
        ? Palette.DifficultyBrush((ChartDifficulty)index)
        : GameColors.FlatBrush;

    private static string ChartTypeLabel(string chartType) => chartType.Trim().ToLowerInvariant() switch
    {
        "dx" or "1" => "DX",
        "standard" or "std" or "0" => "标准",
        "utage" or "2" => "宴会",
        var other => other.ToUpperInvariant(),
    };

    // ------------------------------------------------------------- normalising

    private static ScoreRow ParseScore(JsonElement element, bool isChuni)
    {
        var songId = OAuthPageJson.Int(element, "songId", "song_id", "id") ?? 0;
        var title = OAuthPageJson.Str(element, "title", "songName", "song_name", "name") ?? "未知曲目";
        var artist = OAuthPageJson.Str(element, "artist", "artistName", "artist_name") ?? string.Empty;

        var chartType = (OAuthPageJson.Str(element, "chartType", "chart_type", "type") ?? string.Empty).Trim().ToLowerInvariant();
        chartType = chartType switch
        {
            "0" => "standard",
            "1" => "dx",
            "2" => "utage",
            var other => other,
        };

        var difficultyIndex = OAuthPageJson.Int(element, "difficultyIndex", "difficulty_index", "levelIndex", "level_index") ?? -1;
        var difficultyRaw = OAuthPageJson.Str(element, "difficultyName", "difficulty_name", "difficulty");
        var difficultyName = ResolveDifficultyName(difficultyRaw, difficultyIndex, isChuni);
        var level = OAuthPageJson.Str(element, "level", "chartLevel", "chart_level") ?? string.Empty;
        var constant = OAuthPageJson.Dbl(element, "constant", "ds", "chartConstant") ?? 0d;

        var achievements = OAuthPageJson.Dbl(element, "achievements", "achievement");
        var dxScore = OAuthPageJson.Lng(element, "dxScore", "dx_score");
        var dxStar = OAuthPageJson.Int(element, "dxStar", "dx_star");
        var dxRating = OAuthPageJson.Dbl(element, "dxRating", "dx_rating");
        var score = OAuthPageJson.Lng(element, "score");
        var rating = OAuthPageJson.Dbl(element, "rating");
        var overPower = OAuthPageJson.Dbl(element, "overPower", "over_power");
        var rank = OAuthPageJson.Str(element, "rank", "rate") ?? string.Empty;

        var fc = OAuthPageJson.ParseFc(element, isChuni);
        var fsLabel = isChuni ? string.Empty : OAuthPageJson.FormatFs(OAuthPageJson.Str(element, "fs", "fullSync", "full_sync"));
        var fullChainLabel = isChuni ? ChuniUi.FullChainLabel(OAuthPageJson.Str(element, "fullChain", "full_chain")) : string.Empty;
        var coverUrl = OAuthPageJson.Str(element, "coverUrl", "cover_url", "cover", "jacketUrl", "jacket_url");
        var uploadTime = OAuthPageJson.Str(element, "uploadTime", "upload_time", "playTime", "play_time") ?? string.Empty;

        return new ScoreRow(
            songId,
            title,
            artist,
            chartType,
            difficultyIndex,
            difficultyName,
            level.Trim(),
            constant,
            achievements,
            dxScore,
            dxStar,
            dxRating,
            score,
            rating,
            overPower,
            fc,
            fsLabel,
            fullChainLabel,
            rank.Trim(),
            coverUrl,
            uploadTime)
        {
            MetricsAvailable = isChuni
                ? score.HasValue && rating.HasValue
                : achievements.HasValue && dxRating.HasValue,
        };
    }

    private static string ResolveDifficultyName(string? raw, int index, bool isChuni)
        => isChuni ? OfficialText.ChuniDifficulty(raw, index) : OfficialText.MaimaiDifficulty(raw, index);

    private sealed record ScoreRow(
        int SongId,
        string Title,
        string Artist,
        string ChartType,
        int DifficultyIndex,
        string DifficultyName,
        string Level,
        double Constant,
        double? Achievements,
        long? DxScore,
        int? DxStar,
        double? DxRating,
        long? Score,
        double? Rating,
        double? OverPower,
        FcBadge Fc,
        string FsLabel,
        string FullChainLabel,
        string Rank,
        string? CoverUrl,
        string UploadTime)
    {
        public double? OriginalRating { get; init; }
        public bool MetricsAvailable { get; init; }
        public bool IsFullCombo => Fc.IsFullCombo;
        public bool IsAllPerfectPlus => Fc.IsAllPerfectPlus;
        public bool IsAllPerfect => Fc.IsAllPerfect;
    }
}

/// <summary>Normalised full-combo information for one score row.</summary>
internal readonly record struct FcBadge(
    string Raw,
    string Label,
    FcType Kind,
    bool IsFullCombo,
    bool IsAllPerfectPlus,
    bool IsAllPerfect);

/// <summary>
/// Case-insensitive, shape-tolerant JSON helpers shared by the three new pages.
/// Kept in this file so the change stays limited to six new files.
/// </summary>
internal static class OAuthPageJson
{
    public static bool TryProp(JsonElement obj, string name, out JsonElement value)
    {
        value = default;
        if (obj.ValueKind != JsonValueKind.Object) return false;
        if (obj.TryGetProperty(name, out value)) return true;
        foreach (var property in obj.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        return false;
    }

    public static JsonElement Unwrap(JsonElement root, string key)
    {
        if (root.ValueKind != JsonValueKind.Object) return root;
        if (TryProp(root, key, out _)) return root;
        if (TryProp(root, "data", out var data) && data.ValueKind == JsonValueKind.Object) return data;
        if (TryProp(root, "result", out var result) && result.ValueKind == JsonValueKind.Object) return result;
        return root;
    }

    public static string? Str(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryProp(obj, name, out var value)) continue;
            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    var text = value.GetString();
                    if (!string.IsNullOrWhiteSpace(text)) return text.Trim();
                    break;
                case JsonValueKind.Number:
                    return value.GetRawText();
                case JsonValueKind.True:
                    return "true";
                case JsonValueKind.False:
                    return "false";
            }
        }

        return null;
    }

    public static bool TryNumber(JsonElement value, out double number)
    {
        number = 0d;
        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
                return value.TryGetDouble(out number) && double.IsFinite(number);
            case JsonValueKind.String:
                var text = (value.GetString() ?? string.Empty).Trim().TrimEnd('%').Trim().Replace(",", string.Empty);
                return text.Length > 0
                    && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                    && double.IsFinite(number);
            default:
                return false;
        }
    }

    public static double? Dbl(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryProp(obj, name, out var value) && TryNumber(value, out var number)) return number;
        }

        return null;
    }

    public static long? Lng(JsonElement obj, params string[] names)
    {
        var number = Dbl(obj, names);
        if (number is null || Math.Abs(number.Value) > 9e15) return null;
        return (long)Math.Round(number.Value, MidpointRounding.AwayFromZero);
    }

    public static int? Int(JsonElement obj, params string[] names)
    {
        var number = Dbl(obj, names);
        if (number is null || Math.Abs(number.Value) > 2_000_000_000d) return null;
        return (int)Math.Round(number.Value, MidpointRounding.AwayFromZero);
    }

    public static bool? Bool(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryProp(obj, name, out var value)) continue;
            switch (value.ValueKind)
            {
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                case JsonValueKind.Number:
                    return value.TryGetDouble(out var number) && Math.Abs(number) > 0.000001;
                case JsonValueKind.String:
                    var text = (value.GetString() ?? string.Empty).Trim().ToLowerInvariant();
                    if (text is "true" or "1" or "yes" or "y" or "on") return true;
                    if (text is "false" or "0" or "no" or "n" or "off") return false;
                    break;
            }
        }

        return null;
    }

    public static List<JsonElement> GetArray(JsonElement root, params string[] names)
    {
        var list = new List<JsonElement>();
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray()) list.Add(item);
            return list;
        }

        foreach (var name in names)
        {
            if (!TryProp(root, name, out var value)) continue;
            if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in value.EnumerateArray()) list.Add(item);
                return list;
            }

            if (value.ValueKind == JsonValueKind.Object)
            {
                // Tolerate objects keyed by id / name: treat their object values as the list.
                foreach (var property in value.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.Object) list.Add(property.Value);
                }

                return list;
            }
        }

        return list;
    }

    public static FcBadge ParseFc(JsonElement element, bool isChuni)
    {
        var raw = (isChuni
            ? Str(element, "fullCombo", "full_combo", "fc")
            : Str(element, "fc", "fullCombo", "full_combo")) ?? string.Empty;
        raw = raw.Trim();
        var lower = raw.ToLowerInvariant();

        if (isChuni)
        {
            var chuniLabel = ChuniUi.FullComboLabel(raw);
            if (raw.Length > 0 && chuniLabel.Length == 0) chuniLabel = raw.ToUpperInvariant();
            var ajc = lower is "alljusticecritical" or "ajc";
            var aj = !ajc && lower is "alljustice" or "aj";
            var chuniKind = chuniLabel == "FC" ? FcType.Fc : FcType.None;
            return new FcBadge(raw, chuniLabel, chuniKind, chuniKind == FcType.Fc || ajc || aj, ajc, aj);
        }

        var text = lower.Replace(" ", string.Empty).Replace("_", string.Empty).Replace("-", string.Empty);
        var numericKind = lower switch
        {
            "1" => FcType.Fc,
            "2" => FcType.FcPlus,
            "3" => FcType.Ap,
            "4" => FcType.ApPlus,
            _ => FcType.None,
        };
        // Upstream codes: app = All Perfect+, ap = All Perfect, fcp = Full Combo+, fc = Full Combo.
        var isApPlus = numericKind == FcType.ApPlus
            || text is "app" or "ap+" or "applus" or "allperfect+" or "allperfectplus";
        var isAp = numericKind == FcType.Ap
            || text is "ap" or "allperfect";

        string label;
        FcType kind;
        if (isApPlus)
        {
            label = "AP+";
            kind = FcType.ApPlus;
        }
        else if (isAp)
        {
            label = "AP";
            kind = FcType.Ap;
        }
        else if (numericKind == FcType.FcPlus || text is "fcp" or "fc+" or "fcplus" or "fullcombo+" or "fullcomboplus")
        {
            label = "FC+";
            kind = FcType.FcPlus;
        }
        else if (numericKind == FcType.Fc || text is "fc" or "fullcombo")
        {
            label = "FC";
            kind = FcType.Fc;
        }
        else if (raw.Length > 0)
        {
            label = raw.ToUpperInvariant();
            kind = FcType.None;
        }
        else
        {
            label = string.Empty;
            kind = FcType.None;
        }

        return new FcBadge(raw, label, kind, kind != FcType.None, isApPlus, isAp);
    }

    public static string FormatFs(string? raw)
    {
        var value = (raw ?? string.Empty).Trim();
        var lower = value.ToLowerInvariant();
        return lower switch
        {
            "" => string.Empty,
            "1" => "SYNC",
            "2" => "FS",
            "3" => "FS+",
            "4" => "FDX",
            "5" => "FDX+",
            "sync" => "SYNC",
            "fs" => "FS",
            // Upstream codes: fsp = FS+, fsd = FDX, fsdp = FDX+.
            "fsp" or "fs+" or "fsplus" or "fs_plus" => "FS+",
            "fsd" or "fdx" => "FDX",
            "fsdp" or "fdx+" or "fdxplus" or "fdx_plus" => "FDX+",
            _ => lower.ToUpperInvariant(),
        };
    }

}
