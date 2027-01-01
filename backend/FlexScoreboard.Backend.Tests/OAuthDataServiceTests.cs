using System.Net;
using System.Text.Json;
using FlexScoreboard.Backend.OAuth;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class OAuthDataServiceTests
{
    private sealed class Harness : IDisposable
    {
        public required OAuthTestEnv Env { get; init; }
        public required RoutingHttpHandler Handler { get; init; }
        public required MutableTimeProvider Time { get; init; }
        public required CapturingLogger<LxnsOAuthApiClient> ApiLog { get; init; }
        public required CapturingLogger<OAuthSessionService> SessionLog { get; init; }
        public required CapturingLogger<OAuthDataService> DataLog { get; init; }
        public required OAuthSessionService Session { get; init; }
        public required OAuthDataService Data { get; init; }

        public string AllLogs => SessionLog.AllText + "\n" + ApiLog.AllText + "\n" + DataLog.AllText;

        public void Dispose() => Env.Dispose();
    }

    private static Harness Create(
        Func<HttpRequestMessage, string?, HttpResponseMessage?> dataHandler,
        bool login = true,
        Func<HttpRequestMessage, string?, HttpResponseMessage?>? preHandler = null)
    {
        var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) =>
        {
            var pre = preHandler?.Invoke(request, body);
            if (pre is not null)
            {
                return pre;
            }

            var auth = OAuthFixtures.RouteAuth(request, body);
            return auth ?? dataHandler(request, body);
        });
        var time = new MutableTimeProvider(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));
        var apiLog = new CapturingLogger<LxnsOAuthApiClient>();
        var api = new LxnsOAuthApiClient(env.Config, apiLog, handler);
        var store = new OAuthTokenStore(env.Config, new FakeTokenProtector());
        var sessionLog = new CapturingLogger<OAuthSessionService>();
        var session = new OAuthSessionService(env.Config, api, store, time, sessionLog);
        if (login)
        {
            OAuthFixtures.LoginAsync(session).GetAwaiter().GetResult();
        }

        var maimaiMetadata = new MetadataProvider(FakeMetadataSource.Returning(TestData.FullCatalog), MetadataProvider.DefaultTtl, time);
        var chuniMetadata = new ChuniMetadataProvider(FakeChuniMetadataSource.Returning(ChuniTestData.FullCatalog), ChuniMetadataProvider.DefaultTtl, time);
        var dataLog = new CapturingLogger<OAuthDataService>();
        var data = new OAuthDataService(session, api, maimaiMetadata, chuniMetadata, dataLog, time);
        return new Harness
        {
            Env = env,
            Handler = handler,
            Time = time,
            ApiLog = apiLog,
            SessionLog = sessionLog,
            DataLog = dataLog,
            Session = session,
            Data = data,
        };
    }

    private static HttpResponseMessage? SuccessData(HttpRequestMessage request, string? body)
    {
        var path = request.RequestUri!.AbsolutePath;
        return path switch
        {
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
            _ => null,
        };
    }

    private static HttpResponseMessage Error(HttpStatusCode status, int code, string rawMarker = "raw-upstream-body-marker") =>
        RoutingHttpHandler.Json(status, "{\"success\":false,\"code\":" + code + ",\"message\":\"" + rawMarker + "\"}");

    private static Dictionary<string, string> ParseForm(string? body)
        => (body ?? string.Empty).Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace('+', ' ')) : string.Empty);

    private static bool IsRefreshPost(CapturedOAuthRequest request)
        => request.Method == "POST"
            && new Uri(request.Url).AbsolutePath == OAuthConfig.TokenPath
            && ParseForm(request.Body).TryGetValue("grant_type", out var grantType)
            && grantType == "refresh_token";

    private static string? Bearer(CapturedOAuthRequest request)
        => request.AuthorizationValues.Length == 1 ? request.AuthorizationValues[0] : null;

    // ---------- snapshots ----------

    [Fact]
    public async Task Maimai_snapshot_fetches_all_oauth_endpoints_and_maps_existing_model()
    {
        using var h = Create(SuccessData);

        var snapshot = await h.Data.GetMaimaiSnapshotAsync(CancellationToken.None);

        Assert.Empty(snapshot.Warnings);
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal(16633, snapshot.Player.Rating);
        Assert.Equal(888888888888888L, snapshot.Player.FriendCode);
        Assert.Equal("里皆传", snapshot.Player.CourseRankName);
        Assert.Equal("LEGEND", snapshot.Player.ClassRankName);
        Assert.Equal("https://assets2.lxns.net/maimai/icon/1.png", snapshot.Player.AvatarUrl);
        Assert.Equal(h.Time.GetUtcNow(), snapshot.FetchedAt);

        Assert.Equal(new[] { 1820 }, snapshot.Best15.Select(s => s.SongId).ToArray());
        Assert.Equal(338, snapshot.Best15[0].DxRating);
        Assert.Equal(new[] { 834 }, snapshot.Best35.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1869 }, snapshot.DxSelections!.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1687 }, snapshot.StandardSelections!.Select(s => s.SongId).ToArray());
        Assert.Equal(279, snapshot.StandardSelections[0].DxRating);
        Assert.Equal(ChartType.Dx, snapshot.StandardSelections[0].Type);
        Assert.Equal(ChartDifficulty.Expert, snapshot.StandardSelections[0].Difficulty);
        Assert.Equal(0d, snapshot.StandardSelections[0].Constant); // id 1687 is outside the synthetic catalog (songs 1..400)

        Assert.Equal(new[] { 1820 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1820, 834, 1 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1820, 834, 1, 2 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 338, 320, 280, 200 }, snapshot.SearchScores.Select(s => s.DxRating).ToArray());
        // High song ids (1820, 834) are outside the synthetic catalog, so raw score text is used.
        Assert.Equal("Xaleid◆scopiX", snapshot.SearchScores[0].Title);
        Assert.Equal(string.Empty, snapshot.SearchScores[0].Artist);
        Assert.Equal(0d, snapshot.SearchScores[0].Constant);
        Assert.Equal("Song 1", snapshot.SearchScores[2].Title);
        Assert.Equal("Artist 1", snapshot.SearchScores[2].Artist);
        Assert.Equal(13.7, snapshot.SearchScores[2].Constant);
        Assert.All(snapshot.SearchScores, s => Assert.True(s.MetricsAvailable));

        // OAuth has no recent-play list endpoint; best scores must never be presented as recents.
        Assert.Empty(snapshot.Recents);

        Assert.Equal(new[] { "2025-07-29", "2025-08-04", "2026-01-03" }, snapshot.UploadHeatmap!.Select(d => d.Date).ToArray());
        Assert.Equal(new[] { 671, 39, 56 }, snapshot.UploadHeatmap.Select(d => d.Count).ToArray());
        Assert.Empty(snapshot.RatingTrend!);

        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(1820, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal(2, snapshot.FeaturedSongProgress.History.Count);
        Assert.Equal(new[] { 100.2, 101.0 }, snapshot.FeaturedSongProgress.History.Select(h => h.Chart.Achievements).ToArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 9, 57, 59, TimeSpan.Zero), snapshot.FeaturedSongProgress.History[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 0, 0, TimeSpan.Zero), snapshot.FeaturedSongProgress.History[1].PlayedAt);

        var expectedPaths = new[]
        {
            "/api/v0/user/maimai/player",
            "/api/v0/user/maimai/player/bests",
            "/api/v0/user/maimai/player/scores",
            "/api/v0/user/maimai/player/heatmap",
            "/api/v0/user/maimai/player/score/history?song_id=1820&level_index=4&song_type=dx",
        };
        Assert.Equal(expectedPaths, h.Handler.Requests.Skip(2).Select(r => new Uri(r.Url).PathAndQuery).OrderBy(x => Array.IndexOf(expectedPaths, x)).ToArray());
        Assert.All(h.Handler.Requests.Skip(2), r => Assert.Equal(new[] { "Bearer access-1" }, r.AuthorizationValues));

        Assert.Contains("OAuth maimai snapshot ok", h.DataLog.AllText);
        Assert.DoesNotContain("access-1", h.AllLogs);
        Assert.DoesNotContain("refresh-1", h.AllLogs);
        Assert.DoesNotContain("test-secret", h.AllLogs);
        Assert.DoesNotContain("888888888888888", h.AllLogs);
        Assert.DoesNotContain("理论值", h.AllLogs);
        Assert.DoesNotContain("1820", h.AllLogs);
    }

    [Fact]
    public async Task Chuni_snapshot_fetches_all_oauth_endpoints_and_maps_existing_model()
    {
        using var h = Create(SuccessData);

        var snapshot = await h.Data.GetChunithmSnapshotAsync(CancellationToken.None);

        Assert.Empty(snapshot.Warnings);
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal(17.41, snapshot.Player.Rating, 6);
        Assert.Equal(99, snapshot.Player.Level);
        Assert.Equal(126001d, snapshot.Player.OverPower);
        Assert.Equal(new[] { 982 }, snapshot.Best30.Select(c => c.SongId).ToArray());
        Assert.Equal(new[] { 2838 }, snapshot.New20.Select(c => c.SongId).ToArray());
        Assert.Equal(new[] { 1687 }, snapshot.Selections.Select(c => c.SongId).ToArray());
        // OAuth has no recent-play list endpoint; best scores must never be presented as recents.
        Assert.Empty(snapshot.Recents);
        Assert.Equal(1, snapshot.AjcCount);
        Assert.Equal(1, snapshot.AjCount);
        Assert.Equal(1, snapshot.FcOnlyCount);
        Assert.Equal(3, snapshot.FcTotalCount);
        Assert.Equal(3, snapshot.FullChainCount);
        Assert.Equal(4, snapshot.ScoresTotal);
        Assert.Equal(new[] { 671, 39, 56 }, snapshot.UploadHeatmap.Select(d => d.Count).ToArray());
        Assert.Empty(snapshot.RatingTrend);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(982, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal(2, snapshot.FeaturedSongProgress.History.Count);
        Assert.Equal(new[] { 17.2, 17.85 }, snapshot.FeaturedSongProgress.History.Select(h => h.Chart.Rating).ToArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 7, 0, 0, TimeSpan.Zero), snapshot.FeaturedSongProgress.History[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 0, 0, TimeSpan.Zero), snapshot.FeaturedSongProgress.History[1].PlayedAt);

        var expectedPaths = new[]
        {
            "/api/v0/user/chunithm/player",
            "/api/v0/user/chunithm/player/bests",
            "/api/v0/user/chunithm/player/scores",
            "/api/v0/user/chunithm/player/heatmap",
            "/api/v0/user/chunithm/player/score/history?song_id=982&level_index=3",
        };
        Assert.Equal(expectedPaths, h.Handler.Requests.Skip(2).Select(r => new Uri(r.Url).PathAndQuery).OrderBy(x => Array.IndexOf(expectedPaths, x)).ToArray());
        Assert.All(h.Handler.Requests.Skip(2), r => Assert.Equal(new[] { "Bearer access-1" }, r.AuthorizationValues));
        Assert.Contains("OAuth chunithm snapshot ok", h.DataLog.AllText);
        Assert.DoesNotContain("access-1", h.AllLogs);
        Assert.DoesNotContain("982", h.AllLogs);
        Assert.DoesNotContain("理论值", h.AllLogs);
    }

    [Theory]
    [InlineData("maimai", "舞萌 DX")]
    [InlineData("chunithm", "中二节奏")]
    public async Task Player_404_maps_to_oauth_player_not_bound_without_reading_other_endpoints(string game, string expectedMessagePart)
    {
        using var h = Create((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == $"/api/v0/user/{game}/player")
            {
                return Error(HttpStatusCode.NotFound, 404, "raw-not-bound-marker");
            }

            return SuccessData(request, null);
        });

        var exception = game == "maimai"
            ? await Assert.ThrowsAsync<ApiException>(() => h.Data.GetMaimaiSnapshotAsync(CancellationToken.None))
            : await Assert.ThrowsAsync<ApiException>(() => h.Data.GetChunithmSnapshotAsync(CancellationToken.None));

        Assert.Equal(404, exception.Error.StatusCode);
        Assert.Equal("oauth_player_not_bound", exception.Error.Code);
        Assert.Contains(expectedMessagePart, exception.Error.Message);
        Assert.DoesNotContain("raw-not-bound-marker", exception.Error.Message);
        var dataRequests = h.Handler.Requests.Where(r => new Uri(r.Url).AbsolutePath.StartsWith("/api/v0/user/", StringComparison.Ordinal) && new Uri(r.Url).AbsolutePath != "/api/v0/user/profile").ToList();
        Assert.Single(dataRequests);
        Assert.Equal($"/api/v0/user/{game}/player", new Uri(dataRequests[0].Url).AbsolutePath);
        Assert.DoesNotContain("raw-not-bound-marker", h.AllLogs);
    }

    [Fact]
    public async Task Not_logged_in_returns_401_oauth_required_before_any_data_http_call()
    {
        using var h = Create(SuccessData, login: false);

        var snapshotError = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetMaimaiSnapshotAsync(CancellationToken.None));
        var friendsError = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetFriendsAsync(CancellationToken.None));
        var scoresError = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetScoresAsync("maimai", CancellationToken.None));

        foreach (var error in new[] { snapshotError, friendsError, scoresError })
        {
            Assert.Equal(401, error.Error.StatusCode);
            Assert.Equal("oauth_required", error.Error.Code);
            Assert.Equal("登录已失效，请重新登录", error.Error.Message);
        }

        Assert.Empty(h.Handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, 401, "oauth_required")]
    [InlineData(HttpStatusCode.Forbidden, 403, "oauth_forbidden")]
    [InlineData(HttpStatusCode.InternalServerError, 502, "oauth_upstream_error")]
    [InlineData(HttpStatusCode.BadGateway, 502, "oauth_upstream_error")]
    public async Task Required_player_failures_map_to_documented_errors(HttpStatusCode status, int expectedStatus, string expectedCode)
    {
        using var h = Create((request, _) =>
            request.RequestUri!.AbsolutePath == "/api/v0/user/maimai/player"
                ? Error(status, (int)status)
                : SuccessData(request, null));

        var exception = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetMaimaiSnapshotAsync(CancellationToken.None));

        Assert.Equal(expectedStatus, exception.Error.StatusCode);
        Assert.Equal(expectedCode, exception.Error.Code);
        Assert.DoesNotContain("raw-upstream-body-marker", exception.Error.Message);
        if (expectedStatus == 401)
        {
            Assert.False(h.Session.GetStatus().Authenticated);
            Assert.False(File.Exists(h.Env.TokenFile));
        }
        else
        {
            Assert.True(h.Session.GetStatus().Authenticated);
        }
    }

    [Fact]
    public async Task Optional_source_403_degrades_snapshot_with_natural_warning()
    {
        using var h = Create((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path is "/api/v0/user/maimai/player/bests" or "/api/v0/user/chunithm/player/bests")
            {
                return Error(HttpStatusCode.Forbidden, 403);
            }

            return SuccessData(request, null);
        });

        var maimai = await h.Data.GetMaimaiSnapshotAsync(CancellationToken.None);
        var chuni = await h.Data.GetChunithmSnapshotAsync(CancellationToken.None);

        Assert.Empty(maimai.Best15);
        Assert.Empty(maimai.Best35);
        Assert.Single(maimai.ApScores);
        Assert.Equal(4, maimai.SearchScores.Count);
        Assert.Equal(new[] { "最佳成绩暂时无法获取" }, maimai.Warnings.ToArray());
        Assert.Empty(chuni.Best30);
        Assert.Empty(chuni.New20);
        Assert.Empty(chuni.Selections);
        Assert.Empty(chuni.Recents);
        Assert.Equal(new[] { "最佳成绩暂时无法获取" }, chuni.Warnings.ToArray());
    }

    [Fact]
    public async Task Optional_sources_403_or_failures_degrade_scores_heatmap_and_history()
    {
        using var h = Create((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/v0/user/maimai/player") return RoutingHttpHandler.Ok(OAuthFixtures.MaimaiPlayerJson);
            if (path == "/api/v0/user/maimai/player/bests") return RoutingHttpHandler.Ok(OAuthFixtures.MaimaiBestsJson);
            return path switch
            {
                "/api/v0/user/maimai/player/scores" => Error(HttpStatusCode.NotFound, 404),
                "/api/v0/user/maimai/player/heatmap" => Error(HttpStatusCode.Forbidden, 403),
                "/api/v0/user/maimai/player/score/history" => Error(HttpStatusCode.InternalServerError, 500),
                _ => null,
            };
        });

        var snapshot = await h.Data.GetMaimaiSnapshotAsync(CancellationToken.None);

        Assert.Single(snapshot.Best15);
        Assert.Empty(snapshot.SearchScores);
        Assert.Empty(snapshot.Recents);
        Assert.Empty(snapshot.ApScores);
        Assert.Empty(snapshot.FcScores);
        Assert.Contains(snapshot.Warnings, w => w == "全部成绩暂未同步，AP 与 FC 可能不完整");
        Assert.Contains(snapshot.Warnings, w => w == "上传热力图暂不可用");
        Assert.Contains(snapshot.Warnings, w => w == "单曲历史暂不可用");
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(1820, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
        Assert.True(h.Session.GetStatus().Authenticated);
    }

    // ---------- all scores ----------

    [Theory]
    [InlineData("maimai")]
    [InlineData("chunithm")]
    public async Task All_scores_preserve_original_fields_and_remove_credentials(string game)
    {
        using var h = Create((request, body) =>
        {
            if (request.RequestUri!.AbsolutePath == $"/api/v0/user/{game}/player/scores")
                return RoutingHttpHandler.Ok("""
                    {"success":true,"data":[
                      {"id":2,"level":13,"achievements":99,"dx_rating":1,"score":900000,"rating":1,
                       "future":{"values":[1,{"flag":true,"access_token":"hidden"}]},"api_key":"hidden"},
                      {"id":1,"level":"14+","achievements":100,"dx_rating":300,"score":1000000,"rating":15,
                       "future":{"values":[null,"kept"]},"nested":{"clientSecret":"hidden","other":42}}
                    ]}
                    """);
            return SuccessData(request, body);
        });

        var response = await h.Data.GetScoresAsync(game, CancellationToken.None);
        Assert.Equal(new[] { 1, 2 }, response.Scores.Select(score => score.SongId));
        var first = response.Scores[0].Lxns!.Value;
        var second = response.Scores[1].Lxns!.Value;
        Assert.Equal("14+", first.GetProperty("level").GetString());
        Assert.Equal(13, second.GetProperty("level").GetInt32());
        Assert.Equal("kept", first.GetProperty("future").GetProperty("values")[1].GetString());
        Assert.Equal(42, first.GetProperty("nested").GetProperty("other").GetInt32());
        Assert.False(first.GetProperty("nested").TryGetProperty("clientSecret", out _));
        Assert.False(second.TryGetProperty("api_key", out _));
        Assert.False(second.GetProperty("future").GetProperty("values")[1].TryGetProperty("access_token", out _));
        var serialized = JsonSerializer.Serialize(response);
        Assert.DoesNotContain("hidden", serialized);
        Assert.DoesNotContain("access-1", serialized);
    }

    [Fact]
    public async Task Scores_endpoint_maimai_normalizes_scores_and_builds_summary()
    {
        using var h = Create(SuccessData);

        var response = await h.Data.GetScoresAsync("maimai", CancellationToken.None);

        Assert.Equal("maimai", response.Game);
        Assert.Equal("理论值", response.PlayerName);
        Assert.Equal(4, response.Total);
        Assert.Equal(new[] { 1820, 834, 1, 2 }, response.Scores.Select(s => s.SongId).ToArray());
        var first = response.Scores[0];
        Assert.Equal("Xaleid◆scopiX", first.Title);
        Assert.Equal(string.Empty, first.Artist);
        Assert.Equal("dx", first.ChartType);
        Assert.Equal(4, first.DifficultyIndex);
        Assert.Equal("Re:Master", first.DifficultyName);
        Assert.Equal("15", first.Level);
        Assert.Equal(0d, first.Constant);
        Assert.Equal(101d, first.Achievements);
        Assert.Equal(6666, first.DxScore);
        Assert.Equal(5, first.DxStar);
        Assert.Equal(338, first.DxRating);
        Assert.Equal("app", first.Fc);
        Assert.Equal("fsdp", first.Fs);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/1820.png", first.CoverUrl);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 0, 0, TimeSpan.Zero), first.PlayTime);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 9, 57, 59, TimeSpan.Zero), first.UploadTime);
        Assert.Null(first.Score);
        Assert.Null(first.Rating);
        Assert.Null(first.OverPower);
        Assert.Null(first.Clear);
        Assert.Null(first.FullCombo);
        Assert.Null(first.FullChain);
        Assert.Null(first.Rank);

        var second = response.Scores[1];
        Assert.Equal("standard", second.ChartType);
        Assert.Equal("Re:Master", second.DifficultyName);
        Assert.Equal(320, second.DxRating);
        Assert.Equal("fcp", second.Fc);
        Assert.Equal("fsd", second.Fs);

        var third = response.Scores[2];
        Assert.Equal("Master", third.DifficultyName);
        Assert.Equal("fc", third.Fc);
        Assert.Equal("sync", third.Fs);
        Assert.Equal("Song 1", third.Title);
        Assert.Equal("Artist 1", third.Artist);
        Assert.Equal(13.7, third.Constant);

        var fourth = response.Scores[3];
        Assert.Null(fourth.Fc);
        Assert.Null(fourth.Fs);
        Assert.Equal(200, fourth.DxRating);

        Assert.Equal(4, response.Summary.Total);
        Assert.Equal(1, response.Summary.ApPlusCount);
        Assert.Equal(0, response.Summary.ApCount);
        Assert.Equal(1, response.Summary.FcPlusCount);
        Assert.Equal(1, response.Summary.FcOnlyCount);
        Assert.Equal(3, response.Summary.FcCount);
        Assert.Null(response.Summary.AjcCount);
        Assert.Null(response.Summary.AjCount);
        Assert.Null(response.Summary.FcTotalCount);
        Assert.Null(response.Summary.FullChainCount);
        Assert.Contains("OAuth scores ok", h.DataLog.AllText);
        Assert.DoesNotContain("access-1", h.AllLogs);
        Assert.DoesNotContain("理论值", h.AllLogs);
    }

    [Fact]
    public async Task Scores_endpoint_chunithm_normalizes_scores_and_builds_summary()
    {
        using var h = Create(SuccessData);

        var response = await h.Data.GetScoresAsync("chunithm", CancellationToken.None);

        Assert.Equal("chunithm", response.Game);
        Assert.Equal("理论值", response.PlayerName);
        Assert.Equal(4, response.Total);
        Assert.Equal(new[] { 982, 2838, 1687, 834 }, response.Scores.Select(s => s.SongId).ToArray());
        var first = response.Scores[0];
        // Song id 982 is outside the synthetic CHUNITHM catalog (songs 1..500), so raw score text is used.
        Assert.Equal("The Metaverse", first.Title);
        Assert.Equal(string.Empty, first.Artist);
        Assert.Equal(string.Empty, first.ChartType);
        Assert.Equal(3, first.DifficultyIndex);
        Assert.Equal("Master", first.DifficultyName);
        Assert.Equal("15+", first.Level);
        Assert.Equal(0d, first.Constant);
        Assert.Equal(1010000, first.Score);
        Assert.NotNull(first.Rating);
        Assert.NotNull(first.OverPower);
        Assert.Equal(17.85, first.Rating!.Value, 6);
        Assert.Equal(93.5, first.OverPower!.Value, 6);
        Assert.Equal("catastrophy", first.Clear);
        Assert.Equal("alljusticecritical", first.FullCombo);
        Assert.Equal("fullchain", first.FullChain);
        Assert.Equal("sssp", first.Rank);
        Assert.Equal("https://assets2.lxns.net/chunithm/jacket/982.png", first.CoverUrl);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 0, 0, TimeSpan.Zero), first.PlayTime);
        Assert.Null(first.Achievements);
        Assert.Null(first.DxScore);
        Assert.Null(first.DxStar);
        Assert.Null(first.DxRating);
        Assert.Null(first.Fc);
        Assert.Null(first.Fs);

        var last = response.Scores[3];
        Assert.Equal(834, last.SongId);
        Assert.Null(last.FullCombo);
        Assert.Equal("fullchain", last.FullChain);

        Assert.Equal(4, response.Summary.Total);
        Assert.Equal(1, response.Summary.AjcCount);
        Assert.Equal(1, response.Summary.AjCount);
        Assert.Equal(1, response.Summary.FcOnlyCount);
        Assert.Equal(3, response.Summary.FcTotalCount);
        Assert.Equal(3, response.Summary.FullChainCount);
        Assert.Null(response.Summary.ApPlusCount);
        Assert.Null(response.Summary.FcCount);
    }

    [Fact]
    public async Task Scores_endpoint_validates_game_and_treats_missing_scores_as_empty()
    {
        using var h = Create((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/v0/user/maimai/player") return RoutingHttpHandler.Ok(OAuthFixtures.MaimaiPlayerJson);
            if (path == "/api/v0/user/maimai/player/scores") return Error(HttpStatusCode.NotFound, 404);
            return null;
        });

        var invalid = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetScoresAsync("weibo", CancellationToken.None));
        Assert.Equal((400, "invalid_request"), (invalid.Error.StatusCode, invalid.Error.Code));

        var response = await h.Data.GetScoresAsync("maimai", CancellationToken.None);
        Assert.Equal(0, response.Total);
        Assert.Empty(response.Scores);
        Assert.Equal(0, response.Summary.Total);
        Assert.Equal("理论值", response.PlayerName);
    }

    // ---------- single-chart history ----------

    [Fact]
    public async Task History_fetches_the_requested_chart_and_maps_typed_results()
    {
        using var h = Create(SuccessData);

        var maimai = await h.Data.GetMaimaiHistoryAsync(1820, 4, " dx ", CancellationToken.None);
        var chuni = await h.Data.GetChuniHistoryAsync(982, 3, CancellationToken.None);

        Assert.Equal(2, maimai.Count);
        Assert.All(maimai, entry => Assert.Equal(1820, entry.Chart.SongId));
        Assert.Equal(2, chuni.Count);
        Assert.All(chuni, entry => Assert.Equal(982, entry.Chart.SongId));
        var maimaiRequest = Assert.Single(h.Handler.Requests.Where(request => request.Url.Contains("/maimai/player/score/history", StringComparison.Ordinal)));
        Assert.Contains("song_id=1820", maimaiRequest.Url, StringComparison.Ordinal);
        Assert.Contains("level_index=4", maimaiRequest.Url, StringComparison.Ordinal);
        Assert.Contains("song_type=dx", maimaiRequest.Url, StringComparison.Ordinal);
        var chuniRequest = Assert.Single(h.Handler.Requests.Where(request => request.Url.Contains("/chunithm/player/score/history", StringComparison.Ordinal)));
        Assert.Contains("song_id=982", chuniRequest.Url, StringComparison.Ordinal);
        Assert.Contains("level_index=3", chuniRequest.Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Maimai_history_omits_song_type_when_not_provided()
    {
        using var h = Create(SuccessData);

        var history = await h.Data.GetMaimaiHistoryAsync(1820, 4, null, CancellationToken.None);

        Assert.NotEmpty(history);
        var request = Assert.Single(h.Handler.Requests.Where(item => item.Url.Contains("/maimai/player/score/history", StringComparison.Ordinal)));
        Assert.DoesNotContain("song_type=", request.Url, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("maimai", 0, 4, null)]
    [InlineData("maimai", 1820, -1, null)]
    [InlineData("maimai", 1820, 6, null)]
    [InlineData("maimai", 1820, 4, "../x")]
    [InlineData("chunithm", 0, 3, null)]
    [InlineData("chunithm", 982, -1, null)]
    [InlineData("chunithm", 982, 6, null)]
    public async Task History_validates_parameters_before_extra_upstream_calls(string game, int songId, int levelIndex, string? songType)
    {
        using var h = Create(SuccessData);
        var requestsAfterLogin = h.Handler.Requests.Count;

        var exception = await Assert.ThrowsAsync<ApiException>(async () =>
        {
            if (game == "maimai")
            {
                await h.Data.GetMaimaiHistoryAsync(songId, levelIndex, songType, CancellationToken.None);
            }
            else
            {
                await h.Data.GetChuniHistoryAsync(songId, levelIndex, CancellationToken.None);
            }
        });

        Assert.Equal((400, "invalid_request"), (exception.Error.StatusCode, exception.Error.Code));
        Assert.Equal(requestsAfterLogin, h.Handler.Requests.Count);
    }

    [Theory]
    [InlineData("maimai")]
    [InlineData("chunithm")]
    public async Task History_propagates_upstream_failures_instead_of_degrading_to_empty(string game)
    {
        using var h = Create((request, _) => request.RequestUri!.AbsolutePath.EndsWith("/score/history", StringComparison.Ordinal) ? Error(HttpStatusCode.InternalServerError, 500) : null);

        var exception = await Assert.ThrowsAsync<ApiException>(async () =>
        {
            if (game == "maimai")
            {
                await h.Data.GetMaimaiHistoryAsync(1820, 4, null, CancellationToken.None);
            }
            else
            {
                await h.Data.GetChuniHistoryAsync(982, 3, CancellationToken.None);
            }
        });

        Assert.Equal((502, "oauth_upstream_error"), (exception.Error.StatusCode, exception.Error.Code));
        Assert.True(h.Session.GetStatus().Authenticated);
    }

    // ---------- friends / ranking / collections ----------

    [Fact]
    public async Task Friends_response_is_camel_case_and_preserves_game_states_and_profiles()
    {
        using var h = Create(SuccessData);

        var response = await h.Data.GetFriendsAsync(CancellationToken.None);

        Assert.Equal(2, response.Friends.Count);
        var first = response.Friends[0];
        Assert.Equal(10001L, first.UserId);
        Assert.Equal("alice", first.Username);
        Assert.Equal("好友A", first.Remark);
        Assert.True(first.IsFavorite);
        Assert.Equal("2025-01-02T03:04:05Z", first.FriendsSince);
        Assert.Equal("visible", first.Games.Maimai?.State);
        Assert.Equal("一号", first.Games.Maimai?.Profile?.Name);
        Assert.Equal(15555d, first.Games.Maimai?.Profile?.Rating);
        Assert.Equal(22, first.Games.Maimai?.Profile?.CourseRank);
        Assert.Equal(24, first.Games.Maimai?.Profile?.ClassRank);
        Assert.Equal(1, first.Games.Maimai?.Profile?.Star);
        Assert.NotNull(first.Games.Maimai?.Profile?.Trophy);
        Assert.NotNull(first.Games.Maimai?.Profile?.Icon);
        Assert.Equal("2026-12-19T09:00:00Z", first.Games.Maimai?.Profile?.UploadTime);
        Assert.Null(first.Games.Maimai?.Profile?.Level);
        Assert.Null(first.Games.Maimai?.Profile?.OverPower);
        Assert.Equal("unbound", first.Games.Chunithm?.State);
        Assert.Null(first.Games.Chunithm?.Profile);

        var second = response.Friends[1];
        Assert.Equal(10002L, second.UserId);
        Assert.False(second.IsFavorite);
        Assert.Null(second.FriendsSince);
        Assert.Equal("private", second.Games.Maimai?.State);
        Assert.Null(second.Games.Maimai?.Profile);
        Assert.Equal("visible", second.Games.Chunithm?.State);
        var chuniProfile = second.Games.Chunithm?.Profile;
        Assert.NotNull(chuniProfile);
        Assert.Equal("二号", chuniProfile!.Name);
        Assert.Equal(16.25, chuniProfile.Rating);
        Assert.Equal("gold", chuniProfile.RatingPossession);
        Assert.Equal(80, chuniProfile.Level);
        Assert.Equal(2, chuniProfile.RebornCount);
        Assert.Equal(5000.5, chuniProfile.OverPower);
        Assert.Equal(0.5, chuniProfile.OverPowerProgress);
        Assert.NotNull(chuniProfile.ClassEmblem);
        Assert.NotNull(chuniProfile.Trophy);
        Assert.NotNull(chuniProfile.Character);
        Assert.Equal("2026-12-19T10:00:00Z", chuniProfile.UploadTime);
        Assert.Null(chuniProfile.CourseRank);
        Assert.Null(chuniProfile.Star);

        var json = JsonSerializer.Serialize(response, BackendJson.Options);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal(2, root.GetProperty("friends").GetArrayLength());
        var jsonFirst = root.GetProperty("friends")[0];
        Assert.True(jsonFirst.TryGetProperty("userId", out var userId));
        Assert.Equal(10001L, userId.GetInt64());
        Assert.True(jsonFirst.TryGetProperty("isFavorite", out _));
        Assert.True(jsonFirst.TryGetProperty("friendsSince", out _));
        Assert.False(jsonFirst.TryGetProperty("user_id", out _));
        var maimai = jsonFirst.GetProperty("games").GetProperty("maimai");
        Assert.Equal("visible", maimai.GetProperty("state").GetString());
        var profile = maimai.GetProperty("profile");
        Assert.Equal("一号", profile.GetProperty("name").GetString());
        Assert.Equal(22, profile.GetProperty("courseRank").GetInt32());
        Assert.Equal(24, profile.GetProperty("classRank").GetInt32());
        Assert.Equal("2026-12-19T09:00:00Z", profile.GetProperty("uploadTime").GetString());
        Assert.False(profile.TryGetProperty("course_rank", out _));
        Assert.False(profile.TryGetProperty("level", out _));
        var chunithm = jsonFirst.GetProperty("games").GetProperty("chunithm");
        Assert.Equal("unbound", chunithm.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, chunithm.GetProperty("profile").ValueKind);

        Assert.Contains("OAuth friends ok: count=2", h.DataLog.AllText);
        Assert.DoesNotContain("alice", h.AllLogs);
        Assert.DoesNotContain("bob", h.AllLogs);
        Assert.DoesNotContain("10001", h.AllLogs);
        Assert.DoesNotContain("好友A", h.AllLogs);
        Assert.DoesNotContain("access-1", h.AllLogs);
    }

    [Fact]
    public async Task Friend_ranking_proxies_maps_entries_and_passes_optional_song_type_only_for_maimai()
    {
        using var h = Create(SuccessData);

        var maimai = await h.Data.GetFriendRankingAsync("maimai", 1820, 4, "dx", CancellationToken.None);
        var chunithm = await h.Data.GetFriendRankingAsync("chunithm", 982, 3, "dx", CancellationToken.None);

        Assert.Equal("maimai", maimai.Game);
        Assert.Equal(1820, maimai.SongId);
        Assert.Equal(4, maimai.LevelIndex);
        Assert.Equal(2, maimai.Ranking.Count);
        var first = maimai.Ranking[0];
        Assert.Equal("10001", first.UserId?.GetRawText());
        Assert.Equal("alice", first.Username);
        Assert.Equal("好友A", first.Remark);
        Assert.Equal("一号", first.Name);
        Assert.Equal(100.5, first.Achievements);
        Assert.Equal(2600, first.DxScore);
        Assert.Equal(4, first.DxStar);
        Assert.Equal("sssp", first.Rate);
        Assert.Equal("app", first.Fc);
        Assert.Equal("fsdp", first.Fs);
        Assert.Equal("2026-12-19T09:00:00Z", first.UploadTime);
        Assert.Null(first.Score);
        var second = maimai.Ranking[1];
        Assert.Equal("10002", second.UserId?.GetRawText());
        Assert.Equal(1010000, second.Score);
        Assert.Equal("sssp", second.Rank);
        Assert.Equal("catastrophy", second.Clear);
        Assert.Equal("alljusticecritical", second.FullCombo);
        Assert.Equal("fullchain", second.FullChain);
        Assert.Equal(93.5, second.OverPower);
        Assert.Null(second.Achievements);

        Assert.Equal("chunithm", chunithm.Game);
        Assert.Equal(982, chunithm.SongId);
        Assert.Equal(3, chunithm.LevelIndex);
        Assert.Equal(2, chunithm.Ranking.Count);

        var rankingRequests = h.Handler.Requests.Where(r => r.Url.Contains("/friends/", StringComparison.Ordinal) && r.Url.Contains("/ranking", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, rankingRequests.Count);
        var maimaiUrl = rankingRequests.Single(r => r.Url.Contains("/friends/maimai/", StringComparison.Ordinal));
        var chuniUrl = rankingRequests.Single(r => r.Url.Contains("/friends/chunithm/", StringComparison.Ordinal));
        Assert.EndsWith("/api/v0/user/friends/maimai/score/ranking?song_id=1820&level_index=4&song_type=dx", new Uri(maimaiUrl.Url).PathAndQuery);
        Assert.EndsWith("/api/v0/user/friends/chunithm/score/ranking?song_id=982&level_index=3", new Uri(chuniUrl.Url).PathAndQuery);
        Assert.All(rankingRequests, r => Assert.Equal(new[] { "Bearer access-1" }, r.AuthorizationValues));

        var json = JsonSerializer.Serialize(maimai, BackendJson.Options);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Number, document.RootElement.GetProperty("ranking")[0].GetProperty("userId").ValueKind);
        Assert.Equal(4, document.RootElement.GetProperty("levelIndex").GetInt32());
        Assert.True(document.RootElement.GetProperty("ranking")[0].TryGetProperty("dxScore", out _));
        Assert.True(document.RootElement.GetProperty("ranking")[0].TryGetProperty("uploadTime", out _));
        Assert.Contains("OAuth ranking ok", h.DataLog.AllText);
        Assert.DoesNotContain("alice", h.AllLogs);
        Assert.DoesNotContain("10001", h.AllLogs);
        Assert.DoesNotContain("access-1", h.AllLogs);
    }

    [Theory]
    [InlineData("weibo", 1820, 4, "dx", 400, "invalid_request")]
    [InlineData("maimai", 0, 4, "dx", 400, "invalid_request")]
    [InlineData("maimai", -5, 4, "dx", 400, "invalid_request")]
    [InlineData("maimai", 1820, -1, "dx", 400, "invalid_request")]
    [InlineData("maimai", 1820, 6, "dx", 400, "invalid_request")]
    [InlineData("maimai", 1820, 4, "../x", 400, "invalid_request")]
    [InlineData("maimai", 1820, 4, "12345678901234567", 400, "invalid_request")]
    public async Task Friend_ranking_validates_parameters_before_extra_upstream_calls(
        string game,
        int songId,
        int levelIndex,
        string songType,
        int expectedStatus,
        string expectedCode)
    {
        using var h = Create(SuccessData);
        var requestsAfterLogin = h.Handler.Requests.Count;

        var exception = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetFriendRankingAsync(game, songId, levelIndex, songType, CancellationToken.None));

        Assert.Equal(expectedStatus, exception.Error.StatusCode);
        Assert.Equal(expectedCode, exception.Error.Code);
        Assert.Equal(requestsAfterLogin, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task Friend_ranking_handles_404_as_unavailable_403_as_forbidden_and_500_as_upstream_error()
    {
        using (var notFound = Create((request, _) => request.RequestUri!.AbsolutePath.Contains("/score/ranking", StringComparison.Ordinal) ? Error(HttpStatusCode.NotFound, 404) : null))
        {
            var exception = await Assert.ThrowsAsync<ApiException>(() => notFound.Data.GetFriendRankingAsync("maimai", 1820, 4, null, CancellationToken.None));
            Assert.Equal((501, "oauth_friends_unavailable"), (exception.Error.StatusCode, exception.Error.Code));
        }

        using (var forbidden = Create((request, _) => request.RequestUri!.AbsolutePath.Contains("/score/ranking", StringComparison.Ordinal) ? Error(HttpStatusCode.Forbidden, 403) : null))
        {
            var exception = await Assert.ThrowsAsync<ApiException>(() => forbidden.Data.GetFriendRankingAsync("maimai", 1820, 4, null, CancellationToken.None));
            Assert.Equal((403, "oauth_forbidden"), (exception.Error.StatusCode, exception.Error.Code));
        }

        using (var failed = Create((request, _) => request.RequestUri!.AbsolutePath.Contains("/score/ranking", StringComparison.Ordinal) ? Error(HttpStatusCode.InternalServerError, 500) : null))
        {
            var exception = await Assert.ThrowsAsync<ApiException>(() => failed.Data.GetFriendRankingAsync("maimai", 1820, 4, null, CancellationToken.None));
            Assert.Equal((502, "oauth_upstream_error"), (exception.Error.StatusCode, exception.Error.Code));
            Assert.True(failed.Session.GetStatus().Authenticated);
        }
    }

    [Fact]
    public async Task Collections_proxies_allowed_types_maps_items_to_camel_case_and_handles_404_and_validation()
    {
        using var h = Create(SuccessData);

        var response = await h.Data.GetCollectionsAsync("chunithm", "characters", CancellationToken.None);
        Assert.Equal("chunithm", response.Game);
        Assert.Equal("characters", response.Type);
        Assert.Equal(2, response.Items.Count);
        var first = response.Items[0];
        Assert.Equal("1", first.Id?.GetRawText());
        Assert.Equal("初代", first.Name);
        Assert.Equal("\"rainbow\"", first.Color?.GetRawText());
        Assert.Equal("5", first.Level?.GetRawText());
        Assert.Equal("\"说明\"", first.Description?.GetRawText());
        Assert.Equal("\"2024-01-01\"", first.ReleaseDate?.GetRawText());
        Assert.Equal("True", first.Required?.GetRawText(), ignoreCase: true);
        var second = response.Items[1];
        Assert.Equal("二代", second.Name);
        Assert.Equal("\"3\"", second.Level?.GetRawText());
        Assert.Equal(JsonValueKind.Object, second.Required?.ValueKind);

        var json = JsonSerializer.Serialize(response, BackendJson.Options);
        using (var document = JsonDocument.Parse(json))
        {
            var root = document.RootElement;
            Assert.Equal("chunithm", root.GetProperty("game").GetString());
            Assert.Equal("characters", root.GetProperty("type").GetString());
            var item = root.GetProperty("items")[0];
            Assert.Equal("初代", item.GetProperty("name").GetString());
            Assert.True(item.TryGetProperty("releaseDate", out var releaseDate));
            Assert.Equal("2024-01-01", releaseDate.GetString());
            Assert.True(item.TryGetProperty("required", out _));
            Assert.False(item.TryGetProperty("release_date", out _));
        }

        var trophies = await h.Data.GetCollectionsAsync("maimai", "trophies", CancellationToken.None);
        Assert.Equal(2, trophies.Items.Count);
        var collectionRequests = h.Handler.Requests.Where(r => r.Url.Contains("/player/characters", StringComparison.Ordinal) || r.Url.Contains("/player/trophies", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, collectionRequests.Count);
        Assert.Contains(collectionRequests, r => new Uri(r.Url).AbsolutePath == "/api/v0/user/chunithm/player/characters");
        Assert.Contains(collectionRequests, r => new Uri(r.Url).AbsolutePath == "/api/v0/user/maimai/player/trophies");
        Assert.All(collectionRequests, r => Assert.Equal(new[] { "Bearer access-1" }, r.AuthorizationValues));

        foreach (var badType in new[] { "passkey", "config", "secrets", "email", "password", "" })
        {
            var invalidType = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetCollectionsAsync("maimai", badType, CancellationToken.None));
            Assert.Equal((400, "invalid_request"), (invalidType.Error.StatusCode, invalidType.Error.Code));
        }

        // Unsupported game/type combinations must be rejected before calling an upstream route
        // that does not exist (maimai characters and chunithm frames both fail upstream).
        foreach (var (game, unsupported) in new[] { ("maimai", "characters"), ("chunithm", "frames") })
        {
            var requestsBefore = h.Handler.Requests.Count;
            var invalidCombo = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetCollectionsAsync(game, unsupported, CancellationToken.None));
            Assert.Equal((400, "invalid_request"), (invalidCombo.Error.StatusCode, invalidCombo.Error.Code));
            Assert.Equal(requestsBefore, h.Handler.Requests.Count);
        }

        var invalidGame = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetCollectionsAsync("weibo", "trophies", CancellationToken.None));
        Assert.Equal((400, "invalid_request"), (invalidGame.Error.StatusCode, invalidGame.Error.Code));
        Assert.Contains("OAuth collections ok", h.DataLog.AllText);
    }

    [Fact]
    public async Task Collections_404_returns_empty_items_and_403_maps_to_forbidden()
    {
        using (var notFound = Create((request, _) => request.RequestUri!.AbsolutePath.Contains("/player/", StringComparison.Ordinal) ? Error(HttpStatusCode.NotFound, 404) : null))
        {
            var response = await notFound.Data.GetCollectionsAsync("maimai", "frames", CancellationToken.None);
            Assert.Empty(response.Items);
        }

        using (var forbidden = Create((request, _) => request.RequestUri!.AbsolutePath.Contains("/player/", StringComparison.Ordinal) ? Error(HttpStatusCode.Forbidden, 403) : null))
        {
            var exception = await Assert.ThrowsAsync<ApiException>(() => forbidden.Data.GetCollectionsAsync("maimai", "icons", CancellationToken.None));
            Assert.Equal((403, "oauth_forbidden"), (exception.Error.StatusCode, exception.Error.Code));
        }
    }

    [Fact]
    public async Task Data_401_on_friends_or_scores_invalidates_session()
    {
        using (var friends401 = Create((request, _) => request.RequestUri!.AbsolutePath == "/api/v0/user/friends" ? Error(HttpStatusCode.Unauthorized, 401) : null))
        {
            var exception = await Assert.ThrowsAsync<ApiException>(() => friends401.Data.GetFriendsAsync(CancellationToken.None));
            Assert.Equal((401, "oauth_required"), (exception.Error.StatusCode, exception.Error.Code));
            Assert.False(friends401.Session.GetStatus().Authenticated);
            Assert.False(File.Exists(friends401.Env.TokenFile));
        }

        using (var scores401 = Create((request, _) =>
               {
                   var path = request.RequestUri!.AbsolutePath;
                   if (path == "/api/v0/user/chunithm/player")
                   {
                       return RoutingHttpHandler.Ok(OAuthFixtures.ChuniPlayerJson);
                   }

                   return path == "/api/v0/user/chunithm/player/scores" ? Error(HttpStatusCode.Unauthorized, 401) : null;
               }))
        {
            var exception = await Assert.ThrowsAsync<ApiException>(() => scores401.Data.GetScoresAsync("chunithm", CancellationToken.None));
            Assert.Equal((401, "oauth_required"), (exception.Error.StatusCode, exception.Error.Code));
            Assert.False(scores401.Session.GetStatus().Authenticated);
            Assert.False(File.Exists(scores401.Env.TokenFile));
        }
    }

    [Fact]
    public async Task Logs_never_contain_tokens_secrets_usernames_ids_or_full_urls_across_all_data_calls()
    {
        using var h = Create(SuccessData);

        await h.Data.GetMaimaiSnapshotAsync(CancellationToken.None);
        await h.Data.GetChunithmSnapshotAsync(CancellationToken.None);
        await h.Data.GetScoresAsync("maimai", CancellationToken.None);
        await h.Data.GetScoresAsync("chunithm", CancellationToken.None);
        await h.Data.GetFriendsAsync(CancellationToken.None);
        await h.Data.GetFriendRankingAsync("maimai", 1820, 4, "dx", CancellationToken.None);
        await h.Data.GetCollectionsAsync("chunithm", "characters", CancellationToken.None);

        var logs = h.AllLogs;
        Assert.Contains("OAuth GET maimai_player", logs);
        Assert.Contains("OAuth GET chuni_scores", logs);
        Assert.Contains("OAuth GET friends", logs);
        Assert.Contains("OAuth GET ranking", logs);
        Assert.Contains("OAuth GET collections", logs);
        foreach (var forbidden in new[]
                 {
                     "access-1", "refresh-1", "test-secret", "oauth.test", "/api/", "Authorization", "Bearer",
                     "888888888888888", "理论值", "alice", "bob", "好友A", "10001", "10002", "1820", "982",
                 })
        {
            Assert.DoesNotContain(forbidden, logs);
        }
    }

    // ---------- upstream 401 -> single-flight refresh -> retry once ----------

    [Fact]
    public async Task Upstream_401_triggers_refresh_once_and_retries_snapshot_with_new_access_token()
    {
        using var h = Create((request, body) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (!path.StartsWith("/api/v0/user/", StringComparison.Ordinal) || path == "/api/v0/user/profile")
            {
                return null;
            }

            var auth = request.Headers.TryGetValues("Authorization", out var values) ? values.FirstOrDefault() : null;
            return auth == "Bearer access-2" ? SuccessData(request, body) : Error(HttpStatusCode.Unauthorized, 401, "invalid_token");
        });

        var snapshot = await h.Data.GetMaimaiSnapshotAsync(CancellationToken.None);

        Assert.Empty(snapshot.Warnings);
        Assert.Single(snapshot.Best15);
        Assert.Equal(4, snapshot.SearchScores.Count);
        Assert.Empty(snapshot.Recents);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(2, snapshot.FeaturedSongProgress!.History.Count);

        var refreshRequests = h.Handler.Requests.Where(IsRefreshPost).ToList();
        Assert.Single(refreshRequests);
        var refreshForm = ParseForm(refreshRequests[0].Body);
        Assert.Equal("refresh-1", refreshForm["refresh_token"]);
        Assert.Equal("test-client", refreshForm["client_id"]);
        Assert.Equal("test-secret", refreshForm["client_secret"]);
        Assert.False(refreshRequests[0].HasAuthorization);

        var stored = new OAuthTokenStore(h.Env.Config, new FakeTokenProtector()).Load();
        Assert.NotNull(stored);
        Assert.Equal("access-2", stored!.AccessToken);
        Assert.Equal("refresh-2", stored.RefreshToken);
        Assert.True(h.Session.GetStatus().Authenticated);
        Assert.Equal("access-2", await h.Session.GetAccessTokenAsync(CancellationToken.None));

        var dataRequests = h.Handler.Requests.Where(r => new Uri(r.Url).AbsolutePath.StartsWith("/api/v0/user/", StringComparison.Ordinal) && new Uri(r.Url).AbsolutePath != "/api/v0/user/profile").ToList();
        Assert.Contains(dataRequests, r => Bearer(r) == "Bearer access-1");
        Assert.Contains(dataRequests, r => Bearer(r) == "Bearer access-2");
        Assert.All(dataRequests.Where(r => Bearer(r) == "Bearer access-2"), r => Assert.Equal("GET", r.Method));
        Assert.Contains("OAuth maimai snapshot ok", h.DataLog.AllText);
        Assert.DoesNotContain("access-1", h.AllLogs);
        Assert.DoesNotContain("access-2", h.AllLogs);
        Assert.DoesNotContain("refresh-1", h.AllLogs);
        Assert.DoesNotContain("refresh-2", h.AllLogs);
        Assert.DoesNotContain("invalid_token", h.AllLogs);
    }

    [Fact]
    public async Task Upstream_401_with_invalid_grant_refresh_clears_session_and_returns_oauth_required()
    {
        using var h = Create(
            (request, body) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (!path.StartsWith("/api/v0/user/", StringComparison.Ordinal) || path == "/api/v0/user/profile")
                {
                    return null;
                }

                return Error(HttpStatusCode.Unauthorized, 401, "invalid_token");
            },
            preHandler: (request, body) =>
                request.Method == HttpMethod.Post
                && request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath
                && body is not null
                && body.Contains("grant_type=refresh_token", StringComparison.Ordinal)
                    ? RoutingHttpHandler.Json(HttpStatusCode.BadRequest, "{\"error\":\"invalid_grant\",\"error_description\":\"raw-refresh-grant-marker\"}")
                    : null);

        var exception = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetMaimaiSnapshotAsync(CancellationToken.None));

        Assert.Equal((401, "oauth_required"), (exception.Error.StatusCode, exception.Error.Code));
        Assert.Equal("登录已失效，请重新登录", exception.Error.Message);
        Assert.DoesNotContain("raw-refresh-grant-marker", exception.Error.Message);
        Assert.Single(h.Handler.Requests.Where(IsRefreshPost));
        Assert.False(h.Session.GetStatus().Authenticated);
        Assert.False(File.Exists(h.Env.TokenFile));
        Assert.Null(new OAuthTokenStore(h.Env.Config, new FakeTokenProtector()).Load());
        Assert.DoesNotContain(h.Handler.Requests, r => Bearer(r) == "Bearer access-2");
        Assert.DoesNotContain("access-1", h.AllLogs);
        Assert.DoesNotContain("refresh-1", h.AllLogs);
        Assert.DoesNotContain("raw-refresh-grant-marker", h.AllLogs);
    }

    [Fact]
    public async Task Upstream_401_after_refresh_retry_also_401_invalidates_refreshed_session()
    {
        using var h = Create((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (!path.StartsWith("/api/v0/user/", StringComparison.Ordinal) || path == "/api/v0/user/profile")
            {
                return null;
            }

            // Always rejects, including the freshly refreshed token.
            return Error(HttpStatusCode.Unauthorized, 401, "invalid_token");
        });

        var exception = await Assert.ThrowsAsync<ApiException>(() => h.Data.GetMaimaiSnapshotAsync(CancellationToken.None));

        Assert.Equal((401, "oauth_required"), (exception.Error.StatusCode, exception.Error.Code));
        var refreshRequests = h.Handler.Requests.Where(IsRefreshPost).ToList();
        Assert.Single(refreshRequests); // no refresh loop
        Assert.Equal("refresh-1", ParseForm(refreshRequests[0].Body)["refresh_token"]);
        var dataRequests = h.Handler.Requests.Where(r => new Uri(r.Url).AbsolutePath.StartsWith("/api/v0/user/", StringComparison.Ordinal) && new Uri(r.Url).AbsolutePath != "/api/v0/user/profile").ToList();
        Assert.Equal(new[] { "Bearer access-1", "Bearer access-2" }, dataRequests.Select(Bearer).ToArray());
        Assert.False(h.Session.GetStatus().Authenticated);
        Assert.False(File.Exists(h.Env.TokenFile));
        Assert.Null(new OAuthTokenStore(h.Env.Config, new FakeTokenProtector()).Load());
        Assert.DoesNotContain("access-2", h.AllLogs);
    }

    [Fact]
    public async Task Concurrent_data_requests_meeting_401_share_one_refresh_retry_and_save_rotated_token()
    {
        using var env = new OAuthTestEnv();
        var refreshCalls = 0;
        var handler = new RoutingHttpHandler(async (request, body, ct) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Post && path == OAuthConfig.TokenPath)
            {
                if (body is not null && body.Contains("grant_type=refresh_token", StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref refreshCalls);
                    await Task.Delay(150, ct);
                    return RoutingHttpHandler.Ok(OAuthFixtures.RefreshedTokenJson);
                }

                return RoutingHttpHandler.Ok(OAuthFixtures.TokenJson);
            }

            if (path == "/api/v0/user/profile")
            {
                return RoutingHttpHandler.Ok(OAuthFixtures.ProfileJson);
            }

            if (path == "/api/v0/user/friends")
            {
                var auth = request.Headers.TryGetValues("Authorization", out var values) ? values.FirstOrDefault() : null;
                return auth == "Bearer access-2"
                    ? RoutingHttpHandler.Ok(OAuthFixtures.FriendsJson)
                    : Error(HttpStatusCode.Unauthorized, 401, "invalid_token");
            }

            return RoutingHttpHandler.Json(HttpStatusCode.NotFound, "{}");
        });
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));
        var apiLog = new CapturingLogger<LxnsOAuthApiClient>();
        var api = new LxnsOAuthApiClient(env.Config, apiLog, handler);
        var store = new OAuthTokenStore(env.Config, new FakeTokenProtector());
        var sessionLog = new CapturingLogger<OAuthSessionService>();
        var session = new OAuthSessionService(env.Config, api, store, clock, sessionLog);
        await OAuthFixtures.LoginAsync(session);
        var data = new OAuthDataService(
            session,
            api,
            new MetadataProvider(FakeMetadataSource.Returning(TestData.FullCatalog), MetadataProvider.DefaultTtl, clock),
            new ChuniMetadataProvider(FakeChuniMetadataSource.Returning(ChuniTestData.FullCatalog), ChuniMetadataProvider.DefaultTtl, clock),
            new CapturingLogger<OAuthDataService>(),
            clock);

        using var _ = env;
        var tasks = Enumerable.Range(0, 8).Select(_ => data.GetFriendsAsync(CancellationToken.None)).ToArray();
        var results = await Task.WhenAll(tasks);

        Assert.All(results, result => Assert.Equal(2, result.Friends.Count));
        Assert.Equal(1, refreshCalls);
        var refreshRequests = handler.Requests.Where(IsRefreshPost).ToList();
        Assert.Single(refreshRequests);
        Assert.Equal("refresh-1", ParseForm(refreshRequests[0].Body)["refresh_token"]);

        var stored = store.Load();
        Assert.NotNull(stored);
        Assert.Equal("access-2", stored!.AccessToken);
        Assert.Equal("refresh-2", stored.RefreshToken);
        Assert.True(session.GetStatus().Authenticated);

        var friendsRequests = handler.Requests.Where(r => new Uri(r.Url).AbsolutePath == "/api/v0/user/friends").ToList();
        Assert.Equal(8, friendsRequests.Count(r => Bearer(r) == "Bearer access-2"));
        var logs = sessionLog.AllText + "\n" + apiLog.AllText;
        Assert.DoesNotContain("access-1", logs);
        Assert.DoesNotContain("access-2", logs);
        Assert.DoesNotContain("refresh-1", logs);
        Assert.DoesNotContain("refresh-2", logs);
        Assert.DoesNotContain("alice", logs);
        Assert.DoesNotContain("10001", logs);
    }
}
