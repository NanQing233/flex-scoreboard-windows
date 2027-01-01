using FlexScoreboard.Core.Plugins;

namespace FlexScoreboard.Core.Models;

/// <summary>
/// The small, self-contained B15 payload shared between the main window and the
/// out-of-process widget provider. It intentionally contains no developer key or friend code.
/// Score lists are kept in full so widget cards can paginate every row; when native-score
/// rules are active the lists contain the projected display order and ratings, while the
/// official totals remain untouched. <see cref="ScoreStyle"/> carries the resolved rule
/// colours so widgets can mirror the main window's single-chart styling.
/// </summary>
public sealed record B15WidgetState(
    bool IsSampleData,
    string PlayerName,
    int Rating,
    int Best15Total,
    IReadOnlyList<ChartScore> Best15,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<ChartScore>? Best35 = null,
    int Best35Total = 0,
    IReadOnlyList<ChartScore>? ApScores = null,
    IReadOnlyList<ChartScore>? FcScores = null,
    IReadOnlyList<ChartScore>? DxSelections = null,
    IReadOnlyList<ChartScore>? StandardSelections = null,
    IReadOnlyList<PlayedChart>? Recents = null,
    IReadOnlyList<RatingTrendPoint>? RatingTrend = null,
    IReadOnlyList<UploadHeatmapDay>? UploadHeatmap = null,
    SongProgress? FeaturedSongProgress = null,
    WidgetProfile? Profile = null,
    int ApCount = 0,
    int ApPlusCount = 0,
    int ApExactCount = 0,
    int FcCount = 0,
    int FcPlusCount = 0,
    int RecentsTotal = 0,
    bool IsLoggedOut = false,
    int ScoresTotal = 0,
    NativeScoreStyle? ScoreStyle = null);
