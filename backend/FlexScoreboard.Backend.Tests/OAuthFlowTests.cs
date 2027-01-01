using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FlexScoreboard.Backend.OAuth;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.Tests;

public class OAuthFlowTests
{
    private static (OAuthSessionService Session, OAuthTokenStore Store, MutableTimeProvider Time, CapturingLogger<OAuthSessionService> Log, CapturingLogger<LxnsOAuthApiClient> ApiLog, FakeTokenProtector Protector) CreateSession(
        OAuthTestEnv env,
        RoutingHttpHandler handler,
        MutableTimeProvider? time = null,
        OAuthConfig? configOverride = null)
    {
        var clock = time ?? new MutableTimeProvider(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));
        var config = configOverride ?? env.Config;
        var apiLog = new CapturingLogger<LxnsOAuthApiClient>();
        var api = new LxnsOAuthApiClient(config, apiLog, handler);
        var protector = new FakeTokenProtector();
        var store = new OAuthTokenStore(config, protector);
        var log = new CapturingLogger<OAuthSessionService>();
        var session = new OAuthSessionService(config, api, store, clock, log);
        return (session, store, clock, log, apiLog, protector);
    }

    private static Dictionary<string, string> ParseQuery(string url)
    {
        var query = new Uri(url).Query.TrimStart('?');
        return query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => Uri.UnescapeDataString(pair[0]), pair => pair.Length > 1 ? Uri.UnescapeDataString(pair[1]) : string.Empty);
    }

    private static Dictionary<string, string> ParseForm(string? body)
        => (body ?? string.Empty).Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace('+', ' ')) : string.Empty);

    private static string Base64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static OAuthConfig Unconfigured(OAuthTestEnv env) => new()
    {
        ClientId = string.Empty,
        ClientSecret = null,
        RedirectUri = env.Config.RedirectUri,
        BaseUrl = env.Config.BaseUrl,
        ConfigFile = env.Config.ConfigFile,
        TokenFile = env.TokenFile,
        Scope = OAuthConfig.DefaultScope,
    };

    [Fact]
    public void Not_configured_status_and_login_methods_return_oauth_not_configured_with_guidance()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((_, _) => null);
        var (session, _, _, _, _, _) = CreateSession(env, handler, configOverride: Unconfigured(env));

        var status = session.GetStatus();
        Assert.False(status.Configured);
        Assert.False(status.Authenticated);
        Assert.Null(status.User);
        Assert.Null(status.Scope);
        Assert.Null(status.ExpiresAt);
        Assert.Contains("C:\\secrets\\lxns-oauth.json", status.Error);
        Assert.Contains("client_id", status.Error);

        var startError = Assert.Throws<ApiException>(() => session.Start());
        Assert.Equal(400, startError.Error.StatusCode);
        Assert.Equal("oauth_not_configured", startError.Error.Code);
        Assert.Contains("C:\\secrets\\lxns-oauth.json", startError.Error.Message);
        Assert.Contains("client_secret", startError.Error.Message);
        Assert.Contains("http://127.0.0.1:5188/oauth/callback", startError.Error.Message);

        var tokenError = Assert.ThrowsAsync<ApiException>(() => session.GetAccessTokenAsync(CancellationToken.None)).GetAwaiter().GetResult();
        Assert.Equal("oauth_not_configured", tokenError.Error.Code);
        var manualError = Assert.ThrowsAsync<ApiException>(() => session.ExchangeManuallyAsync("code", CancellationToken.None)).GetAwaiter().GetResult();
        Assert.Equal("oauth_not_configured", manualError.Error.Code);
        var refreshError = Assert.ThrowsAsync<ApiException>(() => session.ForceRefreshAsync(CancellationToken.None)).GetAwaiter().GetResult();
        Assert.Equal("oauth_not_configured", refreshError.Error.Code);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Status_when_configured_but_not_logged_in_is_safe_and_has_no_tokens()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((_, _) => null);
        var (session, _, _, _, _, _) = CreateSession(env, handler);

        var status = session.GetStatus();
        var json = JsonSerializer.Serialize(status, BackendJson.Options);

        Assert.True(status.Configured);
        Assert.False(status.Authenticated);
        Assert.Null(status.User);
        Assert.Null(status.Scope);
        Assert.Null(status.ExpiresAt);
        Assert.Null(status.Error);
        Assert.Equal(env.Config.RedirectUri, status.RedirectUri);
        Assert.Equal(env.Config.ConfigFile, status.ConfigFile);
        Assert.Contains("\"configured\":true", json);
        Assert.Contains("\"authenticated\":false", json);
        Assert.DoesNotContain("test-secret", json);
        Assert.DoesNotContain("access-1", json);

        var error = await Assert.ThrowsAsync<ApiException>(() => session.GetAccessTokenAsync(CancellationToken.None));
        Assert.Equal((401, "oauth_required"), (error.Error.StatusCode, error.Error.Code));
        Assert.Equal("登录已失效，请重新登录", error.Error.Message);
    }

    [Fact]
    public void Start_builds_pkce_s256_authorize_url_with_required_parameters_and_a_single_pending_login()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((_, _) => null);
        var (session, _, _, _, _, _) = CreateSession(env, handler);

        var first = session.Start();
        var uri = new Uri(first.AuthorizeUrl);
        var query = ParseQuery(first.AuthorizeUrl);

        Assert.Equal("https", uri.Scheme);
        Assert.Equal("oauth.test", uri.Host);
        Assert.Equal("/oauth/authorize", uri.AbsolutePath);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("test-client", query["client_id"]);
        Assert.Equal("http://127.0.0.1:5199/oauth/callback", query["redirect_uri"]);
        Assert.Equal(OAuthConfig.DefaultScope, query["scope"]);
        Assert.Contains("read_player", query["scope"]);
        Assert.Contains("read_user_profile", query["scope"]);
        Assert.DoesNotContain("write_player", query["scope"]);
        Assert.DoesNotContain("read_user_token", query["scope"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", query["state"]);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", query["code_challenge"]);
        Assert.Equal(first.State, query["state"]);
        Assert.Equal("http://127.0.0.1:5199/oauth/callback", first.RedirectUri);
        Assert.Empty(handler.Requests);

        var second = session.Start();
        Assert.NotEqual(first.State, second.State);
        Assert.NotEqual(query["code_challenge"], ParseQuery(second.AuthorizeUrl)["code_challenge"]);
    }

    [Fact]
    public async Task Confidential_client_callback_exchanges_code_with_pkce_and_secret_and_stores_session()
    {
        using var env = new OAuthTestEnv("test-secret");
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var (session, store, time, log, apiLog, protector) = CreateSession(env, handler);

        var start = session.Start();
        var challenge = ParseQuery(start.AuthorizeUrl)["code_challenge"];

        var result = await session.HandleCallbackAsync("the-code", start.State, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Contains("授权成功，请返回 Flex Scoreboard", result.Html);
        Assert.DoesNotContain("<script", result.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("the-code", result.Html);
        Assert.DoesNotContain("access-1", result.Html);

        var tokenRequest = handler.Requests.Single(r => r.Method == "POST" && new Uri(r.Url).AbsolutePath == OAuthConfig.TokenPath);
        Assert.Equal("https://oauth.test/api/v0/oauth/token", tokenRequest.Url);
        Assert.False(tokenRequest.HasAuthorization);
        var form = ParseForm(tokenRequest.Body);
        Assert.Equal("authorization_code", form["grant_type"]);
        Assert.Equal("the-code", form["code"]);
        Assert.Equal(env.Config.RedirectUri, form["redirect_uri"]);
        Assert.Equal("test-client", form["client_id"]);
        Assert.Equal("test-secret", form["client_secret"]);
        Assert.True(form.ContainsKey("code_verifier"));
        Assert.Matches("^[A-Za-z0-9_-]{86}$", form["code_verifier"]);
        Assert.Equal(challenge, Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"]))));

        var profileRequest = handler.Requests.Single(r => new Uri(r.Url).AbsolutePath == "/api/v0/user/profile");
        Assert.Equal(new[] { "Bearer access-1" }, profileRequest.AuthorizationValues);

        var status = session.GetStatus();
        Assert.True(status.Configured);
        Assert.True(status.Authenticated);
        Assert.NotNull(status.User);
        Assert.Equal("123", status.User!.Id);
        Assert.Equal("测试用户", status.User.Name);
        Assert.Equal("user@example.test", status.User.Email);
        Assert.True(status.User.EmailVerified);
        Assert.Equal("user", status.User.Permission);
        Assert.Equal(OAuthConfig.DefaultScope, status.Scope);
        Assert.Equal(time.GetUtcNow().AddSeconds(900), status.ExpiresAt);
        Assert.Null(status.Error);

        Assert.Equal("access-1", await session.GetAccessTokenAsync(CancellationToken.None));
        var stored = store.Load();
        Assert.NotNull(stored);
        Assert.Equal("access-1", stored!.AccessToken);
        Assert.Equal("refresh-1", stored.RefreshToken);
        Assert.Equal("测试用户", stored.User?.Name);
        Assert.Equal(1, protector.ProtectCalls);

        var rawFile = Encoding.UTF8.GetString(File.ReadAllBytes(env.TokenFile));
        Assert.DoesNotContain("access-1", rawFile);
        Assert.DoesNotContain("refresh-1", rawFile);

        var statusJson = JsonSerializer.Serialize(status, BackendJson.Options);
        Assert.DoesNotContain("access-1", statusJson);
        Assert.DoesNotContain("refresh-1", statusJson);
        Assert.DoesNotContain("test-secret", statusJson);

        var logs = log.AllText + "\n" + apiLog.AllText;
        Assert.Contains("OAuth login ok", log.AllText);
        Assert.DoesNotContain("access-1", logs);
        Assert.DoesNotContain("refresh-1", logs);
        Assert.DoesNotContain("test-secret", logs);
        Assert.DoesNotContain("the-code", logs);
        Assert.DoesNotContain("refresh_token", logs);
    }

    [Fact]
    public async Task Public_client_without_secret_omits_client_secret_from_token_form()
    {
        using var env = new OAuthTestEnv(clientSecret: null);
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var (session, _, _, _, _, _) = CreateSession(env, handler);

        var start = session.Start();
        var result = await session.HandleCallbackAsync("public-code", start.State, null, CancellationToken.None);

        Assert.True(result.Success);
        var form = ParseForm(handler.Requests.Single(r => r.Method == "POST").Body);
        Assert.Equal("public-code", form["code"]);
        Assert.Equal("test-client", form["client_id"]);
        Assert.False(form.ContainsKey("client_secret"));
        Assert.True(form.ContainsKey("code_verifier"));
        Assert.True(session.GetStatus().Authenticated);
    }

    [Fact]
    public async Task Invalid_grant_during_exchange_returns_a_safe_failure_page_and_keeps_user_logged_out()
    {
        using var env = new OAuthTestEnv("test-secret");
        var handler = new RoutingHttpHandler((request, body) =>
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath)
            {
                return RoutingHttpHandler.Json(HttpStatusCode.BadRequest, "{\"error\":\"invalid_grant\",\"error_description\":\"raw-upstream-description-should-not-leak\"}");
            }

            return null;
        });
        var (session, _, _, log, apiLog, _) = CreateSession(env, handler);
        var start = session.Start();

        var result = await session.HandleCallbackAsync("bad-code", start.State, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("授权失败", result.Html);
        Assert.Contains("授权码无效或已过期", result.Html);
        Assert.DoesNotContain("raw-upstream-description", result.Html);
        Assert.DoesNotContain("bad-code", result.Html);
        Assert.DoesNotContain("test-secret", result.Html);
        Assert.False(session.GetStatus().Authenticated);
        Assert.False(File.Exists(env.TokenFile));
        var logs = log.AllText + "\n" + apiLog.AllText;
        Assert.DoesNotContain("raw-upstream-description", logs);
        Assert.DoesNotContain("bad-code", logs);
        Assert.DoesNotContain("test-secret", logs);
    }

    [Fact]
    public async Task Invalid_client_during_exchange_maps_to_oauth_upstream_error_with_config_hint()
    {
        using var env = new OAuthTestEnv("wrong-secret");
        var handler = new RoutingHttpHandler((request, _) =>
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath)
            {
                return RoutingHttpHandler.Json(HttpStatusCode.Unauthorized, "{\"error\":\"invalid_client\",\"error_description\":\"raw-secret-description\"}");
            }

            return null;
        });
        var (session, _, _, _, _, _) = CreateSession(env, handler);
        session.Start();

        var error = await Assert.ThrowsAsync<ApiException>(() => session.ExchangeManuallyAsync("code", CancellationToken.None));

        Assert.Equal(502, error.Error.StatusCode);
        Assert.Equal("oauth_upstream_error", error.Error.Code);
        Assert.Contains("client_id", error.Error.Message);
        Assert.DoesNotContain("wrong-secret", error.Error.Message);
        Assert.DoesNotContain("raw-secret-description", error.Error.Message);
    }

    [Fact]
    public async Task Callback_validates_state_expiry_cancellation_and_missing_code()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var (session, _, time, _, _, _) = CreateSession(env, handler);

        var wrongState = await session.HandleCallbackAsync("code", "not-the-state", null, CancellationToken.None);
        Assert.False(wrongState.Success);
        Assert.Contains("登录请求已过期或无效", wrongState.Html);
        Assert.Empty(handler.Requests);

        var start = session.Start();
        var missingCode = await session.HandleCallbackAsync(null, start.State, null, CancellationToken.None);
        Assert.False(missingCode.Success);
        Assert.Contains("未收到授权码", missingCode.Html);
        Assert.False(session.GetStatus().Authenticated);

        var denied = await session.HandleCallbackAsync(null, start.State, "access_denied", CancellationToken.None);
        Assert.False(denied.Success);
        Assert.Contains("已取消授权", denied.Html);

        time.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));
        var expired = await session.HandleCallbackAsync("code", start.State, null, CancellationToken.None);
        Assert.False(expired.Success);
        Assert.Contains("登录请求已过期或无效", expired.Html);

        var manual = await Assert.ThrowsAsync<ApiException>(() => session.ExchangeManuallyAsync("code", CancellationToken.None));
        Assert.Equal((400, "oauth_state_missing"), (manual.Error.StatusCode, manual.Error.Code));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task New_start_overwrites_the_previous_pending_state_and_verifier()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var (session, _, _, _, _, _) = CreateSession(env, handler);

        var first = session.Start();
        var firstChallenge = ParseQuery(first.AuthorizeUrl)["code_challenge"];
        var second = session.Start();

        var oldState = await session.HandleCallbackAsync("code", first.State, null, CancellationToken.None);
        Assert.False(oldState.Success);
        Assert.Empty(handler.Requests);

        var ok = await session.HandleCallbackAsync("code", second.State, null, CancellationToken.None);
        Assert.True(ok.Success);
        var verifier = ParseForm(handler.Requests.Single(r => r.Method == "POST").Body)["code_verifier"];
        Assert.Equal(ParseQuery(second.AuthorizeUrl)["code_challenge"], Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
        Assert.NotEqual(firstChallenge, Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
    }

    [Fact]
    public async Task Manual_exchange_uses_pending_verifier_returns_safe_status_and_consumes_pending()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var (session, _, _, _, _, _) = CreateSession(env, handler);

        session.Start();
        var status = await session.ExchangeManuallyAsync("  manual-code  ", CancellationToken.None);

        Assert.True(status.Authenticated);
        Assert.Equal("测试用户", status.User?.Name);
        var form = ParseForm(handler.Requests.Single(r => r.Method == "POST").Body);
        Assert.Equal("manual-code", form["code"]);
        Assert.Equal(env.Config.RedirectUri, form["redirect_uri"]);
        Assert.Matches("^[A-Za-z0-9_-]{86}$", form["code_verifier"]);
        var json = JsonSerializer.Serialize(status, BackendJson.Options);
        Assert.DoesNotContain("access-1", json);
        Assert.DoesNotContain("refresh-1", json);
        Assert.DoesNotContain("manual-code", json);

        var again = await Assert.ThrowsAsync<ApiException>(() => session.ExchangeManuallyAsync("second-code", CancellationToken.None));
        Assert.Equal("oauth_state_missing", again.Error.Code);

        session.Start();
        var blank = await Assert.ThrowsAsync<ApiException>(() => session.ExchangeManuallyAsync("   ", CancellationToken.None));
        Assert.Equal((400, "invalid_request"), (blank.Error.StatusCode, blank.Error.Code));
    }

    [Fact]
    public async Task Refresh_rotates_tokens_persists_new_refresh_and_reuses_the_access_token_until_near_expiry()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var (session, store, time, log, apiLog, _) = CreateSession(env, handler);
        await OAuthFixtures.LoginAsync(session);
        var requestsAfterLogin = handler.Requests.Count;

        time.Advance(TimeSpan.FromSeconds(839)); // 61 seconds left: still fresh
        Assert.Equal("access-1", await session.GetAccessTokenAsync(CancellationToken.None));
        Assert.Equal(requestsAfterLogin, handler.Requests.Count);

        time.Advance(TimeSpan.FromSeconds(1)); // exactly 60 seconds left: proactive refresh
        Assert.Equal("access-2", await session.GetAccessTokenAsync(CancellationToken.None));

        var refreshRequests = handler.Requests.Where(r => r.Method == "POST" && new Uri(r.Url).AbsolutePath == OAuthConfig.TokenPath).ToList();
        Assert.Equal(2, refreshRequests.Count);
        var refreshForm = ParseForm(refreshRequests[1].Body);
        Assert.Equal("refresh_token", refreshForm["grant_type"]);
        Assert.Equal("refresh-1", refreshForm["refresh_token"]);
        Assert.Equal("test-client", refreshForm["client_id"]);
        Assert.Equal("test-secret", refreshForm["client_secret"]);

        var stored = store.Load();
        Assert.NotNull(stored);
        Assert.Equal("access-2", stored!.AccessToken);
        Assert.Equal("refresh-2", stored.RefreshToken);
        Assert.Equal(time.GetUtcNow().AddSeconds(900), stored.ExpiresAt);
        Assert.Equal("测试用户", stored.User?.Name);

        var status = session.GetStatus();
        Assert.Equal(time.GetUtcNow().AddSeconds(900), status.ExpiresAt);
        Assert.Equal("access-2", await session.GetAccessTokenAsync(CancellationToken.None));
        Assert.Contains("OAuth token refreshed ok", log.AllText);
        var logs = log.AllText + "\n" + apiLog.AllText;
        Assert.DoesNotContain("refresh-1", logs);
        Assert.DoesNotContain("refresh-2", logs);
        Assert.DoesNotContain("access-1", logs);
        Assert.DoesNotContain("access-2", logs);
        Assert.DoesNotContain("test-secret", logs);
    }

    [Fact]
    public async Task Force_refresh_rotates_even_when_token_is_fresh_and_reports_safe_fields()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var (session, store, time, _, _, _) = CreateSession(env, handler);
        await OAuthFixtures.LoginAsync(session);

        var response = await session.ForceRefreshAsync(CancellationToken.None);

        Assert.True(response.Ok);
        Assert.True(response.Authenticated);
        Assert.Equal("测试用户", response.User?.Name);
        Assert.Equal(time.GetUtcNow().AddSeconds(900), response.ExpiresAt);
        var json = JsonSerializer.Serialize(response, BackendJson.Options);
        Assert.DoesNotContain("access-2", json);
        Assert.DoesNotContain("refresh-2", json);
        var stored = store.Load();
        Assert.Equal("access-2", stored!.AccessToken);
        Assert.Equal("refresh-2", stored.RefreshToken);

        await session.ForceRefreshAsync(CancellationToken.None);
        var refreshForms = handler.Requests
            .Where(r => r.Method == "POST" && ParseForm(r.Body)["grant_type"] == "refresh_token")
            .Select(r => ParseForm(r.Body))
            .ToList();
        Assert.Equal(2, refreshForms.Count);
        Assert.Equal("refresh-1", refreshForms[0]["refresh_token"]);
        Assert.Equal("refresh-2", refreshForms[1]["refresh_token"]);
    }

    [Fact]
    public async Task Concurrent_access_token_requests_share_a_single_refresh()
    {
        using var env = new OAuthTestEnv();
        var refreshCalls = 0;
        var handler = new RoutingHttpHandler(async (request, body, ct) =>
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath)
            {
                if (body is not null && body.Contains("grant_type=refresh_token", StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref refreshCalls);
                    await Task.Delay(120, ct);
                    return RoutingHttpHandler.Ok(OAuthFixtures.RefreshedTokenJson);
                }

                return RoutingHttpHandler.Ok(OAuthFixtures.TokenJson);
            }

            if (request.RequestUri!.AbsolutePath == "/api/v0/user/profile")
            {
                return RoutingHttpHandler.Ok(OAuthFixtures.ProfileJson);
            }

            return RoutingHttpHandler.Json(HttpStatusCode.NotFound, "{}");
        });
        var (session, store, time, _, _, _) = CreateSession(env, handler);
        await OAuthFixtures.LoginAsync(session);
        time.Advance(TimeSpan.FromSeconds(900));

        var tasks = Enumerable.Range(0, 12).Select(_ => session.GetAccessTokenAsync(CancellationToken.None)).ToArray();
        var tokens = await Task.WhenAll(tasks);

        Assert.All(tokens, token => Assert.Equal("access-2", token));
        Assert.Equal(1, refreshCalls);
        var stored = store.Load();
        Assert.Equal("access-2", stored!.AccessToken);
        Assert.Equal("refresh-2", stored.RefreshToken);
    }

    [Fact]
    public async Task Concurrent_force_refresh_calls_rotate_only_once()
    {
        using var env = new OAuthTestEnv();
        var refreshCalls = 0;
        var handler = new RoutingHttpHandler(async (request, body, ct) =>
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath)
            {
                if (body is not null && body.Contains("grant_type=refresh_token", StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref refreshCalls);
                    await Task.Delay(100, ct);
                    return RoutingHttpHandler.Ok(OAuthFixtures.RefreshedTokenJson);
                }

                return RoutingHttpHandler.Ok(OAuthFixtures.TokenJson);
            }

            if (request.RequestUri!.AbsolutePath == "/api/v0/user/profile")
            {
                return RoutingHttpHandler.Ok(OAuthFixtures.ProfileJson);
            }

            return RoutingHttpHandler.Json(HttpStatusCode.NotFound, "{}");
        });
        var (session, store, _, _, _, _) = CreateSession(env, handler);
        await OAuthFixtures.LoginAsync(session);

        var first = session.ForceRefreshAsync(CancellationToken.None);
        var second = session.ForceRefreshAsync(CancellationToken.None);
        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, response => Assert.True(response.Ok));
        Assert.Equal(1, refreshCalls);
        Assert.Equal("access-2", store.Load()!.AccessToken);
    }

    [Fact]
    public async Task Refresh_invalid_grant_clears_tokens_and_requires_a_new_login()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) =>
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath)
            {
                if (body is not null && body.Contains("grant_type=refresh_token", StringComparison.Ordinal))
                {
                    return RoutingHttpHandler.Json(HttpStatusCode.BadRequest, "{\"error\":\"invalid_grant\",\"error_description\":\"raw-refresh-description-should-not-leak\"}");
                }

                return RoutingHttpHandler.Ok(OAuthFixtures.TokenJson);
            }

            if (request.RequestUri!.AbsolutePath == "/api/v0/user/profile")
            {
                return RoutingHttpHandler.Ok(OAuthFixtures.ProfileJson);
            }

            return null;
        });
        var (session, store, time, log, apiLog, _) = CreateSession(env, handler);
        await OAuthFixtures.LoginAsync(session);
        Assert.True(File.Exists(env.TokenFile));
        time.Advance(TimeSpan.FromSeconds(895));

        var error = await Assert.ThrowsAsync<ApiException>(() => session.GetAccessTokenAsync(CancellationToken.None));

        Assert.Equal((401, "oauth_required"), (error.Error.StatusCode, error.Error.Code));
        Assert.Equal("登录已失效，请重新登录", error.Error.Message);
        Assert.False(File.Exists(env.TokenFile));
        Assert.False(session.GetStatus().Authenticated);
        Assert.Null(session.GetStatus().ExpiresAt);
        Assert.Null(store.Load());

        var again = await Assert.ThrowsAsync<ApiException>(() => session.ForceRefreshAsync(CancellationToken.None));
        Assert.Equal("oauth_required", again.Error.Code);
        var logs = log.AllText + "\n" + apiLog.AllText;
        Assert.DoesNotContain("raw-refresh-description", logs);
        Assert.DoesNotContain("refresh-1", logs);
        Assert.DoesNotContain("access-1", logs);
    }

    [Fact]
    public async Task Refresh_upstream_transport_or_server_error_keeps_tokens_for_retry()
    {
        using var env = new OAuthTestEnv();
        var failRefresh = false;
        var handler = new RoutingHttpHandler((request, body) =>
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath)
            {
                if (body is not null && body.Contains("grant_type=refresh_token", StringComparison.Ordinal))
                {
                    return failRefresh
                        ? RoutingHttpHandler.Json(HttpStatusCode.ServiceUnavailable, "{\"error\":\"temporarily_unavailable\",\"error_description\":\"raw-outage-detail\"}")
                        : RoutingHttpHandler.Ok(OAuthFixtures.RefreshedTokenJson);
                }

                return RoutingHttpHandler.Ok(OAuthFixtures.TokenJson);
            }

            if (request.RequestUri!.AbsolutePath == "/api/v0/user/profile")
            {
                return RoutingHttpHandler.Ok(OAuthFixtures.ProfileJson);
            }

            return null;
        });
        var (session, store, time, _, _, _) = CreateSession(env, handler);
        await OAuthFixtures.LoginAsync(session);
        failRefresh = true;
        time.Advance(TimeSpan.FromSeconds(900));

        var error = await Assert.ThrowsAsync<ApiException>(() => session.GetAccessTokenAsync(CancellationToken.None));

        Assert.Equal((502, "oauth_upstream_error"), (error.Error.StatusCode, error.Error.Code));
        Assert.DoesNotContain("raw-outage-detail", error.Error.Message);
        Assert.True(File.Exists(env.TokenFile));
        Assert.True(session.GetStatus().Authenticated);
        var stored = store.Load();
        Assert.Equal("access-1", stored!.AccessToken);
        Assert.Equal("refresh-1", stored.RefreshToken);

        failRefresh = false;
        Assert.Equal("access-2", await session.GetAccessTokenAsync(CancellationToken.None));
        Assert.Equal("refresh-2", store.Load()!.RefreshToken);
    }

    [Fact]
    public async Task Stored_tokens_are_loaded_on_startup_and_corrupt_files_are_treated_as_logged_out()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));
        var (first, _, _, _, _, protector) = CreateSession(env, handler, clock);
        await OAuthFixtures.LoginAsync(first);
        var requests = handler.Requests.Count;

        // New process: new API client, store, session sharing only the encrypted file.
        var (second, _, _, _, _, _) = CreateSession(env, handler, clock);
        var status = second.GetStatus();
        Assert.True(status.Authenticated);
        Assert.Equal("测试用户", status.User?.Name);
        Assert.Equal("access-1", await second.GetAccessTokenAsync(CancellationToken.None));
        Assert.Equal(requests, handler.Requests.Count);

        // Corrupt token file: startup succeeds but reports logged out.
        File.WriteAllBytes(env.TokenFile, new byte[] { 9, 8, 7, 6 });
        var (third, _, _, _, _, _) = CreateSession(env, handler, clock);
        Assert.False(third.GetStatus().Authenticated);
    }

    [Fact]
    public async Task Logout_clears_memory_and_encrypted_file()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) => OAuthFixtures.RouteAuth(request, body));
        var (session, store, _, log, _, _) = CreateSession(env, handler);
        await OAuthFixtures.LoginAsync(session);
        Assert.True(File.Exists(env.TokenFile));

        await session.LogoutAsync();

        Assert.False(File.Exists(env.TokenFile));
        Assert.False(session.GetStatus().Authenticated);
        Assert.Null(store.Load());
        var error = await Assert.ThrowsAsync<ApiException>(() => session.GetAccessTokenAsync(CancellationToken.None));
        Assert.Equal("oauth_required", error.Error.Code);
        await session.LogoutAsync();
        Assert.Contains("OAuth logout ok", log.AllText);
        Assert.DoesNotContain("access-1", log.AllText);
        Assert.DoesNotContain("refresh-1", log.AllText);
    }

    [Fact]
    public async Task Profile_fetch_failure_does_not_fail_a_successful_login()
    {
        using var env = new OAuthTestEnv();
        var handler = new RoutingHttpHandler((request, body) =>
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == OAuthConfig.TokenPath)
            {
                return RoutingHttpHandler.Ok(OAuthFixtures.TokenJson);
            }

            if (request.RequestUri!.AbsolutePath == "/api/v0/user/profile")
            {
                return RoutingHttpHandler.Json(HttpStatusCode.InternalServerError, "{\"error\":\"temporary\"}");
            }

            return null;
        });
        var (session, _, _, log, _, _) = CreateSession(env, handler);
        session.Start();

        var status = await session.ExchangeManuallyAsync("code", CancellationToken.None);

        Assert.True(status.Authenticated);
        Assert.Null(status.User);
        Assert.Contains("OAuth login ok", log.AllText);
        Assert.Contains("OAuth profile fetch failed", log.AllText);
        Assert.DoesNotContain("access-1", log.AllText);
    }
}
