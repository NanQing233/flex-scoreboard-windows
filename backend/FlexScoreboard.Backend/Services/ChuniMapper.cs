using System.Globalization;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Services;

/// <summary>Pure mapping from CHUNITHM DTOs to the Core Chuni* models. No I/O, no clock, no logging.</summary>
public static class ChuniMapper
{
    public const string JacketBaseUrl = "https://assets2.lxns.net/chunithm/jacket/";
    public const string CharacterBaseUrl = "https://assets2.lxns.net/chunithm/character/";

    public static string JacketUrl(int songId) => $"{JacketBaseUrl}{songId.ToString(CultureInfo.InvariantCulture)}.png";

    public static string CharacterUrl(int characterId) => $"{CharacterBaseUrl}{characterId.ToString(CultureInfo.InvariantCulture)}.png";

    /// <summary>Maps level_index 0..5 to the display names used by the CHUNITHM cards.</summary>
    public static string DifficultyName(int difficultyIndex) => difficultyIndex switch
    {
        0 => "Basic",
        1 => "Advanced",
        2 => "Expert",
        3 => "Master",
        4 => "Ultima",
        5 => "World's End",
        _ => "Unknown",
    };

    public static ChuniPlayerProfile MapPlayer(LxnsChuniPlayer player, long friendCode)
    {
        ArgumentNullException.ThrowIfNull(player);

        var character = player.Character;
        var trophyName = player.Trophy?.Name;

        return new ChuniPlayerProfile(
            Name: player.Name ?? string.Empty,
            Level: player.Level,
            Rating: player.Rating,
            RatingPossession: player.RatingPossession ?? string.Empty,
            FriendCode: friendCode > 0 ? friendCode : player.FriendCode,
            ClassBase: player.ClassEmblem?.Base ?? 0,
            ClassMedal: player.ClassEmblem?.Medal ?? 0,
            RebornCount: player.RebornCount,
            OverPower: player.OverPower,
            OverPowerProgress: player.OverPowerProgress,
            Currency: player.Currency,
            TotalCurrency: player.TotalCurrency,
            TotalPlayCount: player.TotalPlayCount,
            Trophy: string.IsNullOrWhiteSpace(trophyName) ? "无称号" : trophyName.Trim(),
            CharacterId: character?.Id ?? 0,
            CharacterLevel: character?.Level ?? 0,
            AvatarUrl: character is { Id: > 0 } ? CharacterUrl(character.Id) : null,
            UploadedAt: TimeParser.Parse(player.UploadTime) ?? DateTimeOffset.MinValue,
            TrophyColor: player.Trophy?.Color);
    }

    public static ChuniChartScore MapScore(LxnsChuniScore score, ChuniSongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(score);
        ArgumentNullException.ThrowIfNull(catalog);

        var hasMetadata = catalog.TryGetChart(score.Id, score.LevelIndex, out var metadata);
        var title = hasMetadata && !string.IsNullOrWhiteSpace(metadata.Title) ? metadata.Title : score.SongName ?? string.Empty;
        var artist = hasMetadata ? metadata.Artist : string.Empty;
        var constant = hasMetadata ? metadata.Constant : 0d;

        return new ChuniChartScore(
            SongId: score.Id,
            Title: title,
            Artist: artist,
            DifficultyIndex: score.LevelIndex,
            DifficultyName: DifficultyName(score.LevelIndex),
            Level: score.Level ?? string.Empty,
            Constant: constant,
            Score: score.Score,
            Rating: score.Rating,
            OverPower: score.OverPower,
            Clear: score.Clear ?? string.Empty,
            FullCombo: score.FullCombo,
            FullChain: score.FullChain,
            Rank: score.Rank ?? string.Empty,
            CoverUrl: JacketUrl(score.Id),
            MetricsAvailable: true);
    }

    public static List<ChuniChartScore> MapScores(IEnumerable<LxnsChuniScore>? scores, ChuniSongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var result = new List<ChuniChartScore>();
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
    /// SimpleScore has no score/rating/over_power. Those stay zero and MetricsAvailable is false;
    /// clear/full-combo/full-chain/rank are preserved for statistics only.
    /// </summary>
    public static ChuniChartScore MapSimpleScore(LxnsChuniSimpleScore score, ChuniSongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(score);
        ArgumentNullException.ThrowIfNull(catalog);

        var hasMetadata = catalog.TryGetChart(score.Id, score.LevelIndex, out var metadata);
        var title = hasMetadata && !string.IsNullOrWhiteSpace(metadata.Title) ? metadata.Title : score.SongName ?? string.Empty;
        var artist = hasMetadata ? metadata.Artist : string.Empty;
        var constant = hasMetadata ? metadata.Constant : 0d;

        return new ChuniChartScore(
            SongId: score.Id,
            Title: title,
            Artist: artist,
            DifficultyIndex: score.LevelIndex,
            DifficultyName: DifficultyName(score.LevelIndex),
            Level: score.Level ?? string.Empty,
            Constant: constant,
            Score: 0,
            Rating: 0d,
            OverPower: 0d,
            Clear: score.Clear ?? string.Empty,
            FullCombo: score.FullCombo,
            FullChain: score.FullChain,
            Rank: score.Rank ?? string.Empty,
            CoverUrl: JacketUrl(score.Id),
            MetricsAvailable: false);
    }

    /// <summary>Rating trend points ordered by date ascending. The raw date text is preserved.</summary>
    public static List<ChuniRatingTrendPoint> MapRatingTrend(IEnumerable<LxnsChuniRatingTrendPoint>? points)
    {
        var result = new List<ChuniRatingTrendPoint>();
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

            result.Add(new ChuniRatingTrendPoint(
                Date: (point.Date ?? string.Empty).Trim(),
                Rating: point.Rating,
                BestsRating: point.BestsRating,
                SelectionsRating: point.SelectionsRating ?? 0d,
                RecentsRating: point.RecentsRating,
                NewBestsRating: point.NewBestsRating));
        }

        return result
            .OrderBy(point => LxnsMapper.DateSortKey(point.Date))
            .ThenBy(point => point.Date, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>PlayedAt: play_time ?? upload_time ?? last_played_time ?? DateTimeOffset.MinValue.</summary>
    public static DateTimeOffset PickPlayedAt(LxnsChuniScore score)
    {
        ArgumentNullException.ThrowIfNull(score);
        return TimeParser.Parse(score.PlayTime)
            ?? TimeParser.Parse(score.UploadTime)
            ?? TimeParser.Parse(score.LastPlayedTime)
            ?? DateTimeOffset.MinValue;
    }

    /// <summary>Maps /score/history Score[] into played charts ordered oldest → newest.</summary>
    public static List<ChuniPlayedChart> MapHistory(IEnumerable<LxnsChuniScore>? scores, ChuniSongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var history = new List<ChuniPlayedChart>();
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

            history.Add(new ChuniPlayedChart(MapScore(raw, catalog), PickPlayedAt(raw)));
        }

        return history.OrderBy(entry => entry.PlayedAt).ToList();
    }
}
