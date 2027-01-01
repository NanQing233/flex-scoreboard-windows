namespace FlexScoreboard.Core.Plugins;

/// <summary>
/// Last declared value wins per style property; absent values preserve host styling.
/// Colours are the raw validated <c>#RRGGBB</c>/<c>#AARRGGBB</c> strings. Pages turn them into
/// brushes directly; Windows widgets carry this object in their state and map it to the closest
/// Adaptive Card semantic colour/background because Adaptive Cards do not accept arbitrary hex.
/// </summary>
public sealed record NativeScoreStyle(string? AchievementColor, string? RatingColor, string? RatingBackground)
{
    public static NativeScoreStyle Resolve(IReadOnlyList<NativeScoreRule> rules, bool hasScore, bool hasRating) => new(
        hasScore ? rules.LastOrDefault(r => r.AchievementColor is not null)?.AchievementColor : null,
        hasRating ? rules.LastOrDefault(r => r.RatingColor is not null)?.RatingColor : null,
        hasRating ? rules.LastOrDefault(r => r.RatingBackground is not null)?.RatingBackground : null);
}
