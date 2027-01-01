using System.Text.Json.Serialization;
using FlexScoreboard.Core.Plugins;

namespace FlexScoreboard.Core.Models;

public sealed record ChuniPlayerProfile(
    string Name,
    int Level,
    double Rating,
    string RatingPossession,
    long FriendCode,
    int ClassBase,
    int ClassMedal,
    int RebornCount,
    double OverPower,
    double OverPowerProgress,
    int Currency,
    int TotalCurrency,
    int TotalPlayCount,
    string Trophy,
    int CharacterId,
    int CharacterLevel,
    string? AvatarUrl,
    DateTimeOffset UploadedAt,
    string? TrophyColor = null);

public sealed record ChuniChartScore(
    int SongId,
    string Title,
    string Artist,
    int DifficultyIndex,
    string DifficultyName,
    string Level,
    double Constant,
    int Score,
    double Rating,
    double OverPower,
    string Clear,
    string? FullCombo,
    string? FullChain,
    string Rank,
    string? CoverUrl,
    bool MetricsAvailable = true)
{
    [JsonIgnore]
    public bool IsFullCombo => !string.IsNullOrEmpty(FullCombo);

    [JsonIgnore]
    public bool IsAllJusticeCritical => string.Equals(FullCombo, "alljusticecritical", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool IsAllJustice => string.Equals(FullCombo, "alljustice", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool HasFullChain => !string.IsNullOrEmpty(FullChain);
}

public sealed record ChuniPlayedChart(ChuniChartScore Chart, DateTimeOffset PlayedAt);

public sealed record ChuniRatingTrendPoint(
    string Date,
    double Rating,
    double BestsRating,
    double SelectionsRating,
    double? RecentsRating,
    double? NewBestsRating);

public sealed record ChuniSongProgress(ChuniChartScore Chart, IReadOnlyList<ChuniPlayedChart> History);

/// <summary>Normalized Chunithm developer-API data for one player.</summary>
public sealed record ChuniSnapshot(
    ChuniPlayerProfile Player,
    IReadOnlyList<ChuniChartScore> Best30,
    IReadOnlyList<ChuniChartScore> New20,
    IReadOnlyList<ChuniChartScore> Selections,
    IReadOnlyList<ChuniPlayedChart> Recents,
    IReadOnlyList<ChuniRatingTrendPoint> RatingTrend,
    IReadOnlyList<UploadHeatmapDay> UploadHeatmap,
    ChuniSongProgress? FeaturedSongProgress,
    int AjcCount,
    int AjCount,
    int FcOnlyCount,
    int FcTotalCount,
    int FullChainCount,
    int ScoresTotal,
    IReadOnlyList<string> Warnings,
    DateTimeOffset FetchedAt);

/// <summary>Shared state for all Chunithm widgets. Contains no developer key or friend code.</summary>
/// <remarks>
/// Best30/New20 are projected for display when native-score rules are active. The two
/// official averages are computed from the unprojected official lists and are kept separate
/// so plugin-computed per-chart ratings can never change the Best 30 / New 20 card averages.
/// <see cref="ScoreStyle"/> carries the resolved rule colours for widget cards.
/// </remarks>
public sealed record ChuniWidgetState(
    bool IsSampleData,
    string PlayerName,
    double Rating,
    DateTimeOffset UpdatedAt,
    ChuniPlayerProfile? Profile = null,
    IReadOnlyList<ChuniChartScore>? Best30 = null,
    IReadOnlyList<ChuniChartScore>? New20 = null,
    IReadOnlyList<ChuniChartScore>? Selections = null,
    IReadOnlyList<ChuniPlayedChart>? Recents = null,
    IReadOnlyList<ChuniRatingTrendPoint>? RatingTrend = null,
    IReadOnlyList<UploadHeatmapDay>? UploadHeatmap = null,
    ChuniSongProgress? FeaturedSongProgress = null,
    int AjcCount = 0,
    int AjCount = 0,
    int FcOnlyCount = 0,
    int FcTotalCount = 0,
    int FullChainCount = 0,
    int Best30Total = 0,
    int New20Total = 0,
    int SelectionTotal = 0,
    int RecentsTotal = 0,
    int ScoresTotal = 0,
    bool IsLoggedOut = false,
    double? Best30Average = null,
    double? New20Average = null,
    NativeScoreStyle? ScoreStyle = null);
