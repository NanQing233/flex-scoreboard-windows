using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class WidgetServiceTests
{
    private static (SnapshotService Service, FakeLxnsApi Api, MutableTimeProvider Time, CapturingLogger<SnapshotService> Log) CreateService(
        IMetadataSource? metadataSource = null)
    {
        var api = new FakeLxnsApi();
        var time = new MutableTimeProvider(TestData.FetchedAt);
        var metadata = new MetadataProvider(metadataSource ?? FakeMetadataSource.Returning(TestData.FullCatalog), MetadataProvider.DefaultTtl, time);
        var log = new CapturingLogger<SnapshotService>();
        return (new SnapshotService(api, metadata, log, time), api, time, log);
    }

    private static LxnsScore Timed(
        int id,
        string type = "dx",
        int levelIndex = 3,
        double achievements = 100.5,
        double dxRating = 300.0,
        string? fc = "app",
        string? fs = "fsdp",
        string? playTime = null,
        string? uploadTime = null)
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

        return score;
    }

    [Theory]
    [InlineData("dx", 0, "dx", 0, ChartType.Dx, ChartDifficulty.Basic)]
    [InlineData("standard", 3, "standard", 3, ChartType.Standard, ChartDifficulty.Master)]
    [InlineData("utage", 1, "utage", 1, ChartType.Utage, ChartDifficulty.Advanced)]
    public async Task History_request_uses_the_featured_recent_charts_type_and_level_index(
        string type,
        int levelIndex,
        string expectedType,
        int expectedLevel,
        ChartType expectedChartType,
        ChartDifficulty expectedDifficulty)
    {
        var (service, api, _, _) = CreateService();
        api.Recents = (_, _) => Task.FromResult(new List<LxnsScore>
        {
            Timed(1911, type, levelIndex, playTime: "2026-12-19T07:55:00Z"),
        });

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Contains($"score_history:888888888888888:1911:{expectedType}:{expectedLevel}", api.Calls);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(1911, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal(expectedChartType, snapshot.FeaturedSongProgress.Chart.Type);
        Assert.Equal(expectedDifficulty, snapshot.FeaturedSongProgress.Chart.Difficulty);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
    }

    [Fact]
    public async Task History_request_falls_back_to_the_top_best15_chart_when_recents_are_empty()
    {
        var (service, api, _, _) = CreateService();
        api.Recents = (_, _) => Task.FromResult(new List<LxnsScore>());
        api.Bests = (_, _) => Task.FromResult(TestData.Bests(
            new[] { TestData.Score(1, dxRating: 300.5), TestData.Score(2, dxRating: 330.2, levelIndex: 4) },
            Array.Empty<LxnsScore>()));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Contains("score_history:888888888888888:2:dx:4", api.Calls);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(2, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal(ChartDifficulty.ReMaster, snapshot.FeaturedSongProgress.Chart.Difficulty);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
    }

    [Fact]
    public async Task No_featured_chart_skips_the_history_request_and_returns_null_progress()
    {
        var (service, api, _, _) = CreateService();
        api.Bests = (_, _) => Task.FromResult(new LxnsBestScores());
        api.Recents = (_, _) => Task.FromException<List<LxnsScore>>(new UpstreamException(UpstreamFailureKind.NotFound, 404));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Null(snapshot.FeaturedSongProgress);
        Assert.DoesNotContain(api.Calls, call => call.StartsWith("score_history", StringComparison.Ordinal));
        Assert.Contains("trend:888888888888888", api.Calls);
        Assert.Contains("heatmap:888888888888888", api.Calls);
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("单曲历史"));
    }

    [Fact]
    public async Task Trend_heatmap_and_history_failures_degrade_with_warnings_and_keep_the_snapshot()
    {
        var (service, api, _, log) = CreateService();
        api.Recents = (_, _) => Task.FromResult(new List<LxnsScore> { Timed(21, dxRating: 200) });
        api.Trend = (_, _, _) => Task.FromException<List<LxnsRatingTrendPoint>>(new UpstreamException(UpstreamFailureKind.Forbidden, 403));
        api.Heatmap = (_, _) => Task.FromException<Dictionary<string, int>>(new UpstreamException(UpstreamFailureKind.Timeout, null));
        api.History = (_, _, _, _, _) => Task.FromException<List<LxnsScore>>(new UpstreamException(UpstreamFailureKind.NotFound, 404));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Equal(15, snapshot.Best15.Count);
        Assert.Equal(35, snapshot.Best35.Count);
        Assert.NotNull(snapshot.RatingTrend);
        Assert.Empty(snapshot.RatingTrend!);
        Assert.NotNull(snapshot.UploadHeatmap);
        Assert.Empty(snapshot.UploadHeatmap!);
        Assert.NotNull(snapshot.DxSelections);
        Assert.Empty(snapshot.DxSelections!);
        Assert.NotNull(snapshot.StandardSelections);
        Assert.Empty(snapshot.StandardSelections!);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(21, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
        Assert.Contains(snapshot.Warnings, w => w == "Rating 趋势需要玩家开启历史读取授权");
        Assert.Contains(snapshot.Warnings, w => w == "上传热力图暂不可用");
        Assert.Contains(snapshot.Warnings, w => w == "单曲历史暂不可用");
        Assert.Contains("Snapshot lookup succeeded", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Theory]
    [InlineData(UpstreamFailureKind.Forbidden, "单曲历史需要玩家开启历史与成绩读取授权")]
    [InlineData(UpstreamFailureKind.NotFound, "单曲历史暂不可用")]
    [InlineData(UpstreamFailureKind.Timeout, "单曲历史暂不可用")]
    [InlineData(UpstreamFailureKind.BadResponse, "单曲历史暂不可用")]
    [InlineData(UpstreamFailureKind.RateLimited, "单曲历史暂不可用")]
    public async Task History_failure_keeps_the_featured_chart_with_empty_history_and_a_warning(
        UpstreamFailureKind kind,
        string expectedWarning)
    {
        var (service, api, _, _) = CreateService();
        api.Recents = (_, _) => Task.FromResult(new List<LxnsScore> { Timed(21) });
        api.History = (_, _, _, _, _) => Task.FromException<List<LxnsScore>>(new UpstreamException(kind, 500));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(21, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
        Assert.Contains(snapshot.Warnings, w => w == expectedWarning);
        Assert.Equal("理论值", snapshot.Player.Name);
    }

    [Fact]
    public async Task Complete_widget_data_yields_zero_warnings_and_all_new_fields()
    {
        var (service, api, _, log) = CreateService();

        var bests = TestData.SampleBests();
        bests.DxSelections = Enumerable.Range(0, 10)
            .Select(i => TestData.Score(201 + i, "dx", dxRating: 260 - i, fc: i % 2 == 0 ? "app" : null))
            .ToList();
        bests.StandardSelections = Enumerable.Range(0, 10)
            .Select(i => TestData.Score(301 + i, "standard", dxRating: 250 - i, fc: i % 3 == 0 ? "fc" : null))
            .ToList();
        api.Bests = (_, _) => Task.FromResult(bests);
        api.ApBests = (_, _) => Task.FromResult(TestData.Bests(
            new[] { TestData.Score(1, dxRating: 339.68, fc: "app") },
            Array.Empty<LxnsScore>()));
        api.Recents = (_, _) => Task.FromResult(new List<LxnsScore>
        {
            Timed(1911, "dx", 0, 101, 23.512, "app", "sync", playTime: "2026-12-19T07:55:00Z", uploadTime: "2026-12-19T10:23:31Z"),
        });
        api.SimpleScores = (_, _) => Task.FromResult(new List<LxnsSimpleScore> { TestData.Simple(1, "dx", fc: "app") });
        api.Trend = (_, version, _) =>
        {
            Assert.Null(version);
            return Task.FromResult(new List<LxnsRatingTrendPoint>
            {
                new() { Total = 14162, StandardTotal = 9949, DxTotal = 4213, Date = "2026-12-19" },
            });
        };
        var heatmap = new Dictionary<string, int>();
        for (var day = 15; day >= 1; day--)
        {
            heatmap[$"2026-01-{day:00}"] = day;
        }

        api.Heatmap = (_, _) => Task.FromResult(heatmap);
        api.History = (_, songId, songType, levelIndex, _) =>
        {
            Assert.Equal(1911, songId);
            Assert.Equal("dx", songType);
            Assert.Equal(0, levelIndex);
            return Task.FromResult(new List<LxnsScore>
            {
                Timed(1911, "dx", 0, 101, 23.512, "app", "sync", playTime: "2026-12-19T07:55:00Z"),
                Timed(1911, "dx", 0, 100.5, 20.1, "app", "sync", playTime: "2026-12-18T07:55:00Z"),
            });
        };

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Empty(snapshot.Warnings);

        Assert.Equal(15, snapshot.Best15.Count);
        Assert.Equal(35, snapshot.Best35.Count);
        Assert.Equal(4921, snapshot.Best15.Sum(s => s.DxRating));
        Assert.Equal(11712, snapshot.Best35.Sum(s => s.DxRating));

        Assert.NotNull(snapshot.DxSelections);
        Assert.Equal(10, snapshot.DxSelections!.Count);
        Assert.Equal(260, snapshot.DxSelections[0].DxRating);
        Assert.Equal(201, snapshot.DxSelections[0].SongId);
        Assert.True(snapshot.DxSelections[0].MetricsAvailable);
        Assert.NotNull(snapshot.StandardSelections);
        Assert.Equal(10, snapshot.StandardSelections!.Count);
        Assert.Equal(250, snapshot.StandardSelections[0].DxRating);
        Assert.Equal(301, snapshot.StandardSelections[0].SongId);
        Assert.Equal(ChartType.Standard, snapshot.StandardSelections[0].Type);

        Assert.NotNull(snapshot.RatingTrend);
        var trend = Assert.Single(snapshot.RatingTrend!);
        Assert.Equal(new RatingTrendPoint("2026-12-19", 14162, 9949, 4213), trend);

        Assert.NotNull(snapshot.UploadHeatmap);
        Assert.Equal(15, snapshot.UploadHeatmap!.Count);
        Assert.Equal("2026-01-01", snapshot.UploadHeatmap[0].Date);
        Assert.Equal(1, snapshot.UploadHeatmap[0].Count);
        Assert.Equal("2026-01-15", snapshot.UploadHeatmap[14].Date);
        Assert.Equal(15, snapshot.UploadHeatmap[14].Count);
        Assert.True(snapshot.UploadHeatmap.Select(d => d.Date).SequenceEqual(snapshot.UploadHeatmap.Select(d => d.Date).OrderBy(d => d, StringComparer.Ordinal)));

        Assert.NotNull(snapshot.FeaturedSongProgress);
        var progress = snapshot.FeaturedSongProgress!;
        Assert.Equal(1911, progress.Chart.SongId);
        Assert.Equal(ChartType.Dx, progress.Chart.Type);
        Assert.Equal(ChartDifficulty.Basic, progress.Chart.Difficulty);
        // Song 1911 is outside the synthetic catalog (songs 1..400), so the raw API title is used.
        Assert.Equal("Raw Song 1911", progress.Chart.Title);
        Assert.Equal(0d, progress.Chart.Constant);
        Assert.Equal(101, progress.Chart.Achievements);
        Assert.Equal(2, progress.History.Count);
        Assert.Equal(100.5, progress.History[0].Chart.Achievements);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 7, 55, 0, TimeSpan.Zero), progress.History[0].PlayedAt);
        Assert.Equal(101, progress.History[1].Chart.Achievements);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 55, 0, TimeSpan.Zero), progress.History[1].PlayedAt);
        Assert.All(progress.History, h => Assert.True(h.Chart.MetricsAvailable));

        Assert.Contains("trend:888888888888888", api.Calls);
        Assert.Contains("heatmap:888888888888888", api.Calls);
        Assert.Contains("score_history:888888888888888:1911:dx:0", api.Calls);

        Assert.Contains("dxSelections=10", log.AllText);
        Assert.Contains("standardSelections=10", log.AllText);
        Assert.Contains("trend=1", log.AllText);
        Assert.Contains("heatmap=15", log.AllText);
        Assert.Contains("history=2", log.AllText);
        Assert.Contains("warnings=0", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Fact]
    public async Task Qq_lookup_uses_the_resolved_friend_code_for_new_endpoints()
    {
        var (service, api, _, log) = CreateService();
        api.PlayerByQq = (_, _) => Task.FromResult(new LxnsPlayer
        {
            Name = "QQ 玩家",
            FriendCode = 777777777777777,
            CourseRank = 1,
            ClassRank = 1,
        });
        api.Recents = (_, _) => Task.FromResult(new List<LxnsScore> { Timed(21) });

        var snapshot = await service.GetSnapshotAsync("qq", "123456789", CancellationToken.None);

        Assert.Equal(777777777777777L, snapshot.Player.FriendCode);
        Assert.Contains("trend:777777777777777", api.Calls);
        Assert.Contains("heatmap:777777777777777", api.Calls);
        Assert.Contains("score_history:777777777777777:21:dx:3", api.Calls);
        Assert.DoesNotContain(api.Calls, call => call.Contains("123456789", StringComparison.Ordinal) && !call.StartsWith("player_qq:", StringComparison.Ordinal));
        Assert.DoesNotContain("123456789", log.AllText);
        Assert.DoesNotContain("777777777777777", log.AllText);
    }

    [Fact]
    public async Task Unexpected_new_endpoint_exceptions_degrade_without_logging_raw_messages()
    {
        var (service, api, _, log) = CreateService();
        api.Recents = (_, _) => Task.FromResult(new List<LxnsScore> { Timed(21) });
        api.Trend = (_, _, _) => Task.FromException<List<LxnsRatingTrendPoint>>(new InvalidOperationException("raw-widget-secret"));
        api.Heatmap = (_, _) => Task.FromException<Dictionary<string, int>>(new InvalidOperationException("raw-widget-secret"));
        api.History = (_, _, _, _, _) => Task.FromException<List<LxnsScore>>(new InvalidOperationException("raw-widget-secret"));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Empty(snapshot.RatingTrend!);
        Assert.Empty(snapshot.UploadHeatmap!);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(21, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
        Assert.Contains(snapshot.Warnings, w => w == "Rating 趋势暂不可用，评分变化无法显示");
        Assert.Contains(snapshot.Warnings, w => w == "上传热力图暂不可用");
        Assert.Contains(snapshot.Warnings, w => w == "单曲历史暂不可用");
        Assert.DoesNotContain("raw-widget-secret", log.AllText);
        Assert.Contains("InvalidOperationException", log.AllText);
        Assert.Contains("Snapshot lookup succeeded", log.AllText);
    }
}
