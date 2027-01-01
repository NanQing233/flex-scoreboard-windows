using System.Globalization;
using FlexScoreboard.Controls;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Presentation;
using FlexScoreboard.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Media;

namespace FlexScoreboard.Pages;

/// <summary>
/// Featured single-chart focus shared by both games: big chart hero plus upload history.
/// History is ordered oldest → newest to compute deltas, then shown newest first.
/// </summary>
public sealed partial class SongFocusPage : Page
{
    private SongPreviewRequest? _preview;
    private SongKey? _activeKey;
    private ChartScore? _activeMaimai;
    private ChuniChartScore? _activeChuni;
    private CancellationTokenSource? _historyCts;
    private bool _rendered;

    public SongFocusPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (!_rendered) Render();
        };
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _preview = e.Parameter as SongPreviewRequest;
        _rendered = false;
        Render();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _historyCts?.Cancel();
        base.OnNavigatedFrom(e);
    }

    private async void Render()
    {
        _rendered = true;
        _historyCts?.Cancel();
        var isChuni = App.CurrentGame == GameKind.Chunithm;
        var pinned = FocusSongPreferences.Get(App.CurrentGame);
        var key = _preview?.Key ?? pinned?.Key;
        _activeKey = key;
        _activeMaimai = null;
        _activeChuni = null;
        GameBadgeText.Text = isChuni ? "中二节奏" : "舞萌 DX";
        ContentPanel.Children.Clear();
        HistoryRepeater.ItemsSource = new List<UIElement>();
        HistoryRepeater.Visibility = Visibility.Collapsed;
        AddFocusButton.Visibility = Visibility.Collapsed;
        BackToFocusButton.Visibility = Visibility.Collapsed;
        ClearFocusButton.Visibility = Visibility.Collapsed;
        AddFocusButton.IsEnabled = true;
        AddFocusButton.Content = "关注单曲";
        SubtitleText.Visibility = Visibility.Visible;

        if (isChuni)
        {
            _activeChuni = _preview?.ChuniChart
                ?? ResolveChuni(key)
                ?? (pinned is not null && pinned.Key == key ? pinned.ChuniChart : null);
        }
        else
        {
            _activeMaimai = _preview?.MaimaiChart
                ?? ResolveMaimai(key)
                ?? (pinned is not null && pinned.Key == key ? pinned.MaimaiChart : null);
        }

        if (_preview is not null)
        {
            SubtitleText.Visibility = Visibility.Collapsed;
            AddFocusButton.Visibility = Visibility.Visible;
            BackToFocusButton.Visibility = Visibility.Visible;
            if (pinned?.Key == key)
            {
                AddFocusButton.Content = "已关注";
                AddFocusButton.IsEnabled = false;
            }
        }
        else
        {
            SubtitleText.Text = "当前关注曲目的成绩与上传历史";
        }

        if (_preview is null && (_activeMaimai is not null || _activeChuni is not null))
        {
            ClearFocusButton.Visibility = Visibility.Visible;
        }

        if (_activeMaimai is null && _activeChuni is null)
        {
            ContentPanel.Children.Add(PageUi.EmptyState(
                "暂无单曲聚焦",
                "可在其它页面选中曲目添加到这里。"));
            FooterHost.Children.Clear();
            FooterHost.Children.Add(PageUi.Footer("可在 Best 15、全部成绩、Selection 10 等页面点击曲目预览并添加。"));
            return;
        }

        if (_activeChuni is not null)
            ContentPanel.Children.Add(BuildChuniHero(_activeChuni));
        else if (_activeMaimai is not null)
            ContentPanel.Children.Add(BuildMaimaiHero(_activeMaimai));

        var loading = new StackPanel
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 8),
        };
        loading.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        loading.Children.Add(PageUi.Text("正在加载上传历史…", "AppCaptionTextStyle", 12));
        ContentPanel.Children.Add(loading);

        using var cts = new CancellationTokenSource();
        _historyCts = cts;
        try
        {
            List<UIElement> rows;
            if (string.Equals(Environment.GetEnvironmentVariable("FLEXSCOREBOARD_SAMPLE_MODE"), "1", StringComparison.Ordinal)
                && _activeMaimai is not null)
            {
                var featured = App.Store.FeaturedSongProgress;
                var progress = featured is not null && featured.Chart.SongId == _activeMaimai.SongId
                    ? featured
                    : new SongProgress(_activeMaimai, new[] { new PlayedChart(_activeMaimai, DateTimeOffset.Now) });
                rows = BuildMaimaiHistory(progress);
            }
            else if (_activeChuni is not null)
            {
                var history = await App.Backend.GetOAuthChuniHistoryAsync(
                    _activeChuni.SongId,
                    _activeChuni.DifficultyIndex,
                    cts.Token);
                rows = BuildChuniHistory(new ChuniSongProgress(_activeChuni, history));
            }
            else
            {
                var history = await App.Backend.GetOAuthMaimaiHistoryAsync(
                    _activeMaimai!.SongId,
                    (int)_activeMaimai.Difficulty,
                    MaimaiTypeToApi(_activeMaimai.Type),
                    cts.Token);
                rows = BuildMaimaiHistory(new SongProgress(_activeMaimai, history));
            }

            if (cts.IsCancellationRequested) return;
            ContentPanel.Children.Remove(loading);
            AddHistorySection(rows);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            if (cts.IsCancellationRequested) return;
            ContentPanel.Children.Remove(loading);
            ContentPanel.Children.Add(PageUi.EmptyState(
                "上传历史暂不可用",
                "请确认已开启历史读取授权，或稍后重试。"));
        }
        finally
        {
            if (_historyCts == cts) _historyCts = null;
        }

        const string footer = "按时间从新到旧展示，变化相对上一次上传计算。";
        FooterHost.Children.Clear();
        FooterHost.Children.Add(PageUi.Footer(footer));
    }

    private void OnAddFocusClick(object sender, RoutedEventArgs e)
    {
        if (_activeKey is null) return;
        if (_activeMaimai is not null)
            FocusSongPreferences.SetMaimai(_activeMaimai);
        else if (_activeChuni is not null)
            FocusSongPreferences.SetChuni(_activeChuni);
        else
            return;

        AddFocusButton.Content = "已关注";
        AddFocusButton.IsEnabled = false;
    }

    private void OnBackToFocusClick(object sender, RoutedEventArgs e) => App.ShowPinnedSong();

    private void OnClearFocusClick(object sender, RoutedEventArgs e)
    {
        FocusSongPreferences.Clear(App.CurrentGame);
        App.ShowPinnedSong();
    }

    private static ChartScore? ResolveMaimai(SongKey? key)
    {
        if (key is null || key.Game != GameKind.Maimai) return null;
        return App.Store.AllScores.FirstOrDefault(score =>
            score.SongId == key.SongId
            && (int)score.Type == key.Type
            && (int)score.Difficulty == key.Difficulty)
            ?? App.Store.Best15.Concat(App.Store.Best35).FirstOrDefault(score =>
                score.SongId == key.SongId
                && (int)score.Type == key.Type
                && (int)score.Difficulty == key.Difficulty);
    }

    private static ChuniChartScore? ResolveChuni(SongKey? key)
    {
        if (key is null || key.Game != GameKind.Chunithm) return null;
        var charts = (App.ChuniState.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(App.ChuniState.New20 ?? Array.Empty<ChuniChartScore>())
            .Concat(App.ChuniState.Selections ?? Array.Empty<ChuniChartScore>())
            .Concat((App.ChuniState.Recents ?? Array.Empty<ChuniPlayedChart>()).Select(entry => entry.Chart));
        return charts.FirstOrDefault(chart =>
            chart.SongId == key.SongId && chart.DifficultyIndex == key.Difficulty);
    }

    private static string MaimaiTypeToApi(ChartType type) => type switch
    {
        ChartType.Dx => "dx",
        ChartType.Utage => "utage",
        _ => "standard",
    };

    private void AddHistorySection(List<UIElement> rows)
    {
        var header = new Grid { Margin = new Thickness(0, 4, 0, 0), ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Spacing = 2 };
        left.Children.Add(PageUi.Text("上传历史", "AppSectionTitleStyle"));
        var subtitle = PageUi.Text("按时间从新到旧展示，变化相对上一次上传计算", "AppCaptionTextStyle", 12);
        subtitle.TextWrapping = TextWrapping.Wrap;
        left.Children.Add(subtitle);
        header.Children.Add(left);

        var countChip = PageUi.Chip($"{rows.Count} 条", PageUi.Secondary, PageUi.Subtle, 11);
        countChip.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(countChip, 1);
        header.Children.Add(countChip);
        ContentPanel.Children.Add(header);

        if (rows.Count == 0)
        {
            ContentPanel.Children.Add(PageUi.EmptyState(
                "暂无上传历史记录",
                "暂无单曲上传历史。"));
            return;
        }

        HistoryRepeater.ItemsSource = rows;
        HistoryRepeater.Visibility = Visibility.Visible;
    }

    // ----------------------------------------------------------- maimai hero

    private static Border BuildMaimaiHero(ChartScore chart)
    {
        var cover = PageUi.Cover(
            chart.CoverUrl,
            172,
            $"ms-appx:///Assets/Covers/cover_{chart.SongId}.png",
            18,
            360,
            $"{chart.Title} 曲绘");

        var info = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        var title = PageUi.Text(string.IsNullOrWhiteSpace(chart.Title) ? "未知曲目" : chart.Title, "AppBodyTextStyle", 26, FontWeights.Bold, PageUi.Primary);
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        info.Children.Add(title);

        if (!string.IsNullOrWhiteSpace(chart.Artist))
        {
            var artist = PageUi.Text(chart.Artist, "AppSecondaryTextStyle", 13);
            artist.TextWrapping = TextWrapping.Wrap;
            artist.MaxLines = 1;
            artist.TextTrimming = TextTrimming.CharacterEllipsis;
            info.Children.Add(artist);
        }

        var badges = new BadgeWrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        badges.Children.Add(PageUi.Badge(chart.Type.ToDisplayName(), Palette.TypeBrush(chart.Type), GameColors.WhiteBrush, 10));
        var difficulty = Palette.DifficultyColors(chart.Difficulty);
        badges.Children.Add(PageUi.Badge(chart.Difficulty.ToShortCode(), difficulty.Background, difficulty.Foreground, 10));
        badges.Children.Add(PageUi.Badge(string.IsNullOrWhiteSpace(chart.Level) ? "Lv.—" : $"Lv.{chart.Level}", PageUi.Subtle, PageUi.Primary, 10));
        badges.Children.Add(PageUi.Badge(chart.Constant > 0 ? $"定数 {chart.Constant.ToString("0.0", CultureInfo.InvariantCulture)}" : "定数 —", PageUi.Subtle, PageUi.Primary, 10));
        foreach (UIElement badge in badges.Children)
        {
            ((Border)badge).Margin = new Thickness(0, 0, 6, 4);
        }

        info.Children.Add(badges);

        var badges2 = new BadgeWrapPanel();
        var hasSecondRow = false;
        var fcText = chart.Fc.ToBadgeText();
        if (fcText.Length > 0)
        {
            var colors = Palette.FcColors(chart.Fc);
            badges2.Children.Add(PageUi.Badge(fcText, colors.Background, colors.Foreground, 10));
            hasSecondRow = true;
        }

        var fsText = chart.Fs.ToBadgeText();
        if (fsText.Length > 0)
        {
            badges2.Children.Add(PageUi.Badge(fsText, GameColors.CyanSoftBrush, GameColors.CyanBrush, 10));
            hasSecondRow = true;
        }

        if (chart.MetricsAvailable)
        {
            badges2.Children.Add(PageUi.Badge(chart.Rate, PageUi.Subtle, Palette.AchievementBrush(chart), 11));
            hasSecondRow = true;
        }

        if (hasSecondRow)
        {
            foreach (UIElement badge in badges2.Children)
            {
                ((Border)badge).Margin = new Thickness(0, 0, 6, 4);
            }

            info.Children.Add(badges2);
        }

        var scoreGrid = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 4, 0, 0) };
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var scoreStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        var scoreText = PageUi.Text(
            chart.MetricsAvailable ? $"{chart.Achievements.ToString("0.0000", CultureInfo.InvariantCulture)}%" : "暂无成绩",
            "AppBodyTextStyle",
            34,
            FontWeights.Bold,
            chart.MetricsAvailable ? Palette.AchievementBrush(chart) : PageUi.Tertiary);
        scoreText.TextWrapping = TextWrapping.NoWrap;
        scoreStack.Children.Add(scoreText);
        scoreStack.Children.Add(PageUi.Text("达成率", "AppCaptionTextStyle"));
        scoreGrid.Children.Add(scoreStack);

        var ratingTile = BuildStatTile(
            "DX RATING",
            chart.MetricsAvailable ? $"+{chart.DxRating}" : "—",
            chart.MetricsAvailable ? GameColors.MaimaiRatingBrush(chart.DxRating) : GameColors.FlatBrush,
            chart.MetricsAvailable ? "单曲 Rating" : "暂无明细");
        Grid.SetColumn(ratingTile, 1);
        scoreGrid.Children.Add(ratingTile);

        var dxTile = BuildStatTile(
            "DX SCORE",
            chart.MetricsAvailable ? chart.DxScore.ToString("N0", CultureInfo.InvariantCulture) : "—",
            chart.MetricsAvailable ? PageUi.Primary : GameColors.FlatBrush,
            chart.MetricsAvailable
                ? $"{chart.DxStar}★ · 定数 {(chart.Constant > 0 ? chart.Constant.ToString("0.0", CultureInfo.InvariantCulture) : "—")}"
                : "暂无明细");
        Grid.SetColumn(dxTile, 2);
        scoreGrid.Children.Add(dxTile);
        info.Children.Add(scoreGrid);

        return BuildHeroCard(cover, info);
    }

    // ---------------------------------------------------------- chunithm hero

    private static Border BuildChuniHero(ChuniChartScore chart)
    {
        var cover = PageUi.Cover(chart.CoverUrl, 172, PageUi.ChuniPlaceholder, 18, 360, $"{chart.Title} 曲绘");

        var info = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        var title = PageUi.Text(string.IsNullOrWhiteSpace(chart.Title) ? "未知曲目" : chart.Title, "AppBodyTextStyle", 26, FontWeights.Bold, PageUi.Primary);
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        info.Children.Add(title);

        if (!string.IsNullOrWhiteSpace(chart.Artist))
        {
            var artist = PageUi.Text(chart.Artist, "AppSecondaryTextStyle", 13);
            artist.TextWrapping = TextWrapping.Wrap;
            artist.MaxLines = 1;
            artist.TextTrimming = TextTrimming.CharacterEllipsis;
            info.Children.Add(artist);
        }

        var badges = new BadgeWrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        var difficulty = GameColors.ChuniDifficultyColors(chart.DifficultyIndex);
        badges.Children.Add(PageUi.Badge(ChuniUi.DifficultyName(chart), difficulty.Background, difficulty.Foreground, 10));
        badges.Children.Add(PageUi.Badge(ChuniUi.LevelText(chart), PageUi.Subtle, PageUi.Primary, 10));
        badges.Children.Add(PageUi.Badge(ChuniUi.ConstantText(chart), PageUi.Subtle, PageUi.Primary, 10));
        var rankLabel = ChuniUi.RankLabel(chart.Rank);
        if (chart.MetricsAvailable && rankLabel.Length > 0)
        {
            var rankBrush = rankLabel.StartsWith("SSS", StringComparison.Ordinal) || rankLabel.StartsWith("SS+", StringComparison.Ordinal)
                ? GameColors.GoldBrush
                : PageUi.Primary;
            badges.Children.Add(PageUi.Badge(rankLabel, PageUi.Subtle, rankBrush, 11));
        }

        foreach (UIElement badge in badges.Children)
        {
            ((Border)badge).Margin = new Thickness(0, 0, 6, 4);
        }

        info.Children.Add(badges);

        var badges2 = new BadgeWrapPanel();
        var hasSecondRow = false;
        var fcLabel = ChuniUi.FullComboLabel(chart.FullCombo);
        if (fcLabel.Length > 0)
        {
            badges2.Children.Add(PageUi.Badge(fcLabel, GameColors.ChuniFullComboBrush(chart.FullCombo), GameColors.ChuniFullComboForeground(chart.FullCombo), 10));
            hasSecondRow = true;
        }

        var chainLabel = ChuniUi.FullChainLabel(chart.FullChain);
        if (chainLabel.Length > 0)
        {
            badges2.Children.Add(PageUi.Badge(chainLabel, GameColors.CyanSoftBrush, GameColors.CyanBrush, 10));
            hasSecondRow = true;
        }

        if (!string.IsNullOrWhiteSpace(chart.Clear))
        {
            badges2.Children.Add(PageUi.Badge(chart.Clear.Trim().ToUpperInvariant(), PageUi.Subtle, PageUi.Secondary, 10));
            hasSecondRow = true;
        }

        if (hasSecondRow)
        {
            foreach (UIElement badge in badges2.Children)
            {
                ((Border)badge).Margin = new Thickness(0, 0, 6, 4);
            }

            info.Children.Add(badges2);
        }

        var scoreGrid = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 4, 0, 0) };
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var scoreStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        var scoreBrush = !chart.MetricsAvailable
            ? PageUi.Tertiary
            : GameColors.ChuniRankBrush(chart.Score);
        var scoreText = PageUi.Text(
            chart.MetricsAvailable ? chart.Score.ToString("N0", CultureInfo.InvariantCulture) : "暂无成绩",
            "AppBodyTextStyle",
            34,
            FontWeights.Bold,
            scoreBrush);
        scoreText.TextWrapping = TextWrapping.NoWrap;
        scoreStack.Children.Add(scoreText);
        scoreStack.Children.Add(PageUi.Text("分数 SCORE", "AppCaptionTextStyle"));
        scoreGrid.Children.Add(scoreStack);

        var ratingTile = BuildStatTile(
            "RATING",
            chart.MetricsAvailable ? chart.Rating.ToString("0.00", CultureInfo.InvariantCulture) : "—",
            chart.MetricsAvailable ? GameColors.ChuniRatingBrush(chart.Rating) : GameColors.FlatBrush,
            chart.MetricsAvailable ? "单曲 Rating" : "暂无明细");
        Grid.SetColumn(ratingTile, 1);
        scoreGrid.Children.Add(ratingTile);

        var opTile = BuildStatTile(
            "OVER POWER",
            chart.MetricsAvailable ? chart.OverPower.ToString("0.0", CultureInfo.InvariantCulture) : "—",
            chart.MetricsAvailable ? PageUi.Primary : GameColors.FlatBrush,
            $"定数 {(chart.Constant > 0 ? chart.Constant.ToString("0.0", CultureInfo.InvariantCulture) : "—")}");
        Grid.SetColumn(opTile, 2);
        scoreGrid.Children.Add(opTile);
        info.Children.Add(scoreGrid);

        return BuildHeroCard(cover, info);
    }

    private static Border BuildHeroCard(Border cover, StackPanel info)
    {
        var grid = new Grid { ColumnSpacing = 24 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cover.VerticalAlignment = VerticalAlignment.Top;
        grid.Children.Add(cover);
        Grid.SetColumn(info, 1);
        grid.Children.Add(info);
        return PageUi.Card(grid, 24, 18);
    }

    private static Border BuildStatTile(string caption, string value, Brush valueBrush, string subtext)
    {
        var stack = new StackPanel { Spacing = 1, MinWidth = 112 };
        var captionBlock = PageUi.Text(caption, "AppCaptionTextStyle", 10, FontWeights.SemiBold, PageUi.Tertiary);
        captionBlock.CharacterSpacing = 80;
        captionBlock.TextWrapping = TextWrapping.NoWrap;
        stack.Children.Add(captionBlock);
        var valueBlock = PageUi.Text(value, "AppBodyTextStyle", 20, FontWeights.Bold, valueBrush);
        valueBlock.TextWrapping = TextWrapping.NoWrap;
        stack.Children.Add(valueBlock);
        var subBlock = PageUi.Text(subtext, "AppCaptionTextStyle", 11);
        subBlock.TextWrapping = TextWrapping.NoWrap;
        stack.Children.Add(subBlock);
        return PageUi.Inset(stack, 12, 11);
    }

    // ------------------------------------------------------- maimai history

    private static List<UIElement> BuildMaimaiHistory(SongProgress progress)
    {
        var history = (progress.History ?? Array.Empty<PlayedChart>())
            .Where(entry => entry is not null && entry.Chart is not null)
            .OrderBy(entry => entry.PlayedAt)
            .ToList();

        ChartScore? previous = null;
        var display = new List<UIElement>(history.Count);
        for (var i = 0; i < history.Count; i++)
        {
            var entry = history[i];
            var chart = entry.Chart;
            var comparable = previous is not null && previous.MetricsAvailable && chart.MetricsAvailable;
            var achievementDelta = comparable ? chart.Achievements - previous!.Achievements : (double?)null;
            var ratingDelta = comparable ? chart.DxRating - previous!.DxRating : (int?)null;
            display.Add(BuildMaimaiHistoryRow(entry, achievementDelta, ratingDelta, i == 0));
            previous = chart;
        }

        display.Reverse();
        return display;
    }

    private static Border BuildMaimaiHistoryRow(PlayedChart entry, double? achievementDelta, int? ratingDelta, bool isOldest)
    {
        var chart = entry.Chart;
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var timeStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        if (entry.PlayedAt.Year < 2000)
        {
            timeStack.Children.Add(PageUi.Text("时间未知", "AppBodyTextStyle", 13, FontWeights.SemiBold, PageUi.Primary));
        }
        else
        {
            var local = entry.PlayedAt.ToLocalTime();
            var dateLine = PageUi.Text(local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "AppBodyTextStyle", 13, FontWeights.SemiBold, PageUi.Primary);
            dateLine.TextWrapping = TextWrapping.NoWrap;
            timeStack.Children.Add(dateLine);
            timeStack.Children.Add(PageUi.Text(local.ToString("HH:mm", CultureInfo.InvariantCulture), "AppCaptionTextStyle", 11));
        }

        Grid.SetColumn(timeStack, 0);
        grid.Children.Add(timeStack);

        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        var mainLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var score = PageUi.Text(
            chart.MetricsAvailable ? $"{chart.Achievements.ToString("0.0000", CultureInfo.InvariantCulture)}%" : "暂无成绩",
            "AppBodyTextStyle",
            17,
            FontWeights.Bold,
            chart.MetricsAvailable ? Palette.AchievementBrush(chart) : PageUi.Tertiary);
        score.TextWrapping = TextWrapping.NoWrap;
        mainLine.Children.Add(score);
        if (chart.MetricsAvailable)
        {
            var rate = PageUi.Text(chart.Rate, "AppSecondaryTextStyle", 11, FontWeights.SemiBold);
            rate.VerticalAlignment = VerticalAlignment.Center;
            rate.TextWrapping = TextWrapping.NoWrap;
            mainLine.Children.Add(rate);
        }

        middle.Children.Add(mainLine);

        var subParts = new List<string>();
        if (chart.MetricsAvailable)
        {
            subParts.Add($"DX Rating +{chart.DxRating}");
            subParts.Add($"DX Score {chart.DxScore.ToString("N0", CultureInfo.InvariantCulture)}");
        }
        else
        {
            subParts.Add("暂无成绩明细");
        }

        var fcText = chart.Fc.ToBadgeText();
        if (fcText.Length > 0)
        {
            subParts.Add(fcText);
        }

        var sub = PageUi.Text(string.Join(" · ", subParts), "AppCaptionTextStyle", 11);
        sub.TextWrapping = TextWrapping.Wrap;
        middle.Children.Add(sub);

        Grid.SetColumn(middle, 1);
        grid.Children.Add(middle);

        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Right };
        if (achievementDelta is double delta)
        {
            var chip = BuildDeltaChip($"达成率 {FormatSigned(delta, "0.00")}%", delta, 0.005);
            chip.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(chip);
        }
        else
        {
            var chip = PageUi.Chip(isOldest ? "最早记录" : "—", GameColors.FlatBrush, GameColors.FlatSoftBrush, 11);
            chip.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(chip);
        }

        if (ratingDelta is int ratingChange && ratingChange != 0)
        {
            var ratingLine = PageUi.Text(
                $"DX Rating {(ratingChange > 0 ? "+" : string.Empty)}{ratingChange}",
                "AppCaptionTextStyle",
                11,
                FontWeights.SemiBold,
                ratingChange > 0 ? GameColors.PositiveBrush : GameColors.NegativeBrush);
            ratingLine.HorizontalAlignment = HorizontalAlignment.Right;
            ratingLine.TextWrapping = TextWrapping.NoWrap;
            right.Children.Add(ratingLine);
        }

        Grid.SetColumn(right, 2);
        grid.Children.Add(right);
        return PageUi.ListRow(grid);
    }

    // ------------------------------------------------------ chunithm history

    private static List<UIElement> BuildChuniHistory(ChuniSongProgress progress)
    {
        var history = (progress.History ?? Array.Empty<ChuniPlayedChart>())
            .Where(entry => entry is not null && entry.Chart is not null)
            .OrderBy(entry => entry.PlayedAt)
            .ToList();

        ChuniChartScore? previous = null;
        var display = new List<UIElement>(history.Count);
        for (var i = 0; i < history.Count; i++)
        {
            var entry = history[i];
            var chart = entry.Chart;
            var comparable = previous is not null && previous.MetricsAvailable && chart.MetricsAvailable;
            var scoreDelta = comparable ? chart.Score - previous!.Score : (int?)null;
            var ratingDelta = comparable ? Math.Round(chart.Rating - previous!.Rating, 2) : (double?)null;
            display.Add(BuildChuniHistoryRow(entry, scoreDelta, ratingDelta, i == 0));
            previous = chart;
        }

        display.Reverse();
        return display;
    }

    private static Border BuildChuniHistoryRow(ChuniPlayedChart entry, int? scoreDelta, double? ratingDelta, bool isOldest)
    {
        var chart = entry.Chart;
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var timeStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        if (entry.PlayedAt.Year < 2000)
        {
            timeStack.Children.Add(PageUi.Text("时间未知", "AppBodyTextStyle", 13, FontWeights.SemiBold, PageUi.Primary));
        }
        else
        {
            var local = entry.PlayedAt.ToLocalTime();
            var dateLine = PageUi.Text(local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "AppBodyTextStyle", 13, FontWeights.SemiBold, PageUi.Primary);
            dateLine.TextWrapping = TextWrapping.NoWrap;
            timeStack.Children.Add(dateLine);
            timeStack.Children.Add(PageUi.Text(local.ToString("HH:mm", CultureInfo.InvariantCulture), "AppCaptionTextStyle", 11));
        }

        Grid.SetColumn(timeStack, 0);
        grid.Children.Add(timeStack);

        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        var mainLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var scoreBrush = !chart.MetricsAvailable
            ? PageUi.Tertiary
            : GameColors.ChuniRankBrush(chart.Score);
        var score = PageUi.Text(
            chart.MetricsAvailable ? chart.Score.ToString("N0", CultureInfo.InvariantCulture) : "暂无成绩",
            "AppBodyTextStyle",
            17,
            FontWeights.Bold,
            scoreBrush);
        score.TextWrapping = TextWrapping.NoWrap;
        mainLine.Children.Add(score);

        var rankLabel = ChuniUi.RankLabel(chart.Rank);
        if (chart.MetricsAvailable && rankLabel.Length > 0)
        {
            var rank = PageUi.Text(rankLabel, "AppSecondaryTextStyle", 11, FontWeights.SemiBold);
            rank.VerticalAlignment = VerticalAlignment.Center;
            rank.TextWrapping = TextWrapping.NoWrap;
            mainLine.Children.Add(rank);
        }

        var fcLabel = ChuniUi.FullComboLabel(chart.FullCombo);
        if (fcLabel.Length > 0)
        {
            var fc = PageUi.Text(fcLabel, "AppCaptionTextStyle", 11, FontWeights.Bold, GameColors.ChuniFullComboBrush(chart.FullCombo));
            fc.VerticalAlignment = VerticalAlignment.Center;
            fc.TextWrapping = TextWrapping.NoWrap;
            mainLine.Children.Add(fc);
        }

        middle.Children.Add(mainLine);

        if (chart.MetricsAvailable)
        {
            var subLine = new StackPanel { Orientation = Orientation.Horizontal };
            subLine.Children.Add(PageUi.Text("Rating ", "AppCaptionTextStyle", 11));
            var ratingInline = PageUi.Text(
                chart.Rating.ToString("0.00", CultureInfo.InvariantCulture),
                "AppCaptionTextStyle",
                11,
                FontWeights.SemiBold,
                GameColors.ChuniRatingBrush(chart.Rating));
            subLine.Children.Add(ratingInline);
            var rest = PageUi.Text(
                $"  ·  OverPower {chart.OverPower.ToString("0.0", CultureInfo.InvariantCulture)}  ·  {ChuniUi.ConstantText(chart)}",
                "AppCaptionTextStyle",
                11);
            subLine.Children.Add(rest);
            middle.Children.Add(subLine);
        }
        else
        {
            middle.Children.Add(PageUi.Text("暂无成绩明细", "AppCaptionTextStyle", 11));
        }

        Grid.SetColumn(middle, 1);
        grid.Children.Add(middle);

        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Right };
        if (scoreDelta is int delta)
        {
            var chip = BuildDeltaChip($"分数 {FormatSignedInt(delta)}", delta, 0.5);
            chip.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(chip);
        }
        else
        {
            var chip = PageUi.Chip(isOldest ? "最早记录" : "—", GameColors.FlatBrush, GameColors.FlatSoftBrush, 11);
            chip.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(chip);
        }

        if (ratingDelta is double ratingChange && Math.Abs(ratingChange) >= 0.005)
        {
            var ratingLine = PageUi.Text(
                $"Rating {(ratingChange > 0 ? "+" : string.Empty)}{ratingChange.ToString("0.00", CultureInfo.InvariantCulture)}",
                "AppCaptionTextStyle",
                11,
                FontWeights.SemiBold,
                ratingChange > 0 ? GameColors.PositiveBrush : GameColors.NegativeBrush);
            ratingLine.HorizontalAlignment = HorizontalAlignment.Right;
            ratingLine.TextWrapping = TextWrapping.NoWrap;
            right.Children.Add(ratingLine);
        }

        Grid.SetColumn(right, 2);
        grid.Children.Add(right);
        return PageUi.ListRow(grid);
    }

    // ------------------------------------------------------------- formatting

    private static Border BuildDeltaChip(string text, double delta, double epsilon)
    {
        if (delta > epsilon)
        {
            return PageUi.Chip(text, GameColors.PositiveBrush, GameColors.PositiveSoftBrush, 11);
        }

        if (delta < -epsilon)
        {
            return PageUi.Chip(text, GameColors.NegativeBrush, GameColors.NegativeSoftBrush, 11);
        }

        return PageUi.Chip(text, GameColors.FlatBrush, GameColors.FlatSoftBrush, 11);
    }

    private static string FormatSigned(double value, string format)
    {
        var rounded = Math.Round(value, 2);
        if (Math.Abs(rounded) < 0.005)
        {
            return 0d.ToString(format, CultureInfo.InvariantCulture);
        }

        return rounded > 0
            ? "+" + rounded.ToString(format, CultureInfo.InvariantCulture)
            : rounded.ToString(format, CultureInfo.InvariantCulture);
    }

    private static string FormatSignedInt(int value) => value > 0
        ? "+" + value.ToString("N0", CultureInfo.InvariantCulture)
        : value.ToString("N0", CultureInfo.InvariantCulture);
}
