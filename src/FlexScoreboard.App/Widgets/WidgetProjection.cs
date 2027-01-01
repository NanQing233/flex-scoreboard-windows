using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;

namespace FlexScoreboard.Widgets;

/// <summary>
/// Applies the same native-score projection used by the supported pages before a widget
/// snapshot is written. Full lists are ranked using unrounded projected ratings and only then
/// rounded into display fields, so widgets keep the page order even when rounding ties.
/// Official totals, official Chunithm averages and upstream records stay untouched; only the
/// per-chart display ratings, list order and resolved colour style are carried to widgets.
/// Lists stay complete so cards can paginate every row after projection.
/// </summary>
internal static class WidgetProjection
{
    public static B15WidgetState Apply(B15WidgetState state, IReadOnlyList<NativeScoreRule> rules)
    {
        if (rules.Count == 0) return state;
        var style = NativeScoreStyle.Resolve(rules, hasScore: true, hasRating: true);
        var best15 = ProjectList(state.Best15, rules);
        var best35 = ProjectList(state.Best35, rules);
        var ap = ProjectList(state.ApScores, rules);
        var fc = ProjectList(state.FcScores, rules);
        var dx = ProjectList(state.DxSelections, rules);
        var standard = ProjectList(state.StandardSelections, rules);
        var recents = state.Recents?.Select(entry => entry with { Chart = Project(entry.Chart, rules) }).ToList();
        var featured = state.FeaturedSongProgress is { } progress
            ? progress with
            {
                Chart = Project(progress.Chart, rules),
                History = progress.History.Select(entry => entry with { Chart = Project(entry.Chart, rules) }).ToList(),
            }
            : null;
        return state with
        {
            Best15 = best15,
            Best35 = best35,
            ApScores = ap,
            FcScores = fc,
            DxSelections = dx,
            StandardSelections = standard,
            Recents = recents,
            FeaturedSongProgress = featured,
            ScoreStyle = style,
        };
    }

    public static ChuniWidgetState Apply(ChuniWidgetState state, IReadOnlyList<NativeScoreRule> rules)
    {
        if (rules.Count == 0) return state;
        // Capture the official averages from the incoming (unprojected) official lists before
        // replacing Best30/New20 with their display-projected versions. States created by the
        // factory already carry these values; the fallback keeps manually built states correct.
        var officialBest30Average = state.Best30Average ?? ChuniRating.FrameAverage(state.Best30, ChuniRating.BestFrame);
        var officialNew20Average = state.New20Average ?? ChuniRating.FrameAverage(state.New20, ChuniRating.NewFrame);
        var style = NativeScoreStyle.Resolve(rules, hasScore: true, hasRating: true);
        var best30 = ProjectList(state.Best30, rules);
        var new20 = ProjectList(state.New20, rules);
        var selections = ProjectList(state.Selections, rules);
        var recents = state.Recents?.Select(entry => entry with { Chart = Project(entry.Chart, rules) }).ToList();
        var featured = state.FeaturedSongProgress is { } progress
            ? progress with
            {
                Chart = Project(progress.Chart, rules),
                History = progress.History.Select(entry => entry with { Chart = Project(entry.Chart, rules) }).ToList(),
            }
            : null;
        return state with
        {
            Best30 = best30,
            New20 = new20,
            Selections = selections,
            Recents = recents,
            FeaturedSongProgress = featured,
            Best30Average = officialBest30Average,
            New20Average = officialNew20Average,
            ScoreStyle = style,
        };
    }

    private static List<ChartScore> ProjectList(IReadOnlyList<ChartScore>? scores, IReadOnlyList<NativeScoreRule> rules)
    {
        if (scores is null) return new List<ChartScore>();
        // Sort the original rows with the rules so the key is the unrounded projected rating
        // (and the same tie breakers as the pages). Projecting first would round DxRating and
        // could reorder near-equal rows differently from the page.
        var ordered = NativeScoreProjection.Sort(scores, "rating", rules);
        return ordered.Select(score => Project(score, rules)).ToList();
    }

    private static List<ChuniChartScore> ProjectList(IReadOnlyList<ChuniChartScore>? scores, IReadOnlyList<NativeScoreRule> rules)
    {
        if (scores is null) return new List<ChuniChartScore>();
        var ordered = NativeScoreProjection.Sort(scores, "rating", rules);
        return ordered.Select(score => Project(score, rules)).ToList();
    }

    private static ChartScore Project(ChartScore score, IReadOnlyList<NativeScoreRule> rules) =>
        score with
        {
            DxRating = (int)Math.Round(NativeScoreProjection.Rating(score, rules), MidpointRounding.AwayFromZero),
        };

    private static ChuniChartScore Project(ChuniChartScore score, IReadOnlyList<NativeScoreRule> rules) =>
        score with { Rating = NativeScoreProjection.Rating(score, rules) };
}
