using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Core.Plugins;

/// <summary>Display-only rating and ordering; inputs and official totals are never changed.</summary>
public static class NativeScoreProjection
{
    public static double Rating(ChartScore score, IReadOnlyList<NativeScoreRule> rules)
        => Apply(score.DxRating, score.Constant, score.MetricsAvailable ? score.Achievements : null, ParseLevel(score.Level), rules, score.MetricsAvailable);

    public static double Rating(ChuniChartScore score, IReadOnlyList<NativeScoreRule> rules)
        => Apply(score.Rating, score.Constant, score.MetricsAvailable ? score.Score : null, ParseLevel(score.Level), rules, score.MetricsAvailable);

    private static double Apply(double rating, double constant, double? score, double level, IReadOnlyList<NativeScoreRule> rules, bool available)
    {
        if (!available) return rating;
        return ApplyRules(rating, constant, score, level, rules);
    }

    /// <summary>
    /// Applies a rule chain to a starting rating without rounding between rules. The rating
    /// that entered the chain stays available to every expression as <c>originalRating</c>,
    /// while <c>rating</c> is the previous rule's result. Used by both pages and widgets.
    /// </summary>
    public static double ApplyRules(double rating, double constant, double? score, double level, IReadOnlyList<NativeScoreRule> rules)
    {
        var original = rating;
        foreach (var rule in rules) rating = rule.Apply(rating, constant, score, level, original);
        return rating;
    }

    /// <summary>
    /// Extracts the numeric level used by <c>level</c> expressions from a display level such as
    /// <c>"14+"</c> or <c>"13.7"</c>. Both pages and widgets use this same parser.
    /// </summary>
    public static double ParseLevel(string? level)
    {
        if (string.IsNullOrWhiteSpace(level)) return 0;
        var span = level.AsSpan().Trim();
        var length = 0;
        while (length < span.Length && (char.IsDigit(span[length]) || span[length] == '.')) length++;
        return length > 0 && double.TryParse(span[..length], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    public static IReadOnlyList<ChartScore> Sort(IEnumerable<ChartScore> source, string mode, IReadOnlyList<NativeScoreRule> rules)
    {
        var scores = source.Where(score => score is not null);
        double RatingKey(ChartScore score) => Rating(score, rules);
        return mode switch
        {
            "score" => scores.OrderByDescending(s => s.Achievements).ThenByDescending(RatingKey).ThenByDescending(s => s.Constant).ThenBy(s => s.SongId).ToList(),
            "constant" => scores.OrderByDescending(s => s.Constant).ThenByDescending(RatingKey).ThenByDescending(s => (int)s.Difficulty).ThenBy(s => s.SongId).ToList(),
            "difficulty" => scores.OrderByDescending(s => (int)s.Difficulty).ThenByDescending(s => s.Constant).ThenByDescending(RatingKey).ThenBy(s => s.SongId).ToList(),
            _ => scores.OrderByDescending(RatingKey).ThenByDescending(s => s.Achievements).ThenByDescending(s => s.Constant).ThenBy(s => s.SongId).ToList(),
        };
    }

    public static IReadOnlyList<ChuniChartScore> Sort(IEnumerable<ChuniChartScore> source, string mode, IReadOnlyList<NativeScoreRule> rules)
    {
        var scores = source.Where(score => score is not null);
        double RatingKey(ChuniChartScore score) => Rating(score, rules);
        return mode switch
        {
            "score" => scores.OrderByDescending(s => s.Score).ThenByDescending(RatingKey).ThenByDescending(s => s.Constant).ThenBy(s => s.SongId).ToList(),
            "constant" => scores.OrderByDescending(s => s.Constant).ThenByDescending(RatingKey).ThenByDescending(s => s.DifficultyIndex).ThenBy(s => s.SongId).ToList(),
            "difficulty" => scores.OrderByDescending(s => s.DifficultyIndex).ThenByDescending(s => s.Constant).ThenByDescending(RatingKey).ThenBy(s => s.SongId).ToList(),
            _ => scores.OrderByDescending(RatingKey).ThenByDescending(s => s.Score).ThenByDescending(s => s.Constant).ThenBy(s => s.SongId).ToList(),
        };
    }
}
