namespace FlexScoreboard.Core.Models;

/// <summary>One point of the cached DX Rating trend returned by /trend.</summary>
public sealed record RatingTrendPoint(string Date, int Total, int StandardTotal, int DxTotal);

/// <summary>One date bucket of the upload heatmap returned by /heatmap.</summary>
public sealed record UploadHeatmapDay(string Date, int Count);

/// <summary>
/// A featured single-chart card: the current cached score plus its upload history
/// (oldest first, newest last) from /score/history.
/// </summary>
public sealed record SongProgress(ChartScore Chart, IReadOnlyList<PlayedChart> History);

/// <summary>Public player fields shown by the profile/Rating widgets (no friend code).</summary>
public sealed record WidgetProfile(
    string Name,
    int Rating,
    int CourseRank,
    string CourseRankName,
    int ClassRank,
    string ClassRankName,
    int Star,
    string Trophy,
    string? AvatarUrl,
    DateTimeOffset UploadedAt,
    string? TrophyColor = null);
