using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Services;

/// <summary>
/// Pure CHUNITHM snapshot assembly. The player lookup has already succeeded; every score source
/// is optional and degrades to empty lists plus short Chinese warnings.
/// </summary>
public static class ChuniSnapshotBuilder
{
    public static ChuniSnapshot Build(
        LxnsChuniPlayer player,
        long friendCode,
        FetchResult<LxnsChuniBests> bests,
        FetchResult<List<LxnsChuniScore>> recents,
        FetchResult<List<LxnsChuniSimpleScore>> simpleScores,
        ChuniSongCatalog catalog,
        DateTimeOffset fetchedAt,
        FetchResult<List<LxnsChuniRatingTrendPoint>>? ratingTrend = null,
        FetchResult<Dictionary<string, int>>? uploadHeatmap = null,
        FetchResult<List<LxnsChuniScore>>? scoreHistory = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(catalog);

        var warnings = new List<string>();
        var profile = ChuniMapper.MapPlayer(player, friendCode);

        // Detailed lists are sorted by Rating descending (stable; API order breaks ties).
        var best30 = new List<ChuniChartScore>();
        var new20 = new List<ChuniChartScore>();
        var selections = new List<ChuniChartScore>();
        if (bests.Succeeded && bests.Data is not null)
        {
            best30 = SortByRating(ChuniMapper.MapScores(bests.Data.Bests, catalog));
            new20 = SortByRating(ChuniMapper.MapScores(bests.Data.NewBests, catalog));
            selections = SortByRating(ChuniMapper.MapScores(bests.Data.Selections, catalog));
        }

        // Recents keep API order (newest play first) with their own mapped charts.
        var recentPlays = new List<ChuniPlayedChart>();
        if (recents.Succeeded && recents.Data is not null)
        {
            foreach (var raw in recents.Data)
            {
                if (raw is null)
                {
                    continue;
                }

                recentPlays.Add(new ChuniPlayedChart(ChuniMapper.MapScore(raw, catalog), ChuniMapper.PickPlayedAt(raw)));
            }
        }

        // Detailed pool for the count fallback: Best30 + New20 + Selections + Recents, deduped by (songId, difficultyIndex).
        var pool = new List<ChuniChartScore>();
        var poolKeys = new HashSet<ChuniChartKey>();
        void AddToPool(ChuniChartScore chart)
        {
            if (poolKeys.Add(new ChuniChartKey(chart.SongId, chart.DifficultyIndex)))
            {
                pool.Add(chart);
            }
        }

        foreach (var chart in best30)
        {
            AddToPool(chart);
        }

        foreach (var chart in new20)
        {
            AddToPool(chart);
        }

        foreach (var chart in selections)
        {
            AddToPool(chart);
        }

        foreach (var played in recentPlays)
        {
            AddToPool(played.Chart);
        }

        // ---------- warnings (fixed Chinese strings only) ----------
        if (!bests.Succeeded)
        {
            warnings.Add(bests.Failure == UpstreamFailureKind.Forbidden
                ? "玩家未开启最佳成绩读取授权，Best 30 / New 20 / Selection 暂无法显示"
                : "最佳成绩接口暂不可用，Best 30 / New 20 / Selection 暂无法显示");
        }
        else if (best30.Count == 0 && new20.Count == 0 && selections.Count == 0)
        {
            warnings.Add("未获取到最佳成绩（Best 30 / New 20），玩家可能尚未上传成绩");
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
                ? "玩家未开启完整成绩读取授权，AJ/FC 统计仅包含详细缓存"
                : "简化成绩接口不可用，AJ/FC 统计仅包含详细缓存");
        }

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
            warnings.Add("曲目目录暂不可用，定数、曲名或曲师可能不完整");
        }

        // ---------- AJ / FC / Full Chain counts ----------
        var ajcCount = 0;
        var ajCount = 0;
        var fcOnlyCount = 0;
        var fullChainCount = 0;
        var scoresTotal = 0;

        if (simpleScores.Succeeded && simpleScores.Data is not null)
        {
            // SimpleScore[] is authoritative when available; an empty list means all counts are zero.
            foreach (var raw in simpleScores.Data)
            {
                if (raw is null)
                {
                    continue;
                }

                scoresTotal++;
                switch (Normalize(raw.FullCombo))
                {
                    case "alljusticecritical":
                        ajcCount++;
                        break;
                    case "alljustice":
                        ajCount++;
                        break;
                    case "fullcombo":
                        fcOnlyCount++;
                        break;
                }

                if (IsPresent(raw.FullChain))
                {
                    fullChainCount++;
                }
            }
        }
        else
        {
            // Fallback: compute the same counts from the deduped detailed pool.
            foreach (var chart in pool)
            {
                switch (Normalize(chart.FullCombo))
                {
                    case "alljusticecritical":
                        ajcCount++;
                        break;
                    case "alljustice":
                        ajCount++;
                        break;
                    case "fullcombo":
                        fcOnlyCount++;
                        break;
                }

                if (IsPresent(chart.FullChain))
                {
                    fullChainCount++;
                }
            }

            scoresTotal = pool.Count;
        }

        var fcTotalCount = ajcCount + ajCount + fcOnlyCount;

        // ---------- featured single-chart progress ----------
        // Priority: newest recent play, then Best30[0], then New20[0], otherwise none.
        var featuredChart = recentPlays.Count > 0
            ? recentPlays[0].Chart
            : best30.Count > 0
                ? best30[0]
                : new20.Count > 0
                    ? new20[0]
                    : null;

        ChuniSongProgress? featuredSongProgress = null;
        if (featuredChart is not null)
        {
            var history = new List<ChuniPlayedChart>();
            if (scoreHistory is { Succeeded: true })
            {
                history = ChuniMapper.MapHistory(scoreHistory.Data, catalog);
                if (history.Count == 0)
                {
                    // For CHUNITHM an empty history array (or data:null) counts as "no history".
                    warnings.Add("单曲历史暂不可用");
                }
            }
            else if (scoreHistory is { Succeeded: false })
            {
                warnings.Add(scoreHistory.Failure == UpstreamFailureKind.Forbidden
                    ? "单曲历史需要玩家开启历史与成绩读取授权"
                    : "单曲历史暂不可用");
            }

            featuredSongProgress = new ChuniSongProgress(featuredChart, history);
        }

        var trendPoints = ratingTrend is { Succeeded: true }
            ? ChuniMapper.MapRatingTrend(ratingTrend.Data)
            : new List<ChuniRatingTrendPoint>();
        var heatmapDays = uploadHeatmap is { Succeeded: true }
            ? LxnsMapper.MapUploadHeatmap(uploadHeatmap.Data)
            : new List<UploadHeatmapDay>();

        return new ChuniSnapshot(
            Player: profile,
            Best30: best30,
            New20: new20,
            Selections: selections,
            Recents: recentPlays,
            RatingTrend: trendPoints,
            UploadHeatmap: heatmapDays,
            FeaturedSongProgress: featuredSongProgress,
            AjcCount: ajcCount,
            AjCount: ajCount,
            FcOnlyCount: fcOnlyCount,
            FcTotalCount: fcTotalCount,
            FullChainCount: fullChainCount,
            ScoresTotal: scoresTotal,
            Warnings: warnings,
            FetchedAt: fetchedAt);
    }

    /// <summary>
    /// The chart whose history is fetched: Recents[0], else Best30[0], else New20[0], else none.
    /// Mirrors the choice made inside <see cref="Build"/>.
    /// </summary>
    public static ChuniChartScore? ChooseFeaturedChart(
        FetchResult<List<LxnsChuniScore>> recents,
        FetchResult<LxnsChuniBests> bests,
        ChuniSongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (recents.Succeeded && recents.Data is not null)
        {
            var first = recents.Data.FirstOrDefault(score => score is not null);
            if (first is not null)
            {
                return ChuniMapper.MapScore(first, catalog);
            }
        }

        if (bests.Succeeded && bests.Data is not null)
        {
            var best30 = SortByRating(ChuniMapper.MapScores(bests.Data.Bests, catalog));
            if (best30.Count > 0)
            {
                return best30[0];
            }

            var new20 = SortByRating(ChuniMapper.MapScores(bests.Data.NewBests, catalog));
            if (new20.Count > 0)
            {
                return new20[0];
            }
        }

        return null;
    }

    private static List<ChuniChartScore> SortByRating(IEnumerable<ChuniChartScore> scores)
        => scores.OrderByDescending(score => score.Rating).ToList();

    private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();

    private static bool IsPresent(string? value) => !string.IsNullOrWhiteSpace(value);
}
