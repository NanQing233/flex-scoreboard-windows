using System.Globalization;
using FlexScoreboard.Controls;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FlexScoreboard.Pages;

/// <summary>
/// Selection 10 shared by both games. Maimai shows 新版本 Selection 10 and 旧版本 Selection 10
/// separately; CHUNITHM shows App.ChuniState.Selections. Empty groups render their own empty state.
/// </summary>
public sealed partial class SelectionPage : Page
{
    public SelectionPage()
    {
        InitializeComponent();
        SortBar.SortChanged += _ => Render();
        Render();
        NativeRuleRefresh.Attach(this, Render);
    }

    private void Render()
    {
        var isChuni = App.CurrentGame == GameKind.Chunithm;
        GameBadgeText.Text = isChuni ? "中二节奏" : "舞萌 DX";
        SubtitleText.Text = isChuni
            ? "Selection 10 候选曲目与成绩"
            : "新版本 Selection 10 与旧版本 Selection 10";
        SectionsPanel.Children.Clear();

        if (isChuni)
        {
            var state = App.ChuniState;
            var rules = NativeScoreRules.Active("chunithm");
            var list = NativeScoreProjection.Sort(state.Selections ?? Array.Empty<ChuniChartScore>(), SortBar.SortMode, rules);
            var rows = new List<UIElement>(list.Count);
            var index = 0;
            foreach (var chart in list)
            {
                if (chart is not null)
                {
                    index++;
                    rows.Add(BuildChuniRow(chart, index, rules));
                }
            }

            // CHUNITHM has only one section, so the page title is enough; do not repeat it as a
            // second-level heading. The list itself uses a deterministic, non-virtualizing grid.
            SectionsPanel.Children.Add(rows.Count == 0
                ? PageUi.EmptyState("暂无 Selection 10 候选", "完成游玩后，候选曲目会显示在这里。")
                : BuildList(rows));
        }
        else
        {
            var store = App.Store;
            var rules = NativeScoreRules.Active("maimai");
            SectionsPanel.Children.Add(BuildMaimaiSection(
                "新版本 Selection 10",
                "当前版本谱面候选曲目，不参与 DX Rating 计算。",
                NativeScoreProjection.Sort(store.DxSelections ?? Array.Empty<ChartScore>(), SortBar.SortMode, rules),
                "暂无新版本 Selection 10 候选",
                "完成游玩后，候选曲目会显示在这里。", rules));
            SectionsPanel.Children.Add(BuildMaimaiSection(
                "旧版本 Selection 10",
                "旧版本谱面候选曲目，不参与 DX Rating 计算。",
                NativeScoreProjection.Sort(store.StandardSelections ?? Array.Empty<ChartScore>(), SortBar.SortMode, rules),
                "暂无旧版本 Selection 10 候选",
                "完成游玩后，候选曲目会显示在这里。", rules));
        }

        var footer = isChuni
            ? "最多展示 10 首候选曲目。"
            : "新版本与旧版本分别最多展示 10 首候选曲目。";

        FooterHost.Children.Clear();
        FooterHost.Children.Add(PageUi.Footer(footer));
    }

    private static StackPanel BuildMaimaiSection(
        string title,
        string description,
        IReadOnlyList<ChartScore>? items,
        string emptyTitle,
        string emptyHint,
        IReadOnlyList<NativeScoreRule> rules)
    {
        var source = items ?? Array.Empty<ChartScore>();
        var rows = new List<UIElement>(source.Count);
        var index = 0;
        foreach (var chart in source)
        {
            if (chart is null)
            {
                continue;
            }

            index++;
            rows.Add(BuildMaimaiRow(chart, index, rules));
        }

        return BuildSection(title, description, rows, emptyTitle, emptyHint);
    }

    private static StackPanel BuildSection(
        string title,
        string description,
        List<UIElement> rows,
        string emptyTitle,
        string emptyHint)
    {
        var section = new StackPanel { Spacing = 10 };
        var left = new StackPanel { Spacing = 2 };
        left.Children.Add(PageUi.Text(title, "AppSectionTitleStyle"));
        var desc = PageUi.Text(description, "AppCaptionTextStyle", 12);
        desc.TextWrapping = TextWrapping.Wrap;
        left.Children.Add(desc);
        section.Children.Add(left);

        if (rows.Count == 0)
        {
            section.Children.Add(PageUi.EmptyState(emptyTitle, emptyHint));
        }
        else
        {
            section.Children.Add(BuildList(rows));
        }

        return section;
    }

    /// <summary>
    /// Non-virtualizing responsive grid for at most 20 rows. Unlike ItemsRepeater it never
    /// realises/recycles rows while scrolling, so the page cannot jump back as new rows appear.
    /// A small hysteresis band prevents the scrollbar from flipping the column count at the edge.
    /// </summary>
    private static UIElement BuildList(List<UIElement> rows)
    {
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        foreach (var row in rows) grid.Children.Add(row);
        var columns = 1;

        void Layout()
        {
            var width = grid.ActualWidth;
            var next = columns switch
            {
                1 => width >= 1120 ? (width >= 1660 ? 3 : 2) : 1,
                2 => width < 1040 ? 1 : width >= 1660 ? 3 : 2,
                _ => width < 1580 ? 2 : 3,
            };
            if (next == columns && grid.ColumnDefinitions.Count == columns) return;
            columns = next;
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            for (var c = 0; c < columns; c++)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var rowCount = (rows.Count + columns - 1) / columns;
            for (var r = 0; r < rowCount; r++)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (var i = 0; i < rows.Count; i++)
            {
                Grid.SetColumn((FrameworkElement)rows[i], i % columns);
                Grid.SetRow((FrameworkElement)rows[i], i / columns);
            }
        }

        grid.SizeChanged += (_, _) => Layout();
        Layout();
        return grid;
    }

    private static Button BuildMaimaiRow(ChartScore chart, int index, IReadOnlyList<NativeScoreRule>? rules = null)
    {
        rules ??= Array.Empty<NativeScoreRule>();
        var style = NativeScoreStyle.Resolve(rules, chart.MetricsAvailable, chart.MetricsAvailable);
        var grid = new Grid { ColumnSpacing = 12 };
        var column = 0;

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var rankColors = Palette.RankColors(index <= 3 ? index : null);
        var rankBadge = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(10),
            Background = rankColors.Background,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 0, 0),
            Child = new TextBlock
            {
                Text = $"#{index:00}",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = rankColors.Foreground,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        Grid.SetColumn(rankBadge, column++);
        grid.Children.Add(rankBadge);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var cover = PageUi.Cover(
            chart.CoverUrl,
            64,
            $"ms-appx:///Assets/Covers/cover_{chart.SongId}.png",
            12,
            160,
            $"{chart.Title} 曲绘");
        Grid.SetColumn(cover, column++);
        grid.Children.Add(cover);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3 };
        middle.Children.Add(PageUi.RowTitle(string.IsNullOrWhiteSpace(chart.Title) ? "未知曲目" : chart.Title, 15));
        if (!string.IsNullOrWhiteSpace(chart.Artist))
        {
            middle.Children.Add(PageUi.RowSubtitle(chart.Artist, 12));
        }

        var badges = new BadgeWrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        badges.Children.Add(PageUi.Badge(chart.Type.ToDisplayName(), Palette.TypeBrush(chart.Type), GameColors.WhiteBrush, 10));
        var difficulty = Palette.DifficultyColors(chart.Difficulty);
        badges.Children.Add(PageUi.Badge(chart.Difficulty.ToShortCode(), difficulty.Background, difficulty.Foreground, 10));
        badges.Children.Add(PageUi.Badge(string.IsNullOrWhiteSpace(chart.Level) ? "Lv.—" : $"Lv.{chart.Level}", PageUi.Subtle, PageUi.Primary, 10));

        var fcText = chart.Fc.ToBadgeText();
        if (fcText.Length > 0)
        {
            var fcColors = Palette.FcColors(chart.Fc);
            badges.Children.Add(PageUi.Badge(fcText, fcColors.Background, fcColors.Foreground, 10));
        }

        var fsText = chart.Fs.ToBadgeText();
        if (fsText.Length > 0)
        {
            badges.Children.Add(PageUi.Badge(fsText, GameColors.CyanSoftBrush, GameColors.CyanBrush, 10));
        }

        foreach (UIElement badge in badges.Children)
        {
            ((Border)badge).Margin = new Thickness(0, 0, 6, 4);
        }

        middle.Children.Add(badges);
        Grid.SetColumn(middle, column++);
        grid.Children.Add(middle);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var right = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 1,
            MinWidth = 104,
        };

        var scoreText = PageUi.Text(
            chart.MetricsAvailable ? $"{chart.Achievements.ToString("0.0000", CultureInfo.InvariantCulture)}%" : "暂无成绩",
            "AppBodyTextStyle",
            18,
            FontWeights.Bold,
            style.AchievementColor is string achievementColor ? Palette.Brush(achievementColor)
                : chart.MetricsAvailable ? Palette.AchievementBrush(chart) : PageUi.Tertiary);
        scoreText.HorizontalAlignment = HorizontalAlignment.Right;
        scoreText.TextWrapping = TextWrapping.NoWrap;
        right.Children.Add(scoreText);

        var ratingLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        if (chart.MetricsAvailable)
        {
            var rate = PageUi.Text(chart.Rate, "AppCaptionTextStyle", 10, FontWeights.SemiBold, PageUi.Secondary);
            rate.VerticalAlignment = VerticalAlignment.Center;
            ratingLine.Children.Add(rate);
        }

        var ratingCaption = PageUi.Text(rules.Count > 0 && chart.MetricsAvailable ? "插件计算" : "DX RATING", "AppCaptionTextStyle", 9, FontWeights.SemiBold, PageUi.Tertiary);
        ratingCaption.CharacterSpacing = 60;
        ratingCaption.VerticalAlignment = VerticalAlignment.Center;
        ratingLine.Children.Add(ratingCaption);

        var ratingValue = PageUi.Text(
            chart.MetricsAvailable ? rules.Count > 0 ? $"+{NativeScoreProjection.Rating(chart, rules):0.##}" : $"+{chart.DxRating}" : "—",
            "AppBodyTextStyle",
            15,
            FontWeights.Bold,
            style.RatingColor is string ratingColor ? Palette.Brush(ratingColor)
                : chart.MetricsAvailable ? GameColors.MaimaiRatingBrush((int)Math.Round(NativeScoreProjection.Rating(chart, rules), MidpointRounding.AwayFromZero)) : GameColors.FlatBrush);
        ratingValue.TextWrapping = TextWrapping.NoWrap;
        ratingLine.Children.Add(ratingValue);
        if (style.RatingBackground is string ratingBackground)
        {
            right.Children.Add(new Border
            {
                Background = Palette.Brush(ratingBackground),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4, 2, 4, 2),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = ratingLine,
            });
        }
        else
        {
            right.Children.Add(ratingLine);
        }

        Grid.SetColumn(right, column);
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
        button.Click += (_, _) => App.ShowSongPreview(
            GameKind.Maimai, chart.SongId, (int)chart.Type, (int)chart.Difficulty, chart, null);
        return button;
    }

    /// <summary>
    /// CHUNITHM row with the same structure as <see cref="BuildMaimaiRow"/> (rank badge, cover, title /
    /// artist / badges, right-hand value column). Only the content differs: CHUNITHM has no DX/standard
    /// type and no DX RATING caption, but keeps its own Rating colour, FC family, Full Chain and OVER POWER.
    /// </summary>
    private static Button BuildChuniRow(ChuniChartScore chart, int index, IReadOnlyList<NativeScoreRule>? rules = null)
    {
        rules ??= Array.Empty<NativeScoreRule>();
        var style = NativeScoreStyle.Resolve(rules, chart.MetricsAvailable, chart.MetricsAvailable);
        var grid = new Grid { ColumnSpacing = 12 };
        var column = 0;

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var rankColors = Palette.RankColors(index <= 3 ? index : null);
        var rankBadge = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(10),
            Background = rankColors.Background,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 0, 0),
            Child = new TextBlock
            {
                Text = $"#{index:00}",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = rankColors.Foreground,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        Grid.SetColumn(rankBadge, column++);
        grid.Children.Add(rankBadge);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var cover = PageUi.Cover(
            chart.CoverUrl,
            64,
            PageUi.ChuniPlaceholder,
            12,
            160,
            $"{chart.Title} 曲绘");
        Grid.SetColumn(cover, column++);
        grid.Children.Add(cover);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3 };
        middle.Children.Add(PageUi.RowTitle(string.IsNullOrWhiteSpace(chart.Title) ? "未知曲目" : chart.Title, 15));
        if (!string.IsNullOrWhiteSpace(chart.Artist))
        {
            middle.Children.Add(PageUi.RowSubtitle(chart.Artist, 12));
        }

        var badges = new BadgeWrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        badges.Children.Add(PageUi.Badge(
            ChuniUi.DifficultyName(chart),
            GameColors.ChuniDifficultyColors(chart.DifficultyIndex).Background,
            GameColors.ChuniDifficultyColors(chart.DifficultyIndex).Foreground,
            10));
        badges.Children.Add(PageUi.Badge(ChuniUi.LevelText(chart), PageUi.Subtle, PageUi.Primary, 10));
        badges.Children.Add(PageUi.Badge(ChuniUi.ConstantText(chart), PageUi.Subtle, PageUi.Primary, 10));

        var fcLabel = ChuniUi.FullComboLabel(chart.FullCombo);
        if (fcLabel.Length > 0)
        {
            badges.Children.Add(PageUi.Badge(
                fcLabel,
                GameColors.ChuniFullComboBrush(chart.FullCombo),
                GameColors.ChuniFullComboForeground(chart.FullCombo),
                10));
        }

        var chainLabel = ChuniUi.FullChainLabel(chart.FullChain);
        if (chainLabel.Length > 0)
        {
            badges.Children.Add(PageUi.Badge(chainLabel, GameColors.CyanSoftBrush, GameColors.CyanBrush, 10));
        }

        foreach (UIElement badge in badges.Children)
        {
            ((Border)badge).Margin = new Thickness(0, 0, 6, 4);
        }

        middle.Children.Add(badges);
        Grid.SetColumn(middle, column++);
        grid.Children.Add(middle);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var right = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 1,
            MinWidth = 104,
        };

        var scoreText = PageUi.Text(
            ChuniUi.ScoreText(chart),
            "AppBodyTextStyle",
            18,
            FontWeights.Bold,
            style.AchievementColor is string achievementColor ? Palette.Brush(achievementColor)
                : chart.MetricsAvailable ? GameColors.ChuniRankBrush(chart.Score) : PageUi.Tertiary);
        scoreText.HorizontalAlignment = HorizontalAlignment.Right;
        scoreText.TextWrapping = TextWrapping.NoWrap;
        right.Children.Add(scoreText);

        // CHUNITHM has no DX RATING, so this line is grade letter + Rating value only.
        var ratingLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        if (chart.MetricsAvailable)
        {
            var rankLabel = ChuniUi.RankLabel(chart.Rank);
            if (rankLabel.Length > 0)
            {
                var grade = PageUi.Text(rankLabel, "AppCaptionTextStyle", 10, FontWeights.SemiBold, PageUi.Secondary);
                grade.VerticalAlignment = VerticalAlignment.Center;
                ratingLine.Children.Add(grade);
            }
        }

        var ratingValue = PageUi.Text(
            chart.MetricsAvailable && rules.Count > 0 ? NativeScoreProjection.Rating(chart, rules).ToString("0.00", CultureInfo.InvariantCulture) : ChuniUi.RatingText(chart),
            "AppBodyTextStyle",
            15,
            FontWeights.Bold,
            style.RatingColor is string ratingColor ? Palette.Brush(ratingColor)
                : chart.MetricsAvailable ? GameColors.ChuniRatingBrush(NativeScoreProjection.Rating(chart, rules)) : GameColors.FlatBrush);
        ratingValue.TextWrapping = TextWrapping.NoWrap;
        ratingLine.Children.Add(ratingValue);
        if (style.RatingBackground is string ratingBackground)
        {
            right.Children.Add(new Border
            {
                Background = Palette.Brush(ratingBackground),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4, 2, 4, 2),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = ratingLine,
            });
        }
        else
        {
            right.Children.Add(ratingLine);
        }

        if (chart.MetricsAvailable && chart.OverPower > 0)
        {
            var opText = PageUi.Text(
                $"OP {chart.OverPower.ToString("0.0", CultureInfo.InvariantCulture)}",
                "AppCaptionTextStyle",
                10,
                foreground: PageUi.Tertiary);
            opText.HorizontalAlignment = HorizontalAlignment.Right;
            opText.TextWrapping = TextWrapping.NoWrap;
            right.Children.Add(opText);
        }

        Grid.SetColumn(right, column);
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
        button.Click += (_, _) => App.ShowSongPreview(
            GameKind.Chunithm, chart.SongId, 0, chart.DifficultyIndex, null, chart);
        return button;
    }
}
