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

public sealed partial class ChuniOverviewPage : Page
{
    private bool _friendCodeHidden;

    public ChuniOverviewPage()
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
            new OverviewCardSpec("profile", "中二玩家名片", OverviewCardSize.Large, BuildProfileCard),
            new OverviewCardSpec("ajfc", "成绩统计", OverviewCardSize.Medium, BuildAjfcCard),
            new OverviewCardSpec("composition", "Rating 构成", OverviewCardSize.Medium, BuildCompositionCard),
            new OverviewCardSpec("best30", "Best 30", OverviewCardSize.Large, () => BuildScoreListCard("BEST 30", "旧版本谱面", App.ChuniState.Best30, RatingShare(App.ChuniState.Best30, ChuniRating.BestFrame), "计入 Rating")),
            new OverviewCardSpec("new20", "New 20", OverviewCardSize.Large, () => BuildScoreListCard("NEW 20", "当前版本谱面", App.ChuniState.New20, RatingShare(App.ChuniState.New20, ChuniRating.NewFrame), "计入 Rating")),
            new OverviewCardSpec("selection", "Selection 10", OverviewCardSize.Medium, BuildSelectionCard),
            new OverviewCardSpec("scores", "全部成绩", OverviewCardSize.Medium, BuildAllScoresCard),
            new OverviewCardSpec("aj", "AJ 谱面", OverviewCardSize.Large, BuildAjCard, DefaultVisible: false),
            new OverviewCardSpec("fc", "FC 谱面", OverviewCardSize.Large, BuildFcCard, DefaultVisible: false),
            new OverviewCardSpec("trend", "Rating 趋势", OverviewCardSize.Medium, BuildTrendCard, DefaultVisible: false),
            new OverviewCardSpec("heatmap", "上传热力", OverviewCardSize.Medium, BuildHeatmapCard, DefaultVisible: false),
            new OverviewCardSpec("song", "单曲聚焦", OverviewCardSize.Medium, BuildSongCard, DefaultVisible: false),
        };
        foreach (var (plugin, card) in PluginManager.Installed.SelectMany(p =>
                     p.Manifest.Contributions.OverviewCards
                         .Where(c => string.Equals(c.Game, "chunithm", StringComparison.OrdinalIgnoreCase))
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
        Board.Configure(specs, "chunithm");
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
        var state = App.ChuniState;
        var profile = state.Profile;
        var root = new Grid { RowSpacing = 14 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var identity = new Grid { ColumnSpacing = 14 };
        identity.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        identity.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var avatarGrid = new Grid();
        void ShowFallbackAvatar()
        {
            if (avatarGrid.Children.Any(child => child is TextBlock)) return;
            avatarGrid.Children.Add(new TextBlock
            {
                Text = "\U0001F427",
                FontFamily = new FontFamily("Segoe UI Emoji"),
                FontSize = 60,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        var avatarUrl = profile?.AvatarUrl;
        if (!string.IsNullOrWhiteSpace(avatarUrl))
        {
            var image = new Image { Width = 116, Height = 116, Stretch = Stretch.UniformToFill };
            image.Source = RemoteImages.Load(avatarUrl, 232, onFailure: () =>
            {
                image.Visibility = Visibility.Collapsed;
                ShowFallbackAvatar();
            });
            avatarGrid.Children.Add(image);
        }
        else
        {
            ShowFallbackAvatar();
        }

        var avatar = new Border
        {
            Width = 116,
            Height = 116,
            CornerRadius = new CornerRadius(29),
            Child = avatarGrid,
        };
        identity.Children.Add(avatar);
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 5 };
        var name = string.IsNullOrWhiteSpace(profile?.Name)
            ? (string.IsNullOrWhiteSpace(state.PlayerName) ? "未知玩家" : state.PlayerName)
            : profile!.Name;
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var nameText = PageUi.Ellipsis(Text(name, 20, FontWeights.Bold));
        nameText.MaxWidth = 174;
        nameText.VerticalAlignment = VerticalAlignment.Center;
        nameRow.Children.Add(nameText);
        var ratingText = Text($"CHUNITHM Rating {state.Rating.ToString("0.00", CultureInfo.InvariantCulture)}", 11,
            FontWeights.Bold, GameColors.ChuniRatingBrush(state.Rating));
        ratingText.VerticalAlignment = VerticalAlignment.Center;
        nameRow.Children.Add(ratingText);
        info.Children.Add(nameRow);
        var trophy = Text(string.IsNullOrWhiteSpace(profile?.Trophy) ? "无称号" : profile!.Trophy, 13, FontWeights.SemiBold,
            GameColors.ChuniTrophyBrush(profile?.TrophyColor));
        trophy.MaxWidth = 280;
        trophy.HorizontalAlignment = HorizontalAlignment.Left;
        info.Children.Add(PageUi.Ellipsis(trophy));
        var uploaded = profile?.UploadedAt ?? state.UpdatedAt;
        info.Children.Add(Text($"同步于 {uploaded.ToLocalTime():yyyy-MM-dd HH:mm}", 11, FontWeights.Normal, PageUi.Tertiary));
        // CHUNITHM-only stats stay in the identity block as compact chips so the shared friend-code
        // row can keep the same full-width position it has on the maimai player card.
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        chips.Children.Add(StatChip("等级", profile is null ? "—" : $"Lv.{profile.Level}"));
        chips.Children.Add(StatChip("角色等级", profile is null ? "—" : $"Lv.{profile.CharacterLevel}"));
        chips.Children.Add(StatChip("总游玩", profile is null ? "—" : profile.TotalPlayCount.ToString("N0", CultureInfo.InvariantCulture)));
        info.Children.Add(chips);
        Grid.SetColumn(info, 1);
        identity.Children.Add(info);
        root.Children.Add(identity);

        // Centred inside the scroll area so a taller card splits the extra height instead of
        // leaving a large blank at the bottom.
        var details = new StackPanel { Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        details.Children.Add(BuildFriendCodeRow());

        // Rating details (OVER POWER + class emblem + averages) live in the player card now.
        var ratingRow = new Grid { ColumnSpacing = 10 };
        ratingRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ratingRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var bestAverage = ChuniRating.FrameAverage(state.Best30, ChuniRating.BestFrame);
        var freshAverage = ChuniRating.FrameAverage(state.New20, ChuniRating.NewFrame);
        var op = profile?.OverPower ?? 0;
        var progress = NormalizeProgress(profile?.OverPowerProgress ?? 0);
        var opStack = new StackPanel { Spacing = 2 };
        opStack.Children.Add(Text("OVER POWER", 10, FontWeights.SemiBold, PageUi.Secondary));
        opStack.Children.Add(Text(profile is null ? "—" : op.ToString("N1", CultureInfo.InvariantCulture), 23, FontWeights.Bold));
        opStack.Children.Add(PageUi.Bar(progress, GameColors.CyanBrush, 4));
        opStack.Children.Add(Text($"进度 {(progress * 100).ToString("0", CultureInfo.InvariantCulture)}% · B30 {Avg(bestAverage)} · N20 {Avg(freshAverage)}", 10, FontWeights.Normal, PageUi.Tertiary));
        var opBorder = new Border
        {
            Background = PageUi.Subtle,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 8, 12, 8),
            Child = opStack,
        };
        ratingRow.Children.Add(opBorder);
        var classBlock = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        classBlock.Children.Add(Text("CLASS 段位 / 勋章", 12, FontWeights.SemiBold, PageUi.Secondary));
        classBlock.Children.Add(RankBadgeUi.ChuniClassBadge(profile?.ClassBase ?? 0, profile?.ClassMedal ?? 0));
        Grid.SetColumn(classBlock, 1);
        ratingRow.Children.Add(classBlock);
        details.Children.Add(ratingRow);

        var scroll = Scroll(details);
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        return root;
    }

    /// <summary>Same full-width friend-code row (label, formatted code, eye toggle) as the maimai card.</summary>
    private Border BuildFriendCodeRow()
    {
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
        var code = App.ChuniFriendCode;
        var friendValue = Text(
            _friendCodeHidden ? "•••• •••• •••• ••••" : code > 0 ? code.ToString("### #### #### ####", CultureInfo.InvariantCulture) : "—",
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
        return friend;
    }

    private static Border StatChip(string label, string value)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(Text(label, 11, FontWeights.Normal, PageUi.Secondary));
        row.Children.Add(Text(value, 11, FontWeights.SemiBold, PageUi.Primary));
        var chip = new Border
        {
            Background = PageUi.Subtle,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 3, 8, 3),
            Child = row,
        };
        AutomationProperties.SetName(chip, $"{label} {value}");
        return chip;
    }

    private UIElement BuildCompositionCard()
    {
        var state = App.ChuniState;
        var best30 = state.Best30 ?? Array.Empty<ChuniChartScore>();
        var new20 = state.New20 ?? Array.Empty<ChuniChartScore>();
        var root = new Grid { RowSpacing = 8 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(CardHeader("Rating 构成", "总 Rating = (Best 30 + New 20) / 50，空位按 0"));
        var stats = new Grid { ColumnSpacing = 8 };
        for (var i = 0; i < 3; i++) stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stats.Children.Add(CompositionTile("Best 30", ChuniRating.FrameAverage(best30, ChuniRating.BestFrame), "30 格"));
        var fresh = CompositionTile("New 20", ChuniRating.FrameAverage(new20, ChuniRating.NewFrame), "20 格");
        Grid.SetColumn(fresh, 1);
        stats.Children.Add(fresh);
        var computed = CompositionTile("计算 Rating", ChuniRating.PlayerRating(best30, new20), "对照官方值");
        Grid.SetColumn(computed, 2);
        stats.Children.Add(computed);
        Grid.SetRow(stats, 1);
        root.Children.Add(stats);
        return root;
    }

    private Border CompositionTile(string label, double average, string footer)
    {
        var stack = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(Text(label, 11, FontWeights.SemiBold, PageUi.Secondary));
        stack.Children.Add(Text(Avg(average), 20, FontWeights.Bold,
            average > 0 ? PageUi.Primary : PageUi.Tertiary));
        stack.Children.Add(Text(footer, 10, FontWeights.Normal, PageUi.Tertiary));
        return new Border { Background = PageUi.Subtle, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 5, 10, 5), Child = stack };
    }

    private UIElement BuildAjfcCard()
    {
        var state = App.ChuniState;
        var root = new Grid { RowSpacing = 8 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(CardHeader("成绩统计"));
        var stats = new Grid { ColumnSpacing = 6 };
        for (var i = 0; i < 4; i++) stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stats.Children.Add(MiniStat(state.AjcCount.ToString("N0", CultureInfo.InvariantCulture), "AJC", GameColors.CountAccent(state.AjcCount, GameColors.ApPlusGradientBrush), 20));
        var aj = MiniStat(state.AjCount.ToString("N0", CultureInfo.InvariantCulture), "AJ", GameColors.CountAccent(state.AjCount, GameColors.YellowDeepBrush), 20);
        Grid.SetColumn(aj, 1);
        stats.Children.Add(aj);
        var chain = MiniStat(state.FullChainCount.ToString("N0", CultureInfo.InvariantCulture), "Full Chain", GameColors.CountAccent(state.FullChainCount, GameColors.CyanBrush), 20);
        Grid.SetColumn(chain, 2);
        stats.Children.Add(chain);
        var fc = MiniStat(state.FcOnlyCount.ToString("N0", CultureInfo.InvariantCulture), "仅 FC", GameColors.CountAccent(state.FcOnlyCount, GameColors.FcGreenBrush), 20);
        Grid.SetColumn(fc, 3);
        stats.Children.Add(fc);
        Grid.SetRow(stats, 1);
        root.Children.Add(stats);
        var footer = Text($"全连合计 {state.FcTotalCount.ToString("N0", CultureInfo.InvariantCulture)} · Full Chain 独立统计 · 成绩总数 {state.ScoresTotal.ToString("N0", CultureInfo.InvariantCulture)}", 10, FontWeights.Normal, PageUi.Secondary);
        footer.TextWrapping = TextWrapping.Wrap;
        footer.Margin = new Thickness(0, 2, 0, 0);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        return root;
    }

    private static string RatingShare(IReadOnlyList<ChuniChartScore>? charts, int frameSize)
        => (ChuniRating.FrameSum(charts, frameSize) / ChuniRating.TotalSlots).ToString("0.00", CultureInfo.InvariantCulture);

    private UIElement BuildScoreListCard(string title, string caption, IReadOnlyList<ChuniChartScore>? scores, int total, string valueNote = "谱面")
        => BuildScoreListCard(title, caption, scores, total.ToString("N0", CultureInfo.InvariantCulture), valueNote);

    private UIElement BuildScoreListCard(string title, string caption, IReadOnlyList<ChuniChartScore>? scores, string value, string valueNote)
    {
        var rules = NativeScoreRules.Active("chunithm");
        var listData = scores ?? Array.Empty<ChuniChartScore>();
        var ordered = NativeScoreProjection.Sort(listData, "rating", rules);
        var root = new Grid { RowSpacing = 2 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(CardHeader(title, caption, value, PageUi.Primary, valueNote));
        var list = new StackPanel();
        if (ordered.Count == 0) list.Children.Add(Text("暂无成绩。", 12, FontWeights.Normal, PageUi.Secondary));
        for (var i = 0; i < ordered.Count; i++) list.Children.Add(BuildChuniRow(i + 1, ordered[i], rules));
        var scroll = Scroll(list);
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        return root;
    }

    private static IReadOnlyList<ChuniChartScore> GetAvailableScores()
    {
        var state = App.ChuniState;
        return (state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.Selections ?? Array.Empty<ChuniChartScore>())
            .GroupBy(score => (score.SongId, score.DifficultyIndex))
            .Select(group => group.First())
            .ToList();
    }

    private UIElement BuildAllScoresCard()
    {
        var rules = NativeScoreRules.Active("chunithm");
        var scores = NativeScoreProjection.Sort(GetAvailableScores(), "rating", rules).ToList();
        var state = App.ChuniState;
        return BuildScoreListCard("已收录成绩", "Best 30 / New 20 / Selection", scores.Take(5).ToList(), scores.Count);
    }

    private UIElement BuildAjCard()
    {
        var state = App.ChuniState;
        var rules = NativeScoreRules.Active("chunithm");
        var scores = NativeScoreProjection.Sort((state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
            .Where(score => score.IsAllJustice || score.IsAllJusticeCritical)
            .GroupBy(score => (score.SongId, score.DifficultyIndex))
            .Select(group => group.First()), "rating", rules).ToList();
        return BuildScoreListCard("ALL JUSTICE", "AJ / AJC 谱面", scores.Take(5).ToList(), scores.Count);
    }

    private UIElement BuildFcCard()
    {
        var state = App.ChuniState;
        var rules = NativeScoreRules.Active("chunithm");
        var scores = NativeScoreProjection.Sort((state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
            .Where(score => ChuniUi.FullComboLabel(score.FullCombo) == "FC")
            .GroupBy(score => (score.SongId, score.DifficultyIndex))
            .Select(group => group.First()), "rating", rules).ToList();
        return BuildScoreListCard("FULL COMBO", "FC 谱面", scores.Take(5).ToList(), scores.Count);
    }

    private UIElement BuildTrendCard()
    {
        var points = (App.ChuniState.RatingTrend ?? Array.Empty<ChuniRatingTrendPoint>())
            .Where(point => point is not null)
            .OrderBy(point => point.Date)
            .ToList();
        var current = App.ChuniState.Rating;
        if (points.Count == 0)
        {
            return BuildSummaryCard("RATING TREND", "历史 Rating 变化", current.ToString("0.00", CultureInfo.InvariantCulture), ("暂无趋势记录", "等待上传"));
        }

        var first = points[0];
        var latest = points[^1];
        var delta = Math.Round(latest.Rating - first.Rating, 2);
        var deltaText = (delta > 0 ? "+" : string.Empty) + delta.ToString("0.00", CultureInfo.InvariantCulture);
        var deltaBrush = delta > 0 ? GameColors.PositiveBrush : delta < 0 ? GameColors.NegativeBrush : GameColors.FlatBrush;
        var root = SummaryRoot("RATING TREND", "历史 Rating 变化", current.ToString("0.00", CultureInfo.InvariantCulture));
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
        var days = (App.ChuniState.UploadHeatmap ?? Array.Empty<UploadHeatmapDay>())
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
        var pinned = FocusSongPreferences.Get(GameKind.Chunithm);
        var key = pinned?.Key;
        var state = App.ChuniState;
        var chart = key is null || key.Game != GameKind.Chunithm
            ? null
            : (state.Best30 ?? Array.Empty<ChuniChartScore>())
                .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
                .Concat(state.Selections ?? Array.Empty<ChuniChartScore>())
                .Concat((state.Recents ?? Array.Empty<ChuniPlayedChart>()).Select(entry => entry.Chart))
                .FirstOrDefault(score => score.SongId == key.SongId && score.DifficultyIndex == key.Difficulty)
                ?? pinned?.ChuniChart;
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
        body.Children.Add(PageUi.RowSubtitle($"{ChuniUi.DifficultyName(chart)} {ChuniUi.LevelText(chart)}", 11));
        var stats = new Grid { ColumnSpacing = 8 };
        stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var rules = NativeScoreRules.Active("chunithm");
        var style = NativeScoreStyle.Resolve(rules, chart.MetricsAvailable, chart.MetricsAvailable);
        stats.Children.Add(MiniStat(
            ChuniUi.ScoreText(chart), "分数",
            style.AchievementColor is string achievementColor ? Palette.Brush(achievementColor) : PageUi.Primary, 18));
        var displayRating = NativeScoreProjection.Rating(chart, rules);
        var rating = MiniStat(
            chart.MetricsAvailable ? displayRating.ToString("0.00", CultureInfo.InvariantCulture) : "—",
            rules.Count > 0 ? "Rating（插件计算）" : "Rating",
            style.RatingColor is string ratingColor ? Palette.Brush(ratingColor)
                : chart.MetricsAvailable ? GameColors.ChuniRatingBrush(displayRating) : PageUi.Tertiary,
            18,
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
        var state = App.ChuniState;
        var rules = NativeScoreRules.Active("chunithm");
        var rows = NativeScoreProjection.Sort(state.Selections ?? Array.Empty<ChuniChartScore>(), "rating", rules);
        var root = new Grid { RowSpacing = 2 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(CardHeader("SELECTION 10", "候选评分对象"));
        var list = new StackPanel();
        if (rows.Count == 0) list.Children.Add(Text("暂无候选谱面。", 12, FontWeights.Normal, PageUi.Secondary));
        for (var i = 0; i < rows.Count; i++) list.Children.Add(BuildChuniRow(i + 1, rows[i], rules));
        var scroll = Scroll(list);
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        return root;
    }

    private static UIElement BuildChuniRow(int rank, ChuniChartScore score, IReadOnlyList<NativeScoreRule>? rules = null)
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
        var meta = $"{ChuniUi.DifficultyName(score)} {ChuniUi.LevelText(score)}";
        var fc = ChuniUi.FullComboLabel(score.FullCombo);
        if (!string.IsNullOrWhiteSpace(fc)) meta += $" · {fc}";
        middle.Children.Add(PageUi.Ellipsis(PageUi.RowSubtitle(meta, 11)));
        Grid.SetColumn(middle, 1);
        grid.Children.Add(middle);
        var right = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        var scoreText = Text(ChuniUi.ScoreText(score), 13, FontWeights.Bold,
            style.AchievementColor is string achievementColor ? Palette.Brush(achievementColor)
                : score.MetricsAvailable ? GameColors.ChuniRankBrush(score.Score) : PageUi.Tertiary);
        scoreText.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(scoreText);
        var displayRating = NativeScoreProjection.Rating(score, rules);
        var rating = Text(
            score.MetricsAvailable
                ? rules.Count > 0 ? $"插件 {displayRating:0.00}" : $"Rating {ChuniUi.RatingText(score)}"
                : "—",
            10, FontWeights.SemiBold,
            style.RatingColor is string ratingColor ? Palette.Brush(ratingColor)
                : score.MetricsAvailable ? GameColors.ChuniRatingBrush(displayRating) : PageUi.Tertiary);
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

    // ------------------------------------------------------------------- helpers

    private static string Avg(double value) => value > 0 ? value.ToString("0.00", CultureInfo.InvariantCulture) : "—";

    private static double NormalizeProgress(double value)
    {
        if (value > 1) value /= 100d;
        return Math.Clamp(value, 0, 1);
    }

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

    private static Border MiniStat(string value, string label, Brush valueBrush, double valueSize = 22, Brush? background = null)
    {
        var panel = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(Text(value, valueSize, FontWeights.Bold, valueBrush));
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
