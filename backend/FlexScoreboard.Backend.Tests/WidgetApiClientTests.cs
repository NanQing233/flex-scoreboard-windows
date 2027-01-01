using System.Net;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.Tests;

public class WidgetApiClientTests
{
    private const string TestKey = "dummy-test-key-not-real";
    private const string Fc = "888888888888888";

    private static LxnsApiClient Create(StubHttpHandler handler, CapturingLogger<LxnsApiClient>? logger = null)
        => new(TestKey, "https://maimai.lxns.net", logger, handler);

    [Fact]
    public async Task Bests_request_parses_dx_and_standard_selections_with_snake_case_fields()
    {
        const string json = """
            {"success":true,"code":200,"message":"","data":{"standard_total":9949,"dx_total":4213,"standard":[],"dx":[],"standard_selections":[{"id":1687,"song_name":"MarbleBlue.","level":"12+","level_index":2,"achievements":100.1603,"fc":"fcp","fs":"sync","dx_score":1798,"dx_star":1,"dx_rating":279.08665992,"rate":"sss","type":"dx","upload_time":"2026-01-03T10:38:59Z","last_played_time":"2025-08-04T08:07:00Z"}],"dx_selections":[{"id":1869,"song_name":"ホラフキパペット","level":"13+","level_index":3,"achievements":98.8232,"fc":null,"fs":null,"dx_score":1970,"dx_star":1,"dx_rating":272.83109056,"rate":"sp","type":"dx","upload_time":"2026-12-19T10:23:34Z"}]}}
            """;
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        using var client = Create(handler);

        var bests = await client.GetBestsAsync(Fc, CancellationToken.None);

        var dx = Assert.Single(bests.DxSelections);
        Assert.Equal(1869, dx.Id);
        Assert.Equal("ホラフキパペット", dx.SongName);
        Assert.Equal("13+", dx.Level);
        Assert.Equal(3, dx.LevelIndex);
        Assert.Equal(98.8232, dx.Achievements, 6);
        Assert.Null(dx.Fc);
        Assert.Null(dx.Fs);
        Assert.Equal(1970, dx.DxScore);
        Assert.Equal(1, dx.DxStar);
        Assert.Equal(272.83109056, dx.DxRating, 6);
        Assert.Equal("dx", dx.Type);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 10, 23, 34, TimeSpan.Zero), TimeParser.Parse(dx.UploadTime));

        var standard = Assert.Single(bests.StandardSelections);
        Assert.Equal(1687, standard.Id);
        Assert.Equal("MarbleBlue.", standard.SongName);
        Assert.Equal(2, standard.LevelIndex);
        Assert.Equal(100.1603, standard.Achievements, 6);
        Assert.Equal("fcp", standard.Fc);
        Assert.Equal("sync", standard.Fs);
        Assert.Equal(1798, standard.DxScore);
        Assert.Equal(1, standard.DxStar);
        Assert.Equal(279.08665992, standard.DxRating, 6);
        Assert.Equal("dx", standard.Type);
        Assert.Equal(new DateTimeOffset(2026, 1, 3, 10, 38, 59, TimeSpan.Zero), TimeParser.Parse(standard.UploadTime));
        Assert.Equal(new DateTimeOffset(2025, 8, 4, 8, 7, 0, TimeSpan.Zero), TimeParser.Parse(standard.LastPlayedTime));
        Assert.Equal(9949, bests.StandardTotal);
        Assert.Equal(4213, bests.DxTotal);
    }

    [Theory]
    [InlineData("{\"success\":true,\"code\":200,\"data\":{\"standard_total\":1,\"dx_total\":1,\"standard\":[],\"dx\":[]}}")]
    [InlineData("{\"success\":true,\"code\":200,\"data\":{\"standard_total\":1,\"dx_total\":1,\"standard\":[],\"dx\":[],\"dx_selections\":null,\"standard_selections\":null}}")]
    public async Task Bests_missing_or_null_selections_become_empty_lists(string json)
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        using var client = Create(handler);

        var bests = await client.GetBestsAsync(Fc, CancellationToken.None);

        Assert.NotNull(bests.DxSelections);
        Assert.NotNull(bests.StandardSelections);
        Assert.Empty(bests.DxSelections);
        Assert.Empty(bests.StandardSelections);
    }

    [Fact]
    public async Task Trend_request_parses_points_and_supports_optional_version_query()
    {
        const string json = """
            {"success":true,"code":200,"message":"","data":[{"total":14162,"standard_total":9949,"dx_total":4213,"date":"2026-12-19"},{"total":14000,"standard_total":9800,"dx_total":4200,"date":"2026-12-18"}]}
            """;
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        using var client = Create(handler);

        var points = await client.GetRatingTrendAsync(Fc, null, CancellationToken.None);
        var versioned = await client.GetRatingTrendAsync(Fc, "  2025  ", CancellationToken.None);
        var blankVersion = await client.GetRatingTrendAsync(Fc, "   ", CancellationToken.None);

        Assert.Equal(2, points.Count);
        Assert.Equal(14162, points[0].Total);
        Assert.Equal(9949, points[0].StandardTotal);
        Assert.Equal(4213, points[0].DxTotal);
        Assert.Equal("2026-12-19", points[0].Date);
        Assert.Equal("2026-12-18", points[1].Date);
        Assert.Equal(2, versioned.Count);
        Assert.Equal(2, blankVersion.Count);

        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/888888888888888/trend", handler.Requests[0].Url);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/888888888888888/trend?version=2025", handler.Requests[1].Url);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/888888888888888/trend", handler.Requests[2].Url);
        Assert.All(handler.Requests, request =>
        {
            Assert.Equal("GET", request.Method);
            Assert.Equal(new[] { TestKey }, request.AuthorizationValues);
        });
    }

    [Fact]
    public async Task Trend_empty_array_is_success_with_empty_list_and_404_maps_to_not_found()
    {
        var emptyHandler = new StubHttpHandler(_ => StubHttpHandler.Ok("{\"success\":true,\"code\":200,\"data\":[]}"));
        using (var client = Create(emptyHandler))
        {
            Assert.Empty(await client.GetRatingTrendAsync(Fc, null, CancellationToken.None));
        }

        var missingHandler = new StubHttpHandler(_ => StubHttpHandler.Json(HttpStatusCode.NotFound, "{\"success\":false,\"code\":404,\"message\":\"not found\"}"));
        using (var client = Create(missingHandler))
        {
            var exception = await Assert.ThrowsAsync<UpstreamException>(() => client.GetRatingTrendAsync(Fc, null, CancellationToken.None));
            Assert.Equal(UpstreamFailureKind.NotFound, exception.Kind);
            Assert.Equal(404, exception.StatusCode);
        }
    }

    [Fact]
    public async Task Heatmap_request_parses_date_count_object_and_logs_safely()
    {
        const string json = """
            {"success":true,"code":200,"message":"","data":{"2025-07-29":671,"2026-12-19":189,"2025-08-04":39}}
            """;
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        var logger = new CapturingLogger<LxnsApiClient>();
        using var client = Create(handler, logger);

        var heatmap = await client.GetUploadHeatmapAsync(Fc, CancellationToken.None);

        Assert.Equal(3, heatmap.Count);
        Assert.Equal(671, heatmap["2025-07-29"]);
        Assert.Equal(39, heatmap["2025-08-04"]);
        Assert.Equal(189, heatmap["2026-12-19"]);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/888888888888888/heatmap", request.Url);
        Assert.Equal(new[] { TestKey }, request.AuthorizationValues);
        Assert.Contains("heatmap", logger.AllText);
        Assert.Contains("200", logger.AllText);
        Assert.DoesNotContain(Fc, logger.AllText);
        Assert.DoesNotContain(TestKey, logger.AllText);
        Assert.DoesNotContain("maimai.lxns.net", logger.AllText);
        Assert.DoesNotContain("/api/", logger.AllText);
    }

    [Fact]
    public async Task Heatmap_empty_object_is_success_with_empty_dictionary()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok("{\"success\":true,\"code\":200,\"data\":{}}"));
        using var client = Create(handler);

        var heatmap = await client.GetUploadHeatmapAsync(Fc, CancellationToken.None);

        Assert.Empty(heatmap);
    }

    [Fact]
    public async Task History_request_builds_song_query_and_parses_scores()
    {
        const string json = """
            {"success":true,"code":200,"message":"","data":[{"id":1911,"song_name":"Overdose","level":"1","level_index":0,"achievements":101,"fc":"app","fs":"sync","dx_score":293,"dx_star":3,"dx_rating":23.512,"rate":"sssp","type":"dx","play_time":"2026-12-19T07:55:00Z","upload_time":"2026-12-19T10:23:31Z"}]}
            """;
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        using var client = Create(handler);

        var history = await client.GetScoreHistoryAsync(Fc, 1911, "dx", 0, CancellationToken.None);
        var utage = await client.GetScoreHistoryAsync(Fc, 100018, "utage", 4, CancellationToken.None);

        var score = Assert.Single(history);
        Assert.Equal(1911, score.Id);
        Assert.Equal("Overdose", score.SongName);
        Assert.Equal("1", score.Level);
        Assert.Equal(0, score.LevelIndex);
        Assert.Equal(101, score.Achievements);
        Assert.Equal("app", score.Fc);
        Assert.Equal("sync", score.Fs);
        Assert.Equal(293, score.DxScore);
        Assert.Equal(3, score.DxStar);
        Assert.Equal(23.512, score.DxRating, 6);
        Assert.Equal("dx", score.Type);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 55, 0, TimeSpan.Zero), TimeParser.Parse(score.PlayTime));
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 10, 23, 31, TimeSpan.Zero), TimeParser.Parse(score.UploadTime));
        Assert.Single(utage);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/888888888888888/score/history?song_id=1911&song_type=dx&level_index=0", handler.Requests[0].Url);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/888888888888888/score/history?song_id=100018&song_type=utage&level_index=4", handler.Requests[1].Url);
        Assert.All(handler.Requests, request =>
        {
            Assert.Equal("GET", request.Method);
            Assert.Equal(new[] { TestKey }, request.AuthorizationValues);
        });
    }

    [Fact]
    public async Task New_widget_endpoints_404_map_to_not_found_without_leaking_raw_text()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(
            HttpStatusCode.NotFound,
            "{\"success\":false,\"code\":404,\"message\":\"raw-history-message-should-not-leak\"}"));
        using var client = Create(handler);

        var trend = await Assert.ThrowsAsync<UpstreamException>(() => client.GetRatingTrendAsync(Fc, null, CancellationToken.None));
        var heatmap = await Assert.ThrowsAsync<UpstreamException>(() => client.GetUploadHeatmapAsync(Fc, CancellationToken.None));
        var history = await Assert.ThrowsAsync<UpstreamException>(() => client.GetScoreHistoryAsync(Fc, 1911, "dx", 0, CancellationToken.None));

        Assert.All(new[] { trend, heatmap, history }, exception =>
        {
            Assert.Equal(UpstreamFailureKind.NotFound, exception.Kind);
            Assert.Equal(404, exception.StatusCode);
            Assert.DoesNotContain("raw-history-message", exception.ToString());
            Assert.DoesNotContain(TestKey, exception.ToString());
        });
        Assert.Equal(
            new[]
            {
                "https://maimai.lxns.net/api/v0/maimai/player/888888888888888/trend",
                "https://maimai.lxns.net/api/v0/maimai/player/888888888888888/heatmap",
                "https://maimai.lxns.net/api/v0/maimai/player/888888888888888/score/history?song_id=1911&song_type=dx&level_index=0",
            },
            handler.Requests.Select(r => r.Url).ToArray());
    }
}
