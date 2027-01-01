using System.Globalization;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Presentation;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace FlexScoreboard.Pages;

/// <summary>
/// Upload heatmap shared by both games. Counts only positive buckets, aggregates duplicate
/// dates, derives total / active days / longest streak / busiest day and renders a line chart.
/// </summary>
public sealed partial class HeatmapPage : Page
{
    public HeatmapPage()
    {
        InitializeComponent();
        PageScroller.SizeChanged += (_, _) => SyncContentHeight();
        Loaded += (_, _) => SyncContentHeight();
        Render();
    }

    /// <summary>
    /// The content grid lives inside a ScrollViewer, so its star row would otherwise collapse to
    /// its content height. Forcing a minimum of one viewport keeps the chart filling the page when
    /// the window is tall, while the star row's own MinHeight keeps the chart usable (and the page
    /// scrollable) when the window is short.
    /// </summary>
    private void SyncContentHeight()
    {
        ContentGrid.MinHeight = PageScroller.ActualHeight;
    }

    private void Render()
    {
        var isChuni = App.CurrentGame == GameKind.Chunithm;
        GameBadgeText.Text = isChuni ? "中二节奏" : "舞萌 DX";

        IReadOnlyList<UploadHeatmapDay>? raw = isChuni ? App.ChuniState.UploadHeatmap : App.Store.UploadHeatmap;
        var days = BuildDays(raw);
        var total = days.Sum(day => day.Count);
        var maxCount = days.Count > 0 ? days.Max(day => day.Count) : 0;
        var longest = LongestStreak(days);

        TotalUploadsText.Text = total.ToString("N0", CultureInfo.InvariantCulture);
        ActiveDaysText.Text = $"{days.Count} 天";
        LongestStreakText.Text = $"{longest} 天";
        MaxDayText.Text = $"{maxCount.ToString("N0", CultureInfo.InvariantCulture)} 次";

        ChartHost.Children.Clear();
        if (days.Count == 0)
        {
            CountBadgeText.Text = "暂无活跃记录";
            var empty = PageUi.EmptyState(
                "暂无上传热力记录",
                "有上传记录后，这里会显示每日的上传活跃度。");
            empty.VerticalAlignment = VerticalAlignment.Top;
            ChartHost.Children.Add(empty);
        }
        else
        {
            CountBadgeText.Text = $"{days.Count} 个活跃日期 · 合计 {total.ToString("N0", CultureInfo.InvariantCulture)} 次";

            ChartHost.Children.Add(PageUi.Card(BuildLineChart(days, maxCount), 16, 16));
        }

    }

    // ------------------------------------------------------------------ line chart

    private const double PlotTop = 30;     // room for the value pill above the highest point
    private const double PlotBottom = 24;  // x-axis labels
    private const double PlotLeft = 46;    // y-axis labels
    private const double PlotRight = 18;

    /// <summary>
    /// Line chart of the active days (oldest → newest) drawn on a canvas with a tight y scale.
    /// The canvas stretches to whatever height the page gives it; the plot area is derived from
    /// the measured height on every redraw.
    /// Hovering dims the other markers and shows the exact count of the nearest point; the wheel
    /// zooms the x range, dragging pans it and a double tap restores the full range.
    /// </summary>
    private static UIElement BuildLineChart(List<HeatDay> days, int maxCount)
    {
        var ordered = days
            .OrderBy(day => day.Parsed ?? DateTime.MinValue)
            .ThenBy(day => day.Date, StringComparer.Ordinal)
            .ToList();
        var n = ordered.Count;
        var (step, tickCount) = NiceScale(Math.Max(1, maxCount));
        var yMax = (double)step * tickCount;

        var host = new Grid();
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var canvas = new Canvas
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        AutomationProperties.SetName(canvas, "上传热力折线图");
        Grid.SetRow(canvas, 0);
        host.Children.Add(canvas);

        var hint = PageUi.Text("滚轮缩放 · 按住左键拖动平移 · 双击还原", "AppCaptionTextStyle", 10, FontWeights.Normal, PageUi.Tertiary);
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        hint.Margin = new Thickness(0, 4, 0, 0);
        Grid.SetRow(hint, 1);
        host.Children.Add(hint);

        var start = 0d;
        var end = Math.Max(0d, n - 1d);
        int? hover = null;
        var dragging = false;
        var dragStartX = 0d;
        var dragStartRange = (Start: 0d, End: 0d);

        var plotHeight = 0d; // measured from the canvas on every redraw

        double YOf(double value) => PlotTop + plotHeight - plotHeight * value / yMax;

        double XOf(double index, double width)
        {
            var plotW = Math.Max(1, width - PlotLeft - PlotRight);
            return n <= 1
                ? PlotLeft + plotW / 2
                : PlotLeft + plotW * (index - start) / Math.Max(0.0001, end - start);
        }

        int IndexAt(double x, double width)
        {
            if (n <= 1) return 0;
            var plotW = Math.Max(1, width - PlotLeft - PlotRight);
            var ratio = Math.Clamp((x - PlotLeft) / plotW, 0, 1);
            var index = (int)Math.Round(start + ratio * (end - start));
            return Math.Clamp(index, (int)Math.Ceiling(start), (int)Math.Floor(end));
        }

        void Redraw()
        {
            canvas.Children.Clear();
            var width = canvas.ActualWidth;
            if (width <= PlotLeft + PlotRight + 10) return;
            plotHeight = Math.Max(120, canvas.ActualHeight - PlotTop - PlotBottom);
            var plotW = width - PlotLeft - PlotRight;

            // guide lines + y labels
            for (var t = 0; t <= tickCount; t++)
            {
                var value = step * t;
                var y = YOf(value);
                canvas.Children.Add(new Line
                {
                    X1 = PlotLeft,
                    X2 = PlotLeft + plotW,
                    Y1 = y,
                    Y2 = y,
                    Stroke = PageUi.Stroke,
                    StrokeThickness = 1,
                });
                var label = PageUi.Text(value.ToString("N0", CultureInfo.InvariantCulture), "AppCaptionTextStyle", 10, FontWeights.Normal, PageUi.Tertiary);
                Canvas.SetLeft(label, 0);
                Canvas.SetTop(label, y - 8);
                canvas.Children.Add(label);
            }

            var visible = new List<(int Index, double X, double Y)>();
            for (var i = 0; i < n; i++)
            {
                if (i < start - 0.5 || i > end + 0.5) continue;
                visible.Add((i, XOf(i, width), YOf(ordered[i].Count)));
            }

            if (visible.Count >= 2)
            {
                var area = new Polygon { Fill = GameColors.AccentSoftBrush };
                foreach (var p in visible) area.Points.Add(new Point(p.X, p.Y));
                area.Points.Add(new Point(visible[^1].X, YOf(0)));
                area.Points.Add(new Point(visible[0].X, YOf(0)));
                canvas.Children.Add(area);

                var line = new Polyline { Stroke = GameColors.AccentBrush, StrokeThickness = 2.5 };
                foreach (var p in visible) line.Points.Add(new Point(p.X, p.Y));
                canvas.Children.Add(line);
            }

            // x labels: evenly spaced inside the visible range, plus the hovered point
            var maxLabels = Math.Max(2, (int)(plotW / 76));
            var stride = Math.Max(1, (int)Math.Ceiling(visible.Count / (double)maxLabels));
            for (var k = 0; k < visible.Count; k++)
            {
                var p = visible[k];
                var isHover = hover == p.Index;
                if (!isHover && k != 0 && k != visible.Count - 1 && k % stride != 0) continue;
                var date = ordered[p.Index].Date;
                var text = date.Length >= 10 ? date.Substring(5) : date;
                var label = PageUi.Text(text, "AppCaptionTextStyle", 10, FontWeights.Normal, isHover ? PageUi.Primary : PageUi.Tertiary);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                var holder = new Border { Width = 44, Child = label };
                Canvas.SetLeft(holder, p.X - 22);
                Canvas.SetTop(holder, PlotTop + plotHeight + 6);
                canvas.Children.Add(holder);
            }

            foreach (var p in visible)
            {
                var isHover = hover == p.Index;
                var size = isHover ? 11 : 7;
                var marker = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = PageUi.Surface,
                    Stroke = GameColors.AccentBrush,
                    StrokeThickness = isHover ? 3 : 2,
                    Opacity = hover is null || isHover ? 1 : 0.35,
                };
                Canvas.SetLeft(marker, p.X - size / 2);
                Canvas.SetTop(marker, p.Y - size / 2);
                canvas.Children.Add(marker);
            }

            if (hover is int hovered && visible.Any(v => v.Index == hovered))
            {
                var p = visible.First(v => v.Index == hovered);
                canvas.Children.Add(new Line
                {
                    X1 = p.X,
                    X2 = p.X,
                    Y1 = PlotTop,
                    Y2 = PlotTop + plotHeight,
                    Stroke = PageUi.Stroke,
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 3, 3 },
                });
                var pill = new Border
                {
                    Background = PageUi.Surface,
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6, 2, 6, 2),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Child = PageUi.Text(
                        $"{ordered[hovered].Count.ToString("N0", CultureInfo.InvariantCulture)} 次",
                        "AppBodyTextStyle",
                        12,
                        FontWeights.Bold,
                        PageUi.Primary),
                };
                var pillHolder = new Grid { Width = 72 };
                pillHolder.Children.Add(pill);
                Canvas.SetLeft(pillHolder, Math.Clamp(p.X - 36, PlotLeft, PlotLeft + plotW - 72));
                Canvas.SetTop(pillHolder, Math.Max(0, p.Y - 30));
                canvas.Children.Add(pillHolder);
            }
        }

        canvas.SizeChanged += (_, _) => Redraw();

        canvas.PointerMoved += (_, e) =>
        {
            var point = e.GetCurrentPoint(canvas);
            if (dragging)
            {
                var plotW = Math.Max(1, canvas.ActualWidth - PlotLeft - PlotRight);
                var span = dragStartRange.End - dragStartRange.Start;
                var shift = -(point.Position.X - dragStartX) / plotW * span;
                var newStart = Math.Clamp(dragStartRange.Start + shift, 0, Math.Max(0, n - 1 - span));
                start = newStart;
                end = newStart + span;
                hover = null;
                Redraw();
                return;
            }

            var index = IndexAt(point.Position.X, canvas.ActualWidth);
            if (hover == index) return;
            hover = index;
            Redraw();
        };

        canvas.PointerExited += (_, _) =>
        {
            if (dragging || hover is null) return;
            hover = null;
            Redraw();
        };

        canvas.PointerPressed += (_, e) =>
        {
            if (n <= 2 || !e.GetCurrentPoint(canvas).Properties.IsLeftButtonPressed) return;
            dragging = true;
            dragStartX = e.GetCurrentPoint(canvas).Position.X;
            dragStartRange = (start, end);
            canvas.CapturePointer(e.Pointer);
            e.Handled = true;
        };

        canvas.PointerReleased += (_, e) =>
        {
            if (!dragging) return;
            dragging = false;
            canvas.ReleasePointerCaptures();
            e.Handled = true;
        };

        canvas.PointerCaptureLost += (_, _) => dragging = false;

        canvas.PointerWheelChanged += (_, e) =>
        {
            if (n <= 2) return;
            var point = e.GetCurrentPoint(canvas);
            var delta = point.Properties.MouseWheelDelta;
            if (delta == 0) return;
            var plotW = Math.Max(1, canvas.ActualWidth - PlotLeft - PlotRight);
            var center = Math.Clamp(start + Math.Clamp((point.Position.X - PlotLeft) / plotW, 0, 1) * (end - start), 0, n - 1);
            var span = Math.Max(0.0001, end - start);
            var newSpan = Math.Clamp(span * (delta > 0 ? 0.8 : 1.25), 1, n - 1);
            var newStart = Math.Clamp(center - (center - start) * newSpan / span, 0, Math.Max(0, n - 1 - newSpan));
            start = newStart;
            end = newStart + newSpan;
            hover = null;
            Redraw();
            e.Handled = true;
        };

        canvas.DoubleTapped += (_, _) =>
        {
            start = 0;
            end = Math.Max(0, n - 1);
            hover = null;
            Redraw();
        };

        return host;
    }

    /// <summary>
    /// Picks a y scale that hugs the data: the step is an integer from {1, 2, 5} × 10^k and the
    /// segment count runs 4..8; among every combination whose top (step × segments) covers the
    /// maximum, the one with the smallest headroom wins (ties go to the smaller segment count).
    /// Small maxima (≤ 4) simply use step 1 with exactly <paramref name="max"/> segments.
    /// </summary>
    private static (int Step, int Ticks) NiceScale(int max)
    {
        if (max <= 4)
        {
            return (1, Math.Max(1, max));
        }

        long bestSlack = long.MaxValue;
        var bestStep = 1;
        var bestTicks = 4;

        for (long pow = 1; pow <= max; pow *= 10)
        {
            foreach (var multiplier in new[] { 1L, 2L, 5L })
            {
                var candidate = multiplier * pow;
                if (candidate > max) continue;
                for (var ticks = 4; ticks <= 8; ticks++)
                {
                    var slack = candidate * ticks - max;
                    if (slack < 0) continue;
                    if (slack < bestSlack || (slack == bestSlack && ticks < bestTicks))
                    {
                        bestSlack = slack;
                        bestStep = (int)candidate;
                        bestTicks = ticks;
                    }
                }
            }

            if (pow > long.MaxValue / 10) break;
        }

        return (bestStep, bestTicks);
    }

    private static List<HeatDay> BuildDays(IReadOnlyList<UploadHeatmapDay>? raw)
    {
        if (raw is null || raw.Count == 0)
        {
            return new List<HeatDay>();
        }

        return raw
            .Where(day => day is not null && day.Count > 0)
            .GroupBy(day => string.IsNullOrWhiteSpace(day.Date) ? "日期未知" : day.Date.Trim(), StringComparer.Ordinal)
            .Select(group => new HeatDay(group.Key, group.Sum(day => day.Count), ParseDate(group.Key)))
            .OrderByDescending(day => day.Parsed ?? DateTime.MinValue)
            .ThenByDescending(day => day.Date, StringComparer.Ordinal)
            .ToList();
    }

    private static DateTime? ParseDate(string value)
    {
        if (DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
        {
            return exact;
        }

        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed)
            ? parsed
            : null;
    }

    private static int LongestStreak(IEnumerable<HeatDay> days)
    {
        var dates = days
            .Where(day => day.Parsed.HasValue)
            .Select(day => day.Parsed!.Value.Date)
            .Distinct()
            .OrderBy(date => date)
            .ToList();

        var longest = 0;
        var current = 0;
        DateTime? previous = null;
        foreach (var date in dates)
        {
            current = previous.HasValue && date == previous.Value.AddDays(1) ? current + 1 : 1;
            if (current > longest)
            {
                longest = current;
            }

            previous = date;
        }

        return longest;
    }

    private sealed record HeatDay(string Date, int Count, DateTime? Parsed);
}
