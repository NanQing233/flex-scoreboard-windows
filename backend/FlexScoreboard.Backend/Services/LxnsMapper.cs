using System.Globalization;
using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Services;

/// <summary>Pure mapping from lxns DTOs to the Core models. No I/O, no clock, no logging.</summary>
public static class LxnsMapper
{
    public const string JacketBaseUrl = "https://assets2.lxns.net/maimai/jacket/";
    public const string IconBaseUrl = "https://assets2.lxns.net/maimai/icon/";

    public static string JacketUrl(int songId) => $"{JacketBaseUrl}{songId.ToString(CultureInfo.InvariantCulture)}.png";

    public static string IconUrl(int iconId) => $"{IconBaseUrl}{iconId.ToString(CultureInfo.InvariantCulture)}.png";

    public static ChartType MapType(string? type) => (type ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "dx" => ChartType.Dx,
        "utage" => ChartType.Utage,
        _ => ChartType.Standard,
    };

    public static ChartDifficulty MapDifficulty(int levelIndex) => levelIndex switch
    {
        0 => ChartDifficulty.Basic,
        1 => ChartDifficulty.Advanced,
        2 => ChartDifficulty.Expert,
        3 => ChartDifficulty.Master,
        4 => ChartDifficulty.ReMaster,
        // Out-of-range indexes are tolerated and shown as Master instead of crashing.
        _ => ChartDifficulty.Master,
    };

    public static FcType MapFc(string? fc) => (fc ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "app" => FcType.ApPlus,
        "ap" => FcType.Ap,
        "fcp" => FcType.FcPlus,
        "fc" => FcType.Fc,
        _ => FcType.None,
    };

    public static FsType MapFs(string? fs) => (fs ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "fsdp" => FsType.FdxPlus,
        "fsd" => FsType.Fdx,
        "fsp" => FsType.FsPlus,
        "fs" => FsType.Fs,
        "sync" => FsType.Sync,
        _ => FsType.None,
    };

    /// <summary>DX rating is a double upstream; the model and totals use the floored integer.</summary>
    public static int MapDxRating(double dxRating)
        => double.IsFinite(dxRating) ? (int)Math.Floor(dxRating) : 0;

    public static ChartScore MapScore(LxnsScore score, SongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(score);
        ArgumentNullException.ThrowIfNull(catalog);

        var type = MapType(score.Type);
        var difficulty = MapDifficulty(score.LevelIndex);
        var hasMetadata = catalog.TryGetChart(score.Id, type, score.LevelIndex, out var metadata);

        var title = hasMetadata && !string.IsNullOrWhiteSpace(metadata.Title) ? metadata.Title : score.SongName ?? string.Empty;
        var artist = hasMetadata ? metadata.Artist : string.Empty;
        var level = hasMetadata && !string.IsNullOrEmpty(metadata.Level) ? metadata.Level : score.Level ?? string.Empty;
        var constant = hasMetadata ? metadata.Constant : 0d;

        return new ChartScore(
            SongId: score.Id,
            Title: title,
            Artist: artist,
            Type: type,
            Difficulty: difficulty,
            Level: level,
            Constant: constant,
            Achievements: score.Achievements,
            DxScore: score.DxScore,
            DxStar: score.DxStar,
            DxRating: MapDxRating(score.DxRating),
            Fc: MapFc(score.Fc),
            Fs: MapFs(score.Fs),
            CoverUrl: JacketUrl(score.Id),
            MetricsAvailable: true);
    }

    public static List<ChartScore> MapScores(IEnumerable<LxnsScore>? scores, SongCatalog catalog)
    {
        var result = new List<ChartScore>();
        if (scores is null)
        {
            return result;
        }

        foreach (var score in scores)
        {
            if (score is not null)
            {
                result.Add(MapScore(score, catalog));
            }
        }

        return result;
    }

    /// <summary>
    /// SimpleScore carries no achievements / dx_score / dx_rating. Those stay zero and
    /// <see cref="ChartScore.MetricsAvailable"/> is false so the client never shows fake numbers.
    /// </summary>
    public static ChartScore MapSimpleScore(LxnsSimpleScore score, SongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(score);
        ArgumentNullException.ThrowIfNull(catalog);

        var type = MapType(score.Type);
        var difficulty = MapDifficulty(score.LevelIndex);
        var hasMetadata = catalog.TryGetChart(score.Id, type, score.LevelIndex, out var metadata);

        var title = hasMetadata && !string.IsNullOrWhiteSpace(metadata.Title) ? metadata.Title : score.SongName ?? string.Empty;
        var artist = hasMetadata ? metadata.Artist : string.Empty;
        var level = hasMetadata && !string.IsNullOrEmpty(metadata.Level) ? metadata.Level : score.Level ?? string.Empty;
        var constant = hasMetadata ? metadata.Constant : 0d;

        return new ChartScore(
            SongId: score.Id,
            Title: title,
            Artist: artist,
            Type: type,
            Difficulty: difficulty,
            Level: level,
            Constant: constant,
            Achievements: 0d,
            DxScore: 0,
            DxStar: 0,
            DxRating: 0,
            Fc: MapFc(score.Fc),
            Fs: MapFs(score.Fs),
            CoverUrl: JacketUrl(score.Id),
            MetricsAvailable: false);
    }

    /// <summary>Chart type as used by the developer API path/query strings.</summary>
    public static string TypeToApiString(ChartType type) => type switch
    {
        ChartType.Dx => "dx",
        ChartType.Utage => "utage",
        _ => "standard",
    };

    /// <summary>Rating trend points ordered by date ascending. The raw date text is preserved.</summary>
    public static List<RatingTrendPoint> MapRatingTrend(IEnumerable<LxnsRatingTrendPoint>? points)
    {
        var result = new List<RatingTrendPoint>();
        if (points is null)
        {
            return result;
        }

        foreach (var point in points)
        {
            if (point is null)
            {
                continue;
            }

            result.Add(new RatingTrendPoint(
                (point.Date ?? string.Empty).Trim(),
                point.Total,
                point.StandardTotal,
                point.DxTotal));
        }

        return result
            .OrderBy(point => DateSortKey(point.Date))
            .ThenBy(point => point.Date, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Upload heatmap buckets ordered by date ascending (YYYY-MM-DD keys sort chronologically).</summary>
    public static List<UploadHeatmapDay> MapUploadHeatmap(IEnumerable<KeyValuePair<string, int>>? heatmap)
    {
        if (heatmap is null)
        {
            return new List<UploadHeatmapDay>();
        }

        return heatmap
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Key))
            .Select(pair => new UploadHeatmapDay(pair.Key.Trim(), pair.Value))
            .OrderBy(day => day.Date, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Maps /score/history Score[] into played charts ordered oldest → newest by
    /// play_time ?? upload_time ?? last_played_time ?? DateTimeOffset.MinValue.
    /// </summary>
    public static List<PlayedChart> MapHistory(IEnumerable<LxnsScore>? scores, SongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var history = new List<PlayedChart>();
        if (scores is null)
        {
            return history;
        }

        foreach (var raw in scores)
        {
            if (raw is null)
            {
                continue;
            }

            history.Add(new PlayedChart(MapScore(raw, catalog), PickPlayedAt(raw)));
        }

        return history.OrderBy(entry => entry.PlayedAt).ToList();
    }

    internal static long DateSortKey(string date)
    {
        if (DateTimeOffset.TryParse(
                date,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed))
        {
            return parsed.UtcDateTime.Ticks;
        }

        return long.MaxValue;
    }

    public static PlayerProfile MapPlayer(LxnsPlayer player, long friendCode, SongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(catalog);

        var courseRank = player.CourseRank ?? 0;
        var classRank = player.ClassRank ?? 0;
        var trophyName = player.Trophy?.Name;
        var iconId = player.Icon?.Id;

        return new PlayerProfile(
            Name: player.Name ?? string.Empty,
            Rating: player.Rating,
            FriendCode: friendCode > 0 ? friendCode : player.FriendCode,
            CourseRank: courseRank,
            CourseRankName: catalog.GetCourseRankName(courseRank),
            ClassRank: classRank,
            ClassRankName: catalog.GetClassRankName(classRank),
            Star: player.Star ?? 0,
            Trophy: string.IsNullOrWhiteSpace(trophyName) ? "无称号" : trophyName.Trim(),
            AvatarAssetName: "avatar.png",
            UploadedAt: TimeParser.Parse(player.UploadTime) ?? DateTimeOffset.MinValue,
            AvatarUrl: iconId is int id && id > 0 ? IconUrl(id) : null,
            TrophyColor: player.Trophy?.Color);
    }

    /// <summary>Recent-play timestamp: play_time, then upload_time, then last_played_time, else MinValue.</summary>
    public static DateTimeOffset PickPlayedAt(LxnsScore score)
    {
        ArgumentNullException.ThrowIfNull(score);
        return TimeParser.Parse(score.PlayTime)
            ?? TimeParser.Parse(score.UploadTime)
            ?? TimeParser.Parse(score.LastPlayedTime)
            ?? DateTimeOffset.MinValue;
    }
}

/// <summary>Lenient timestamp parsing for upstream JSON values (ISO strings or unix seconds/milliseconds).</summary>
public static class TimeParser
{
    public static DateTimeOffset? Parse(JsonElement? element)
    {
        if (element is not { } value)
        {
            return null;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                var text = value.GetString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    return null;
                }

                text = text.Trim();
                if (DateTimeOffset.TryParse(
                        text,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var parsed))
                {
                    return parsed;
                }

                return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numeric)
                    ? FromUnix(numeric)
                    : null;
            case JsonValueKind.Number:
                if (value.TryGetInt64(out var integer))
                {
                    return FromUnix(integer);
                }

                return value.TryGetDouble(out var real) && double.IsFinite(real) ? FromUnix((long)real) : null;
            default:
                return null;
        }
    }

    private static DateTimeOffset? FromUnix(long value)
    {
        try
        {
            if (value >= 100_000_000_000L || value <= -100_000_000_000L)
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(value);
            }

            if (value >= 1_000_000_000L || value <= -1_000_000_000L)
            {
                return DateTimeOffset.FromUnixTimeSeconds(value);
            }

            return null;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
