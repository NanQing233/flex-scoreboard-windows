using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using Microsoft.UI.Xaml.Controls;

namespace FlexScoreboard.Pages;

public sealed partial class FcPage : Page
{
    public FcPage()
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
        var scores = store.FullComboScores
            .Where(score => score.Fc is FcType.Fc or FcType.FcPlus)
            .ToList();
        var rules = NativeScoreRules.Active("maimai");
        var items = NativeScoreProjection.Sort(scores, mode, rules)
            .Select((score, index) => new ScoreCardView(score, index + 1, rules: rules))
            .ToList();
        var fcCount = scores.Count(score => score.Fc == FcType.Fc);
        var fcPlusCount = scores.Count(score => score.Fc == FcType.FcPlus);
        Board.Configure(
            "FC 谱面",
            "Full Combo 谱面 · 仅 FC 与 FC+",
            $"FC+ / FC  {scores.Count}",
            (fcPlusCount.ToString(), "FC+ 谱面"),
            (fcCount.ToString(), "FC 谱面"),
            items,
            "仅统计 FC 与 FC+；AP / AP+ 不计入 FC 列表。",
            "暂无 FC 谱面",
            "暂无 FC / FC+ 记录。",
            showSubtitle: false);
        Board.SetMetricValueBrush(1, GameColors.CountAccent(fcPlusCount, GameColors.FcPlusGradientBrush));
        Board.SetMetricValueBrush(2, GameColors.CountAccent(fcCount, GameColors.FcGreenBrush));
    }
}
