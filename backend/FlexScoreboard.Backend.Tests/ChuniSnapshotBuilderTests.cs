using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class ChuniSnapshotBuilderTests
{
    private static ChuniSnapshot Build(
        FetchResult<LxnsChuniBests>? bests = null,
        FetchResult<List<LxnsChuniScore>>? recents = null,
        FetchResult<List<LxnsChuniSimpleScore>>? simple = null,
        FetchResult<List<LxnsChuniRatingTrendPoint>>? trend = null,
        FetchResult<Dictionary<string, int>>? heatmap = null,
        FetchResult<List<LxnsChuniScore>>? history = null,
        ChuniSongCatalog? catalog = null,
        DateTimeOffset? fetchedAt = null)
    {
        return ChuniSnapshotBuilder.Build(
            ChuniTestData.Player(),
            888888888888888,
            bests ?? FetchResult<LxnsChuniBests>.Ok(new LxnsChuniBests()),
            recents ?? FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()),
            simple ?? FetchResult<List<LxnsChuniSimpleScore>>.Ok(new List<LxnsChuniSimpleScore>()),
            catalog ?? ChuniTestData.FullCatalog,
            fetchedAt ?? ChuniTestData.FetchedAt,
            trend ?? FetchResult<List<LxnsChuniRatingTrendPoint>>.Ok(new List<LxnsChuniRatingTrendPoint>()),
            heatmap ?? FetchResult<Dictionary<string, int>>.Ok(new Dictionary<string, int>()),
            history);
    }

    private static FetchResult<LxnsChuniBests> BestsOk(
        IEnumerable<LxnsChuniScore>? bests = null,
        IEnumerable<LxnsChuniScore>? selections = null,
        IEnumerable<LxnsChuniScore>? newBests = null)
        => FetchResult<LxnsChuniBests>.Ok(ChuniTestData.Bests(bests, selections, newBests));

    private static LxnsChuniRatingTrendPoint TrendPoint(
        string date,
        double rating,
        double bestsRating,
        double selectionsRating,
        double? recentsRating = null,
        double? newBestsRating = null)
        => new()
        {
            Date = date,
            Rating = rating,
            BestsRating = bestsRating,
            SelectionsRating = selectionsRating,
            RecentsRating = recentsRating,
            NewBestsRating = newBestsRating,
        };

    [Fact]
    public void Best30_new20_and_selections_are_detailed_and_sorted_by_rating_descending()
    {
        var snapshot = Build(bests: BestsOk(
            bests: new[]
            {
                ChuniTestData.Score(11, 3, 17.1),
                ChuniTestData.Score(12, 3, 17.8),
                ChuniTestData.Score(13, 3, 17.5),
            },
            selections: new[]
            {
                ChuniTestData.Score(21, 3, 16.9),
                ChuniTestData.Score(22, 3, 17.2),
            },
            newBests: new[]
            {
                ChuniTestData.Score(31, 3, 17.4),
                ChuniTestData.Score(32, 3, 17.7),
            }));

        Assert.Equal(new[] { 12, 13, 11 }, snapshot.Best30.Select(c => c.SongId).ToArray());
        Assert.Equal(new[] { 17.8, 17.5, 17.1 }, snapshot.Best30.Select(c => c.Rating).ToArray());
        Assert.Equal(new[] { 32, 31 }, snapshot.New20.Select(c => c.SongId).ToArray());
        Assert.Equal(new[] { 22, 21 }, snapshot.Selections.Select(c => c.SongId).ToArray());
        Assert.All(snapshot.Best30.Concat(snapshot.New20).Concat(snapshot.Selections), chart =>
        {
            Assert.True(chart.MetricsAvailable);
            Assert.Equal("Master", chart.DifficultyName);
            Assert.Equal(3, chart.DifficultyIndex);
            Assert.Equal("15+", chart.Level);
            Assert.Equal(15.0, chart.Constant, 6);
            Assert.Equal(1010000, chart.Score);
            Assert.Equal(93.5, chart.OverPower, 6);
            Assert.Equal("catastrophy", chart.Clear);
            Assert.Equal("alljusticecritical", chart.FullCombo);
            Assert.Equal("fullchain", chart.FullChain);
            Assert.Equal("sssp", chart.Rank);
        });

        var top = snapshot.Best30[0];
        Assert.Equal("Chuni Song 12", top.Title);
        Assert.Equal("Chuni Artist 12", top.Artist);
        Assert.Equal("https://assets2.lxns.net/chunithm/jacket/12.png", top.CoverUrl);
    }

    [Fact]
    public void Counts_come_from_simple_scores_case_insensitively_and_cover_all_six_buckets()
    {
        var simple = FetchResult<List<LxnsChuniSimpleScore>>.Ok(new List<LxnsChuniSimpleScore>
        {
            ChuniTestData.Simple(1, fullCombo: "alljusticecritical", fullChain: "fullchain"),
            ChuniTestData.Simple(2, fullCombo: "ALLJUSTICECRITICAL", fullChain: "fullchain2"),
            ChuniTestData.Simple(3, fullCombo: "alljustice", fullChain: null),
            ChuniTestData.Simple(4, fullCombo: "AllJustice", fullChain: ""),
            ChuniTestData.Simple(5, fullCombo: "fullcombo", fullChain: "FULLCHAIN"),
            ChuniTestData.Simple(6, fullCombo: "fullcombo", fullChain: null),
            ChuniTestData.Simple(7, fullCombo: null, fullChain: "fullchain"),
            ChuniTestData.Simple(8, fullCombo: null, fullChain: null),
            ChuniTestData.Simple(9, fullCombo: "some-other-value", fullChain: "  "),
        });

        var snapshot = Build(bests: BestsOk(bests: new[] { ChuniTestData.Score(11, 3, 17.1) }), simple: simple);

        Assert.Equal(2, snapshot.AjcCount);
        Assert.Equal(2, snapshot.AjCount);
        Assert.Equal(2, snapshot.FcOnlyCount);
        Assert.Equal(6, snapshot.FcTotalCount);
        Assert.Equal(4, snapshot.FullChainCount);
        Assert.Equal(9, snapshot.ScoresTotal);

        // SimpleScore entries are statistics only: they never enter the detailed lists.
        Assert.Equal(new[] { 11 }, snapshot.Best30.Select(c => c.SongId).ToArray());
        Assert.Empty(snapshot.New20);
        Assert.Empty(snapshot.Selections);
        Assert.Empty(snapshot.Recents);
    }

    [Fact]
    public void Counts_fall_back_to_the_deduped_detailed_pool_when_simple_scores_fail()
    {
        var bests = BestsOk(
            bests: new[]
            {
                ChuniTestData.Score(1, 3, fullCombo: "alljusticecritical", fullChain: "fullchain"),
                ChuniTestData.Score(2, 3, fullCombo: "alljustice", fullChain: null),
                ChuniTestData.Score(3, 4, fullCombo: "fullcombo", fullChain: "fullchain2"),
            },
            selections: new[]
            {
                // Duplicate of detailed chart (2, 3): must not be counted twice.
                ChuniTestData.Score(2, 3, fullCombo: "fullcombo", fullChain: null),
                ChuniTestData.Score(4, 2, fullCombo: "alljusticecritical", fullChain: null),
            },
            newBests: new[]
            {
                ChuniTestData.Score(5, 3, fullCombo: "fullcombo", fullChain: "fullchain"),
                ChuniTestData.Score(1, 3, fullCombo: "alljusticecritical", fullChain: "fullchain"),
            });
        var recents = FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(6, 0, fullCombo: "alljustice", fullChain: "fullchain2"), playTime: "2026-12-19T07:55:00Z"),
            // Duplicate of detailed chart (3, 4): must not be counted twice.
            ChuniTestData.WithTimes(ChuniTestData.Score(3, 4, fullCombo: "alljusticecritical", fullChain: "fullchain"), playTime: "2026-12-18T07:55:00Z"),
        });

        var snapshot = Build(bests: bests, recents: recents, simple: FetchResult<List<LxnsChuniSimpleScore>>.Failed(UpstreamFailureKind.NotFound));

        Assert.Equal(2, snapshot.AjcCount);      // charts 1, 4
        Assert.Equal(2, snapshot.AjCount);       // charts 2, 6
        Assert.Equal(2, snapshot.FcOnlyCount);   // charts 3, 5
        Assert.Equal(6, snapshot.FcTotalCount);
        Assert.Equal(4, snapshot.FullChainCount); // charts 1, 3, 5, 6
        Assert.Equal(6, snapshot.ScoresTotal);    // deduped detailed pool
        Assert.Contains(snapshot.Warnings, w => w.Contains("简化成绩接口不可用") && w.Contains("AJ/FC 统计仅包含详细缓存"));
    }

    [Fact]
    public void Forbidden_simple_scores_fallback_mentions_authorization_and_still_counts_pool()
    {
        var bests = BestsOk(bests: new[]
        {
            ChuniTestData.Score(1, 3, fullCombo: "alljusticecritical", fullChain: "fullchain"),
            ChuniTestData.Score(2, 3, fullCombo: "fullcombo", fullChain: null),
        });

        var snapshot = Build(bests: bests, simple: FetchResult<List<LxnsChuniSimpleScore>>.Failed(UpstreamFailureKind.Forbidden));

        Assert.Equal(1, snapshot.AjcCount);
        Assert.Equal(0, snapshot.AjCount);
        Assert.Equal(1, snapshot.FcOnlyCount);
        Assert.Equal(2, snapshot.FcTotalCount);
        Assert.Equal(1, snapshot.FullChainCount);
        Assert.Equal(2, snapshot.ScoresTotal);
        Assert.Contains(snapshot.Warnings, w => w.Contains("未开启完整成绩读取授权") && w.Contains("AJ/FC 统计仅包含详细缓存"));
    }

    [Fact]
    public void Simple_scores_success_with_empty_list_yields_zero_counts_and_no_warning()
    {
        var bests = BestsOk(bests: new[]
        {
            ChuniTestData.Score(1, 3, fullCombo: "alljusticecritical", fullChain: "fullchain"),
            ChuniTestData.Score(2, 3, fullCombo: "alljustice", fullChain: "fullchain2"),
        });

        var snapshot = Build(bests: bests, simple: FetchResult<List<LxnsChuniSimpleScore>>.Ok(new List<LxnsChuniSimpleScore>()));

        Assert.Equal(0, snapshot.AjcCount);
        Assert.Equal(0, snapshot.AjCount);
        Assert.Equal(0, snapshot.FcOnlyCount);
        Assert.Equal(0, snapshot.FcTotalCount);
        Assert.Equal(0, snapshot.FullChainCount);
        Assert.Equal(0, snapshot.ScoresTotal);
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("AJ/FC"));
    }

    [Fact]
    public void Bests_failure_degrades_to_empty_lists_with_warning()
    {
        var snapshot = Build(
            bests: FetchResult<LxnsChuniBests>.Failed(UpstreamFailureKind.NotFound),
            recents: FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound));

        Assert.Empty(snapshot.Best30);
        Assert.Empty(snapshot.New20);
        Assert.Empty(snapshot.Selections);
        Assert.Empty(snapshot.Recents);
        Assert.Null(snapshot.FeaturedSongProgress);
        Assert.Contains(snapshot.Warnings, w => w == "最佳成绩接口暂不可用，Best 30 / New 20 / Selection 暂无法显示");
        Assert.Contains(snapshot.Warnings, w => w == "Recent 缓存不可用，最近游玩记录暂无法显示");
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("单曲历史"));
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal(TestData.FetchedAt, snapshot.FetchedAt);

        var forbidden = Build(
            bests: FetchResult<LxnsChuniBests>.Failed(UpstreamFailureKind.Forbidden),
            recents: FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.Forbidden));
        Assert.Contains(forbidden.Warnings, w => w == "玩家未开启最佳成绩读取授权，Best 30 / New 20 / Selection 暂无法显示");
        Assert.Contains(forbidden.Warnings, w => w == "玩家未开启最近游玩记录读取授权，Recent 暂无法显示");
    }

    [Fact]
    public void Bests_success_with_empty_lists_adds_a_helpful_warning_and_null_featured()
    {
        var snapshot = Build(bests: BestsOk());

        Assert.Contains(snapshot.Warnings, w => w.Contains("未获取到最佳成绩（Best 30 / New 20）"));
        Assert.Null(snapshot.FeaturedSongProgress);
        Assert.Equal(0, snapshot.AjcCount);
        Assert.Equal(0, snapshot.ScoresTotal);
    }

    [Fact]
    public void Featured_prefers_first_recent_then_top_best30_then_top_new20_then_null()
    {
        var history = FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 16.0), playTime: "2026-12-19T07:55:00Z"),
        });

        // 1) Recents[0] wins even when Best30[0] has a higher rating.
        var fromRecents = Build(
            bests: BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.9) }, newBests: new[] { ChuniTestData.Score(31, 3, 17.8) }),
            recents: FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>
            {
                ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 16.0), playTime: "2026-12-19T07:55:00Z"),
                ChuniTestData.WithTimes(ChuniTestData.Score(42, 3, 17.7), playTime: "2026-12-18T07:55:00Z"),
            }),
            history: history);
        Assert.NotNull(fromRecents.FeaturedSongProgress);
        Assert.Equal(41, fromRecents.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal(0, fromRecents.FeaturedSongProgress.Chart.DifficultyIndex);
        Assert.Equal("Basic", fromRecents.FeaturedSongProgress.Chart.DifficultyName);
        Assert.Equal(16.0, fromRecents.FeaturedSongProgress.Chart.Rating, 6);
        Assert.Equal(1, fromRecents.FeaturedSongProgress.History.Count);

        // 2) No recent play -> Best30[0] (highest rating, stable for ties).
        var fromBest30 = Build(
            bests: BestsOk(
                bests: new[] { ChuniTestData.Score(11, 3, 17.1), ChuniTestData.Score(12, 3, 17.8) },
                newBests: new[] { ChuniTestData.Score(31, 3, 17.7) }));
        Assert.NotNull(fromBest30.FeaturedSongProgress);
        Assert.Equal(12, fromBest30.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal("Master", fromBest30.FeaturedSongProgress.Chart.DifficultyName);

        // 3) Best30 empty -> New20[0].
        var fromNew20 = Build(
            bests: BestsOk(
                selections: new[] { ChuniTestData.Score(21, 3, 17.9) },
                newBests: new[] { ChuniTestData.Score(31, 3, 17.2), ChuniTestData.Score(32, 4, 17.8) }));
        Assert.NotNull(fromNew20.FeaturedSongProgress);
        Assert.Equal(32, fromNew20.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal("Ultima", fromNew20.FeaturedSongProgress.Chart.DifficultyName);

        // 4) No recents, no Best30, no New20 -> null even if history data is supplied.
        var none = Build(
            bests: BestsOk(selections: new[] { ChuniTestData.Score(21, 3, 17.9) }),
            history: history);
        Assert.Null(none.FeaturedSongProgress);
        Assert.DoesNotContain(none.Warnings, w => w.Contains("单曲历史"));
    }

    [Fact]
    public void History_is_attached_oldest_to_newest_to_the_featured_chart()
    {
        var history = FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(12, 3, 17.8, 1010000, 93.5), playTime: "2026-12-19T08:00:00Z", uploadTime: "2026-12-19T09:00:00Z"),
            ChuniTestData.WithTimes(ChuniTestData.Score(12, 3, 17.2, 1005000, 60.0, fullCombo: "fullcombo", fullChain: null), uploadTime: "2026-12-18T12:00:00Z", lastPlayedTime: "2026-12-17T00:00:00Z"),
            ChuniTestData.Score(12, 3, 16.8, 1000000, 50.0, fullCombo: "alljustice", fullChain: null),
        });

        var snapshot = Build(
            bests: BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.8) }),
            history: history);

        var progress = snapshot.FeaturedSongProgress;
        Assert.NotNull(progress);
        Assert.Equal(12, progress!.Chart.SongId);
        Assert.Equal(3, progress.Chart.DifficultyIndex);
        Assert.Equal("Master", progress.Chart.DifficultyName);
        Assert.Equal(3, progress.History.Count);
        Assert.Equal(new[] { 16.8, 17.2, 17.8 }, progress.History.Select(h => h.Chart.Rating).ToArray());
        Assert.Equal(new[] { 1000000, 1005000, 1010000 }, progress.History.Select(h => h.Chart.Score).ToArray());
        Assert.Equal(DateTimeOffset.MinValue, progress.History[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero), progress.History[1].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero), progress.History[2].PlayedAt);
        Assert.All(progress.History, h =>
        {
            Assert.Equal(12, h.Chart.SongId);
            Assert.Equal("Chuni Song 12", h.Chart.Title);
            Assert.Equal(15.0, h.Chart.Constant, 6);
            Assert.True(h.Chart.MetricsAvailable);
        });
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("单曲历史"));
    }

    [Fact]
    public void History_failure_or_empty_keeps_featured_chart_and_warns()
    {
        var bests = BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.8) });

        var notFound = Build(bests: bests, history: FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound));
        Assert.NotNull(notFound.FeaturedSongProgress);
        Assert.Equal(12, notFound.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(notFound.FeaturedSongProgress.History);
        Assert.Contains(notFound.Warnings, w => w == "单曲历史暂不可用");

        var forbidden = Build(bests: bests, history: FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.Forbidden));
        Assert.NotNull(forbidden.FeaturedSongProgress);
        Assert.Empty(forbidden.FeaturedSongProgress!.History);
        Assert.Contains(forbidden.Warnings, w => w == "单曲历史需要玩家开启历史与成绩读取授权");

        var emptySuccess = Build(bests: bests, history: FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()));
        Assert.NotNull(emptySuccess.FeaturedSongProgress);
        Assert.Equal(12, emptySuccess.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(emptySuccess.FeaturedSongProgress.History);
        Assert.Contains(emptySuccess.Warnings, w => w == "单曲历史暂不可用");

        var badResponse = Build(bests: bests, history: FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.BadResponse));
        Assert.NotNull(badResponse.FeaturedSongProgress);
        Assert.Empty(badResponse.FeaturedSongProgress!.History);
        Assert.Contains(badResponse.Warnings, w => w == "单曲历史暂不可用");
    }

    [Fact]
    public void Trend_and_heatmap_are_mapped_sorted_and_success_empty_is_silent()
    {
        var trend = FetchResult<List<LxnsChuniRatingTrendPoint>>.Ok(new List<LxnsChuniRatingTrendPoint>
        {
            TrendPoint("2026-12-19", 17.41, 17.85, 16.5, recentsRating: null, newBestsRating: 17.2),
            TrendPoint("2026-12-17", 17.10, 17.50, 16.2, recentsRating: 16.1, newBestsRating: null),
            TrendPoint("2026-12-18", 17.25, 17.70, 16.3, recentsRating: 16.0, newBestsRating: 17.0),
        });
        var heatmap = FetchResult<Dictionary<string, int>>.Ok(new Dictionary<string, int>
        {
            ["2026-01-03"] = 56,
            ["2025-07-29"] = 671,
            ["2025-08-04"] = 39,
        });

        var snapshot = Build(bests: BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.8) }), trend: trend, heatmap: heatmap);

        Assert.Equal(new[] { "2026-12-17", "2026-12-18", "2026-12-19" }, snapshot.RatingTrend.Select(p => p.Date).ToArray());
        Assert.Equal(new ChuniRatingTrendPoint("2026-12-19", 17.41, 17.85, 16.5, null, 17.2), snapshot.RatingTrend[2]);
        Assert.Equal(16.1, snapshot.RatingTrend[0].RecentsRating);
        Assert.Null(snapshot.RatingTrend[0].NewBestsRating);
        Assert.Equal(new[] { "2025-07-29", "2025-08-04", "2026-01-03" }, snapshot.UploadHeatmap.Select(d => d.Date).ToArray());
        Assert.Equal(new[] { 671, 39, 56 }, snapshot.UploadHeatmap.Select(d => d.Count).ToArray());
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("趋势") || w.Contains("热力图"));

        var empty = Build(
            bests: BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.8) }),
            trend: FetchResult<List<LxnsChuniRatingTrendPoint>>.Ok(new List<LxnsChuniRatingTrendPoint>()),
            heatmap: FetchResult<Dictionary<string, int>>.Ok(new Dictionary<string, int>()));
        Assert.Empty(empty.RatingTrend);
        Assert.Empty(empty.UploadHeatmap);
        Assert.DoesNotContain(empty.Warnings, w => w.Contains("趋势") || w.Contains("热力图"));
    }

    [Fact]
    public void Trend_and_heatmap_failures_degrade_to_empty_lists_with_warnings()
    {
        var notFound = Build(
            bests: BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.8) }),
            trend: FetchResult<List<LxnsChuniRatingTrendPoint>>.Failed(UpstreamFailureKind.NotFound),
            heatmap: FetchResult<Dictionary<string, int>>.Failed(UpstreamFailureKind.Timeout));
        Assert.Empty(notFound.RatingTrend);
        Assert.Empty(notFound.UploadHeatmap);
        Assert.Contains(notFound.Warnings, w => w == "Rating 趋势暂不可用，评分变化无法显示");
        Assert.Contains(notFound.Warnings, w => w == "上传热力图暂不可用");
        Assert.DoesNotContain(notFound.Warnings, w => w.Contains("历史读取授权"));

        var forbidden = Build(
            bests: BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.8) }),
            trend: FetchResult<List<LxnsChuniRatingTrendPoint>>.Failed(UpstreamFailureKind.Forbidden),
            heatmap: FetchResult<Dictionary<string, int>>.Failed(UpstreamFailureKind.Forbidden));
        Assert.Empty(forbidden.RatingTrend);
        Assert.Empty(forbidden.UploadHeatmap);
        Assert.Contains(forbidden.Warnings, w => w == "Rating 趋势需要玩家开启历史读取授权");
        Assert.Contains(forbidden.Warnings, w => w == "上传热力图需要玩家开启历史读取授权");
    }

    [Fact]
    public void Unavailable_catalog_adds_warning_and_falls_back_to_score_text()
    {
        var snapshot = Build(
            bests: BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.8, level: "15+", songName: "Raw Title") }),
            catalog: ChuniSongCatalog.Empty);

        var chart = Assert.Single(snapshot.Best30);
        Assert.Equal("Raw Title", chart.Title);
        Assert.Equal(string.Empty, chart.Artist);
        Assert.Equal("15+", chart.Level);
        Assert.Equal(0d, chart.Constant);
        Assert.Equal("Master", chart.DifficultyName);
        Assert.Equal("https://assets2.lxns.net/chunithm/jacket/12.png", chart.CoverUrl);
        Assert.Contains(snapshot.Warnings, w => w.Contains("曲目目录暂不可用"));
    }

    [Fact]
    public void Full_success_snapshot_has_zero_warnings_and_round_trips_with_client_web_options()
    {
        var bests = BestsOk(
            bests: new[]
            {
                ChuniTestData.Score(12, 3, 17.85, 1010000, 93.5, fullCombo: "alljusticecritical", fullChain: "fullchain"),
                ChuniTestData.Score(13, 4, 17.55, 1009000, 80.0, fullCombo: "alljustice", fullChain: "fullchain2"),
            },
            selections: new[] { ChuniTestData.Score(21, 3, 17.20, 1008000, 70.0, fullCombo: "fullcombo", fullChain: null) },
            newBests: new[] { ChuniTestData.Score(31, 3, 17.70, 1009500, 75.0, fullCombo: "alljusticecritical", fullChain: "fullchain") });
        var recents = FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 16.10, 1002000, 40.0, fullCombo: "fullcombo", fullChain: "fullchain"), playTime: "2026-12-19T07:55:00Z", uploadTime: "2026-12-19T10:23:31Z"),
        });
        var simple = FetchResult<List<LxnsChuniSimpleScore>>.Ok(new List<LxnsChuniSimpleScore>
        {
            ChuniTestData.Simple(1, fullCombo: "alljusticecritical", fullChain: "fullchain"),
            ChuniTestData.Simple(2, fullCombo: "alljustice", fullChain: null),
            ChuniTestData.Simple(3, fullCombo: "fullcombo", fullChain: "fullchain2"),
            ChuniTestData.Simple(4, fullCombo: null, fullChain: null),
        });
        var trend = FetchResult<List<LxnsChuniRatingTrendPoint>>.Ok(new List<LxnsChuniRatingTrendPoint>
        {
            TrendPoint("2026-12-19", 17.41, 17.85, 17.20, recentsRating: 16.10, newBestsRating: 17.70),
        });
        var heatmap = FetchResult<Dictionary<string, int>>.Ok(new Dictionary<string, int>
        {
            ["2026-01-03"] = 56,
            ["2025-07-29"] = 671,
        });
        var history = FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 16.30, 1005000, 45.0), playTime: "2026-12-19T07:55:00Z"),
            ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 15.90, 995000, 35.0), playTime: "2026-12-17T06:00:00Z"),
        });

        var snapshot = Build(bests, recents, simple, trend, heatmap, history);

        Assert.Empty(snapshot.Warnings);
        Assert.Equal(2, snapshot.Best30.Count);
        Assert.Equal(1, snapshot.New20.Count);
        Assert.Equal(1, snapshot.Selections.Count);
        Assert.Equal(1, snapshot.Recents.Count);
        Assert.Equal(1, snapshot.RatingTrend.Count);
        Assert.Equal(2, snapshot.UploadHeatmap.Count);
        Assert.Equal(1, snapshot.AjcCount);
        Assert.Equal(1, snapshot.AjCount);
        Assert.Equal(1, snapshot.FcOnlyCount);
        Assert.Equal(3, snapshot.FcTotalCount);
        Assert.Equal(2, snapshot.FullChainCount);
        Assert.Equal(4, snapshot.ScoresTotal);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(41, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal(new[] { 15.90, 16.30 }, snapshot.FeaturedSongProgress.History.Select(h => h.Chart.Rating).ToArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 6, 0, 0, TimeSpan.Zero), snapshot.FeaturedSongProgress.History[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 55, 0, TimeSpan.Zero), snapshot.FeaturedSongProgress.History[1].PlayedAt);

        var json = JsonSerializer.Serialize(snapshot, BackendJson.Options);
        using (var document = JsonDocument.Parse(json))
        {
            var root = document.RootElement;
            foreach (var name in new[]
                     {
                         "player", "best30", "new20", "selections", "recents", "ratingTrend", "uploadHeatmap",
                         "featuredSongProgress", "ajcCount", "ajCount", "fcOnlyCount", "fcTotalCount", "fullChainCount",
                         "scoresTotal", "warnings", "fetchedAt",
                     })
            {
                Assert.True(root.TryGetProperty(name, out _), $"missing root property {name}");
            }

            Assert.False(root.TryGetProperty("Best30", out _));
            Assert.False(root.TryGetProperty("AjcCount", out _));

            var player = root.GetProperty("player");
            Assert.Equal("理论值", player.GetProperty("name").GetString());
            Assert.Equal(99, player.GetProperty("level").GetInt32());
            Assert.Equal(17.41, player.GetProperty("rating").GetDouble(), 6);
            Assert.Equal("rainbow", player.GetProperty("ratingPossession").GetString());
            Assert.Equal(JsonValueKind.Number, player.GetProperty("friendCode").ValueKind);
            Assert.Equal(888888888888888L, player.GetProperty("friendCode").GetInt64());
            Assert.Equal(6, player.GetProperty("classBase").GetInt32());
            Assert.Equal(6, player.GetProperty("classMedal").GetInt32());
            Assert.Equal(126001d, player.GetProperty("overPower").GetDouble());
            Assert.Equal("https://assets2.lxns.net/chunithm/character/1.png", player.GetProperty("avatarUrl").GetString());
            Assert.Equal("理论值", player.GetProperty("trophy").GetString());

            var first = root.GetProperty("best30")[0];
            Assert.Equal(12, first.GetProperty("songId").GetInt32());
            Assert.Equal("Chuni Song 12", first.GetProperty("title").GetString());
            Assert.Equal("Chuni Artist 12", first.GetProperty("artist").GetString());
            Assert.Equal(3, first.GetProperty("difficultyIndex").GetInt32());
            Assert.Equal("Master", first.GetProperty("difficultyName").GetString());
            Assert.Equal("15+", first.GetProperty("level").GetString());
            Assert.Equal(15.0, first.GetProperty("constant").GetDouble(), 6);
            Assert.Equal(1010000, first.GetProperty("score").GetInt32());
            Assert.Equal(17.85, first.GetProperty("rating").GetDouble(), 6);
            Assert.Equal(93.5, first.GetProperty("overPower").GetDouble(), 6);
            Assert.Equal("catastrophy", first.GetProperty("clear").GetString());
            Assert.Equal("alljusticecritical", first.GetProperty("fullCombo").GetString());
            Assert.Equal("fullchain", first.GetProperty("fullChain").GetString());
            Assert.Equal("sssp", first.GetProperty("rank").GetString());
            Assert.Equal("https://assets2.lxns.net/chunithm/jacket/12.png", first.GetProperty("coverUrl").GetString());
            Assert.True(first.GetProperty("metricsAvailable").GetBoolean());
            Assert.False(first.TryGetProperty("isFullCombo", out _));
            Assert.False(first.TryGetProperty("isAllJusticeCritical", out _));
            Assert.False(first.TryGetProperty("hasFullChain", out _));

            var featured = root.GetProperty("featuredSongProgress");
            Assert.Equal(41, featured.GetProperty("chart").GetProperty("songId").GetInt32());
            Assert.Equal(2, featured.GetProperty("history").GetArrayLength());
        }

        // Same options as the WinUI BackendClient.
        var clientOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        var restored = JsonSerializer.Deserialize<ChuniSnapshot>(json, clientOptions);

        Assert.NotNull(restored);
        Assert.Equal("理论值", restored!.Player.Name);
        Assert.Equal(17.41, restored.Player.Rating, 6);
        Assert.Equal(888888888888888L, restored.Player.FriendCode);
        Assert.Equal(2, restored.Best30.Count);
        Assert.Equal(1, restored.New20.Count);
        Assert.Equal(1, restored.Selections.Count);
        Assert.Equal(1, restored.Recents.Count);
        Assert.Equal(1, restored.RatingTrend.Count);
        Assert.Equal(2, restored.UploadHeatmap.Count);
        Assert.Equal(1, restored.AjcCount);
        Assert.Equal(1, restored.AjCount);
        Assert.Equal(1, restored.FcOnlyCount);
        Assert.Equal(3, restored.FcTotalCount);
        Assert.Equal(2, restored.FullChainCount);
        Assert.Equal(4, restored.ScoresTotal);
        Assert.Empty(restored.Warnings);
        Assert.Equal(ChuniTestData.FetchedAt, restored.FetchedAt);
        Assert.NotNull(restored.FeaturedSongProgress);
        Assert.Equal(2, restored.FeaturedSongProgress!.History.Count);
        Assert.True(restored.Best30[0].IsAllJusticeCritical);
        Assert.True(restored.Best30[0].MetricsAvailable);
        Assert.Equal("World's End", ChuniMapper.DifficultyName(5));
    }

    [Fact]
    public void ChooseFeaturedChart_matches_the_builder_choice()
    {
        var catalog = ChuniTestData.FullCatalog;
        var recents = FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore> { ChuniTestData.Score(41, 0, 16.0), ChuniTestData.Score(42, 3, 17.7) });
        var bests = BestsOk(bests: new[] { ChuniTestData.Score(12, 3, 17.8) }, newBests: new[] { ChuniTestData.Score(31, 3, 17.9) });

        var chosen = ChuniSnapshotBuilder.ChooseFeaturedChart(recents, bests, catalog);
        Assert.NotNull(chosen);
        Assert.Equal(41, chosen!.SongId);
        Assert.Equal(0, chosen.DifficultyIndex);

        var fromBest = ChuniSnapshotBuilder.ChooseFeaturedChart(FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()), bests, catalog);
        Assert.NotNull(fromBest);
        Assert.Equal(12, fromBest!.SongId);

        var fromNew = ChuniSnapshotBuilder.ChooseFeaturedChart(
            FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound),
            BestsOk(newBests: new[] { ChuniTestData.Score(31, 3, 17.9) }),
            catalog);
        Assert.NotNull(fromNew);
        Assert.Equal(31, fromNew!.SongId);

        Assert.Null(ChuniSnapshotBuilder.ChooseFeaturedChart(
            FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound),
            BestsOk(),
            catalog));
    }
}
