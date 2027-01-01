using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.OAuth;

/// <summary>
/// Pure assembly of a maimai PlayerSnapshot from OAuth-authorized data (all detailed scores
/// instead of the developer-API AP endpoint / SimpleScore endpoints).
/// </summary>
public static class OAuthMaimaiSnapshotBuilder
{
    public static PlayerSnapshot Build(
        LxnsPlayer player,
        FetchResult<LxnsBestScores> bests,
        FetchResult<List<LxnsScore>> scores,
        FetchResult<Dictionary<string, int>> heatmap,
        SongCatalog catalog,
        DateTimeOffset fetchedAt,
        FetchResult<List<LxnsScore>>? history = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(catalog);

        var warnings = new List<string>();
        var profile = LxnsMapper.MapPlayer(player, player.FriendCode, catalog);

        var best15 = new List<ChartScore>();
        var best35 = new List<ChartScore>();
        var dxSelections = new List<ChartScore>();
        var standardSelections = new List<ChartScore>();
        if (bests.Succeeded && bests.Data is not null)
        {
            best15 = SortByRating(LxnsMapper.MapScores(bests.Data.Dx, catalog));
            best35 = SortByRating(LxnsMapper.MapScores(bests.Data.Standard, catalog));
            dxSelections = SortByRating(LxnsMapper.MapScores(bests.Data.DxSelections, catalog));
            standardSelections = SortByRating(LxnsMapper.MapScores(bests.Data.StandardSelections, catalog));
        }
        else
        {
            warnings.Add("最佳成绩暂时无法获取");
        }

        var apScores = new List<ChartScore>();
        var fcScores = new List<ChartScore>();
        var searchScores = new List<ChartScore>();
        if (scores.Succeeded && scores.Data is not null)
        {
            var detailed = new List<ChartScore>();
            var seen = new HashSet<ChartKey>();
            foreach (var raw in scores.Data)
            {
                if (raw is null)
                {
                    continue;
                }

                var chart = LxnsMapper.MapScore(raw, catalog);
                if (seen.Add(new ChartKey(chart.SongId, chart.Type, chart.Difficulty)))
                {
                    detailed.Add(chart);
                }
            }

            apScores = SortByRating(detailed.Where(score => score.Fc.IsAllPerfect()));
            fcScores = detailed
                .Where(score => score.Fc.IsFullCombo())
                .OrderByDescending(score => score.DxRating)
                .ThenByDescending(score => score.MetricsAvailable)
                .ToList();
            searchScores = detailed
                .OrderByDescending(score => score.DxRating)
                .ThenByDescending(score => score.MetricsAvailable)
                .ToList();
        }
        else
        {
            warnings.Add("全部成绩暂未同步，AP 与 FC 可能不完整");
        }

        var heatmapDays = Enumerable.Empty<UploadHeatmapDay>().ToList();
        if (heatmap.Succeeded && heatmap.Data is not null)
        {
            heatmapDays = LxnsMapper.MapUploadHeatmap(heatmap.Data);
        }
        else
        {
            warnings.Add("上传热力图暂不可用");
        }

        if (catalog.SongCount == 0)
        {
            warnings.Add("曲目资料暂不可用，部分曲名与定数可能不完整");
        }

        // OAuth has no recent-play list endpoint; focus the highest-rated Best 15 chart instead.
        var featuredChart = best15.Count > 0 ? best15[0] : best35.Count > 0 ? best35[0] : null;
        SongProgress? featuredSongProgress = null;
        if (featuredChart is not null)
        {
            var historyList = new List<PlayedChart>();
            if (history is { Succeeded: true })
            {
                historyList = LxnsMapper.MapHistory(history.Data, catalog);
                if (historyList.Count == 0)
                {
                    warnings.Add("单曲历史暂不可用");
                }
            }
            else if (history is { Succeeded: false })
            {
                warnings.Add("单曲历史暂不可用");
            }

            featuredSongProgress = new SongProgress(featuredChart, historyList);
        }

        return new PlayerSnapshot(
            Player: profile,
            Best15: best15,
            Best35: best35,
            ApScores: apScores,
            FcScores: fcScores,
            SearchScores: searchScores,
            Recents: new List<PlayedChart>(),
            Warnings: warnings,
            FetchedAt: fetchedAt,
            DxSelections: dxSelections,
            StandardSelections: standardSelections,
            RatingTrend: new List<RatingTrendPoint>(),
            UploadHeatmap: heatmapDays,
            FeaturedSongProgress: featuredSongProgress);
    }

    /// <summary>Featured chart: the highest-rated Best 15 chart (OAuth has no recent-play list).</summary>
    public static ChartScore? ChooseFeaturedChart(
        FetchResult<LxnsBestScores> bests,
        FetchResult<List<LxnsScore>> scores,
        SongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        _ = scores;

        if (bests.Succeeded && bests.Data is not null)
        {
            var best15 = SortByRating(LxnsMapper.MapScores(bests.Data.Dx, catalog));
            if (best15.Count > 0)
            {
                return best15[0];
            }

            var best35 = SortByRating(LxnsMapper.MapScores(bests.Data.Standard, catalog));
            if (best35.Count > 0)
            {
                return best35[0];
            }
        }

        return null;
    }

    private static List<ChartScore> SortByRating(IEnumerable<ChartScore> scores)
        => scores.OrderByDescending(score => score.DxRating).ToList();
}

/// <summary>
/// Pure assembly of a ChuniSnapshot from OAuth-authorized data. The OAuth scores endpoint returns
/// detailed best scores for every chart, so AJ/FC counts are derived from it directly. It is not
/// a recent-play log, so Recents stays empty.
/// </summary>
public static class OAuthChuniSnapshotBuilder
{
    public static ChuniSnapshot Build(
        LxnsChuniPlayer player,
        FetchResult<LxnsChuniBests> bests,
        FetchResult<List<LxnsChuniScore>> scores,
        FetchResult<Dictionary<string, int>> heatmap,
        ChuniSongCatalog catalog,
        DateTimeOffset fetchedAt,
        FetchResult<List<LxnsChuniScore>>? history = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(catalog);

        var warnings = new List<string>();
        var profile = ChuniMapper.MapPlayer(player, player.FriendCode);

        var best30 = new List<ChuniChartScore>();
        var new20 = new List<ChuniChartScore>();
        var selections = new List<ChuniChartScore>();
        if (bests.Succeeded && bests.Data is not null)
        {
            best30 = SortByRating(ChuniMapper.MapScores(bests.Data.Bests, catalog));
            new20 = SortByRating(ChuniMapper.MapScores(bests.Data.NewBests, catalog));
            selections = SortByRating(ChuniMapper.MapScores(bests.Data.Selections, catalog));
        }
        else
        {
            warnings.Add("最佳成绩暂时无法获取");
        }

        var ajcCount = 0;
        var ajCount = 0;
        var fcOnlyCount = 0;
        var fullChainCount = 0;
        var scoresTotal = 0;

        if (scores.Succeeded && scores.Data is not null)
        {
            foreach (var raw in scores.Data)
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

                if (!string.IsNullOrWhiteSpace(raw.FullChain))
                {
                    fullChainCount++;
                }

            }
        }
        else
        {
            // Fallback: compute the same counts from the deduped detailed Best30/New20/Selections pool.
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

                if (!string.IsNullOrWhiteSpace(chart.FullChain))
                {
                    fullChainCount++;
                }
            }

            scoresTotal = pool.Count;
            warnings.Add("全部成绩暂未同步，AJ/FC 统计仅包含已同步成绩");
        }

        var fcTotalCount = ajcCount + ajCount + fcOnlyCount;

        var heatmapDays = Enumerable.Empty<UploadHeatmapDay>().ToList();
        if (heatmap.Succeeded && heatmap.Data is not null)
        {
            heatmapDays = LxnsMapper.MapUploadHeatmap(heatmap.Data);
        }
        else
        {
            warnings.Add("上传热力图暂不可用");
        }

        if (catalog.SongCount == 0)
        {
            warnings.Add("曲目资料暂不可用，部分曲名与定数可能不完整");
        }

        // OAuth has no recent-play list endpoint; focus the highest-rated Best 30 chart instead.
        var featuredChart = best30.Count > 0 ? best30[0] : new20.Count > 0 ? new20[0] : null;

        ChuniSongProgress? featuredSongProgress = null;
        if (featuredChart is not null)
        {
            var historyList = new List<ChuniPlayedChart>();
            if (history is { Succeeded: true })
            {
                historyList = ChuniMapper.MapHistory(history.Data, catalog);
                if (historyList.Count == 0)
                {
                    warnings.Add("单曲历史暂不可用");
                }
            }
            else if (history is { Succeeded: false })
            {
                warnings.Add("单曲历史暂不可用");
            }

            featuredSongProgress = new ChuniSongProgress(featuredChart, historyList);
        }

        return new ChuniSnapshot(
            Player: profile,
            Best30: best30,
            New20: new20,
            Selections: selections,
            Recents: new List<ChuniPlayedChart>(),
            RatingTrend: new List<ChuniRatingTrendPoint>(),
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

    /// <summary>Featured chart: highest-rated Best 30 chart, else New 20[0] (no recent-play list).</summary>
    public static ChuniChartScore? ChooseFeaturedChart(
        FetchResult<LxnsChuniBests> bests,
        FetchResult<List<LxnsChuniScore>> scores,
        ChuniSongCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        _ = scores;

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
}
