using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class WidgetDataTests
{
    private static PlayerSnapshot Build(
        FetchResult<LxnsBestScores>? bests = null,
        FetchResult<List<LxnsScore>>? recents = null,
        FetchResult<List<LxnsSimpleScore>>? simple = null,
        FetchResult<LxnsBestScores>? ap = null,
        FetchResult<List<LxnsRatingTrendPoint>>? trend = null,
        FetchResult<Dictionary<string, int>>? heatmap = null,
        FetchResult<List<LxnsScore>>? history = null,
        SongCatalog? catalog = null)
    {
        return SnapshotBuilder.Build(
            TestData.Player(),
            888888888888888,
            bests ?? FetchResult<LxnsBestScores>.Ok(new LxnsBestScores()),
            ap ?? FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.NotFound),
            recents ?? FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            simple ?? FetchResult<List<LxnsSimpleScore>>.Failed(UpstreamFailureKind.NotFound),
            catalog ?? TestData.FullCatalog,
            TestData.FetchedAt,
            trend,
            heatmap,
            history);
    }

    private static LxnsScore WithTimes(
        int id,
        string type = "dx",
        int levelIndex = 3,
        double achievements = 100.0,
        double dxRating = 300.0,
        string? fc = "app",
        string? fs = "fsdp",
        string? playTime = null,
        string? uploadTime = null,
        string? lastPlayedTime = null)
    {
        var score = TestData.Score(id, type, levelIndex, achievements, dxRating, fc, fs);
        if (playTime is not null)
        {
            score.PlayTime = TestData.Json("\"" + playTime + "\"");
        }

        if (uploadTime is not null)
        {
            score.UploadTime = TestData.Json("\"" + uploadTime + "\"");
        }

        if (lastPlayedTime is not null)
        {
            score.LastPlayedTime = TestData.Json("\"" + lastPlayedTime + "\"");
        }

        return score;
    }

    private static LxnsRatingTrendPoint TrendPoint(string date, int total, int standardTotal, int dxTotal)
        => new() { Date = date, Total = total, StandardTotal = standardTotal, DxTotal = dxTotal };

    // ---------- mapper tests ----------

    [Theory]
    [InlineData(ChartType.Standard, "standard")]
    [InlineData(ChartType.Dx, "dx")]
    [InlineData(ChartType.Utage, "utage")]
    public void TypeToApiString_maps_all_chart_types(ChartType type, string expected)
        => Assert.Equal(expected, LxnsMapper.TypeToApiString(type));

    [Fact]
    public void MapRatingTrend_sorts_by_date_ascending_and_preserves_fields()
    {
        var mapped = LxnsMapper.MapRatingTrend(new[]
        {
            TrendPoint("2026-12-19", 14162, 9949, 4213),
            TrendPoint("2026-12-17", 14000, 9800, 4200),
            TrendPoint("2026-12-18", 14100, 9900, 4200),
        });

        Assert.Equal(new[] { "2026-12-17", "2026-12-18", "2026-12-19" }, mapped.Select(p => p.Date).ToArray());
        Assert.Equal(new RatingTrendPoint("2026-12-19", 14162, 9949, 4213), mapped[2]);
        Assert.Equal(14000, mapped[0].Total);
        Assert.Equal(9800, mapped[0].StandardTotal);
        Assert.Equal(4200, mapped[0].DxTotal);
    }

    [Fact]
    public void MapRatingTrend_handles_single_empty_null_and_unparseable_dates()
    {
        var single = LxnsMapper.MapRatingTrend(new[] { TrendPoint("2026-12-19", 1, 2, 3) });
        Assert.Equal("2026-12-19", Assert.Single(single).Date);

        Assert.Empty(LxnsMapper.MapRatingTrend(Array.Empty<LxnsRatingTrendPoint>()));
        Assert.Empty(LxnsMapper.MapRatingTrend(null));

        var weird = LxnsMapper.MapRatingTrend(new[]
        {
            TrendPoint("not-a-date", 1, 1, 0),
            TrendPoint("2026-12-19", 2, 1, 1),
            TrendPoint("also-not-a-date", 3, 2, 1),
        });
        Assert.Equal(new[] { "2026-12-19", "also-not-a-date", "not-a-date" }, weird.Select(p => p.Date).ToArray());
    }

    [Fact]
    public void MapUploadHeatmap_sorts_dates_ascending_and_keeps_counts()
    {
        var heatmap = new Dictionary<string, int>
        {
            ["2026-01-03"] = 56,
            ["2025-07-29"] = 671,
            ["2025-08-04"] = 39,
            ["   "] = 9,
        };

        var mapped = LxnsMapper.MapUploadHeatmap(heatmap);

        Assert.Equal(new[] { "2025-07-29", "2025-08-04", "2026-01-03" }, mapped.Select(d => d.Date).ToArray());
        Assert.Equal(new[] { 671, 39, 56 }, mapped.Select(d => d.Count).ToArray());
        Assert.Empty(LxnsMapper.MapUploadHeatmap(new Dictionary<string, int>()));
        Assert.Empty(LxnsMapper.MapUploadHeatmap(null));
    }

    [Fact]
    public void MapHistory_maps_scores_and_orders_oldest_to_newest_using_played_at_precedence()
    {
        var newest = WithTimes(1, achievements: 100.5, dxRating: 300.9, playTime: "2026-12-19T07:55:00Z", uploadTime: "2026-12-19T10:23:31Z");
        var uploadOnly = WithTimes(2, achievements: 99.5, dxRating: 250.2, uploadTime: "2026-12-18T12:00:00Z", lastPlayedTime: "2026-12-17T00:00:00Z");
        var lastOnly = WithTimes(3, achievements: 98.0, dxRating: 200.8, fc: "fc", lastPlayedTime: "2026-12-17T08:00:00Z");
        var noTime = WithTimes(4, achievements: 97.0, dxRating: 150.1, fc: null, fs: null);

        // API order is newest first; the output must be oldest -> newest.
        var history = LxnsMapper.MapHistory(new[] { newest, uploadOnly, lastOnly, noTime }, TestData.FullCatalog);

        Assert.Equal(new[] { 4, 3, 2, 1 }, history.Select(h => h.Chart.SongId).ToArray());
        Assert.Equal(DateTimeOffset.MinValue, history[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 8, 0, 0, TimeSpan.Zero), history[1].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero), history[2].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 55, 0, TimeSpan.Zero), history[3].PlayedAt);

        var chart = history[3].Chart;
        Assert.Equal("Song 1", chart.Title);
        Assert.Equal("Artist 1", chart.Artist);
        Assert.Equal("13+", chart.Level);
        Assert.Equal(13.7, chart.Constant);
        Assert.Equal(300, chart.DxRating);
        Assert.Equal(100.5, chart.Achievements);
        Assert.Equal(FcType.ApPlus, chart.Fc);
        Assert.Equal(FsType.FdxPlus, chart.Fs);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/1.png", chart.CoverUrl);
        Assert.True(chart.MetricsAvailable);
        Assert.Equal(FcType.None, history[0].Chart.Fc);
        Assert.Equal(FsType.None, history[0].Chart.Fs);
        Assert.Equal(150, history[0].Chart.DxRating);
    }

    [Fact]
    public void MapHistory_handles_empty_and_null_inputs()
    {
        Assert.Empty(LxnsMapper.MapHistory(Array.Empty<LxnsScore>(), TestData.FullCatalog));
        Assert.Empty(LxnsMapper.MapHistory(null, TestData.FullCatalog));
    }

    // ---------- selections ----------

    [Fact]
    public void Selections_are_mapped_as_detailed_scores_sorted_descending_and_kept_out_of_other_lists()
    {
        var bests = TestData.Bests(
            new[] { TestData.Score(1, dxRating: 330, fc: "app") },
            new[] { TestData.Score(2, "standard", dxRating: 300, fc: "fc") });
        bests.DxSelections = new List<LxnsScore>
        {
            TestData.Score(11, dxRating: 280.5, fc: "fc", fs: "fsd", dxScore: 1500, dxStar: 2, achievements: 99.5),
            TestData.Score(12, dxRating: 300.2, fc: null),
        };
        bests.StandardSelections = new List<LxnsScore>
        {
            TestData.Score(13, "standard", dxRating: 260.9, fc: "fcp"),
            TestData.Score(14, "standard", dxRating: 275.1, fc: "app"),
            TestData.Score(15, "dx", dxRating: 270.3, fc: "fc"),
        };

        var snapshot = Build(bests: FetchResult<LxnsBestScores>.Ok(bests));

        var dxSelections = snapshot.DxSelections!;
        Assert.Equal(new[] { 12, 11 }, dxSelections.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 300, 280 }, dxSelections.Select(s => s.DxRating).ToArray());

        var detailed = dxSelections[1];
        Assert.Equal("Song 11", detailed.Title);
        Assert.Equal("Artist 11", detailed.Artist);
        Assert.Equal(ChartType.Dx, detailed.Type);
        Assert.Equal(ChartDifficulty.Master, detailed.Difficulty);
        Assert.Equal("13+", detailed.Level);
        Assert.Equal(13.7, detailed.Constant);
        Assert.Equal(99.5, detailed.Achievements);
        Assert.Equal(1500, detailed.DxScore);
        Assert.Equal(2, detailed.DxStar);
        Assert.Equal(FcType.Fc, detailed.Fc);
        Assert.Equal(FsType.Fdx, detailed.Fs);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/11.png", detailed.CoverUrl);
        Assert.True(detailed.MetricsAvailable);
        Assert.Equal(FcType.None, dxSelections[0].Fc);
        Assert.True(dxSelections[0].MetricsAvailable);

        var standardSelections = snapshot.StandardSelections!;
        Assert.Equal(new[] { 14, 15, 13 }, standardSelections.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 275, 270, 260 }, standardSelections.Select(s => s.DxRating).ToArray());
        Assert.Equal(ChartType.Dx, standardSelections[1].Type);
        Assert.Equal(FcType.ApPlus, standardSelections[0].Fc);
        Assert.Equal(FcType.FcPlus, standardSelections[2].Fc);
        Assert.All(standardSelections, s => Assert.True(s.MetricsAvailable));

        // Selections are separate widget data: they do not alter the B50/AP/FC/Search lists.
        Assert.Equal(new[] { 1 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1, 2 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1, 2 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("Selection", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Selections_are_empty_lists_when_bests_fails_or_has_no_selections()
    {
        var failed = Build(bests: FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.NotFound));
        Assert.NotNull(failed.DxSelections);
        Assert.NotNull(failed.StandardSelections);
        Assert.Empty(failed.DxSelections!);
        Assert.Empty(failed.StandardSelections!);
        Assert.Contains(failed.Warnings, w => w.Contains("最佳成绩（B50）接口暂不可用"));

        var noSelections = Build(bests: FetchResult<LxnsBestScores>.Ok(new LxnsBestScores()));
        Assert.NotNull(noSelections.DxSelections);
        Assert.NotNull(noSelections.StandardSelections);
        Assert.Empty(noSelections.DxSelections!);
        Assert.Empty(noSelections.StandardSelections!);
    }

    // ---------- trend / heatmap ----------

    [Fact]
    public void Rating_trend_and_heatmap_are_mapped_sorted_and_exposed_on_the_snapshot()
    {
        var trend = FetchResult<List<LxnsRatingTrendPoint>>.Ok(new List<LxnsRatingTrendPoint>
        {
            TrendPoint("2026-12-19", 14162, 9949, 4213),
            TrendPoint("2026-12-17", 14000, 9800, 4200),
        });
        var heatmap = FetchResult<Dictionary<string, int>>.Ok(new Dictionary<string, int>
        {
            ["2026-01-03"] = 56,
            ["2025-07-29"] = 671,
            ["2025-08-04"] = 39,
        });

        var snapshot = Build(trend: trend, heatmap: heatmap);

        Assert.NotNull(snapshot.RatingTrend);
        Assert.Equal(new[] { "2026-12-17", "2026-12-19" }, snapshot.RatingTrend!.Select(p => p.Date).ToArray());
        Assert.Equal(14162, snapshot.RatingTrend[1].Total);
        Assert.Equal(9949, snapshot.RatingTrend[1].StandardTotal);
        Assert.Equal(4213, snapshot.RatingTrend[1].DxTotal);
        Assert.NotNull(snapshot.UploadHeatmap);
        Assert.Equal(new[] { "2025-07-29", "2025-08-04", "2026-01-03" }, snapshot.UploadHeatmap!.Select(d => d.Date).ToArray());
        Assert.Equal(new[] { 671, 39, 56 }, snapshot.UploadHeatmap.Select(d => d.Count).ToArray());
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("趋势") || w.Contains("热力图"));
    }

    [Fact]
    public void Rating_trend_and_heatmap_success_with_empty_data_are_empty_lists_without_warnings()
    {
        var snapshot = Build(
            trend: FetchResult<List<LxnsRatingTrendPoint>>.Ok(new List<LxnsRatingTrendPoint>()),
            heatmap: FetchResult<Dictionary<string, int>>.Ok(new Dictionary<string, int>()));

        Assert.NotNull(snapshot.RatingTrend);
        Assert.Empty(snapshot.RatingTrend!);
        Assert.NotNull(snapshot.UploadHeatmap);
        Assert.Empty(snapshot.UploadHeatmap!);
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("趋势") || w.Contains("热力图"));
    }

    [Fact]
    public void Rating_trend_and_heatmap_failures_degrade_to_empty_lists_with_permission_or_generic_warnings()
    {
        var notFound = Build(
            trend: FetchResult<List<LxnsRatingTrendPoint>>.Failed(UpstreamFailureKind.NotFound),
            heatmap: FetchResult<Dictionary<string, int>>.Failed(UpstreamFailureKind.Timeout));

        Assert.NotNull(notFound.RatingTrend);
        Assert.Empty(notFound.RatingTrend!);
        Assert.NotNull(notFound.UploadHeatmap);
        Assert.Empty(notFound.UploadHeatmap!);
        Assert.Contains(notFound.Warnings, w => w.Contains("Rating 趋势暂不可用"));
        Assert.Contains(notFound.Warnings, w => w.Contains("上传热力图暂不可用"));
        Assert.DoesNotContain(notFound.Warnings, w => w.Contains("历史读取授权"));
        Assert.Equal("理论值", notFound.Player.Name);
        Assert.Equal(TestData.FetchedAt, notFound.FetchedAt);

        var forbidden = Build(
            trend: FetchResult<List<LxnsRatingTrendPoint>>.Failed(UpstreamFailureKind.Forbidden),
            heatmap: FetchResult<Dictionary<string, int>>.Failed(UpstreamFailureKind.Forbidden));

        Assert.Empty(forbidden.RatingTrend!);
        Assert.Empty(forbidden.UploadHeatmap!);
        Assert.Contains(forbidden.Warnings, w => w == "Rating 趋势需要玩家开启历史读取授权");
        Assert.Contains(forbidden.Warnings, w => w == "上传热力图需要玩家开启历史读取授权");
    }

    // ---------- featured chart / history ----------

    [Fact]
    public void Featured_chart_prefers_the_first_recent_play_even_when_its_rating_is_lower_than_best15()
    {
        var recents = FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>
        {
            WithTimes(21, "dx", levelIndex: 0, achievements: 101, dxRating: 23.5, fc: "app", fs: "sync", playTime: "2026-12-19T07:55:00Z", uploadTime: "2026-12-19T10:23:31Z"),
            WithTimes(22, "standard", levelIndex: 3, achievements: 99, dxRating: 200),
        });
        var bests = FetchResult<LxnsBestScores>.Ok(TestData.Bests(new[] { TestData.Score(1, dxRating: 339.68) }, Array.Empty<LxnsScore>()));
        var history = FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>
        {
            WithTimes(21, "dx", levelIndex: 0, achievements: 101, dxRating: 23.5, fc: "app", fs: "sync", playTime: "2026-12-19T07:55:00Z"),
        });

        var snapshot = Build(bests: bests, recents: recents, history: history);

        var progress = snapshot.FeaturedSongProgress;
        Assert.NotNull(progress);
        Assert.Equal(21, progress!.Chart.SongId);
        Assert.Equal(ChartType.Dx, progress.Chart.Type);
        Assert.Equal(ChartDifficulty.Basic, progress.Chart.Difficulty);
        Assert.Equal("Song 21", progress.Chart.Title);
        Assert.Equal(23, progress.Chart.DxRating);
        Assert.Equal(101, progress.Chart.Achievements);
        var played = Assert.Single(progress.History);
        Assert.Equal(21, played.Chart.SongId);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 55, 0, TimeSpan.Zero), played.PlayedAt);
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("单曲历史"));
    }

    [Fact]
    public void Featured_chart_falls_back_to_the_top_best15_chart_when_recents_are_empty_or_unavailable()
    {
        var bests = FetchResult<LxnsBestScores>.Ok(TestData.Bests(
            new[] { TestData.Score(1, dxRating: 300.5), TestData.Score(2, dxRating: 330.2, levelIndex: 4) },
            new[] { TestData.Score(3, "standard", dxRating: 350.1) }));

        foreach (var recents in new[]
                 {
                     FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>()),
                     FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
                 })
        {
            var snapshot = Build(bests: bests, recents: recents, history: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>()));

            var progress = snapshot.FeaturedSongProgress;
            Assert.NotNull(progress);
            Assert.Equal(2, progress!.Chart.SongId);
            Assert.Equal(ChartType.Dx, progress.Chart.Type);
            Assert.Equal(ChartDifficulty.ReMaster, progress.Chart.Difficulty);
            Assert.Equal(330, progress.Chart.DxRating);
            Assert.Empty(progress.History);
        }
    }

    [Fact]
    public void Featured_song_progress_is_null_when_there_is_no_recent_play_and_no_best15()
    {
        var history = FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore> { TestData.Score(1) });

        var noData = Build(
            bests: FetchResult<LxnsBestScores>.Ok(new LxnsBestScores()),
            recents: FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            history: history);
        Assert.Null(noData.FeaturedSongProgress);
        Assert.DoesNotContain(noData.Warnings, w => w.Contains("单曲历史"));

        var failedBests = Build(
            bests: FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.Forbidden),
            recents: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>()),
            history: FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound));
        Assert.Null(failedBests.FeaturedSongProgress);
        Assert.DoesNotContain(failedBests.Warnings, w => w.Contains("单曲历史"));
    }

    [Fact]
    public void History_is_attached_oldest_to_newest_to_the_featured_chart()
    {
        var recents = FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>
        {
            WithTimes(21, "dx", levelIndex: 2, achievements: 99.5, dxRating: 250.9, fc: "fc", fs: "fsd", playTime: "2026-12-19T07:55:00Z", uploadTime: "2026-12-19T10:23:31Z"),
        });
        var history = FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>
        {
            WithTimes(21, "dx", levelIndex: 2, achievements: 100.5, dxRating: 300.7, fc: "app", playTime: "2026-12-19T08:00:00Z", uploadTime: "2026-12-19T09:00:00Z"),
            WithTimes(21, "dx", levelIndex: 2, achievements: 98.0, dxRating: 220.3, fc: "fc", playTime: "2026-12-18T08:00:00Z"),
            WithTimes(21, "dx", levelIndex: 2, achievements: 97.0, dxRating: 200.1, fc: "fc"),
        });

        var snapshot = Build(recents: recents, history: history);

        var progress = snapshot.FeaturedSongProgress;
        Assert.NotNull(progress);
        Assert.Equal(21, progress!.Chart.SongId);
        Assert.Equal(99.5, progress.Chart.Achievements);
        Assert.Equal(250, progress.Chart.DxRating);
        Assert.Equal(ChartDifficulty.Expert, progress.Chart.Difficulty);
        Assert.Equal(3, progress.History.Count);
        Assert.Equal(new[] { 97.0, 98.0, 100.5 }, progress.History.Select(h => h.Chart.Achievements).ToArray());
        Assert.Equal(new[] { 200, 220, 300 }, progress.History.Select(h => h.Chart.DxRating).ToArray());
        Assert.Equal(DateTimeOffset.MinValue, progress.History[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 8, 0, 0, TimeSpan.Zero), progress.History[1].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero), progress.History[2].PlayedAt);
        Assert.All(progress.History, h =>
        {
            Assert.Equal(21, h.Chart.SongId);
            Assert.Equal("Song 21", h.Chart.Title);
            Assert.Equal(13.7, h.Chart.Constant);
            Assert.True(h.Chart.MetricsAvailable);
        });
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("单曲历史"));
    }

    [Fact]
    public void History_failure_keeps_the_featured_chart_with_empty_history_and_a_warning()
    {
        var recents = FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore> { WithTimes(21) });

        var notFound = Build(recents: recents, history: FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound));
        Assert.NotNull(notFound.FeaturedSongProgress);
        Assert.Equal(21, notFound.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(notFound.FeaturedSongProgress.History);
        Assert.Contains(notFound.Warnings, w => w == "单曲历史暂不可用");

        var forbidden = Build(recents: recents, history: FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.Forbidden));
        Assert.NotNull(forbidden.FeaturedSongProgress);
        Assert.Equal(21, forbidden.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(forbidden.FeaturedSongProgress.History);
        Assert.Contains(forbidden.Warnings, w => w == "单曲历史需要玩家开启历史与成绩读取授权");

        var emptySuccess = Build(recents: recents, history: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>()));
        Assert.NotNull(emptySuccess.FeaturedSongProgress);
        Assert.Empty(emptySuccess.FeaturedSongProgress!.History);
        Assert.DoesNotContain(emptySuccess.Warnings, w => w.Contains("单曲历史"));
    }

    [Fact]
    public void ChooseFeaturedChart_matches_the_builder_choice()
    {
        var catalog = TestData.FullCatalog;
        var recents = FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore> { TestData.Score(21), TestData.Score(22) });
        var bests = FetchResult<LxnsBestScores>.Ok(TestData.Bests(new[] { TestData.Score(1, dxRating: 330) }, Array.Empty<LxnsScore>()));

        var chosen = SnapshotBuilder.ChooseFeaturedChart(recents, bests, catalog);
        Assert.NotNull(chosen);
        Assert.Equal(21, chosen!.SongId);

        var fromBest = SnapshotBuilder.ChooseFeaturedChart(
            FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            bests,
            catalog);
        Assert.NotNull(fromBest);
        Assert.Equal(1, fromBest!.SongId);

        Assert.Null(SnapshotBuilder.ChooseFeaturedChart(
            FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<LxnsBestScores>.Ok(new LxnsBestScores()),
            catalog));
    }
}
