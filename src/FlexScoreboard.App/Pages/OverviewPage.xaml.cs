using System.Globalization;
using FlexScoreboard.Controls;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using FlexScoreboard.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;

namespace FlexScoreboard.Pages;

public sealed partial class OverviewPage : Page
{
    private bool _friendCodeHidden;

    public OverviewPage()
    {
        InitializeComponent();
        _friendCodeHidden = ShellPreferences.FriendCodeHidden;
        Board.EditingChanged += editing =>
        {
            CustomizeButton.Content = editing ? "完成" : "自定义";
            AddCardButton.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            CustomizeHint.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        };
        var specs = new List<OverviewCardSpec>
        {
            new OverviewCardSpec("profile", "玩家名片", OverviewCardSize.Large, BuildProfileCard),
            new OverviewCardSpec("apfc", "成绩统计", OverviewCardSize.Medium, BuildApfcCard),
            new OverviewCardSpec("composition", "Rating 构成", OverviewCardSize.Medium, BuildCompositionCard),
            new OverviewCardSpec("b15", "Best 15", OverviewCardSize.Large, () => BuildScoreListCard("BEST 15", "当前版本谱面", App.Store.Best15, App.Store.Best15Total, "计入 Rating")),
            new OverviewCardSpec("b35", "Best 35", OverviewCardSize.Large, () => BuildScoreListCard("BEST 35", "旧版本谱面", App.Store.Best35, App.Store.Best35Total, "计入 Rating")),
            new OverviewCardSpec("selection", "Selection 10", OverviewCardSize.Medium, BuildSelectionCard),
            new OverviewCardSpec("scores", "全部成绩", OverviewCardSize.Medium, BuildAllScoresCard),
            new OverviewCardSpec("ap", "AP 谱面", OverviewCardSize.Large, BuildApCard, DefaultVisible: false),
            new OverviewCardSpec("fc", "FC 谱面", OverviewCardSize.Large, BuildFcCard, DefaultVisible: false),
            new OverviewCardSpec("trend", "Rating 趋势", OverviewCardSize.Medium, BuildTrendCard, DefaultVisible: false),
            new OverviewCardSpec("heatmap", "上传热力", OverviewCardSize.Medium, BuildHeatmapCard, DefaultVisible: false),
            new OverviewCardSpec("song", "单曲聚焦", OverviewCardSize.Medium, BuildSongCard, DefaultVisible: false),
        };
        foreach (var (plugin, card) in PluginManager.Installed.SelectMany(p =>
                     p.Manifest.Contributions.OverviewCards
                         .Where(c => string.Equals(c.Game, "maimai", StringComparison.OrdinalIgnoreCase))
                         .Select(c => (Plugin: p, Card: c))))
        {
            var pluginId = plugin.Id;
            var cardCopy = card;
            specs.Add(new OverviewCardSpec(
                $"plugin:{plugin.Id}:{card.Id}",
                card.Title,
                ParseCardSize(card.DefaultSize),
                () => new PluginWebCard(pluginId, cardCopy),
                card.DefaultVisible,
                () => BuildPluginPreview(card.Title)));
        }
        Board.Configure(specs, "maimai");
    }

    private static OverviewCardSize ParseCardSize(string? value) => value?.ToLowerInvariant() switch
    {
        "small" => OverviewCardSize.Small,
        "large" => OverviewCardSize.Large,
        _ => OverviewCardSize.Medium,
    };

    private static UIElement BuildPluginPreview(string title)
    {
        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(PageUi.Text(title, "AppSectionTitleStyle", 16, Microsoft.UI.Text.FontWeights.SemiBold));
        stack.Children.Add(PageUi.Text("插件概览卡片", "AppCaptionTextStyle"));
        return stack;
    }

    private void OnCustomizeClick(object sender, RoutedEventArgs e) => Board.ToggleEditMode();
    private void OnAddCardClick(object sender, RoutedEventArgs e) => Board.ToggleAddPicker();

    // ------------------------------------------------------------------- cards

    private UIElement BuildProfileCard()
    {
        var store = App.Store;
        var player = store.Player;
        var root = new Grid { RowSpacing = 14 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var identity = new Grid { ColumnSpacing = 14 };
        identity.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        identity.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var avatar = new Border
        {
            Width = 116,
            Height = 116,
            CornerRadius = new CornerRadius(29),
            Child = new Image
            {
                Width = 116,
                Height = 116,
                Stretch = Stretch.UniformToFill,
                Source = RemoteImages.Load(player.AvatarUrl, 232, $"ms-appx:///Assets/{player.AvatarAssetName}"),
            },
        };
        AutomationProperties.SetName(avatar, "玩家头像");
        identity.Children.Add(avatar);
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 5 };
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var name = PageUi.Ellipsis(Text(player.Name, 23, FontWeights.Bold));
        name.MaxWidth = 208;
        name.VerticalAlignment = VerticalAlignment.Center;
        nameRow.Children.Add(name);
        var ratingText = Text($"DX Rating {player.Rating}", 12,
            FontWeights.Bold, GameColors.MaimaiRatingBrush(player.Rating));
        ratingText.VerticalAlignment = VerticalAlignment.Center;
        nameRow.Children.Add(ratingText);
        info.Children.Add(nameRow);
        var trophy = Text(string.IsNullOrWhiteSpace(player.Trophy) ? "无称号" : player.Trophy, 13, FontWeights.SemiBold,
            GameColors.MaimaiTrophyBrush(player.TrophyColor));
        trophy.MaxWidth = 280;
        trophy.HorizontalAlignment = HorizontalAlignment.Left;
        info.Children.Add(PageUi.Ellipsis(trophy));
        info.Children.Add(Text($"同步于 {player.UploadedAt.ToLocalTime():yyyy-MM-dd HH:mm}", 11, FontWeights.Normal, PageUi.Tertiary));
        Grid.SetColumn(info, 1);
        identity.Children.Add(info);
        root.Children.Add(identity);

        // Centred inside the scroll area so a taller card splits the extra height instead of
        // leaving a large blank at the bottom.
        var details = new StackPanel { Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        var friend = new Border
        {
            Background = PageUi.Subtle,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10, 6, 10),
        };
        var friendGrid = new Grid { ColumnSpacing = 8 };
        friendGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        friendGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        friendGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var friendLabel = Text("好友码", 12, FontWeights.Normal, PageUi.Secondary);
        friendLabel.VerticalAlignment = VerticalAlignment.Center;
        friendGrid.Children.Add(friendLabel);
        var friendValue = Text(
            _friendCodeHidden ? "•••• •••• •••• ••••" : player.FriendCode.ToString("### #### #### ####", CultureInfo.InvariantCulture),
            15, FontWeights.SemiBold);
        friendValue.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(friendValue, 1);
        friendGrid.Children.Add(friendValue);
        var eye = new Button
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 2, 6, 2),
            MinWidth = 0,
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Content = new FontIcon
            {
                Glyph = _friendCodeHidden ? "\uED1A" : "\uE7B3",
                FontSize = 14,
                Foreground = PageUi.Secondary,
            },
        };
        var eyeName = _friendCodeHidden ? "显示好友码" : "隐藏好友码";
        AutomationProperties.SetName(eye, eyeName);
        ToolTipService.SetToolTip(eye, eyeName);
        eye.Click += (_, _) =>
        {
            _friendCodeHidden = !_friendCodeHidden;
            ShellPreferences.FriendCodeHidden = _friendCodeHidden;
            Board.RefreshCards();
        };
        Grid.SetColumn(eye, 2);
        friendGrid.Children.Add(eye);
        friend.Child = friendGrid;
        details.Children.Add(friend);

        var ranks = new Grid { ColumnSpacing = 14 };
        ranks.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ranks.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ranks.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ranks.Children.Add(RankBlock("段位", RankBadgeUi.MaimaiCourseBadge(player.CourseRank, player.CourseRankName)));
        var battle = RankBlock("阶级", RankBadgeUi.MaimaiClassBadge(player.ClassRank));
        Grid.SetColumn(battle, 1);
        ranks.Children.Add(battle);
        var starBlock = RankBlock("搭档觉醒", RankBadgeUi.MaimaiStarBadge(player.Star));
        Grid.SetColumn(starBlock, 2);
        ranks.Children.Add(starBlock);
        details.Children.Add(ranks);

        var scroll = Scroll(details);
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        return root;
    }

    private static StackPanel RankBlock(string label, UIElement badge)
    {
        var stack = new StackPanel { Spacing = 5 };
        stack.Children.Add(Text(label, 12, FontWeights.SemiBold, PageUi.Secondary));
        stack.Children.Add(badge);
        return stack;
    }

    private UIElement BuildApfcCard()
    {
        var store = App.Store;
        var root = new Grid { RowSpacing = 8 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(CardHeader("成绩统计"));
        var stats = new Grid { ColumnSpacing = 8 };
        for (var i = 0; i < 3; i++) stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var apPlus = store.AllPerfectScores.Count(score => score.Fc == FcType.ApPlus);
        var ap = store.AllPerfectScores.Count(score => score.Fc == FcType.Ap);
        stats.Children.Add(MiniStat(
        [
            (apPlus.ToString("N0", CultureInfo.InvariantCulture), GameColors.CountAccent(apPlus, GameColors.ApPlusGradientBrush)),
            (" / ", PageUi.Primary),
            (ap.ToString("N0", CultureInfo.InvariantCulture), GameColors.CountAccent(ap, GameColors.YellowDeepBrush)),
        ], "AP+ / AP", 24));
        var fcPlus = store.FullComboScores.Count(score => score.Fc == FcType.FcPlus);
        var fcOnly = store.FullComboScores.Count(score => score.Fc == FcType.Fc);
        var fc = MiniStat(
        [
            (fcPlus.ToString("N0", CultureInfo.InvariantCulture), GameColors.CountAccent(fcPlus, GameColors.FcPlusGradientBrush)),
            (" / ", PageUi.Primary),
            (fcOnly.ToString("N0", CultureInfo.InvariantCulture), GameColors.CountAccent(fcOnly, GameColors.FcGreenBrush)),
        ], "FC+ / FC", 24);
        Grid.SetColumn(fc, 1);
        stats.Children.Add(fc);
        var total = MiniStat(store.AllScores.Count.ToString("N0", CultureInfo.InvariantCulture), "成绩总数", PageUi.Primary, 24);
        Grid.SetColumn(total, 2);
        stats.Children.Add(total);
        Grid.SetRow(stats, 1);
        root.Children.Add(stats);
        return root;
    }

    private UIElement BuildCompositionCard()
    {
        var store = App.Store;
        var best15 = store.Best15 ?? Array.Empty<ChartScore>();
        var best35 = store.Best35 ?? Array.Empty<ChartScore>();
        var root = new Grid { RowSpacing = 8 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        // maimai DX total Rating is Best 15 + Best 35 only; Selection 10 does not contribute.
        root.Children.Add(CardHeader("Rating 构成", "DX Rating = Best 15 + Best 35"));
        var stats = new Grid { ColumnSpacing = 8 };
        for (var i = 0; i < 2; i++) stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stats.Children.Add(CompositionTile("Best 15", DxRatingAverage(best15), best15.Count));
        var old = CompositionTile("Best 35", DxRatingAverage(best35), best35.Count);
        Grid.SetColumn(old, 1);
        stats.Children.Add(old);
        Grid.SetRow(stats, 1);
        root.Children.Add(stats);
        return root;
    }

    private Border CompositionTile(string label, double average, int count)
    {
        var stack = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(Text(label, 11, FontWeights.SemiBold, PageUi.Secondary));
        stack.Children.Add(Text(Avg(average), 20, FontWeights.Bold, average > 0 ? PageUi.Primary : PageUi.Tertiary));
        stack.Children.Add(Text($"{count} 首", 10, FontWeights.Normal, PageUi.Tertiary));
        return new Border { Background = PageUi.Subtle, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 5, 10, 5), Child = stack };
    }

    /// <summary>Average DX Rating of a list (empty list → 0).</summary>
    private static double DxRatingAverage(IReadOnlyList<ChartScore> scores)
    {
        if (scores.Count == 0)
        {
            return 0;
        }

        var sum = 0;
        foreach (var score in scores)
        {
            sum += score.DxRating;
        }

        return sum / (double)scores.Count;
    }

    private static string Avg(double value) => value > 0 ? value.ToString("0.00", CultureInfo.InvariantCulture) : "—";

    private UIElement BuildScoreListCard(string title, string caption, IReadOnlyList<ChartScore> scores, int total, string valueNote = "谱面")
    {
        var rules = NativeScoreRules.Active("maimai");
        var ordered = NativeScoreProjection.Sort(scores, "rating", rules);
        var root = new Grid { RowSpacing = 2 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(CardHeader(title, caption, total.ToString("N0", CultureInfo.InvariantCulture), PageUi.Primary, valueNote));
        var list = new StackPanel();
        if (ordered.Count == 0) list.Children.Add(Text("暂无成绩。", 12, FontWeights.Normal, PageUi.Secondary));
        for (var i = 0; i < ordered.Count; i++) list.Children.Add(BuildMaimaiRow(i + 1, ordered[i], rules: rules));
        var scroll = Scroll(list);
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        return root;
    }

    private UIElement BuildAllScoresCard()
    {
        var scores = NativeScoreProjection.Sort(App.Store.AllScores, "rating", NativeScoreRules.Active("maimai"))
            .Take(5)
            .ToList();
        return BuildScoreListCard("ALL SCORES", "全部曲目最佳成绩", scores, App.Store.AllScores.Count);
    }

    private UIElement BuildApCard() => BuildScoreListCard(
        "ALL PERFECT", "AP / AP+ 谱面",
        App.Store.AllPerfectScores.Take(5).ToList(), App.Store.AllPerfectScores.Count);

    private UIElement BuildFcCard() => BuildScoreListCard(
        "FULL COMBO", "FC 谱面",
        App.Store.FullComboScores.Where(score => score.Fc is FcType.Fc or FcType.FcPlus).Take(5).ToList(),
        App.Store.FullComboScores.Count(score => score.Fc is FcType.Fc or FcType.FcPlus));

    private UIElement BuildTrendCard()
    {
        var points = (App.Store.RatingTrend ?? Array.Empty<RatingTrendPoint>())
            .Where(point => point is not null)
            .OrderBy(point => point.Date)
            .ToList();
        var current = App.Store.TotalRating;
        if (points.Count == 0)
        {
            return BuildSummaryCard("RATING TREND", "历史 Rating 变化", current.ToString("N0", CultureInfo.InvariantCulture), ("暂无趋势记录", "等待上传"));
        }

        var first = points[0];
        var latest = points[^1];
        var delta = (double)latest.Total - first.Total;
        var deltaText = (delta > 0 ? "+" : string.Empty) + delta.ToString("N0", CultureInfo.InvariantCulture);
        var deltaBrush = delta > 0 ? GameColors.PositiveBrush : delta < 0 ? GameColors.NegativeBrush : GameColors.FlatBrush;
        var root = SummaryRoot("RATING TREND", "历史 Rating 变化", current.ToString("N0", CultureInfo.InvariantCulture));
        var body = new Grid { ColumnSpacing = 8 };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(MiniStat(string.IsNullOrWhiteSpace(latest.Date) ? "日期未知" : latest.Date, "最新趋势日期", PageUi.Primary, 13));
        var change = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        change.Children.Add(PageUi.Chip(deltaText, deltaBrush, PageUi.Subtle, 14));
        change.Children.Add(Text("较最早记录", 10, FontWeights.Normal, PageUi.Secondary));
        Grid.SetColumn(change, 1);
        body.Children.Add(change);
        AddSummaryBody(root, body);
        return root;
    }

    private UIElement BuildHeatmapCard()
    {
        var days = (App.Store.UploadHeatmap ?? Array.Empty<UploadHeatmapDay>())
            .Where(day => day is not null && day.Count > 0)
            .OrderBy(day => day.Date)
            .ToList();
        if (days.Count == 0)
        {
            return BuildSummaryCard("UPLOAD HEATMAP", "每日上传活跃度", "—", ("暂无", "上传记录"));
        }

        var latest = days[^1];
        return BuildSummaryCard(
            "UPLOAD HEATMAP", "每日上传活跃度",
            days.Sum(day => day.Count).ToString("N0", CultureInfo.InvariantCulture),
            (days.Count.ToString("N0", CultureInfo.InvariantCulture), "活跃天数"),
            (latest.Date, "最近活跃日期"));
    }

    private UIElement BuildSongCard()
    {
        var pinned = FocusSongPreferences.Get(GameKind.Maimai);
        var key = pinned?.Key;
        var chart = key is null || key.Game != GameKind.Maimai
            ? null
            : App.Store.AllScores.FirstOrDefault(score =>
                score.SongId == key.SongId
                && (int)score.Type == key.Type
                && (int)score.Difficulty == key.Difficulty)
                ?? pinned?.MaimaiChart;
        if (chart is null)
        {
            return BuildSummaryCard(
                "SINGLE SONG FOCUS", "当前关注单曲", "—",
                (pinned is null ? "可在成绩页点击曲目关注" : "关注的单曲暂未收录到当前成绩数据", "单曲聚焦"));
        }

        var root = SummaryRoot("SINGLE SONG FOCUS", "当前关注单曲");
        var body = new StackPanel { Spacing = 8 };
        var title = PageUi.RowTitle(string.IsNullOrWhiteSpace(chart.Title) ? "未知曲目" : chart.Title, 16);
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxLines = 2;
        body.Children.Add(title);
        body.Children.Add(PageUi.RowSubtitle($"{chart.Difficulty.ToShortCode()} Lv.{chart.Level} · {chart.Type.ToDisplayName()}", 11));
        var stats = new Grid { ColumnSpacing = 8 };
        stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stats.Children.Add(MiniStat(
            chart.Achievements.ToString("0.0000", CultureInfo.InvariantCulture) + "%",
            "达成率", GameColors.MaimaiRankBrush(chart.Achievements), 18));
        var rules = NativeScoreRules.Active("maimai");
        var style = NativeScoreStyle.Resolve(rules, chart.MetricsAvailable, chart.MetricsAvailable);
        var achievementBrush = style.AchievementColor is string achievementColor
            ? Palette.Brush(achievementColor)
            : GameColors.MaimaiRankBrush(chart.Achievements);
        stats.Children[0] = MiniStat(
            chart.Achievements.ToString("0.0000", CultureInfo.InvariantCulture) + "%",
            "达成率", achievementBrush, 18);
        var rating = MiniStat(
            chart.MetricsAvailable ? NativeScoreProjection.Rating(chart, rules).ToString("0.##", CultureInfo.InvariantCulture) : "—",
            rules.Count > 0 ? "DX Rating（插件计算）" : "DX Rating",
            style.RatingColor is string ratingColor ? Palette.Brush(ratingColor) : PageUi.Primary, 18,
            style.RatingBackground is string ratingBackground ? Palette.Brush(ratingBackground) : null);
        Grid.SetColumn(rating, 1);
        stats.Children.Add(rating);
        body.Children.Add(stats);
        AddSummaryBody(root, body);
        return root;
    }

    private static UIElement BuildSummaryCard(string title, string caption, string value, params (string Value, string Label)[] stats)
    {
        var root = SummaryRoot(title, caption, value);
        if (stats.Length == 0)
        {
            AddSummaryBody(root, Text(value, 13, FontWeights.Normal, PageUi.Secondary));
            return root;
        }

        if (value == "—" || stats[0].Value.StartsWith("暂无", StringComparison.Ordinal))
        {
            var empty = PageUi.Text(stats[0].Value, "AppSecondaryTextStyle", 12, foreground: PageUi.Secondary);
            empty.TextWrapping = TextWrapping.Wrap;
            AddSummaryBody(root, empty);
            return root;
        }

        var grid = new Grid { ColumnSpacing = 8 };
        for (var i = 0; i < stats.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var stat = MiniStat(stats[i].Value, stats[i].Label, PageUi.Primary, stats[i].Value.Length > 10 ? 12 : 18);
            Grid.SetColumn(stat, i);
            grid.Children.Add(stat);
        }

        AddSummaryBody(root, grid);
        return root;
    }

    private static Grid SummaryRoot(string title, string caption, string? value = null)
    {
        var root = new Grid { RowSpacing = 8 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(CardHeader(title, caption, value, PageUi.Primary));
        return root;
    }

    private static void AddSummaryBody(Grid root, FrameworkElement body)
    {
        body.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetRow(body, 1);
        root.Children.Add(body);
    }

    private UIElement BuildSelectionCard()
    {
        var store = App.Store;
        var rules = NativeScoreRules.Active("maimai");
        var rows = (store.DxSelections ?? Array.Empty<ChartScore>())
            .Concat(store.StandardSelections ?? Array.Empty<ChartScore>())
            .ToList();
        rows = NativeScoreProjection.Sort(rows, "rating", rules).ToList();
        var root = new Grid { RowSpacing = 2 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(CardHeader("SELECTION 10", "候选谱面"));
        var list = new StackPanel();
        if (rows.Count == 0) list.Children.Add(Text("暂无候选谱面。", 12, FontWeights.Normal, PageUi.Secondary));
        for (var i = 0; i < rows.Count; i++) list.Children.Add(BuildMaimaiRow(i + 1, rows[i], showType: true, rules: rules));
        var scroll = Scroll(list);
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        return root;
    }

    private static UIElement BuildMaimaiRow(int rank, ChartScore score, bool showType = false, IReadOnlyList<NativeScoreRule>? rules = null)
    {
        rules ??= Array.Empty<NativeScoreRule>();
        var style = NativeScoreStyle.Resolve(rules, score.MetricsAvailable, score.MetricsAvailable);
        var grid = new Grid { ColumnSpacing = 10, Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var rankText = Text(rank.ToString("00", CultureInfo.InvariantCulture), 11, FontWeights.Bold, PageUi.Tertiary);
        rankText.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(rankText);
        var middle = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        middle.Children.Add(PageUi.Ellipsis(PageUi.RowTitle(string.IsNullOrWhiteSpace(score.Title) ? "未知曲目" : score.Title, 13)));
        var type = showType ? $"{score.Type.ToDisplayName()} " : string.Empty;
        var fc = score.Fc.ToBadgeText();
        var meta = $"{type}{score.Difficulty.ToShortCode()} Lv.{score.Level}";
        if (!string.IsNullOrWhiteSpace(fc)) meta += $" · {fc}";
        middle.Children.Add(PageUi.Ellipsis(PageUi.RowSubtitle(meta, 11)));
        Grid.SetColumn(middle, 1);
        grid.Children.Add(middle);
        var right = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        // Score percentage is the primary right-hand value (colored by rank); DX rating is the
        // smaller secondary line underneath.
        var value = Text(score.Achievements.ToString("0.0000", CultureInfo.InvariantCulture) + "%", 13, FontWeights.Bold,
            style.AchievementColor is string achievementColor ? Palette.Brush(achievementColor) : GameColors.MaimaiRankBrush(score.Achievements));
        value.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(value);
        var rating = Text(
            score.MetricsAvailable && rules.Count > 0
                ? $"插件 {NativeScoreProjection.Rating(score, rules):0.##}"
                : $"DX {score.DxRating}",
            10, FontWeights.SemiBold,
            style.RatingColor is string ratingColor ? Palette.Brush(ratingColor)
                : score.MetricsAvailable ? PageUi.Secondary : PageUi.Tertiary);
        rating.HorizontalAlignment = HorizontalAlignment.Right;
        if (style.RatingBackground is string ratingBackground)
        {
            right.Children.Add(new Border
            {
                Background = Palette.Brush(ratingBackground),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4, 2, 4, 2),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = rating,
            });
        }
        else
        {
            right.Children.Add(rating);
        }
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);
        return grid;
    }

    // ------------------------------------------------------------------- ui helpers

    private static TextBlock Text(string text, double size, FontWeight weight, Brush? foreground = null) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = foreground ?? PageUi.Primary,
        TextTrimming = TextTrimming.CharacterEllipsis,
        MaxLines = 1,
    };

    private static UIElement CardHeader(string title, string? caption = null, string? value = null, Brush? valueBrush = null, string? valueNote = null)
    {
        var grid = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Spacing = 1 };
        left.Children.Add(Text(title, 12, FontWeights.SemiBold, PageUi.Secondary));
        if (!string.IsNullOrWhiteSpace(caption)) left.Children.Add(Text(caption!, 10, FontWeights.Normal, PageUi.Tertiary));
        grid.Children.Add(left);
        if (!string.IsNullOrWhiteSpace(value))
        {
            var stack = new StackPanel { Spacing = 0, HorizontalAlignment = HorizontalAlignment.Right };
            var v = Text(value!, 19, FontWeights.Bold, valueBrush ?? PageUi.Primary);
            v.HorizontalAlignment = HorizontalAlignment.Right;
            stack.Children.Add(v);
            if (!string.IsNullOrWhiteSpace(valueNote))
            {
                var note = Text(valueNote!, 10, FontWeights.Normal, PageUi.Tertiary);
                note.HorizontalAlignment = HorizontalAlignment.Right;
                stack.Children.Add(note);
            }

            stack.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(stack, 1);
            grid.Children.Add(stack);
        }

        return grid;
    }

    private static Border MiniStat(IReadOnlyList<(string Text, Brush Foreground)> runs, string label, double valueSize = 22)
    {
        var valuePanel = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var run in runs)
        {
            valuePanel.Children.Add(Text(run.Text, valueSize, FontWeights.Bold, run.Foreground));
        }

        return MiniStat(valuePanel, label);
    }

    private static Border MiniStat(string value, string label, Brush valueBrush, double valueSize = 22, Brush? background = null)
    {
        return MiniStat(Text(value, valueSize, FontWeights.Bold, valueBrush), label, background);
    }

    private static Border MiniStat(UIElement value, string label, Brush? background = null)
    {
        var panel = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(value);
        panel.Children.Add(Text(label, 10, FontWeights.Normal, PageUi.Secondary));
        return new Border
        {
            Background = background ?? PageUi.Subtle,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 7, 9, 7),
            Child = panel,
        };
    }

    private static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Padding = new Thickness(0, 0, 6, 0),
    };
}
