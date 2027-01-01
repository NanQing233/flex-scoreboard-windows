using System.Globalization;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace FlexScoreboard.Pages;

/// <summary>
/// CHUNITHM list pages selected by the navigation parameter:
/// "new20", "best30", "aj" or "fc" (unknown / missing → "new20").
/// All data comes from App.ChuniState and every list is rendered through CollectionBoard,
/// the same control and card template the maimai list pages use.
/// </summary>
public sealed partial class ChuniListPage : Page
{
    private string _tag = "new20";

    public ChuniListPage()
    {
        InitializeComponent();
        Board.SortChanged += _ => Render();
        Board.CardTapped += item =>
        {
            if (item is ChuniScoreCardView view)
            {
                var chart = view.Model;
                App.ShowSongPreview(GameKind.Chunithm, chart.SongId, 0, chart.DifficultyIndex, null, chart);
            }
        };
        NativeRuleRefresh.Attach(this, Render);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _tag = NormalizeTag(e.Parameter as string);
        Render();
    }

    private static string NormalizeTag(string? parameter)
    {
        var tag = (parameter ?? string.Empty).Trim().ToLowerInvariant();
        return tag switch
        {
            "new20" or "best30" or "aj" or "fc" => tag,
            _ => "new20",
        };
    }

    private void Render()
    {
        var state = App.ChuniState;
        switch (_tag)
        {
            case "best30":
                RenderBest30(state);
                break;
            case "aj":
                RenderAj(state);
                break;
            case "fc":
                RenderFc(state);
                break;
            default:
                RenderNew20(state);
                break;
        }
    }

    // ------------------------------------------------------------- New 20

    private void RenderNew20(ChuniWidgetState state)
    {
        var list = TakeCharts(state.New20, 20);
        var average = ChuniRating.FrameAverage(list, ChuniRating.NewFrame).ToString("0.00", CultureInfo.InvariantCulture);
        var count = list.Count;

        Board.Configure(
            "New 20",
            "当前版本谱面最佳成绩",
            $"N20 平均  {average}",
            (average, NativeScoreRules.Active("chunithm").Count > 0 ? "原始平均 Rating，空位按 0" : "平均 Rating，空位按 0"),
            (AverageScore(list), $"{count} 张谱面平均得分"),
            (JusticeSplitText(list), "AJC / AJ"),
            BuildItems(list, Board.SortMode),
            "仅展示最佳成绩记录。",
            "暂无 New 20 成绩",
            "暂无最佳成绩记录。");
        ColorJusticeSplit(list);
    }

    // ------------------------------------------------------------ Best 30

    private void RenderBest30(ChuniWidgetState state)
    {
        var list = TakeCharts(state.Best30, 30);
        var average = ChuniRating.FrameAverage(list, ChuniRating.BestFrame).ToString("0.00", CultureInfo.InvariantCulture);
        var count = list.Count;

        Board.Configure(
            "Best 30",
            "旧版本谱面最佳成绩",
            $"B30 平均  {average}",
            (average, NativeScoreRules.Active("chunithm").Count > 0 ? "原始平均 Rating，空位按 0" : "平均 Rating，空位按 0"),
            (AverageScore(list), $"{count} 张谱面平均得分"),
            (JusticeSplitText(list), "AJC / AJ"),
            BuildItems(list, Board.SortMode),
            "仅展示最佳成绩记录。",
            "暂无 Best 30 成绩",
            "暂无最佳成绩记录。");
        ColorJusticeSplit(list);
    }

    // ---------------------------------------------------------- AJ 谱面

    private void RenderAj(ChuniWidgetState state)
    {
        var list = BuildPool(state)
            .Where(chart => FullComboOrder(chart.FullCombo) <= 1)
            .ToList();
        var count = list.Count;

        Board.Configure(
            "AJ 谱面",
            "All Justice 谱面 · 仅 AJC 与 AJ",
            $"AJC / AJ  {count}",
            (list.Count(chart => FullComboOrder(chart.FullCombo) == 0).ToString(CultureInfo.InvariantCulture), "AJC 谱面"),
            (list.Count(chart => FullComboOrder(chart.FullCombo) == 1).ToString(CultureInfo.InvariantCulture), "AJ 谱面"),
            BuildItems(list, Board.SortMode),
            "仅统计 AJC 与 AJ；FC 不计入 AJ 列表。",
            "暂无 AJ 谱面",
            "暂无 AJC / AJ 记录。",
            showSubtitle: false);
        var aj = list.Count(chart => FullComboOrder(chart.FullCombo) == 1);
        var ajc = list.Count(chart => FullComboOrder(chart.FullCombo) == 0);
        Board.SetMetricValueBrush(1, GameColors.CountAccent(ajc, GameColors.ApPlusGradientBrush));
        Board.SetMetricValueBrush(2, GameColors.CountAccent(aj, GameColors.YellowDeepBrush));
    }

    // ---------------------------------------------------------- FC 谱面

    private void RenderFc(ChuniWidgetState state)
    {
        var list = BuildPool(state)
            .Where(chart => FullComboOrder(chart.FullCombo) == 2)
            .ToList();
        var count = list.Count;
        var fullChainCount = list.Count(chart => !string.IsNullOrWhiteSpace(chart.FullChain));

        Board.Configure(
            "FC 谱面",
            "Full Combo 谱面 · 仅 FC",
            $"FC 谱面  {count}",
            (fullChainCount.ToString(CultureInfo.InvariantCulture), "Full Chain 谱面"),
            (count.ToString(CultureInfo.InvariantCulture), "FC 谱面"),
            BuildItems(list, Board.SortMode),
            "仅统计 FC；AJC / AJ 不计入 FC 列表。Full Chain 为 FC 谱面上的额外标记。",
            "暂无 FC 谱面",
            "暂无 FC 记录。",
            showSubtitle: false);
        Board.SetMetricValueBrush(2, GameColors.CountAccent(count, GameColors.FcGreenBrush));
    }

    // ---------------------------------------------------------- helpers

    private static List<ChuniChartScore> TakeCharts(IReadOnlyList<ChuniChartScore>? source, int count) =>
        (source ?? Array.Empty<ChuniChartScore>())
            .Where(chart => chart is not null)
            .Take(count)
            .ToList();

    /// <summary>Best 30 ∪ New 20, de-duplicated by (SongId, DifficultyIndex), first entry wins.</summary>
    private static List<ChuniChartScore> BuildPool(ChuniWidgetState state) =>
        (state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
            .Where(chart => chart is not null)
            .GroupBy(chart => (chart.SongId, chart.DifficultyIndex))
            .Select(group => group.First())
            .ToList();

    private static IReadOnlyList<object> BuildItems(IReadOnlyList<ChuniChartScore> source, string mode)
    {
        var rules = NativeScoreRules.Active("chunithm");
        var list = NativeScoreProjection.Sort(source, mode, rules);
        var items = new List<object>(list.Count);
        for (var i = 0; i < list.Count; i++)
        {
            items.Add(new ChuniScoreCardView(list[i], i + 1, rules));
        }

        return items;
    }

    private static string AverageScore(IReadOnlyList<ChuniChartScore> list)
    {
        var sum = 0d;
        var count = 0;
        foreach (var chart in list)
        {
            if (!chart.MetricsAvailable)
            {
                continue;
            }

            sum += chart.Score;
            count++;
        }

        return count > 0
            ? (sum / count).ToString("N0", CultureInfo.InvariantCulture)
            : "—";
    }

    private static string JusticeSplitText(IReadOnlyList<ChuniChartScore> list)
    {
        var (ajc, aj) = CountJustice(list);
        return $"{ajc.ToString(CultureInfo.InvariantCulture)} / {aj.ToString(CultureInfo.InvariantCulture)}";
    }

    private void ColorJusticeSplit(IReadOnlyList<ChuniChartScore> list)
    {
        var (ajc, aj) = CountJustice(list);
        Board.SetMetricValueRuns(3,
        [
            (ajc.ToString(CultureInfo.InvariantCulture), GameColors.CountAccent(ajc, GameColors.ApPlusGradientBrush)),
            (" / ", PageUi.Primary),
            (aj.ToString(CultureInfo.InvariantCulture), GameColors.CountAccent(aj, GameColors.YellowDeepBrush)),
        ]);
    }

    private static (int Ajc, int Aj) CountJustice(IReadOnlyList<ChuniChartScore> list)
    {
        var ajc = 0;
        var aj = 0;
        foreach (var chart in list)
        {
            switch (FullComboOrder(chart.FullCombo))
            {
                case 0: ajc++; break;
                case 1: aj++; break;
            }
        }

        return (ajc, aj);
    }

    private static int FullComboOrder(string? fullCombo) => (fullCombo ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "alljusticecritical" or "ajc" => 0,
        "alljustice" or "aj" => 1,
        "fullcombo" or "fc" => 2,
        _ => 3,
    };
}
