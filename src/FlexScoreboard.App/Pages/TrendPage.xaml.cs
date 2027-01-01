using System.Globalization;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Presentation;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FlexScoreboard.Pages;

/// <summary>
/// Rating trend shared by maimai DX and CHUNITHM. Reads App.CurrentGame and shows the
/// chronological list with per-point deltas (green up / red down / grey flat).
/// </summary>
public sealed partial class TrendPage : Page
{
    public TrendPage()
    {
        InitializeComponent();
        Render();
    }

    private void Render()
    {
        var isChuni = App.CurrentGame == GameKind.Chunithm;
        GameBadgeText.Text = isChuni ? "中二节奏" : "舞萌 DX";
        SubtitleText.Text = "Rating 随时间的变化";

        var rows = isChuni
            ? BuildChuniRows(App.ChuniState.RatingTrend ?? Array.Empty<ChuniRatingTrendPoint>())
            : BuildMaimaiRows(App.Store.RatingTrend ?? Array.Empty<RatingTrendPoint>());
        var decimalValue = isChuni;
        var current = isChuni ? App.ChuniState.Rating : App.Store.TotalRating;

        RatingText.Text = isChuni
            ? current.ToString("0.00", CultureInfo.InvariantCulture)
            : ((int)current).ToString("N0", CultureInfo.InvariantCulture);
        RatingText.Foreground = isChuni
            ? GameColors.ChuniRatingBrush(current)
            : GameColors.MaimaiRatingBrush((int)current);

        ItemsPanel.Children.Clear();
        ItemsPanel.Visibility = Visibility.Visible;
        RowsRepeater.ItemsSource = new List<UIElement>();
        RowsCard.Visibility = Visibility.Collapsed;
        if (rows.Count == 0)
        {
            CountBadgeText.Text = "暂无记录点";
            SummaryText.Text = "0 个记录点 · 暂无 Rating 趋势数据";
            CountValueText.Text = "0";
            CountValueText.Foreground = PageUi.Primary;
            CountSubtext.Text = "暂无日期记录";
            ChangeText.Text = "—";
            ChangeText.Foreground = GameColors.FlatBrush;
            ChangeSubtext.Text = "暂无可比较的记录";
            ItemsPanel.Children.Add(PageUi.EmptyState(
                "暂无 Rating 趋势记录",
                "完成游玩后，Rating 的变化会显示在这里。"));
        }
        else
        {
            var first = rows[0];
            var last = rows[^1];
            var totalDelta = last.Value - first.Value;
            var deltaText = FormatSigned(totalDelta, decimalValue);

            CountBadgeText.Text = $"共 {rows.Count} 个记录点";
            SummaryText.Text = $"{rows.Count} 个记录点 · 从 {first.ValueText} 到 {last.ValueText} · 变化 {deltaText}";
            CountValueText.Text = rows.Count.ToString(CultureInfo.InvariantCulture);
            CountValueText.Foreground = PageUi.Primary;
            CountSubtext.Text = $"最早 {first.Date}";
            ChangeText.Text = deltaText;
            ChangeText.Foreground = totalDelta > 0.005
                ? GameColors.PositiveBrush
                : totalDelta < -0.005
                    ? GameColors.NegativeBrush
                    : GameColors.FlatBrush;
            ChangeSubtext.Text = $"最新 {last.Date}";

            var rowElements = new List<UIElement>(rows.Count);
            foreach (var row in rows)
            {
                var rowGrid = new Grid { ColumnSpacing = 14 };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var dateStack = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                dateStack.Children.Add(new Border
                {
                    Width = 4,
                    Height = 34,
                    CornerRadius = new CornerRadius(2),
                    Background = row.ValueBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                var dateText = PageUi.Text(row.Date, "AppBodyTextStyle", 13, FontWeights.SemiBold, PageUi.Primary);
                dateText.TextWrapping = TextWrapping.NoWrap;
                dateText.VerticalAlignment = VerticalAlignment.Center;
                dateStack.Children.Add(dateText);
                Grid.SetColumn(dateStack, 0);
                rowGrid.Children.Add(dateStack);

                var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
                var valueText = PageUi.Text(row.ValueText, "AppBodyTextStyle", 20, FontWeights.Bold, row.ValueBrush);
                valueText.TextWrapping = TextWrapping.NoWrap;
                middle.Children.Add(valueText);
                if (!string.IsNullOrEmpty(row.SubLine))
                {
                    var subLine = PageUi.Text(row.SubLine, "AppSecondaryTextStyle", 11);
                    subLine.TextWrapping = TextWrapping.Wrap;
                    middle.Children.Add(subLine);
                }

                Grid.SetColumn(middle, 1);
                rowGrid.Children.Add(middle);

                var chip = PageUi.Chip(row.DeltaText, row.DeltaBrush, row.DeltaBackground, 11);
                chip.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetColumn(chip, 2);
                rowGrid.Children.Add(chip);

                rowElements.Add(PageUi.Inset(rowGrid, 14, 12));
            }

            ItemsPanel.Visibility = Visibility.Collapsed;
            RowsCard.Visibility = Visibility.Visible;
            RowsRepeater.ItemsSource = rowElements;
        }

        var footer = isChuni
            ? "最多保留最近 60 个记录点；Best 30 / Selection / New 20 为各构成项的平均 Rating。"
            : "Best 15 / Best 35 为当日 Rating 的两个构成项。";

        FooterHost.Children.Clear();
        FooterHost.Children.Add(PageUi.Footer(footer));
    }

    private static List<TrendRow> BuildMaimaiRows(IReadOnlyList<RatingTrendPoint> points)
    {
        var ordered = points
            .Where(point => point is not null)
            .Select(point => new { Point = point, Key = DateKey(point.Date) })
            .OrderBy(item => item.Key)
            .Select(item => item.Point)
            .ToList();

        var rows = new List<TrendRow>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var point = ordered[i];
            var value = point.Total;
            var delta = i == 0 ? 0 : (double)value - ordered[i - 1].Total;
            var deltaView = DescribeDelta(delta, i > 0, decimalValue: false);
            rows.Add(new TrendRow(
                Date: string.IsNullOrWhiteSpace(point.Date) ? "日期未知" : point.Date.Trim(),
                Value: value,
                ValueText: value.ToString("N0", CultureInfo.InvariantCulture),
                ValueBrush: GameColors.MaimaiRatingBrush(value),
                SubLine: $"Best 15 {point.DxTotal.ToString("N0", CultureInfo.InvariantCulture)}  ·  Best 35 {point.StandardTotal.ToString("N0", CultureInfo.InvariantCulture)}",
                DeltaText: deltaView.Text,
                DeltaBrush: deltaView.Foreground,
                DeltaBackground: deltaView.Background));
        }

        return rows;
    }

    private static List<TrendRow> BuildChuniRows(IReadOnlyList<ChuniRatingTrendPoint> points)
    {
        var ordered = points
            .Where(point => point is not null)
            .Select(point => new { Point = point, Key = DateKey(point.Date) })
            .OrderBy(item => item.Key)
            .Select(item => item.Point)
            .ToList();

        var rows = new List<TrendRow>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var point = ordered[i];
            var value = point.Rating;
            var delta = i == 0 ? 0 : Math.Round(value - ordered[i - 1].Rating, 2);
            var deltaView = DescribeDelta(delta, i > 0, decimalValue: true);
            rows.Add(new TrendRow(
                Date: string.IsNullOrWhiteSpace(point.Date) ? "日期未知" : point.Date.Trim(),
                Value: value,
                ValueText: value.ToString("0.00", CultureInfo.InvariantCulture),
                ValueBrush: GameColors.ChuniRatingBrush(value),
                SubLine: BuildChuniSubLine(point),
                DeltaText: deltaView.Text,
                DeltaBrush: deltaView.Foreground,
                DeltaBackground: deltaView.Background));
        }

        return rows;
    }

    private static string BuildChuniSubLine(ChuniRatingTrendPoint point)
    {
        var parts = new List<string>();
        if (point.BestsRating > 0)
        {
            parts.Add($"Best {point.BestsRating.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        if (point.SelectionsRating > 0)
        {
            parts.Add($"Selection {point.SelectionsRating.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        if (point.NewBestsRating is double newBest && newBest > 0)
        {
            parts.Add($"New {newBest.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        if (point.RecentsRating is double recent && recent > 0)
        {
            parts.Add($"Recent {recent.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        return string.Join("  ·  ", parts);
    }

    private static (string Text, Brush Foreground, Brush Background) DescribeDelta(double delta, bool hasPrevious, bool decimalValue)
    {
        if (!hasPrevious)
        {
            return ("基准", GameColors.FlatBrush, GameColors.FlatSoftBrush);
        }

        var epsilon = decimalValue ? 0.005 : 0.5;
        if (delta > epsilon)
        {
            var text = decimalValue
                ? $"▲ +{delta.ToString("0.00", CultureInfo.InvariantCulture)}"
                : $"▲ +{delta.ToString("N0", CultureInfo.InvariantCulture)}";
            return (text, GameColors.PositiveBrush, GameColors.PositiveSoftBrush);
        }

        if (delta < -epsilon)
        {
            var text = decimalValue
                ? $"▼ {delta.ToString("0.00", CultureInfo.InvariantCulture)}"
                : $"▼ {delta.ToString("N0", CultureInfo.InvariantCulture)}";
            return (text, GameColors.NegativeBrush, GameColors.NegativeSoftBrush);
        }

        return ("— 持平", GameColors.FlatBrush, GameColors.FlatSoftBrush);
    }

    private static string FormatSigned(double value, bool decimalValue)
    {
        if (decimalValue)
        {
            var rounded = Math.Round(value, 2);
            if (Math.Abs(rounded) < 0.005)
            {
                return "0.00";
            }

            return rounded > 0
                ? "+" + rounded.ToString("0.00", CultureInfo.InvariantCulture)
                : rounded.ToString("0.00", CultureInfo.InvariantCulture);
        }

        var roundedInt = (long)Math.Round(value);
        if (roundedInt == 0)
        {
            return "0";
        }

        return roundedInt > 0
            ? "+" + roundedInt.ToString("N0", CultureInfo.InvariantCulture)
            : roundedInt.ToString("N0", CultureInfo.InvariantCulture);
    }

    private static long DateKey(string? date) =>
        DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed)
            ? parsed.Ticks
            : long.MinValue;

    private sealed record TrendRow(
        string Date,
        double Value,
        string ValueText,
        Brush ValueBrush,
        string SubLine,
        string DeltaText,
        Brush DeltaBrush,
        Brush DeltaBackground);
}
