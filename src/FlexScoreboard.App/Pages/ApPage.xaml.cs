using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using Microsoft.UI.Xaml.Controls;

namespace FlexScoreboard.Pages;

public sealed partial class ApPage : Page
{
    public ApPage()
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
        var scores = store.AllPerfectScores;
        var rules = NativeScoreRules.Active("maimai");
        var items = NativeScoreProjection.Sort(scores, mode, rules)
            .Select((score, index) => new ScoreCardView(score, index + 1, rules: rules))
            .ToList();
        var apCount = scores.Count(score => score.Fc == FcType.Ap);
        var apPlusCount = scores.Count(score => score.Fc == FcType.ApPlus);
        Board.Configure(
            "AP 谱面",
            "All Perfect 谱面 · 仅 AP 与 AP+",
            $"AP+ / AP  {scores.Count}",
            (apPlusCount.ToString(), "AP+ 谱面（101.0000%）"),
            (apCount.ToString(), "AP 谱面（100.0000%）"),
            items,
            "仅统计 AP 与 AP+；FC / FC+ 不计入 AP 列表。",
            "暂无 AP 谱面",
            "暂无 AP / AP+ 记录。",
            showSubtitle: false);
        Board.SetMetricValueBrush(1, GameColors.CountAccent(apPlusCount, GameColors.ApPlusGradientBrush));
        Board.SetMetricValueBrush(2, GameColors.CountAccent(apCount, GameColors.YellowDeepBrush));
    }
}
