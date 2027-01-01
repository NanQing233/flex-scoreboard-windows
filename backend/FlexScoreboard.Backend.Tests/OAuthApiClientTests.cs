using System.Net;
using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.OAuth;

namespace FlexScoreboard.Backend.Tests;

public class OAuthApiClientTests
{
    private const string Token = "access-token-abc";

    private static LxnsOAuthApiClient Create(OAuthConfig config, RoutingHttpHandler handler, CapturingLogger<LxnsOAuthApiClient>? logger = null, TimeSpan? timeout = null)
        => new(config, logger, handler, timeout);

    [Fact]
    public async Task User_profile_uses_bearer_authorization_and_parses_profile_fields()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, _) =>
            request.RequestUri!.AbsolutePath == "/api/v0/user/profile" ? RoutingHttpHandler.Ok(OAuthFixtures.ProfileJson) : null);
        using var client = Create(env.Config, handler);

        var profile = await client.GetUserProfileAsync(Token, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://oauth.test/api/v0/user/profile", request.Url);
        Assert.True(request.HasAuthorization);
        Assert.Equal(new[] { "Bearer " + Token }, request.AuthorizationValues);
        Assert.Equal("123", profile.Id?.GetRawText());
        Assert.Equal("lxns-user", profile.Username);
        Assert.Equal("测试用户", profile.Name);
        Assert.Equal("user@example.test", profile.Email);
        Assert.Equal("True", profile.EmailVerified?.GetRawText(), ignoreCase: true);
        Assert.Equal("user", profile.Permission?.GetString());
    }

    [Fact]
    public async Task All_oauth_game_friend_ranking_and_collection_endpoints_use_expected_paths_and_bearer_header()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            return path switch
            {
                "/api/v0/user/profile" => RoutingHttpHandler.Ok(OAuthFixtures.ProfileJson),
                "/api/v0/user/maimai/player" => RoutingHttpHandler.Ok(OAuthFixtures.MaimaiPlayerJson),
                "/api/v0/user/maimai/player/bests" => RoutingHttpHandler.Ok(OAuthFixtures.MaimaiBestsJson),
                "/api/v0/user/maimai/player/scores" => RoutingHttpHandler.Ok(OAuthFixtures.MaimaiScoresJson),
                "/api/v0/user/maimai/player/heatmap" => RoutingHttpHandler.Ok(OAuthFixtures.MaimaiHeatmapJson),
                "/api/v0/user/maimai/player/score/history" => RoutingHttpHandler.Ok(OAuthFixtures.MaimaiHistoryJson),
                "/api/v0/user/chunithm/player" => RoutingHttpHandler.Ok(OAuthFixtures.ChuniPlayerJson),
                "/api/v0/user/chunithm/player/bests" => RoutingHttpHandler.Ok(OAuthFixtures.ChuniBestsJson),
                "/api/v0/user/chunithm/player/scores" => RoutingHttpHandler.Ok(OAuthFixtures.ChuniScoresJson),
                "/api/v0/user/chunithm/player/heatmap" => RoutingHttpHandler.Ok(OAuthFixtures.ChuniHeatmapJson),
                "/api/v0/user/chunithm/player/score/history" => RoutingHttpHandler.Ok(OAuthFixtures.ChuniHistoryJson),
                "/api/v0/user/friends" => RoutingHttpHandler.Ok(OAuthFixtures.FriendsJson),
                "/api/v0/user/friends/maimai/score/ranking" => RoutingHttpHandler.Ok(OAuthFixtures.RankingJson),
                "/api/v0/user/friends/chunithm/score/ranking" => RoutingHttpHandler.Ok(OAuthFixtures.RankingJson),
                "/api/v0/user/maimai/player/trophies" => RoutingHttpHandler.Ok(OAuthFixtures.CollectionsJson),
                "/api/v0/user/chunithm/player/characters" => RoutingHttpHandler.Ok(OAuthFixtures.CollectionsJson),
                _ => RoutingHttpHandler.Json(HttpStatusCode.NotFound, "{\"success\":false,\"code\":404,\"message\":\"raw-not-found\"}"),
            };
        });
        var logger = new CapturingLogger<LxnsOAuthApiClient>();
        using var client = Create(env.Config, handler, logger);

        var maimaiPlayer = await client.GetMaimaiPlayerAsync(Token, CancellationToken.None);
        var maimaiBests = await client.GetMaimaiBestsAsync(Token, CancellationToken.None);
        var maimaiScores = await client.GetMaimaiScoresAsync(Token, CancellationToken.None);
        var maimaiHeatmap = await client.GetMaimaiHeatmapAsync(Token, CancellationToken.None);
        var maimaiHistory = await client.GetMaimaiScoreHistoryAsync(Token, 1820, 4, "dx", CancellationToken.None);
        var maimaiHistoryNoType = await client.GetMaimaiScoreHistoryAsync(Token, 1820, 4, null, CancellationToken.None);

        var chuniPlayer = await client.GetChuniPlayerAsync(Token, CancellationToken.None);
        var chuniBests = await client.GetChuniBestsAsync(Token, CancellationToken.None);
        var chuniScores = await client.GetChuniScoresAsync(Token, CancellationToken.None);
        var chuniHeatmap = await client.GetChuniHeatmapAsync(Token, CancellationToken.None);
        var chuniHistory = await client.GetChuniScoreHistoryAsync(Token, 982, 3, CancellationToken.None);

        var friends = await client.GetFriendsAsync(Token, CancellationToken.None);
        var maimaiRanking = await client.GetFriendRankingAsync(Token, "maimai", 1820, 4, "dx", CancellationToken.None);
        var chuniRanking = await client.GetFriendRankingAsync(Token, "chunithm", 982, 3, null, CancellationToken.None);
        var trophies = await client.GetCollectionsAsync(Token, "maimai", "trophies", CancellationToken.None);
        var characters = await client.GetCollectionsAsync(Token, "chunithm", "characters", CancellationToken.None);

        Assert.Equal("理论值", maimaiPlayer.Name);
        Assert.Equal(16633, maimaiPlayer.Rating);
        Assert.Equal("Xaleid◆scopiX", Assert.Single(maimaiBests.Dx).SongName);
        Assert.Single(maimaiBests.Standard);
        Assert.Equal(1869, Assert.Single(maimaiBests.DxSelections).Id);
        Assert.Equal(4, maimaiScores.Count);
        Assert.Equal(1820, maimaiScores[0].Id);
        Assert.Equal(338.68, maimaiScores[0].DxRating, 4);
        Assert.Equal(3, maimaiHeatmap.Count);
        Assert.Equal(671, maimaiHeatmap["2025-07-29"]);
        Assert.Equal(2, maimaiHistory.Count);
        Assert.Equal(2, maimaiHistoryNoType.Count);
        Assert.Equal(101, maimaiHistory[1].Achievements);

        Assert.Equal("理论值", chuniPlayer.Name);
        Assert.Equal(17.41, chuniPlayer.Rating, 6);
        Assert.Single(chuniBests.Bests);
        Assert.Single(chuniBests.Selections);
        Assert.Single(chuniBests.NewBests);
        Assert.Equal(4, chuniScores.Count);
        Assert.Equal(17.85, chuniScores[0].Rating, 6);
        Assert.Equal(93.5, chuniScores[0].OverPower, 6);
        Assert.Equal(3, chuniHeatmap.Count);
        Assert.Equal(2, chuniHistory.Count);

        Assert.Equal(2, friends.Friends.Count);
        Assert.Equal(10001, friends.Friends[0].UserId);
        Assert.Equal("visible", friends.Friends[0].Games?.Maimai?.State);
        Assert.Equal("一号", friends.Friends[0].Games?.Maimai?.Profile?.Name);
        Assert.Equal(10002, friends.Friends[1].UserId);
        Assert.Equal(2, maimaiRanking.Count);
        Assert.Equal(2, chuniRanking.Count);
        Assert.Equal(2, trophies.Count);
        Assert.Equal(2, characters.Count);

        var expectedPathsAndQueries = new[]
        {
            "/api/v0/user/maimai/player",
            "/api/v0/user/maimai/player/bests",
            "/api/v0/user/maimai/player/scores",
            "/api/v0/user/maimai/player/heatmap",
            "/api/v0/user/maimai/player/score/history?song_id=1820&level_index=4&song_type=dx",
            "/api/v0/user/maimai/player/score/history?song_id=1820&level_index=4",
            "/api/v0/user/chunithm/player",
            "/api/v0/user/chunithm/player/bests",
            "/api/v0/user/chunithm/player/scores",
            "/api/v0/user/chunithm/player/heatmap",
            "/api/v0/user/chunithm/player/score/history?song_id=982&level_index=3",
            "/api/v0/user/friends",
            "/api/v0/user/friends/maimai/score/ranking?song_id=1820&level_index=4&song_type=dx",
            "/api/v0/user/friends/chunithm/score/ranking?song_id=982&level_index=3",
            "/api/v0/user/maimai/player/trophies",
            "/api/v0/user/chunithm/player/characters",
        };
        Assert.Equal(
            expectedPathsAndQueries,
            handler.Requests.Select(r => new Uri(r.Url).PathAndQuery).ToArray());
        Assert.All(handler.Requests, r =>
        {
            Assert.Equal("GET", r.Method);
            Assert.Equal("oauth.test", new Uri(r.Url).Host);
            Assert.Equal(new[] { "Bearer " + Token }, r.AuthorizationValues);
        });

        Assert.Contains("maimai_player", logger.AllText);
        Assert.Contains("chuni_history", logger.AllText);
        Assert.DoesNotContain(Token, logger.AllText);
        Assert.DoesNotContain("oauth.test", logger.AllText);
        Assert.DoesNotContain("/api/", logger.AllText);
        Assert.DoesNotContain("Authorization", logger.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bearer", logger.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("一号", logger.AllText);
        Assert.DoesNotContain("10001", logger.AllText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Token_exchange_and_refresh_forms_carry_required_fields_and_optional_secret(bool withSecret)
    {
        using var env = new OAuthTestEnv(withSecret ? "top-secret-value" : null);
        var handler = new RoutingHttpHandler((request, body) =>
            request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath && request.Method == HttpMethod.Post
                ? RoutingHttpHandler.Ok(OAuthFixtures.RefreshedTokenJson)
                : null);
        using var client = Create(env.Config, handler);

        var exchanged = await client.ExchangeCodeAsync("auth-code-1", "verifier-1", "http://127.0.0.1:5199/oauth/callback", CancellationToken.None);
        var refreshed = await client.RefreshTokenAsync("refresh-token-1", CancellationToken.None);

        Assert.Equal("access-2", exchanged.AccessToken);
        Assert.Equal("refresh-2", exchanged.RefreshToken);
        Assert.Equal(900, exchanged.ExpiresIn);
        Assert.Equal("Bearer", exchanged.TokenType);
        Assert.Equal("access-2", refreshed.AccessToken);

        Assert.Equal(2, handler.Requests.Count);
        Assert.All(handler.Requests, r =>
        {
            Assert.Equal("https://oauth.test/api/v0/oauth/token", r.Url);
            Assert.False(r.HasAuthorization);
        });

        var exchangeForm = ParseForm(handler.Requests[0].Body);
        Assert.Equal("authorization_code", exchangeForm["grant_type"]);
        Assert.Equal("auth-code-1", exchangeForm["code"]);
        Assert.Equal("http://127.0.0.1:5199/oauth/callback", exchangeForm["redirect_uri"]);
        Assert.Equal("test-client", exchangeForm["client_id"]);
        Assert.Equal("verifier-1", exchangeForm["code_verifier"]);
        Assert.Equal(withSecret, exchangeForm.ContainsKey("client_secret"));
        if (withSecret)
        {
            Assert.Equal("top-secret-value", exchangeForm["client_secret"]);
        }

        var refreshForm = ParseForm(handler.Requests[1].Body);
        Assert.Equal("refresh_token", refreshForm["grant_type"]);
        Assert.Equal("refresh-token-1", refreshForm["refresh_token"]);
        Assert.Equal("test-client", refreshForm["client_id"]);
        Assert.Equal(withSecret, refreshForm.ContainsKey("client_secret"));
    }

    private static Dictionary<string, string> ParseForm(string? body)
        => (body ?? string.Empty).Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace('+', ' ')) : string.Empty);

    [Theory]
    [InlineData(400, "{\"error\":\"invalid_grant\",\"error_description\":\"raw-token-error-description\"}", OAuthTokenErrorKind.InvalidGrant)]
    [InlineData(401, "{\"error\":\"invalid_client\",\"error_description\":\"raw-token-error-description\"}", OAuthTokenErrorKind.InvalidClient)]
    [InlineData(500, "{\"error\":\"server_error\",\"error_description\":\"raw-token-error-description\"}", OAuthTokenErrorKind.Other)]
    [InlineData(429, "not json", OAuthTokenErrorKind.Other)]
    [InlineData(200, "not json", OAuthTokenErrorKind.Other)]
    [InlineData(200, "{}", OAuthTokenErrorKind.Other)]
    public async Task Token_endpoint_errors_are_sanitized_and_flat_error_bodies_never_leak(int status, string body, OAuthTokenErrorKind expected)
    {
        using var env = new OAuthTestEnv("top-secret-value");
        var handler = new RoutingHttpHandler((_, _) => RoutingHttpHandler.Json((HttpStatusCode)status, body));
        var logger = new CapturingLogger<LxnsOAuthApiClient>();
        using var client = Create(env.Config, handler, logger);

        var exception = await Assert.ThrowsAsync<OAuthTokenException>(() => client.ExchangeCodeAsync("code-value", "verifier-value", "http://127.0.0.1:5199/oauth/callback", CancellationToken.None));

        Assert.Equal(expected, exception.Kind);
        Assert.Equal(status, exception.StatusCode);
        Assert.Null(exception.InnerException);
        var text = exception.ToString();
        Assert.DoesNotContain("raw-token-error-description", text);
        Assert.DoesNotContain("top-secret-value", text);
        Assert.DoesNotContain("code-value", text);
        Assert.DoesNotContain("verifier-value", text);
        Assert.DoesNotContain("top-secret-value", logger.AllText);
        Assert.DoesNotContain("code-value", logger.AllText);
        Assert.DoesNotContain("verifier-value", logger.AllText);
    }

    [Fact]
    public async Task Token_network_failure_maps_to_upstream_exception_without_leaking_raw_message()
    {
        using var env = new OAuthTestEnv("top-secret-value");
        var handler = new RoutingHttpHandler((_, _) => throw new HttpRequestException("raw network detail top-secret-value"));
        using var client = Create(env.Config, handler);

        var exception = await Assert.ThrowsAsync<OAuthUpstreamException>(() => client.RefreshTokenAsync("refresh-secret-value", CancellationToken.None));

        Assert.Equal(OAuthUpstreamKind.Network, exception.Kind);
        Assert.Null(exception.StatusCode);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("raw network detail", exception.ToString());
        Assert.DoesNotContain("top-secret-value", exception.ToString());
        Assert.DoesNotContain("refresh-secret-value", exception.ToString());
    }

    [Fact]
    public async Task Token_timeout_maps_to_upstream_timeout()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler(async (_, _, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return RoutingHttpHandler.Ok(OAuthFixtures.TokenJson);
        });
        using var client = Create(env.Config, handler, timeout: TimeSpan.FromMilliseconds(60));

        var exception = await Assert.ThrowsAsync<OAuthUpstreamException>(() => client.RefreshTokenAsync("refresh-1", CancellationToken.None));

        Assert.Equal(OAuthUpstreamKind.Timeout, exception.Kind);
    }

    [Theory]
    [InlineData(400, OAuthUpstreamKind.BadRequest)]
    [InlineData(401, OAuthUpstreamKind.Unauthorized)]
    [InlineData(403, OAuthUpstreamKind.Forbidden)]
    [InlineData(404, OAuthUpstreamKind.NotFound)]
    [InlineData(429, OAuthUpstreamKind.RateLimited)]
    [InlineData(500, OAuthUpstreamKind.ServerError)]
    [InlineData(503, OAuthUpstreamKind.ServerError)]
    [InlineData(418, OAuthUpstreamKind.BadResponse)]
    public async Task User_endpoint_http_statuses_map_to_sanitized_upstream_kinds(int status, OAuthUpstreamKind expected)
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((_, _) => RoutingHttpHandler.Json(
            (HttpStatusCode)status,
            "{\"success\":false,\"code\":" + status + ",\"message\":\"raw-user-body-marker\"}"));
        var logger = new CapturingLogger<LxnsOAuthApiClient>();
        using var client = Create(env.Config, handler, logger);

        var exception = await Assert.ThrowsAsync<OAuthUpstreamException>(() => client.GetMaimaiPlayerAsync(Token, CancellationToken.None));

        Assert.Equal(expected, exception.Kind);
        Assert.Equal(status, exception.StatusCode);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("raw-user-body-marker", exception.ToString());
        Assert.DoesNotContain(Token, exception.ToString());
        Assert.DoesNotContain("raw-user-body-marker", logger.AllText);
        Assert.DoesNotContain(Token, logger.AllText);
        Assert.Contains("maimai_player", logger.AllText);
    }

    [Theory]
    [InlineData(401, OAuthUpstreamKind.Unauthorized)]
    [InlineData(403, OAuthUpstreamKind.Forbidden)]
    [InlineData(404, OAuthUpstreamKind.NotFound)]
    public async Task Http_200_with_failure_envelope_maps_to_the_envelope_code(int envelopeCode, OAuthUpstreamKind expected)
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((_, _) => RoutingHttpHandler.Ok(
            "{\"success\":false,\"code\":" + envelopeCode + ",\"message\":\"raw-envelope-marker\"}"));
        using var client = Create(env.Config, handler);

        var exception = await Assert.ThrowsAsync<OAuthUpstreamException>(() => client.GetFriendsAsync(Token, CancellationToken.None));

        Assert.Equal(expected, exception.Kind);
        Assert.Equal(envelopeCode, exception.StatusCode);
        Assert.DoesNotContain("raw-envelope-marker", exception.ToString());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{\"success\":true,\"code\":200,\"data\":null}")]
    [InlineData("{\"success\":true,\"code\":200}")]
    public async Task Malformed_or_null_data_maps_to_bad_response(string body)
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((_, _) => RoutingHttpHandler.Ok(body));
        using var client = Create(env.Config, handler);

        var exception = await Assert.ThrowsAsync<OAuthUpstreamException>(() => client.GetMaimaiScoresAsync(Token, CancellationToken.None));

        Assert.Equal(OAuthUpstreamKind.BadResponse, exception.Kind);
        Assert.Equal(200, exception.StatusCode);
    }

    [Fact]
    public async Task Caller_cancellation_is_propagated()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler(async (_, _, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return RoutingHttpHandler.Ok(OAuthFixtures.ProfileJson);
        });
        using var client = Create(env.Config, handler);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetUserProfileAsync(Token, cts.Token));
    }
}
