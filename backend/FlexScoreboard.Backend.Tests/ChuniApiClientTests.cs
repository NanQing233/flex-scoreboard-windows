using System.Net;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.Tests;

public class ChuniApiClientTests
{
    private const string TestKey = "dummy-test-key-not-real";
    private const string Fc = "888888888888888";

    private const string PlayerJson = """
        {"success":true,"code":200,"message":"","data":{"name":"理论值","level":99,"rating":17.41,"rating_possession":"rainbow","friend_code":888888888888888,"class_emblem":{"base":6,"medal":6},"reborn_count":0,"over_power":126001,"over_power_progress":100,"currency":0,"total_currency":0,"total_play_count":0,"trophy":{"id":-1,"name":"理论值","color":"rainbow"},"character":{"id":1,"name":"","level":200},"upload_time":"2026-12-19T14:36:10Z"}}
        """;

    private const string BestsJson = """
        {"success":true,"code":200,"message":"","data":{"bests":[{"id":982,"song_name":"The Metaverse","level":"15+","level_index":3,"score":1010000,"rating":17.85,"over_power":93.5,"clear":"catastrophy","full_combo":"alljusticecritical","full_chain":"fullchain","rank":"sssp","upload_time":"2026-12-19T14:36:10Z"}],"selections":[{"id":1869,"song_name":"Sel","level":"14","level_index":2,"score":1005000,"rating":16.9,"over_power":50.0,"clear":"hard","full_combo":null,"full_chain":null,"rank":"sss","play_time":"2026-12-18T10:00:00Z"}],"new_bests":[{"id":2838,"song_name":"神鳴","level":"15+","level_index":3,"score":1010000,"rating":17.75,"over_power":93,"clear":"catastrophy","full_combo":"alljustice","full_chain":"fullchain2","rank":"sssp"}]}}
        """;

    private static LxnsApiClient Create(StubHttpHandler handler, CapturingLogger<LxnsApiClient>? logger = null)
        => new(TestKey, "https://maimai.lxns.net", logger, handler);

    [Fact]
    public async Task Player_request_uses_raw_authorization_header_and_parses_snake_case_fields()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(PlayerJson));
        using var client = Create(handler);

        var player = await client.GetChuniPlayerByFriendCodeAsync(Fc, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Equal("https://maimai.lxns.net/api/v0/chunithm/player/888888888888888", request.Url);
        Assert.True(request.HasAuthorization);
        Assert.Equal(new[] { TestKey }, request.AuthorizationValues);
        Assert.DoesNotContain(request.AuthorizationValues, value => value.StartsWith("Bearer", StringComparison.OrdinalIgnoreCase));

        Assert.Equal("理论值", player.Name);
        Assert.Equal(99, player.Level);
        Assert.Equal(17.41, player.Rating, 6);
        Assert.Equal("rainbow", player.RatingPossession);
        Assert.Equal(888888888888888L, player.FriendCode);
        Assert.Equal(6, player.ClassEmblem?.Base);
        Assert.Equal(6, player.ClassEmblem?.Medal);
        Assert.Equal(0, player.RebornCount);
        Assert.Equal(126001d, player.OverPower);
        Assert.Equal(100d, player.OverPowerProgress);
        Assert.Equal(0, player.Currency);
        Assert.Equal(0, player.TotalCurrency);
        Assert.Equal(0, player.TotalPlayCount);
        Assert.Equal("理论值", player.Trophy?.Name);
        Assert.Equal(1, player.Character?.Id);
        Assert.Equal(200, player.Character?.Level);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 14, 36, 10, TimeSpan.Zero), TimeParser.Parse(player.UploadTime));
    }

    [Fact]
    public async Task Qq_request_hits_the_chunithm_qq_endpoint_with_raw_authorization_header()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(PlayerJson));
        using var client = Create(handler);

        var player = await client.GetChuniPlayerByQqAsync("123456789", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://maimai.lxns.net/api/v0/chunithm/player/qq/123456789", request.Url);
        Assert.Equal(new[] { TestKey }, request.AuthorizationValues);
        Assert.Equal(888888888888888L, player.FriendCode);
    }

    [Fact]
    public async Task Bests_request_parses_bests_selections_new_bests_and_score_fields()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(BestsJson));
        using var client = Create(handler);

        var bests = await client.GetChuniBestsAsync(Fc, CancellationToken.None);

        Assert.Equal("https://maimai.lxns.net/api/v0/chunithm/player/888888888888888/bests", Assert.Single(handler.Requests).Url);
        var best = Assert.Single(bests.Bests);
        Assert.Equal(982, best.Id);
        Assert.Equal("The Metaverse", best.SongName);
        Assert.Equal("15+", best.Level);
        Assert.Equal(3, best.LevelIndex);
        Assert.Equal(1010000, best.Score);
        Assert.Equal(17.85, best.Rating, 6);
        Assert.Equal(93.5, best.OverPower, 6);
        Assert.Equal("catastrophy", best.Clear);
        Assert.Equal("alljusticecritical", best.FullCombo);
        Assert.Equal("fullchain", best.FullChain);
        Assert.Equal("sssp", best.Rank);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 14, 36, 10, TimeSpan.Zero), TimeParser.Parse(best.UploadTime));

        var selection = Assert.Single(bests.Selections);
        Assert.Equal(1869, selection.Id);
        Assert.Equal(1005000, selection.Score);
        Assert.Equal(16.9, selection.Rating, 6);
        Assert.Equal(50.0, selection.OverPower, 6);
        Assert.Equal("hard", selection.Clear);
        Assert.Null(selection.FullCombo);
        Assert.Null(selection.FullChain);
        Assert.Equal("sss", selection.Rank);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero), TimeParser.Parse(selection.PlayTime));

        var newBest = Assert.Single(bests.NewBests);
        Assert.Equal(2838, newBest.Id);
        Assert.Equal("神鳴", newBest.SongName);
        Assert.Equal(17.75, newBest.Rating, 6);
        Assert.Equal(93d, newBest.OverPower, 6);
        Assert.Equal("alljustice", newBest.FullCombo);
        Assert.Equal("fullchain2", newBest.FullChain);
    }

    [Fact]
    public async Task Bests_missing_or_null_lists_deserialize_without_throwing()
    {
        var missingHandler = new StubHttpHandler(_ => StubHttpHandler.Ok("{\"success\":true,\"code\":200,\"data\":{\"bests\":[]}}"));
        using (var client = Create(missingHandler))
        {
            var bests = await client.GetChuniBestsAsync(Fc, CancellationToken.None);
            Assert.Empty(bests.Bests);
            Assert.Empty(bests.Selections);
            Assert.Empty(bests.NewBests);
        }

        var nullHandler = new StubHttpHandler(_ => StubHttpHandler.Ok("{\"success\":true,\"code\":200,\"data\":{\"bests\":null,\"selections\":null,\"new_bests\":null}}"));
        using (var client = Create(nullHandler))
        {
            var bests = await client.GetChuniBestsAsync(Fc, CancellationToken.None);
            Assert.Null(bests.Bests);
            Assert.Null(bests.Selections);
            Assert.Null(bests.NewBests);
        }
    }

    [Fact]
    public async Task Recents_and_scores_endpoints_parse_detailed_and_simple_scores()
    {
        const string recentsJson = """
            {"success":true,"code":200,"message":"","data":[{"id":982,"song_name":"The Metaverse","level":"15+","level_index":3,"score":1010000,"rating":17.85,"over_power":93.5,"clear":"catastrophy","full_combo":"alljusticecritical","full_chain":"fullchain","rank":"sssp","play_time":"2026-12-19T07:55:00Z","upload_time":"2026-12-19T14:36:10Z"}]}
            """;
        const string scoresJson = """
            {"success":true,"code":200,"message":"","data":[{"id":982,"song_name":"The Metaverse","level":"15+","level_index":3,"clear":"hard","full_combo":"fullcombo","full_chain":"fullchain2","rank":"sss"}]}
            """;
        var handler = new StubHttpHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/v0/chunithm/player/888888888888888/recents" => StubHttpHandler.Ok(recentsJson),
            "/api/v0/chunithm/player/888888888888888/scores" => StubHttpHandler.Ok(scoresJson),
            _ => StubHttpHandler.Json(HttpStatusCode.NotFound, "{}"),
        });
        using var client = Create(handler);

        var recents = await client.GetChuniRecentsAsync(Fc, CancellationToken.None);
        var scores = await client.GetChuniSimpleScoresAsync(Fc, CancellationToken.None);

        var recent = Assert.Single(recents);
        Assert.Equal(982, recent.Id);
        Assert.Equal("The Metaverse", recent.SongName);
        Assert.Equal(3, recent.LevelIndex);
        Assert.Equal(1010000, recent.Score);
        Assert.Equal(17.85, recent.Rating, 6);
        Assert.Equal(93.5, recent.OverPower, 6);
        Assert.Equal("catastrophy", recent.Clear);
        Assert.Equal("alljusticecritical", recent.FullCombo);
        Assert.Equal("fullchain", recent.FullChain);
        Assert.Equal("sssp", recent.Rank);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 55, 0, TimeSpan.Zero), TimeParser.Parse(recent.PlayTime));
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 14, 36, 10, TimeSpan.Zero), TimeParser.Parse(recent.UploadTime));

        var simple = Assert.Single(scores);
        Assert.Equal(982, simple.Id);
        Assert.Equal("The Metaverse", simple.SongName);
        Assert.Equal("15+", simple.Level);
        Assert.Equal(3, simple.LevelIndex);
        Assert.Equal("hard", simple.Clear);
        Assert.Equal("fullcombo", simple.FullCombo);
        Assert.Equal("fullchain2", simple.FullChain);
        Assert.Equal("sss", simple.Rank);

        Assert.Equal(
            new[]
            {
                "https://maimai.lxns.net/api/v0/chunithm/player/888888888888888/recents",
                "https://maimai.lxns.net/api/v0/chunithm/player/888888888888888/scores",
            },
            handler.Requests.Select(r => r.Url).ToArray());
        Assert.All(handler.Requests, r => Assert.Equal(new[] { TestKey }, r.AuthorizationValues));
    }

    [Fact]
    public async Task Trend_and_heatmap_requests_parse_points_and_date_counts_and_log_safely()
    {
        const string trendJson = """
            {"success":true,"code":200,"message":"","data":[{"rating":17.41,"bests_rating":17.85,"selections_rating":16.5,"recents_rating":null,"new_bests_rating":17.2,"date":"2026-12-19"}]}
            """;
        const string heatmapJson = """
            {"success":true,"code":200,"message":"","data":{"2025-07-29":671,"2026-12-19":189}}
            """;
        var handler = new StubHttpHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/v0/chunithm/player/888888888888888/trend" => StubHttpHandler.Ok(trendJson),
            "/api/v0/chunithm/player/888888888888888/heatmap" => StubHttpHandler.Ok(heatmapJson),
            _ => StubHttpHandler.Json(HttpStatusCode.NotFound, "{}"),
        });
        var logger = new CapturingLogger<LxnsApiClient>();
        using var client = Create(handler, logger);

        var trend = await client.GetChuniRatingTrendAsync(Fc, CancellationToken.None);
        var heatmap = await client.GetChuniUploadHeatmapAsync(Fc, CancellationToken.None);

        var point = Assert.Single(trend);
        Assert.Equal(17.41, point.Rating, 6);
        Assert.Equal(17.85, point.BestsRating, 6);
        Assert.Equal(16.5, point.SelectionsRating);
        Assert.Null(point.RecentsRating);
        Assert.Equal(17.2, point.NewBestsRating);
        Assert.Equal("2026-12-19", point.Date);
        Assert.Equal(2, heatmap.Count);
        Assert.Equal(671, heatmap["2025-07-29"]);
        Assert.Equal(189, heatmap["2026-12-19"]);

        Assert.Equal(
            new[]
            {
                "https://maimai.lxns.net/api/v0/chunithm/player/888888888888888/trend",
                "https://maimai.lxns.net/api/v0/chunithm/player/888888888888888/heatmap",
            },
            handler.Requests.Select(r => r.Url).ToArray());
        Assert.All(handler.Requests, r => Assert.Equal(new[] { TestKey }, r.AuthorizationValues));
        Assert.Contains("chuni_trend", logger.AllText);
        Assert.Contains("chuni_heatmap", logger.AllText);
        Assert.DoesNotContain(Fc, logger.AllText);
        Assert.DoesNotContain(TestKey, logger.AllText);
        Assert.DoesNotContain("maimai.lxns.net", logger.AllText);
        Assert.DoesNotContain("/api/", logger.AllText);
    }

    [Fact]
    public async Task History_request_builds_song_and_level_query_without_song_type_and_parses_scores()
    {
        const string json = """
            {"success":true,"code":200,"message":"","data":[{"id":982,"song_name":"The Metaverse","level":"15+","level_index":3,"score":1009000,"rating":17.6,"over_power":80.0,"clear":"catastrophy","full_combo":"alljustice","full_chain":"fullchain","rank":"sss","play_time":"2026-12-18T07:55:00Z","upload_time":"2026-12-18T10:23:31Z"}]}
            """;
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        using var client = Create(handler);

        var history = await client.GetChuniScoreHistoryAsync(Fc, 982, 3, CancellationToken.None);
        var other = await client.GetChuniScoreHistoryAsync(Fc, 5, 0, CancellationToken.None);

        var score = Assert.Single(history);
        Assert.Equal(982, score.Id);
        Assert.Equal("The Metaverse", score.SongName);
        Assert.Equal(3, score.LevelIndex);
        Assert.Equal(1009000, score.Score);
        Assert.Equal(17.6, score.Rating, 6);
        Assert.Equal(80d, score.OverPower, 6);
        Assert.Equal("alljustice", score.FullCombo);
        Assert.Equal("fullchain", score.FullChain);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 7, 55, 0, TimeSpan.Zero), TimeParser.Parse(score.PlayTime));
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 10, 23, 31, TimeSpan.Zero), TimeParser.Parse(score.UploadTime));
        Assert.Single(other);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("https://maimai.lxns.net/api/v0/chunithm/player/888888888888888/score/history?song_id=982&level_index=3", handler.Requests[0].Url);
        Assert.Equal("https://maimai.lxns.net/api/v0/chunithm/player/888888888888888/score/history?song_id=5&level_index=0", handler.Requests[1].Url);
        Assert.DoesNotContain("song_type", handler.Requests[0].Url);
        Assert.All(handler.Requests, r => Assert.Equal(new[] { TestKey }, r.AuthorizationValues));
    }

    [Fact]
    public async Task Public_song_list_request_sends_no_authorization_header_and_parses_difficulties_array()
    {
        const string json = """
            {"songs":[{"id":1,"title":"Title","artist":"Artist","genre":"G","bpm":200,"version":1,"release_date":"2020-01-01","difficulties":[{"difficulty":0,"level":"4","level_value":4,"note_designer":"x"},{"difficulty":3,"level":"12+","level_value":12.5},{"difficulty":5,"level":"14","level_value":14.0}]}],"genres":[],"versions":[]}
            """;
        var handler = new StubHttpHandler(_ => StubHttpHandler.Ok(json));
        using var client = Create(handler);

        var songs = await client.GetChuniSongListAsync(CancellationToken.None);

        var song = Assert.Single(songs.Songs);
        Assert.Equal(1, song.Id);
        Assert.Equal("Title", song.Title);
        Assert.Equal("Artist", song.Artist);
        Assert.NotNull(song.Difficulties);
        Assert.Equal(3, song.Difficulties!.Count);
        Assert.Equal(0, song.Difficulties[0].Difficulty);
        Assert.Equal("4", song.Difficulties[0].Level);
        Assert.Equal(4d, song.Difficulties[0].LevelValue);
        Assert.Equal(3, song.Difficulties[1].Difficulty);
        Assert.Equal("12+", song.Difficulties[1].Level);
        Assert.Equal(12.5, song.Difficulties[1].LevelValue);
        Assert.Equal(5, song.Difficulties[2].Difficulty);
        Assert.Equal(14d, song.Difficulties[2].LevelValue);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://maimai.lxns.net/api/v0/chunithm/song/list?notes=false", request.Url);
        Assert.Equal("GET", request.Method);
        Assert.False(request.HasAuthorization);
    }

    [Fact]
    public async Task Chunithm_404_and_400_map_to_sanitized_upstream_failures()
    {
        var notFoundHandler = new StubHttpHandler(_ => StubHttpHandler.Json(
            HttpStatusCode.NotFound,
            "{\"success\":false,\"code\":404,\"message\":\"raw-chuni-message-should-not-leak\"}"));
        using (var client = Create(notFoundHandler))
        {
            var recents = await Assert.ThrowsAsync<UpstreamException>(() => client.GetChuniRecentsAsync(Fc, CancellationToken.None));
            var scores = await Assert.ThrowsAsync<UpstreamException>(() => client.GetChuniSimpleScoresAsync(Fc, CancellationToken.None));
            var trend = await Assert.ThrowsAsync<UpstreamException>(() => client.GetChuniRatingTrendAsync(Fc, CancellationToken.None));
            var heatmap = await Assert.ThrowsAsync<UpstreamException>(() => client.GetChuniUploadHeatmapAsync(Fc, CancellationToken.None));
            var history = await Assert.ThrowsAsync<UpstreamException>(() => client.GetChuniScoreHistoryAsync(Fc, 982, 3, CancellationToken.None));

            foreach (var exception in new[] { recents, scores, trend, heatmap, history })
            {
                Assert.Equal(UpstreamFailureKind.NotFound, exception.Kind);
                Assert.Equal(404, exception.StatusCode);
                Assert.Null(exception.InnerException);
                Assert.DoesNotContain("raw-chuni-message", exception.ToString());
                Assert.DoesNotContain(TestKey, exception.ToString());
            }
        }

        var badRequestHandler = new StubHttpHandler(_ => StubHttpHandler.Json(
            HttpStatusCode.BadRequest,
            "{\"success\":false,\"code\":400,\"message\":\"invalid friend code\"}"));
        using (var client = Create(badRequestHandler))
        {
            var exception = await Assert.ThrowsAsync<UpstreamException>(() => client.GetChuniPlayerByFriendCodeAsync("1", CancellationToken.None));
            Assert.Equal(UpstreamFailureKind.BadRequest, exception.Kind);
            Assert.Equal(400, exception.StatusCode);
            Assert.DoesNotContain("invalid friend code", exception.ToString());
        }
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
            await Assert.ThrowsAsync<UpstreamException>(() => client.GetChuniBestsAsync(Fc, CancellationToken.None));
        }

        var failureText = failureLogger.AllText;
        Assert.NotEmpty(failureLogger.Messages);
        Assert.Contains("chuni_bests", failureText);
        Assert.Contains("404", failureText);
        AssertSafeLog(failureText);

        var successLogger = new CapturingLogger<LxnsApiClient>();
        var successHandler = new StubHttpHandler(_ => StubHttpHandler.Ok(BestsJson));
        using (var client = Create(successHandler, successLogger))
        {
            await client.GetChuniBestsAsync(Fc, CancellationToken.None);
        }

        var successText = successLogger.AllText;
        Assert.Contains("chuni_bests", successText);
        Assert.Contains("200", successText);
        Assert.Contains("ms", successText);
        AssertSafeLog(successText);
    }

    private static void AssertSafeLog(string text)
    {
        Assert.DoesNotContain(TestKey, text);
        Assert.DoesNotContain(Fc, text);
        Assert.DoesNotContain("maimai.lxns.net", text);
        Assert.DoesNotContain("/api/", text);
        Assert.DoesNotContain("Authorization", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bearer", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("raw-upstream", text);
    }
}
