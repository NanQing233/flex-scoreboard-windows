using System.Net;
using System.Text;
using FlexScoreboard.Backend.OAuth;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.Tests;

public class OAuthAccountTests
{
    private const string TokenA = """
        {"access_token":"access-a","token_type":"Bearer","expires_in":900,"refresh_token":"refresh-a","scope":"read_player read_user_profile openid profile"}
        """;

    private const string TokenB = """
        {"access_token":"access-b","token_type":"Bearer","expires_in":900,"refresh_token":"refresh-b","scope":"read_player read_user_profile openid profile"}
        """;

    private const string ProfileA = """
        {"success":true,"code":200,"message":"","data":{"id":"acct-a","name":"账号甲","permission":"user"}}
        """;

    private const string ProfileB = """
        {"success":true,"code":200,"message":"","data":{"id":"acct-b","name":"账号乙","permission":"user"}}
        """;

    private const string PlayerA = """
        {"success":true,"code":200,"message":"","data":{"name":"账号甲","rating":1,"friend_code":1}}
        """;

    private const string PlayerB = """
        {"success":true,"code":200,"message":"","data":{"name":"账号乙","rating":2,"friend_code":2}}
        """;

    private const string ScoresA = """
        {"success":true,"code":200,"message":"","data":[{"id":900001,"song_name":"甲曲专属","level":"15","level_index":4,"achievements":100.5,"fc":"fc","fs":"fs","dx_score":1000,"dx_star":1,"dx_rating":200,"rate":"sss","type":"standard","future_marker":"raw-account-a"}]}
        """;

    private const string ScoresB = """
        {"success":true,"code":200,"message":"","data":[{"id":900002,"song_name":"乙曲专属","level":"14","level_index":3,"achievements":99.5,"fc":"fcp","fs":"sync","dx_score":900,"dx_star":1,"dx_rating":180,"rate":"ss","type":"dx","future_marker":"raw-account-b"}]}
        """;

    [Fact]
    public async Task Legacy_single_account_dpapi_file_is_listed_by_the_accounts_route()
    {
        Assert.True(OperatingSystem.IsWindows());
        using var env = new OAuthTestEnv();
        var legacy = """
            {"accessToken":"legacy-access-token","refreshToken":"legacy-refresh-token","expiresAt":"2026-12-21T00:00:00+00:00","scope":"read_player read_user_profile openid profile","tokenType":"Bearer","user":{"id":"old-1","name":"旧账号"}}
            """;
        var protector = new DpapiTokenProtector();
        File.WriteAllBytes(env.TokenFile, protector.Protect(Encoding.UTF8.GetBytes(legacy)));
        var raw = Encoding.UTF8.GetString(File.ReadAllBytes(env.TokenFile));
        Assert.DoesNotContain("legacy-access-token", raw);
        Assert.DoesNotContain("legacy-refresh-token", raw);
        Assert.Equal("dpapi", protector.Name);

        var handler = new RoutingHttpHandler((_, _) => throw new InvalidOperationException("listing a migrated account must not call upstream"));
        using var world = Create(env, handler, protector, hold: false);
        var status = world.Session.GetStatus();
        Assert.True(status.Authenticated);
        Assert.Equal("old-1", status.ActiveAccountId);
        Assert.Equal("旧账号", status.User?.Name);
        Assert.Null(status.LastAuthorizedAccountId);
        Assert.Equal("legacy-access-token", await world.Session.GetAccessTokenAsync(CancellationToken.None));

        await using var host = await OAuthRouteHost.StartAsync(world.Session, world.Data);
        var accounts = await host.Client.GetAsync("/api/oauth/accounts");
        var body = await accounts.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, accounts.StatusCode);
        Assert.Contains("\"activeAccountId\":\"old-1\"", body);
        Assert.Contains("\"id\":\"old-1\"", body);
        Assert.Contains("\"name\":\"旧账号\"", body);
        Assert.Contains("\"active\":true", body);
        Assert.DoesNotContain("legacy-access-token", body);
        Assert.DoesNotContain("legacy-refresh-token", body);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Second_authorization_keeps_the_current_account_and_records_the_new_one()
    {
        using var env = new OAuthTestEnv();
        using var world = Create(env, CreateUpstream(hold: null), new FakeTokenProtector(), hold: false);
        await AuthorizeAsync(world.Session, "code-a");
        var first = world.Session.GetStatus();
        Assert.Equal("acct-a", first.ActiveAccountId);
        Assert.Equal("acct-a", first.LastAuthorizedAccountId);
        Assert.Equal("账号甲", first.User?.Name);
        Assert.True(Assert.Single(first.Accounts).Active);

        await AuthorizeAsync(world.Session, "code-b");
        var second = world.Session.GetStatus();

        Assert.Equal("acct-a", second.ActiveAccountId);
        Assert.Equal("acct-b", second.LastAuthorizedAccountId);
        Assert.NotEqual(first.SessionRevision, second.SessionRevision);
        Assert.Equal("账号甲", second.User?.Name);
        Assert.Equal("access-a", await world.Session.GetAccessTokenAsync(CancellationToken.None));
        Assert.Equal(2, second.Accounts.Count);
        Assert.Equal(("acct-a", "账号甲", true), (second.Accounts[0].Id, second.Accounts[0].Name, second.Accounts[0].Active));
        Assert.Equal(("acct-b", "账号乙", false), (second.Accounts[1].Id, second.Accounts[1].Name, second.Accounts[1].Active));

        await using var host = await OAuthRouteHost.StartAsync(world.Session, world.Data);
        var statusBody = await (await host.Client.GetAsync("/api/oauth/status")).Content.ReadAsStringAsync();
        var accountsBody = await (await host.Client.GetAsync("/api/oauth/accounts")).Content.ReadAsStringAsync();
        Assert.Contains("\"sessionRevision\":", statusBody);
        Assert.Contains("\"lastAuthorizedAccountId\":\"acct-b\"", statusBody);
        Assert.Contains("\"activeAccountId\":\"acct-a\"", statusBody);
        Assert.Contains("\"accounts\":", statusBody);
        Assert.Contains("\"id\":\"acct-b\"", accountsBody);
        Assert.Contains("\"active\":false", accountsBody);
        Assert.DoesNotContain("access-a", statusBody + accountsBody);
        Assert.DoesNotContain("refresh-b", statusBody + accountsBody);
    }

    [Fact]
    public async Task Switch_changes_the_active_account_and_an_in_flight_score_request_returns_account_changed()
    {
        using var env = new OAuthTestEnv();
        var hold = new HoldGate();
        using var world = Create(env, CreateUpstream(hold), new FakeTokenProtector(), hold: true);
        world.Hold = hold;
        await AuthorizeAsync(world.Session, "code-a");
        await AuthorizeAsync(world.Session, "code-b");
        await using var host = await OAuthRouteHost.StartAsync(world.Session, world.Data);

        var pending = host.Client.GetAsync("/api/oauth/scores?game=maimai");
        try
        {
            var entered = await Task.WhenAny(hold.Entered, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.Same(hold.Entered, entered);

            var switched = await host.Client.PostAsync("/api/oauth/switch", Json("{\"accountId\":\"acct-b\"}"));
            var switchedBody = await switched.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
            Assert.Contains("\"activeAccountId\":\"acct-b\"", switchedBody);
            Assert.Contains("\"id\":\"acct-b\"", switchedBody);
            Assert.Contains("\"active\":true", switchedBody);
            Assert.Equal("acct-b", world.Session.GetAccounts().ActiveAccountId);
        }
        finally
        {
            // Release before the host stops, or StopAsync waits on this request forever.
            hold.Release();
        }

        var rejected = await pending;
        var rejectedBody = await rejected.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Contains("\"error\":\"account_changed\"", rejectedBody);
        Assert.Contains("当前账号已变更，请重新加载", rejectedBody);
        Assert.DoesNotContain("甲曲专属", rejectedBody);
        Assert.DoesNotContain("账号甲", rejectedBody);
        Assert.DoesNotContain("raw-account-a", rejectedBody);

        var fresh = await host.Client.GetAsync("/api/oauth/scores?game=maimai");
        var freshBody = await fresh.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        Assert.Contains("账号乙", freshBody);
        Assert.Contains("乙曲专属", freshBody);
        Assert.DoesNotContain("甲曲专属", freshBody);
        Assert.DoesNotContain("账号甲", freshBody);
        Assert.Contains("raw-account-b", freshBody);
        Assert.DoesNotContain("raw-account-a", freshBody);
        var playerCalls = world.Handler.Requests.Where(request => new Uri(request.Url).AbsolutePath == "/api/v0/user/maimai/player").ToList();
        Assert.Equal("Bearer access-b", playerCalls[^1].AuthorizationValues.Single());
    }

    [Fact]
    public async Task Logout_promotes_the_remaining_account_and_new_scores_are_not_the_removed_account()
    {
        using var env = new OAuthTestEnv();
        using var world = Create(env, CreateUpstream(hold: null), new FakeTokenProtector(), hold: false);
        await AuthorizeAsync(world.Session, "code-a");
        await AuthorizeAsync(world.Session, "code-b");
        await using var host = await OAuthRouteHost.StartAsync(world.Session, world.Data);

        var before = await (await host.Client.GetAsync("/api/oauth/scores?game=maimai")).Content.ReadAsStringAsync();
        Assert.Contains("账号甲", before);
        Assert.Contains("甲曲专属", before);

        var logout = await host.Client.PostAsync("/api/oauth/logout", new StringContent(string.Empty));
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);

        var accounts = await (await host.Client.GetAsync("/api/oauth/accounts")).Content.ReadAsStringAsync();
        Assert.Contains("\"activeAccountId\":\"acct-b\"", accounts);
        Assert.Contains("\"id\":\"acct-b\"", accounts);
        Assert.Contains("\"name\":\"账号乙\"", accounts);
        Assert.DoesNotContain("acct-a", accounts);
        Assert.DoesNotContain("账号甲", accounts);

        var after = await (await host.Client.GetAsync("/api/oauth/scores?game=maimai")).Content.ReadAsStringAsync();
        Assert.Contains("账号乙", after);
        Assert.Contains("乙曲专属", after);
        Assert.DoesNotContain("甲曲专属", after);
        Assert.DoesNotContain("账号甲", after);
        var playerCalls = world.Handler.Requests.Where(request => new Uri(request.Url).AbsolutePath == "/api/v0/user/maimai/player").ToList();
        Assert.Equal("Bearer access-b", playerCalls[^1].AuthorizationValues.Single());
        Assert.Equal("acct-b", world.Session.GetStatus().ActiveAccountId);
        Assert.True(world.Session.GetStatus().Authenticated);
    }

    [Fact]
    public async Task Missing_empty_and_unknown_account_ids_are_rejected_without_changing_the_current_account()
    {
        using var env = new OAuthTestEnv();
        using var world = Create(env, CreateUpstream(hold: null), new FakeTokenProtector(), hold: false);
        await AuthorizeAsync(world.Session, "code-a");
        await AuthorizeAsync(world.Session, "code-b");
        await using var host = await OAuthRouteHost.StartAsync(world.Session, world.Data);

        var direct = Assert.Throws<ApiException>(() => world.Session.SwitchAccount(null));
        Assert.Equal((400, "invalid_request"), (direct.Error.StatusCode, direct.Error.Code));
        var blank = Assert.Throws<ApiException>(() => world.Session.SwitchAccount("   "));
        Assert.Equal("invalid_request", blank.Error.Code);

        var cases = new (HttpContent? Content, string Marker)[]
        {
            (null, "不是有效的 JSON"),
            (Json(""), "不是有效的 JSON"),
            (Json("{"), "不是有效的 JSON"),
            (Json("null"), "请求体不能为空"),
            (Json("{}"), "accountId 不能为空"),
            (Json("{\"accountId\":\"\"}"), "accountId 不能为空"),
            (Json("{\"accountId\":\"   \"}"), "accountId 不能为空"),
            (Json("{\"accountId\":\"missing\"}"), "请选择已授权的落雪账号"),
        };

        foreach (var (content, marker) in cases)
        {
            var response = await host.Client.PostAsync("/api/oauth/switch", content);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("\"error\":\"invalid_request\"", body);
            Assert.Contains(marker, body);
            Assert.Equal("acct-a", world.Session.GetAccounts().ActiveAccountId);
            Assert.Equal("access-a", await world.Session.GetAccessTokenAsync(CancellationToken.None));
        }

        var scores = await (await host.Client.GetAsync("/api/oauth/scores?game=maimai")).Content.ReadAsStringAsync();
        Assert.Contains("账号甲", scores);
        Assert.Contains("甲曲专属", scores);
        Assert.DoesNotContain("乙曲专属", scores);
    }

    private static async Task AuthorizeAsync(OAuthSessionService session, string code)
    {
        session.Start();
        var status = await session.ExchangeManuallyAsync(code, CancellationToken.None);
        Assert.True(status.Authenticated);
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static AccountWorld Create(OAuthTestEnv env, RoutingHttpHandler handler, ITokenProtector protector, bool hold)
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));
        var api = new LxnsOAuthApiClient(env.Config, new CapturingLogger<LxnsOAuthApiClient>(), handler);
        var session = new OAuthSessionService(env.Config, api, new OAuthTokenStore(env.Config, protector), clock, new CapturingLogger<OAuthSessionService>());
        var data = new OAuthDataService(
            session,
            api,
            new MetadataProvider(FakeMetadataSource.Returning(TestData.FullCatalog), MetadataProvider.DefaultTtl, clock),
            new ChuniMetadataProvider(FakeChuniMetadataSource.Returning(ChuniTestData.FullCatalog), ChuniMetadataProvider.DefaultTtl, clock),
            new CapturingLogger<OAuthDataService>(),
            clock);
        return new AccountWorld
        {
            Env = env,
            Session = session,
            Data = data,
            Handler = handler,
            Hold = hold ? new HoldGate() : null,
        };
    }

    private static RoutingHttpHandler CreateUpstream(HoldGate? hold) => new(async (request, body, cancellationToken) =>
    {
        var path = request.RequestUri!.AbsolutePath;
        if (request.Method == HttpMethod.Post && path == OAuthConfig.TokenPath)
        {
            return RoutingHttpHandler.Ok(FormValue(body, "code") == "code-b" ? TokenB : TokenA);
        }

        if (request.Method == HttpMethod.Get && path == "/api/v0/user/profile")
        {
            return RoutingHttpHandler.Ok(Bearer(request) == "Bearer access-b" ? ProfileB : ProfileA);
        }

        if (request.Method == HttpMethod.Get && path == "/api/v0/user/maimai/player")
        {
            var token = Bearer(request);
            if (hold is not null && token == "Bearer access-a")
            {
                hold.Enter();
                await hold.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            return RoutingHttpHandler.Ok(token == "Bearer access-b" ? PlayerB : PlayerA);
        }

        if (request.Method == HttpMethod.Get && path == "/api/v0/user/maimai/player/scores")
        {
            return RoutingHttpHandler.Ok(Bearer(request) == "Bearer access-b" ? ScoresB : ScoresA);
        }

        return RoutingHttpHandler.Json(HttpStatusCode.NotFound, "{\"success\":false,\"code\":404,\"message\":\"not found\"}");
    });

    private static string Bearer(HttpRequestMessage request)
        => request.Headers.TryGetValues("Authorization", out var values) ? values.FirstOrDefault() ?? string.Empty : string.Empty;

    private static string FormValue(string? body, string key)
    {
        foreach (var part in (body ?? string.Empty).Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (Uri.UnescapeDataString(pair[0]) == key)
            {
                return pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace('+', ' ')) : string.Empty;
            }
        }

        return string.Empty;
    }

    private sealed class AccountWorld : IDisposable
    {
        public required OAuthTestEnv Env { get; init; }
        public required OAuthSessionService Session { get; init; }
        public required OAuthDataService Data { get; init; }
        public required RoutingHttpHandler Handler { get; init; }
        public HoldGate? Hold { get; set; }

        public void Dispose()
        {
            Hold?.Release();
            Env.Dispose();
        }
    }

    private sealed class HoldGate
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Entered => _entered.Task;

        public void Enter() => _entered.TrySetResult();

        public void Release() => _release.TrySetResult();

        public Task WaitAsync(CancellationToken cancellationToken) => _release.Task.WaitAsync(cancellationToken);
    }
}
