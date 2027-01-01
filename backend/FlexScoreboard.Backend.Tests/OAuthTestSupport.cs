using System.Net;
using System.Text;
using FlexScoreboard.Backend.OAuth;

namespace FlexScoreboard.Backend.Tests;

internal sealed class OAuthTestEnv : IDisposable
{
    public OAuthTestEnv(string? clientSecret = "test-secret", string clientId = "test-client")
    {
        Directory = Path.Combine(Path.GetTempPath(), "flexscoreboard-oauth-tests-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
        Config = new OAuthConfig
        {
            ClientId = clientId,
            ClientSecret = clientSecret,
            RedirectUri = "http://127.0.0.1:5199/oauth/callback",
            BaseUrl = "https://oauth.test",
            ConfigFile = Path.Combine(Directory, "lxns-oauth.json"),
            TokenFile = Path.Combine(Directory, "oauth-tokens.bin"),
            Scope = OAuthConfig.DefaultScope,
        };
    }

    public string Directory { get; }

    public OAuthConfig Config { get; }

    public string TokenFile => Config.TokenFile;

    public void Dispose()
    {
        try
        {
            if (System.IO.Directory.Exists(Directory))
            {
                System.IO.Directory.Delete(Directory, recursive: true);
            }
        }
        catch (Exception)
        {
        }
    }
}

/// <summary>Reversible non-plaintext transform so tests can assert the token file is encrypted.</summary>
internal sealed class FakeTokenProtector : ITokenProtector
{
    public string Name => "fake-xor";

    public int ProtectCalls { get; private set; }

    public int UnprotectCalls { get; private set; }

    public byte[] Protect(byte[] plaintext)
    {
        ProtectCalls++;
        return plaintext.Select(b => (byte)(b ^ 0x5A)).ToArray();
    }

    public byte[] Unprotect(byte[] ciphertext)
    {
        UnprotectCalls++;
        return ciphertext.Select(b => (byte)(b ^ 0x5A)).ToArray();
    }
}

internal sealed record CapturedOAuthRequest(string Method, string Url, string? Body, bool HasAuthorization, string[] AuthorizationValues);

internal sealed class RoutingHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, string?, CancellationToken, Task<HttpResponseMessage>> _handler;
    private readonly List<CapturedOAuthRequest> _requests = new();

    public RoutingHttpHandler(Func<HttpRequestMessage, string?, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        _handler = handler;
    }

    public RoutingHttpHandler(Func<HttpRequestMessage, string?, HttpResponseMessage?> handler)
        : this((request, body, _) =>
        {
            var response = handler(request, body);
            return Task.FromResult(response ?? Json(HttpStatusCode.NotFound, "{\"success\":false,\"code\":404,\"message\":\"not found\"}"));
        })
    {
    }

    public IReadOnlyList<CapturedOAuthRequest> Requests
    {
        get
        {
            lock (_requests)
            {
                return _requests.ToArray();
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var hasAuthorization = request.Headers.TryGetValues("Authorization", out var values);
        var captured = new CapturedOAuthRequest(
            request.Method.Method,
            request.RequestUri!.ToString(),
            body,
            hasAuthorization,
            hasAuthorization ? values!.ToArray() : Array.Empty<string>());
        lock (_requests)
        {
            _requests.Add(captured);
        }

        return await _handler(request, body, cancellationToken).ConfigureAwait(false);
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Ok(string json) => Json(HttpStatusCode.OK, json);
}

internal static class OAuthFixtures
{
    public const string TokenJson = """
        {"access_token":"access-1","token_type":"Bearer","expires_in":900,"refresh_token":"refresh-1","scope":"read_player read_user_profile openid profile"}
        """;

    public const string RefreshedTokenJson = """
        {"access_token":"access-2","token_type":"Bearer","expires_in":900,"refresh_token":"refresh-2","scope":"read_player read_user_profile openid profile"}
        """;

    public const string ProfileJson = """
        {"success":true,"code":200,"message":"","data":{"id":123,"username":"lxns-user","name":"测试用户","email":"user@example.test","email_verified":true,"permission":"user"}}
        """;

    public const string MaimaiPlayerJson = """
        {"success":true,"code":200,"message":"","data":{"name":"理论值","rating":16633,"friend_code":888888888888888,"course_rank":23,"class_rank":25,"star":0,"trophy":{"id":-1,"name":"理论值","genre":"","color":"Rainbow"},"icon":{"id":1,"name":"","genre":""},"upload_time":"2026-12-19T09:57:59Z"}}
        """;

    public const string MaimaiBestsJson = """
        {"success":true,"code":200,"message":"","data":{"standard_total":11712,"dx_total":4921,"standard":[{"id":834,"song_name":"PANDORA PARADOXXX","level":"15","level_index":4,"achievements":101,"fc":"app","fs":"fsdp","dx_score":4026,"dx_star":5,"dx_rating":338.68,"rate":"sssp","type":"standard","upload_time":"2026-12-19T09:57:59Z"}],"dx":[{"id":1820,"song_name":"Xaleid◆scopiX","level":"15","level_index":4,"achievements":101,"fc":"app","fs":"fsdp","dx_score":6666,"dx_star":5,"dx_rating":338.68,"rate":"sssp","type":"dx","upload_time":"2026-12-19T09:57:59Z"}],"standard_selections":[{"id":1687,"song_name":"MarbleBlue.","level":"12+","level_index":2,"achievements":100.1603,"fc":"fcp","fs":"sync","dx_score":1798,"dx_star":1,"dx_rating":279.08665992,"rate":"sss","type":"dx","upload_time":"2026-01-03T10:38:59Z"}],"dx_selections":[{"id":1869,"song_name":"ホラフキパペット","level":"13+","level_index":3,"achievements":98.8232,"fc":null,"fs":null,"dx_score":1970,"dx_star":1,"dx_rating":272.83109056,"rate":"sp","type":"dx","upload_time":"2026-12-19T10:23:34Z"}]}}
        """;

    public const string MaimaiScoresJson = """
        {"success":true,"code":200,"message":"","data":[{"id":1820,"song_name":"Xaleid◆scopiX","level":"15","level_index":4,"achievements":101,"fc":"app","fs":"fsdp","dx_score":6666,"dx_star":5,"dx_rating":338.68,"rate":"sssp","type":"dx","play_time":"2026-12-19T07:00:00Z","upload_time":"2026-12-19T09:57:59Z"},{"id":834,"song_name":"PANDORA PARADOXXX","level":"15","level_index":4,"achievements":100.5,"fc":"fcp","fs":"fsd","dx_score":4026,"dx_star":5,"dx_rating":320.9,"rate":"sssp","type":"standard","play_time":"2026-12-18T07:00:00Z","upload_time":"2026-12-18T09:57:59Z"},{"id":1,"song_name":"Song 1","level":"13+","level_index":3,"achievements":99.5,"fc":"fc","fs":"sync","dx_score":2000,"dx_star":3,"dx_rating":280.2,"rate":"sss","type":"dx","play_time":"2026-12-17T07:00:00Z","upload_time":"2026-12-17T09:57:59Z"},{"id":2,"song_name":"Song 2","level":"13+","level_index":3,"achievements":98.0,"fc":null,"fs":null,"dx_score":1500,"dx_star":2,"dx_rating":200.1,"rate":"s","type":"standard","play_time":"2026-12-16T07:00:00Z","upload_time":"2026-12-16T09:57:59Z"}]}
        """;

    public const string MaimaiHeatmapJson = """
        {"success":true,"code":200,"message":"","data":{"2026-01-03":56,"2025-07-29":671,"2025-08-04":39}}
        """;

    public const string MaimaiHistoryJson = """
        {"success":true,"code":200,"message":"","data":[{"id":1820,"song_name":"Xaleid◆scopiX","level":"15","level_index":4,"achievements":100.2,"fc":"fc","fs":"fsd","dx_score":6500,"dx_star":4,"dx_rating":320.1,"rate":"sss","type":"dx","upload_time":"2026-12-17T09:57:59Z"},{"id":1820,"song_name":"Xaleid◆scopiX","level":"15","level_index":4,"achievements":101,"fc":"app","fs":"fsdp","dx_score":6666,"dx_star":5,"dx_rating":338.68,"rate":"sssp","type":"dx","play_time":"2026-12-19T07:00:00Z","upload_time":"2026-12-19T09:57:59Z"}]}
        """;

    public const string ChuniPlayerJson = """
        {"success":true,"code":200,"message":"","data":{"name":"理论值","level":99,"rating":17.41,"rating_possession":"rainbow","friend_code":888888888888888,"class_emblem":{"base":6,"medal":6},"reborn_count":0,"over_power":126001,"over_power_progress":100,"currency":0,"total_currency":0,"total_play_count":0,"trophy":{"id":-1,"name":"理论值","color":"rainbow"},"character":{"id":1,"name":"","level":200},"upload_time":"2026-12-19T14:36:10Z"}}
        """;

    public const string ChuniBestsJson = """
        {"success":true,"code":200,"message":"","data":{"bests":[{"id":982,"song_name":"The Metaverse","level":"15+","level_index":3,"score":1010000,"rating":17.85,"over_power":93.5,"clear":"catastrophy","full_combo":"alljusticecritical","full_chain":"fullchain","rank":"sssp","upload_time":"2026-12-19T14:36:10Z"}],"selections":[{"id":1687,"song_name":"MarbleBlue.","level":"12+","level_index":2,"score":1008000,"rating":17.2,"over_power":70,"clear":"clear","full_combo":"fullcombo","full_chain":null,"rank":"sss"}],"new_bests":[{"id":2838,"song_name":"神鳴","level":"15+","level_index":3,"score":1010000,"rating":17.75,"over_power":93,"clear":"catastrophy","full_combo":"alljustice","full_chain":"fullchain2","rank":"sssp"}]}}
        """;

    public const string ChuniScoresJson = """
        {"success":true,"code":200,"message":"","data":[{"id":982,"song_name":"The Metaverse","level":"15+","level_index":3,"score":1010000,"rating":17.85,"over_power":93.5,"clear":"catastrophy","full_combo":"alljusticecritical","full_chain":"fullchain","rank":"sssp","play_time":"2026-12-19T07:00:00Z","upload_time":"2026-12-19T14:36:10Z"},{"id":2838,"song_name":"神鳴","level":"15+","level_index":3,"score":1010000,"rating":17.75,"over_power":93,"clear":"catastrophy","full_combo":"alljustice","full_chain":"fullchain2","rank":"sssp","play_time":"2026-12-18T07:00:00Z","upload_time":"2026-12-18T14:36:10Z"},{"id":1687,"song_name":"MarbleBlue.","level":"12+","level_index":2,"score":1008000,"rating":17.2,"over_power":70,"clear":"clear","full_combo":"fullcombo","full_chain":null,"rank":"sss","play_time":"2026-12-17T07:00:00Z","upload_time":"2026-12-17T14:36:10Z"},{"id":834,"song_name":"No FC","level":"13","level_index":3,"score":990000,"rating":15.0,"over_power":10,"clear":"failed","full_combo":null,"full_chain":"fullchain","rank":"s","upload_time":"2026-12-16T14:36:10Z"}]}
        """;

    public const string ChuniHeatmapJson = """
        {"success":true,"code":200,"message":"","data":{"2026-01-03":56,"2025-07-29":671,"2025-08-04":39}}
        """;

    public const string ChuniHistoryJson = """
        {"success":true,"code":200,"message":"","data":[{"id":982,"song_name":"The Metaverse","level":"15+","level_index":3,"score":1005000,"rating":17.2,"over_power":60,"clear":"clear","full_combo":"fullcombo","full_chain":null,"rank":"sss","play_time":"2026-12-17T07:00:00Z","upload_time":"2026-12-17T09:00:00Z"},{"id":982,"song_name":"The Metaverse","level":"15+","level_index":3,"score":1010000,"rating":17.85,"over_power":93.5,"clear":"catastrophy","full_combo":"alljusticecritical","full_chain":"fullchain","rank":"sssp","play_time":"2026-12-19T07:00:00Z","upload_time":"2026-12-19T09:00:00Z"}]}
        """;

    public const string FriendsJson = """
        {"success":true,"code":200,"message":"","data":{"friends":[{"user_id":10001,"username":"alice","remark":"好友A","is_favorite":true,"friends_since":"2025-01-02T03:04:05Z","games":{"maimai":{"state":"visible","profile":{"name":"一号","rating":15555,"course_rank":22,"class_rank":24,"star":1,"trophy":{"id":1,"name":"称号","color":"rainbow"},"icon":{"id":3},"upload_time":"2026-12-19T09:00:00Z"}},"chunithm":{"state":"unbound"}}},{"user_id":10002,"username":"bob","is_favorite":false,"games":{"maimai":{"state":"private"},"chunithm":{"state":"visible","profile":{"name":"二号","rating":16.25,"rating_possession":"gold","level":80,"reborn_count":2,"class_emblem":{"base":5,"medal":4},"over_power":5000.5,"over_power_progress":0.5,"trophy":{"name":"中二称号"},"character":{"id":7},"upload_time":"2026-12-19T10:00:00Z"}}}}]}}
        """;

    public const string RankingJson = """
        {"success":true,"code":200,"message":"","data":[{"user_id":10001,"username":"alice","remark":"好友A","name":"一号","icon_id":3,"achievements":100.5,"dx_score":2600,"dx_star":4,"rate":"sssp","fc":"app","fs":"fsdp","upload_time":"2026-12-19T09:00:00Z"},{"user_id":10002,"username":"bob","name":"二号","score":1010000,"rank":"sssp","clear":"catastrophy","full_combo":"alljusticecritical","full_chain":"fullchain","over_power":93.5,"upload_time":"2026-12-19T10:00:00Z"}]}
        """;

    public const string CollectionsJson = """
        {"success":true,"code":200,"message":"","data":[{"id":1,"name":"初代","color":"rainbow","level":5,"description":"说明","release_date":"2024-01-01","required":true},{"id":2,"name":"二代","color":"gold","level":"3","required":{"maimai":true}}]}
        """;

    /// <summary>Routes the token endpoint and user profile by default; returns null for everything else.</summary>
    public static HttpResponseMessage? RouteAuth(HttpRequestMessage request, string? body)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (request.Method == HttpMethod.Post && path == OAuthConfig.TokenPath)
        {
            var isRefresh = body is not null && body.Contains("grant_type=refresh_token", StringComparison.Ordinal);
            return RoutingHttpHandler.Ok(isRefresh ? RefreshedTokenJson : TokenJson);
        }

        if (request.Method == HttpMethod.Get && path == "/api/v0/user/profile")
        {
            return RoutingHttpHandler.Ok(ProfileJson);
        }

        return null;
    }

    public static async Task LoginAsync(OAuthSessionService session)
    {
        session.Start();
        var status = await session.ExchangeManuallyAsync("test-code", CancellationToken.None);
        Assert.True(status.Authenticated);
    }
}
