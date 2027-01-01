using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Services;

/// <summary>Outcome of one optional upstream call: either data or a sanitized failure kind.</summary>
public sealed record FetchResult<T>(T? Data, UpstreamFailureKind? Failure)
{
    public bool Succeeded => Failure is null && Data is not null;

    public static FetchResult<T> Ok(T data) => new(data, null);

    public static FetchResult<T> Failed(UpstreamFailureKind kind) => new(default, kind);
}

/// <summary>
/// Pure snapshot assembly. The player lookup has already succeeded; every score source is
/// optional and degrades to empty lists plus short Chinese warnings.
/// </summary>
public static class SnapshotBuilder
{
    public static PlayerSnapshot Build(
        LxnsPlayer player,
        long friendCode,
        FetchResult<LxnsBestScores> bests,
        FetchResult<LxnsBestScores> apBests,
        FetchResult<List<LxnsScore>> recents,
        FetchResult<List<LxnsSimpleScore>> simpleScores,
        SongCatalog catalog,
        DateTimeOffset fetchedAt,
        FetchResult<List<LxnsRatingTrendPoint>>? ratingTrend = null,
        FetchResult<Dictionary<string, int>>? uploadHeatmap = null,
        FetchResult<List<LxnsScore>>? scoreHistory = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(catalog);

        var warnings = new List<string>();
        var profile = LxnsMapper.MapPlayer(player, friendCode, catalog);

        // Detailed-score pool: B50 first, then a successful AP list, then every recent entry.
        // The first detailed record for a chart wins, so B50 has priority.
        var detailedPool = new List<ChartScore>();
        var detailedKeys = new HashSet<ChartKey>();
        void AddDetailed(ChartScore score)
        {
            if (detailedKeys.Add(KeyOf(score)))
            {
                detailedPool.Add(score);
            }
        }

        var best15 = new List<ChartScore>();
        var best35 = new List<ChartScore>();
        var dxSelections = new List<ChartScore>();
        var standardSelections = new List<ChartScore>();
        if (bests.Succeeded && bests.Data is not null)
        {
            var dxScores = LxnsMapper.MapScores(bests.Data.Dx, catalog);
            var standardScores = LxnsMapper.MapScores(bests.Data.Standard, catalog);
            foreach (var score in dxScores)
            {
                AddDetailed(score);
            }

            foreach (var score in standardScores)
            {
                AddDetailed(score);
            }

            best15 = SortByRating(dxScores);
            best35 = SortByRating(standardScores);
            dxSelections = SortByRating(LxnsMapper.MapScores(bests.Data.DxSelections, catalog));
            standardSelections = SortByRating(LxnsMapper.MapScores(bests.Data.StandardSelections, catalog));
        }

        var apFromEndpoint = new List<ChartScore>();
        if (apBests.Succeeded && apBests.Data is not null)
        {
            var mappedDx = LxnsMapper.MapScores(apBests.Data.Dx, catalog);
            var mappedStandard = LxnsMapper.MapScores(apBests.Data.Standard, catalog);
            foreach (var score in mappedDx)
            {
                AddDetailed(score);
            }

            foreach (var score in mappedStandard)
            {
                AddDetailed(score);
            }

            apFromEndpoint.AddRange(mappedDx);
            apFromEndpoint.AddRange(mappedStandard);
        }

        var recentPlays = new List<PlayedChart>();
        if (recents.Succeeded && recents.Data is not null)
        {
            foreach (var raw in recents.Data)
            {
                if (raw is null)
                {
                    continue;
                }

                var chart = LxnsMapper.MapScore(raw, catalog);
                AddDetailed(chart);
                recentPlays.Add(new PlayedChart(chart, LxnsMapper.PickPlayedAt(raw)));
            }
        }

        var simpleMapped = simpleScores.Succeeded && simpleScores.Data is not null
            ? simpleScores.Data.Where(score => score is not null).Select(score => LxnsMapper.MapSimpleScore(score, catalog)).ToList()
            : new List<ChartScore>();

        // Warnings: fixed user-facing Chinese strings only; never upstream text or identifiers.
        var allScoreSourcesForbidden = bests.Failure == UpstreamFailureKind.Forbidden
            && apBests.Failure == UpstreamFailureKind.Forbidden
            && recents.Failure == UpstreamFailureKind.Forbidden
            && simpleScores.Failure == UpstreamFailureKind.Forbidden;

        if (allScoreSourcesForbidden)
        {
            warnings.Add("玩家未开启成绩读取授权，暂时无法读取最佳成绩、AP、FC 与最近游玩记录");
        }
        else
        {
            if (!bests.Succeeded)
            {
                warnings.Add(bests.Failure == UpstreamFailureKind.Forbidden
                    ? "玩家未开启最佳成绩读取授权，Best 15 / Best 35 暂无法显示"
                    : "最佳成绩（B50）接口暂不可用，Best 15 / Best 35 暂无法显示");
            }
            else if (best15.Count == 0 && best35.Count == 0)
            {
                warnings.Add("未获取到最佳成绩（B50），玩家可能尚未上传成绩");
            }

            if (!apBests.Succeeded)
            {
                warnings.Add(apBests.Failure == UpstreamFailureKind.Forbidden
                    ? "玩家未开启 AP 成绩读取授权，已从详细最佳成绩中筛选"
                    : "AP 50 缓存接口不可用，已从详细最佳成绩中筛选");
            }
            else if (apFromEndpoint.Count == 0)
            {
                warnings.Add("AP 50 缓存暂无数据，已从详细最佳成绩中筛选");
            }

            if (!recents.Succeeded)
            {
                warnings.Add(recents.Failure == UpstreamFailureKind.Forbidden
                    ? "玩家未开启最近游玩记录读取授权，Recent 暂无法显示"
                    : "Recent 缓存不可用，最近游玩记录暂无法显示");
            }

            if (!simpleScores.Succeeded)
            {
                warnings.Add(simpleScores.Failure == UpstreamFailureKind.Forbidden
                    ? "玩家未开启完整成绩读取授权，FC 列表与搜索仅包含详细成绩"
                    : "简化成绩接口不可用，FC 列表与搜索仅包含详细成绩");
            }
        }

        // Optional widget data (trend / heatmap / single-chart history). null means "not requested"
        // and stays silent so existing callers/tests that only assemble the core snapshot are unchanged.
        if (ratingTrend is { Succeeded: false })
        {
            warnings.Add(ratingTrend.Failure == UpstreamFailureKind.Forbidden
                ? "Rating 趋势需要玩家开启历史读取授权"
                : "Rating 趋势暂不可用，评分变化无法显示");
        }

        if (uploadHeatmap is { Succeeded: false })
        {
            warnings.Add(uploadHeatmap.Failure == UpstreamFailureKind.Forbidden
                ? "上传热力图需要玩家开启历史读取授权"
                : "上传热力图暂不可用");
        }

        if (catalog.SongCount == 0)
        {
            warnings.Add("曲目与段位目录暂不可用，曲名、定数与段位名称可能不完整");
        }

        // Featured single-chart progress: newest recent play, else the top Best 15 chart.
        var featuredChart = recentPlays.Count > 0 ? recentPlays[0].Chart : best15.Count > 0 ? best15[0] : null;
        SongProgress? featuredSongProgress = null;
        if (featuredChart is not null)
        {
            var history = new List<PlayedChart>();
            if (scoreHistory is { Succeeded: true })
            {
                history = LxnsMapper.MapHistory(scoreHistory.Data, catalog);
            }
            else if (scoreHistory is { Succeeded: false })
            {
                warnings.Add(scoreHistory.Failure == UpstreamFailureKind.Forbidden
                    ? "单曲历史需要玩家开启历史与成绩读取授权"
                    : "单曲历史暂不可用");
            }

            featuredSongProgress = new SongProgress(featuredChart, history);
        }

        // AP: prefer the dedicated AP list; fall back to detailed AP/AP+ records otherwise.
        List<ChartScore> apScores;
        if (apFromEndpoint.Count > 0)
        {
            apScores = SortByRating(DistinctByChart(apFromEndpoint));
        }
        else
        {
            apScores = SortByRating(detailedPool.Where(score => score.Fc.IsAllPerfect()));
        }

        // Detailed records always win over simplified records for the same chart.
        var merged = MergeDetailedFirst(detailedPool, simpleMapped);

        var fcScores = merged
            .Where(score => score.Fc.IsFullCombo())
            .OrderByDescending(score => score.DxRating)
            .ThenByDescending(score => score.MetricsAvailable)
            .ToList();

        var searchScores = merged
            .OrderByDescending(score => score.DxRating)
            .ThenByDescending(score => score.MetricsAvailable)
            .ToList();

        return new PlayerSnapshot(
            Player: profile,
            Best15: best15,
            Best35: best35,
            ApScores: apScores,
            FcScores: fcScores,
            SearchScores: searchScores,
            Recents: recentPlays,
            Warnings: warnings,
            FetchedAt: fetchedAt,
            DxSelections: dxSelections,
            StandardSelections: standardSelections,
            RatingTrend: ratingTrend is { Succeeded: true } ? LxnsMapper.MapRatingTrend(ratingTrend.Data) : new List<RatingTrendPoint>(),
            UploadHeatmap: uploadHeatmap is { Succeeded: true } ? LxnsMapper.MapUploadHeatmap(uploadHeatmap.Data) : new List<UploadHeatmapDay>(),
            FeaturedSongProgress: featuredSongProgress);
    }

    public static ChartKey KeyOf(ChartScore score) => new(score.SongId, score.Type, score.Difficulty);

    /// <summary>
    /// The chart whose history is fetched: the newest recent play if present, otherwise the
    /// highest-rated Best 15 chart, otherwise none. Mirrors the choice made inside <see cref="Build"/>.
    /// </summary>
    public static ChartScore? ChooseFeaturedChart(
        FetchResult<List<LxnsScore>> recents,
        FetchResult<LxnsBestScores> bests,
        SongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (recents.Succeeded && recents.Data is not null)
        {
            var first = recents.Data.FirstOrDefault(score => score is not null);
            if (first is not null)
            {
                return LxnsMapper.MapScore(first, catalog);
            }
        }

        if (bests.Succeeded && bests.Data is not null)
        {
            var best15 = SortByRating(LxnsMapper.MapScores(bests.Data.Dx, catalog));
            if (best15.Count > 0)
            {
                return best15[0];
            }
        }

        return null;
    }

    private static List<ChartScore> SortByRating(IEnumerable<ChartScore> scores)
        => scores.OrderByDescending(score => score.DxRating).ToList();

    private static List<ChartScore> DistinctByChart(IEnumerable<ChartScore> scores)
    {
        var seen = new HashSet<ChartKey>();
        var result = new List<ChartScore>();
        foreach (var score in scores)
        {
            if (seen.Add(KeyOf(score)))
            {
                result.Add(score);
            }
        }

        return result;
    }

    private static List<ChartScore> MergeDetailedFirst(IEnumerable<ChartScore> detailed, IEnumerable<ChartScore> simplified)
    {
        var seen = new HashSet<ChartKey>();
        var result = new List<ChartScore>();
        foreach (var score in detailed)
        {
            if (seen.Add(KeyOf(score)))
            {
                result.Add(score);
            }
        }

        foreach (var score in simplified)
        {
            if (seen.Add(KeyOf(score)))
            {
                result.Add(score);
            }
        }

        return result;
    }
}
