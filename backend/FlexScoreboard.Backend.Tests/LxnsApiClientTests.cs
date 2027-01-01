using System.Net;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.Tests;

public class LxnsApiClientTests
{
    private const string TestKey = "dummy-test-key-not-real";
    private const string FriendCode = "888888888888888";

    private const string PlayerJson = """
        {"success":true,"code":200,"message":"","data":{"name":"理论值","rating":16633,"friend_code":888888888888888,"course_rank":23,"class_rank":25,"star":0,"trophy":{"id":-1,"name":"理论值","genre":"","color":"Rainbow"},"icon":{"id":1,"name":"","genre":""},"upload_time":"2026-12-19T09:57:59Z"}}
        """;

    private const string BestsJson = """
        {"success":true,"code":200,"message":"","data":{"standard_total":11712,"dx_total":4921,"standard":[{"id":834,"song_name":"PANDORA PARADOXXX","level":"15","level_index":4,"achievements":101,"fc":"app","fs":"fsdp","dx_score":4026,"dx_star":5,"dx_rating":338.68,"rate":"sssp","type":"standard","upload_time":"2026-12-19T09:57:59Z"}],"dx":[{"id":1820,"song_name":"Xaleid◆scopiX","level":"15","level_index":4,"achievements":101,"fc":"app","fs":"fsdp","dx_score":6666,"dx_star":5,"dx_rating":338.68,"rate":"sssp","type":"dx","upload_time":"2026-12-19T09:57:59Z"}],"standard_selections":[],"dx_selections":[]}}
        """;

    private static LxnsApiClient Create(StubHttpHandler handler, CapturingLogger<LxnsApiClient>? logger = null, TimeSpan? timeout = null)
        => new(TestKey, "https://maimai.lxns.net", logger, handler, timeout);

    [Fact]
    public async Task Player_request_uses_raw_authorization_header_not_bearer_and_parses_snake_case_payload()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(PlayerJson));
        using var client = Create(handler);

        var player = await client.GetPlayerByFriendCodeAsync(FriendCode, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/888888888888888", request.Url);
        Assert.True(request.HasAuthorization);
        Assert.Equal(new[] { TestKey }, request.AuthorizationValues);
        Assert.DoesNotContain(request.AuthorizationValues, value => value.StartsWith("Bearer", StringComparison.OrdinalIgnoreCase));

        Assert.Equal("理论值", player.Name);
        Assert.Equal(16633, player.Rating);
        Assert.Equal(888888888888888L, player.FriendCode);
        Assert.Equal(23, player.CourseRank);
        Assert.Equal(25, player.ClassRank);
        Assert.Equal(0, player.Star);
        Assert.Equal("理论值", player.Trophy?.Name);
        Assert.Equal(1, player.Icon?.Id);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 9, 57, 59, TimeSpan.Zero), TimeParser.Parse(player.UploadTime));
    }

    [Fact]
    public async Task Bests_request_parses_snake_case_scores_and_totals()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(BestsJson));
        using var client = Create(handler);

        var bests = await client.GetBestsAsync(FriendCode, CancellationToken.None);

        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/888888888888888/bests", Assert.Single(handler.Requests).Url);
        Assert.Equal(4921, bests.DxTotal);
        Assert.Equal(11712, bests.StandardTotal);
        var dx = Assert.Single(bests.Dx);
        Assert.Equal(1820, dx.Id);
        Assert.Equal("Xaleid◆scopiX", dx.SongName);
        Assert.Equal("15", dx.Level);
        Assert.Equal(4, dx.LevelIndex);
        Assert.Equal(101d, dx.Achievements);
        Assert.Equal("app", dx.Fc);
        Assert.Equal("fsdp", dx.Fs);
        Assert.Equal(6666, dx.DxScore);
        Assert.Equal(5, dx.DxStar);
        Assert.Equal(338.68, dx.DxRating, 4);
        Assert.Equal("dx", dx.Type);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 9, 57, 59, TimeSpan.Zero), TimeParser.Parse(dx.UploadTime));

        var standard = Assert.Single(bests.Standard);
        Assert.Equal(834, standard.Id);
        Assert.Equal("PANDORA PARADOXXX", standard.SongName);
        Assert.Equal(4, standard.LevelIndex);
        Assert.Equal("standard", standard.Type);
        Assert.Equal(4026, standard.DxScore);
        Assert.Equal(338.68, standard.DxRating, 4);
    }

    [Fact]
    public async Task Qq_request_hits_qq_endpoint_with_raw_authorization_header()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(PlayerJson));
        using var client = Create(handler);

        var player = await client.GetPlayerByQqAsync("123456789", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/player/qq/123456789", request.Url);
        Assert.Equal(new[] { TestKey }, request.AuthorizationValues);
        Assert.Equal(888888888888888L, player.FriendCode);
    }

    [Fact]
    public async Task Ap_recents_and_scores_404_map_to_not_found_and_hit_the_expected_paths()
    {
        var handler = new StubHttpHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/v0/maimai/player/888888888888888/bests/ap" => StubHttpHandler.Json(HttpStatusCode.NotFound, "{\"success\":false,\"code\":404,\"message\":\"score not found\"}"),
            "/api/v0/maimai/player/888888888888888/recents" => StubHttpHandler.Json(HttpStatusCode.NotFound, "{\"success\":false,\"code\":404,\"message\":\"score not found\"}"),
            "/api/v0/maimai/player/888888888888888/scores" => StubHttpHandler.Json(HttpStatusCode.NotFound, "{\"success\":false,\"code\":404,\"message\":\"score not uploaded\"}"),
            _ => StubHttpHandler.Json(HttpStatusCode.NotFound, "{}"),
        });
        using var client = Create(handler);

        var ap = await Assert.ThrowsAsync<UpstreamException>(() => client.GetApBestsAsync(FriendCode, CancellationToken.None));
        var recents = await Assert.ThrowsAsync<UpstreamException>(() => client.GetRecentsAsync(FriendCode, CancellationToken.None));
        var scores = await Assert.ThrowsAsync<UpstreamException>(() => client.GetSimpleScoresAsync(FriendCode, CancellationToken.None));

        Assert.Equal((UpstreamFailureKind.NotFound, 404), (ap.Kind, ap.StatusCode));
        Assert.Equal((UpstreamFailureKind.NotFound, 404), (recents.Kind, recents.StatusCode));
        Assert.Equal((UpstreamFailureKind.NotFound, 404), (scores.Kind, scores.StatusCode));
        Assert.Equal(
            new[]
            {
                "https://maimai.lxns.net/api/v0/maimai/player/888888888888888/bests/ap",
                "https://maimai.lxns.net/api/v0/maimai/player/888888888888888/recents",
                "https://maimai.lxns.net/api/v0/maimai/player/888888888888888/scores",
            },
            handler.Requests.Select(r => r.Url).ToArray());
        Assert.All(handler.Requests, r => Assert.Equal(new[] { TestKey }, r.AuthorizationValues));
    }

    [Fact]
    public async Task Simple_scores_payload_parses_snake_case_fields()
    {
        const string json = """
            {"success":true,"code":200,"message":"","data":[{"id":11451,"song_name":"Test Song","level":"14+","level_index":3,"fc":"fcp","fs":"fsd","rate":"sss","type":"dx"}]}
            """;
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        using var client = Create(handler);

        var scores = await client.GetSimpleScoresAsync(FriendCode, CancellationToken.None);

        var score = Assert.Single(scores);
        Assert.Equal(11451, score.Id);
        Assert.Equal("Test Song", score.SongName);
        Assert.Equal("14+", score.Level);
        Assert.Equal(3, score.LevelIndex);
        Assert.Equal("fcp", score.Fc);
        Assert.Equal("fsd", score.Fs);
        Assert.Equal("dx", score.Type);
    }

    [Fact]
    public async Task Ap_bests_accepts_a_bare_array_payload()
    {
        const string json = """
            {"success":true,"code":200,"message":"","data":[{"id":11451,"song_name":"Test Song","level":"14+","level_index":3,"achievements":100.5,"fc":"ap","fs":"fs","dx_score":2000,"dx_star":4,"dx_rating":300.8,"rate":"sss","type":"dx","upload_time":"2026-12-19T09:57:59Z"},{"id":11452,"song_name":"Other","level":"13+","level_index":3,"achievements":100,"fc":"app","fs":"sync","dx_score":1900,"dx_star":3,"dx_rating":290.2,"rate":"sss","type":"standard"}]}
            """;
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        using var client = Create(handler);

        var bests = await client.GetApBestsAsync(FriendCode, CancellationToken.None);

        Assert.Equal(2, bests.Dx.Count);
        Assert.Empty(bests.Standard);
        Assert.Equal(11451, bests.Dx[0].Id);
        Assert.Equal(300.8, bests.Dx[0].DxRating, 4);
        Assert.Equal(3, bests.Dx[0].LevelIndex);
        Assert.Equal("ap", bests.Dx[0].Fc);
        Assert.Equal("Other", bests.Dx[1].SongName);
        Assert.Equal("standard", bests.Dx[1].Type);
        Assert.Equal(290.2, bests.Dx[1].DxRating, 4);
    }

    [Theory]
    [InlineData(400, UpstreamFailureKind.BadRequest)]
    [InlineData(401, UpstreamFailureKind.Unauthorized)]
    [InlineData(403, UpstreamFailureKind.Forbidden)]
    [InlineData(404, UpstreamFailureKind.NotFound)]
    [InlineData(429, UpstreamFailureKind.RateLimited)]
    [InlineData(500, UpstreamFailureKind.ServerError)]
    [InlineData(503, UpstreamFailureKind.ServerError)]
    [InlineData(418, UpstreamFailureKind.BadResponse)]
    public async Task Http_error_statuses_map_to_sanitized_upstream_failure_kinds(int status, UpstreamFailureKind expected)
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(
            (HttpStatusCode)status,
            "{\"success\":false,\"code\":" + status + ",\"message\":\"raw-upstream-message-should-not-leak\"}"));
        using var client = Create(handler);

        var exception = await Assert.ThrowsAsync<UpstreamException>(() => client.GetBestsAsync(FriendCode, CancellationToken.None));

        Assert.Equal(expected, exception.Kind);
        Assert.Equal(status, exception.StatusCode);
        Assert.DoesNotContain("raw-upstream-message", exception.ToString());
        Assert.DoesNotContain(TestKey, exception.ToString());
        Assert.DoesNotContain(FriendCode, exception.ToString());
        Assert.Null(exception.InnerException);
    }

    [Theory]
    [InlineData(400, UpstreamFailureKind.BadRequest)]
    [InlineData(401, UpstreamFailureKind.Unauthorized)]
    [InlineData(403, UpstreamFailureKind.Forbidden)]
    [InlineData(404, UpstreamFailureKind.NotFound)]
    [InlineData(429, UpstreamFailureKind.RateLimited)]
    [InlineData(500, UpstreamFailureKind.ServerError)]
    public async Task Http_200_with_failure_envelope_maps_to_the_envelope_code(int envelopeCode, UpstreamFailureKind expected)
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(
            "{\"success\":false,\"code\":" + envelopeCode + ",\"message\":\"raw-upstream-message-should-not-leak\"}"));
        using var client = Create(handler);

        var exception = await Assert.ThrowsAsync<UpstreamException>(() => client.GetBestsAsync(FriendCode, CancellationToken.None));

        Assert.Equal(expected, exception.Kind);
        Assert.Equal(envelopeCode, exception.StatusCode);
        Assert.DoesNotContain("raw-upstream-message", exception.ToString());
        Assert.DoesNotContain(TestKey, exception.ToString());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{\"success\":true,\"code\":200,\"data\":null}")]
    [InlineData("{\"success\":true,\"code\":200}")]
    [InlineData("{\"success\":true,\"code\":200,\"data\":\"wrong-type\"}")]
    public async Task Malformed_or_missing_payloads_map_to_bad_response(string body)
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(body));
        using var client = Create(handler);

        var exception = await Assert.ThrowsAsync<UpstreamException>(() => client.GetBestsAsync(FriendCode, CancellationToken.None));

        Assert.Equal(UpstreamFailureKind.BadResponse, exception.Kind);
        Assert.Equal(200, exception.StatusCode);
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public async Task Http_timeout_maps_to_timeout_kind()
    {
        var handler = new StubHttpHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return StubHttpHandler.Ok(BestsJson);
        });
        using var client = Create(handler, timeout: TimeSpan.FromMilliseconds(60));

        var exception = await Assert.ThrowsAsync<UpstreamException>(() => client.GetBestsAsync(FriendCode, CancellationToken.None));

        Assert.Equal(UpstreamFailureKind.Timeout, exception.Kind);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain(TestKey, exception.ToString());
    }

    [Fact]
    public async Task Network_error_maps_to_network_kind_without_leaking_raw_message_or_key()
    {
        var handler = new StubHttpHandler((_, _) => throw new HttpRequestException("raw failure " + TestKey + " " + FriendCode));
        using var client = Create(handler);

        var exception = await Assert.ThrowsAsync<UpstreamException>(() => client.GetBestsAsync(FriendCode, CancellationToken.None));

        Assert.Equal(UpstreamFailureKind.Network, exception.Kind);
        Assert.Null(exception.StatusCode);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("raw failure", exception.ToString());
        Assert.DoesNotContain(TestKey, exception.ToString());
        Assert.DoesNotContain(FriendCode, exception.ToString());
    }

    [Fact]
    public async Task Caller_cancellation_is_propagated_and_not_converted_to_an_upstream_failure()
    {
        var handler = new StubHttpHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return StubHttpHandler.Ok(BestsJson);
        });
        using var client = Create(handler);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetBestsAsync(FriendCode, cts.Token));
    }

    [Fact]
    public async Task Public_catalog_requests_send_no_authorization_header_and_parse_numeric_version_and_level()
    {
        const string songsJson = """
            {"songs":[{"id":30,"title":"ネコ日和。","artist":"Kai/能登有沙","genre":"POPS＆アニメ","bpm":140,"version":22000,"difficulties":{"standard":[{"type":"standard","difficulty":0,"level":2,"level_value":2,"note_designer":"x"}],"dx":[{"type":"dx","difficulty":3,"level":"13+","level_value":13.7}],"utage":[]}},{"id":100018,"title":"[協]Love You","artist":"Q;indivi [cover]","difficulties":{"standard":[],"dx":[],"utage":[{"type":"utage","difficulty":0,"level":"12?","level_value":0}]}}],"genres":[],"versions":[]}
            """;
        const string coursesJson = """
            {"courses":[{"id":601112,"name":"里皆传","category":"真段位认定","course_rank":23},{"id":1,"name":"随机","category":"随机段位认定"}]}
            """;
        var handler = new StubHttpHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/v0/maimai/song/list" => StubHttpHandler.Ok(songsJson),
            "/api/v0/maimai/course/list" => StubHttpHandler.Ok(coursesJson),
            _ => StubHttpHandler.Json(HttpStatusCode.NotFound, "{}"),
        });
        using var client = Create(handler);

        var songs = await client.GetSongListAsync(CancellationToken.None);
        var courses = await client.GetCourseListAsync(CancellationToken.None);

        Assert.Equal(2, songs.Songs.Count);
        var first = songs.Songs[0];
        Assert.Equal(30, first.Id);
        Assert.Equal("ネコ日和。", first.Title);
        Assert.Equal("Kai/能登有沙", first.Artist);
        Assert.Equal("2", first.Difficulties!.Standard![0].Level);
        Assert.Equal(2d, first.Difficulties.Standard![0].LevelValue);
        Assert.Equal(0, first.Difficulties.Standard![0].Difficulty);
        Assert.Equal("13+", first.Difficulties.Dx![0].Level);
        Assert.Equal(13.7, first.Difficulties.Dx![0].LevelValue);
        Assert.Empty(first.Difficulties.Utage!);
        Assert.Equal("12?", songs.Songs[1].Difficulties!.Utage![0].Level);
        Assert.Empty(songs.Songs[1].Difficulties!.Standard!);

        Assert.Equal(2, courses.Courses.Count);
        Assert.Equal("里皆传", courses.Courses[0].Name);
        Assert.Equal(23, courses.Courses[0].CourseRank);
        Assert.Null(courses.Courses[1].CourseRank);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/song/list?notes=false", handler.Requests[0].Url);
        Assert.Equal("https://maimai.lxns.net/api/v0/maimai/course/list", handler.Requests[1].Url);
        Assert.All(handler.Requests, request =>
        {
            Assert.Equal("GET", request.Method);
            Assert.False(request.HasAuthorization);
        });
    }

    [Fact]
    public async Task Logs_never_contain_key_player_identifier_full_url_headers_or_upstream_body()
    {
        var failureLogger = new CapturingLogger<LxnsApiClient>();
        var failureHandler = new StubHttpHandler(_ => StubHttpHandler.Json(
            HttpStatusCode.NotFound,
            "{\"success\":false,\"code\":404,\"message\":\"raw-upstream-body-marker\"}"));
        using (var client = Create(failureHandler, failureLogger))
        {
            await Assert.ThrowsAsync<UpstreamException>(() => client.GetBestsAsync(FriendCode, CancellationToken.None));
        }

        var failureText = failureLogger.AllText;
        Assert.NotEmpty(failureLogger.Messages);
        Assert.Contains("bests", failureText);
        Assert.Contains("404", failureText);
        AssertSafeLog(failureText);

        var successLogger = new CapturingLogger<LxnsApiClient>();
        var successHandler = new StubHttpHandler(_ => StubHttpHandler.Ok(BestsJson));
        using (var client = Create(successHandler, successLogger))
        {
            await client.GetBestsAsync(FriendCode, CancellationToken.None);
        }

        var successText = successLogger.AllText;
        Assert.Contains("bests", successText);
        Assert.Contains("200", successText);
        Assert.Contains("ms", successText);
        AssertSafeLog(successText);
    }

    private static void AssertSafeLog(string text)
    {
        Assert.DoesNotContain(TestKey, text);
        Assert.DoesNotContain(FriendCode, text);
        Assert.DoesNotContain("maimai.lxns.net", text);
        Assert.DoesNotContain("/api/", text);
        Assert.DoesNotContain("Authorization", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bearer", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("raw-upstream", text);
    }
}
