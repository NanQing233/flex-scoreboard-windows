using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using Microsoft.UI.Xaml.Controls;

namespace FlexScoreboard.Pages;

public sealed partial class Best15Page : Page
{
    public Best15Page()
    {
        InitializeComponent();
        Board.SortChanged += mode => Render(mode);
        Board.CardTapped += item =>
        {
            if (item is ScoreCardView view)
            {
                var chart = view.Model;
                App.ShowSongPreview(GameKind.Maimai, chart.SongId, (int)chart.Type, (int)chart.Difficulty, chart, null);
            }
        };
        Render(Board.SortMode);
        NativeRuleRefresh.Attach(this, () => Render(Board.SortMode));
    }

    private void Render(string mode)
    {
        var store = App.Store;
        var scores = store.Best15;
        var rules = NativeScoreRules.Active("maimai");
        var items = NativeScoreProjection.Sort(scores, mode, rules)
            .Select((score, index) => new ScoreCardView(score, index + 1, rules: rules))
            .ToList();
        var average = scores.Count > 0 ? $"{scores.Average(s => s.Achievements):0.00}%" : "—";
        var apPlus = scores.Count(score => score.Fc == FcType.ApPlus);
        var ap = scores.Count(score => score.Fc == FcType.Ap);
        Board.Configure(
            "Best 15",
            "当前版本谱面最佳成绩",
            $"B15 总分  {store.Best15Total}",
            (store.Best15Total.ToString(), rules.Count > 0 ? "原始当前版本 Rating 总分" : "当前版本 Rating 总分"),
            (average, scores.Count > 0 ? $"{scores.Count} 张谱面平均达成率" : "暂无谱面达成率"),
            ($"{apPlus} / {ap}", "AP+ / AP"),
            items,
            "仅展示最佳成绩记录。",
            "暂无 Best 15 成绩",
            "暂无最佳成绩记录。");
        Board.SetMetricValueRuns(3,
        [
            (apPlus.ToString(), GameColors.CountAccent(apPlus, GameColors.ApPlusGradientBrush)),
            (" / ", PageUi.Primary),
            (ap.ToString(), GameColors.CountAccent(ap, GameColors.YellowDeepBrush)),
        ]);
    }
}
