using System.Text.Json.Serialization;

namespace FlexScoreboard.Core.Models;

/// <summary>
/// A single chart result. The field names follow the lxns Score structure where practical;
/// this offline prototype only contains sample values and never serializes real API payloads.
/// </summary>
public sealed record ChartScore(
    int SongId,
    string Title,
    string Artist,
    ChartType Type,
    ChartDifficulty Difficulty,
    string Level,
    double Constant,
    double Achievements,
    int DxScore,
    int DxStar,
    int DxRating,
    FcType Fc,
    FsType Fs,
    string? CoverUrl = null,
    bool MetricsAvailable = true)
{
    [JsonIgnore]
    public bool IsFullCombo => Fc.IsFullCombo();

    [JsonIgnore]
    public bool IsAllPerfect => Fc.IsAllPerfect();

    [JsonIgnore]
    public string CoverAssetName => $"cover_{SongId}.png";

    [JsonIgnore]
    public string Rate => RateFor(Achievements);

    public static string RateFor(double achievements) => achievements switch
    {
        >= 100.5 => "SSS+",
        >= 100.0 => "SSS",
        >= 99.5 => "SS+",
        >= 99.0 => "SS",
        >= 98.0 => "S+",
        >= 97.0 => "S",
        >= 94.0 => "AAA",
        >= 90.0 => "AA",
        >= 80.0 => "A",
        >= 75.0 => "BBB",
        >= 70.0 => "BB",
        >= 60.0 => "B",
        >= 50.0 => "C",
        _ => "D",
    };
}

public sealed record PlayedChart(ChartScore Chart, DateTimeOffset PlayedAt);

public sealed record PlayerProfile(
    string Name,
    int Rating,
    long FriendCode,
    int CourseRank,
    string CourseRankName,
    int ClassRank,
    string ClassRankName,
    int Star,
    string Trophy,
    string AvatarAssetName,
    DateTimeOffset UploadedAt,
    string? AvatarUrl = null,
    string? TrophyColor = null);

/// <summary>
/// Normalized data returned by the local backend for one player. All scores are cached
/// developer-API data; entries with MetricsAvailable=false came from SimpleScore only.
/// </summary>
public sealed record PlayerSnapshot(
    PlayerProfile Player,
    IReadOnlyList<ChartScore> Best15,
    IReadOnlyList<ChartScore> Best35,
    IReadOnlyList<ChartScore> ApScores,
    IReadOnlyList<ChartScore> FcScores,
    IReadOnlyList<ChartScore> SearchScores,
    IReadOnlyList<PlayedChart> Recents,
    IReadOnlyList<string> Warnings,
    DateTimeOffset FetchedAt,
    IReadOnlyList<ChartScore>? DxSelections = null,
    IReadOnlyList<ChartScore>? StandardSelections = null,
    IReadOnlyList<RatingTrendPoint>? RatingTrend = null,
    IReadOnlyList<UploadHeatmapDay>? UploadHeatmap = null,
    SongProgress? FeaturedSongProgress = null);

public sealed record ScoreQuery(
    string Keyword = "",
    ChartType? Type = null,
    ChartDifficulty? Difficulty = null,
    ScoreFcFilter FcFilter = ScoreFcFilter.Any,
    ScoreSortMode Sort = ScoreSortMode.RatingDescending);
