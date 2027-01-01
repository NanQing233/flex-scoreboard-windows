using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.OAuth;

public sealed class OAuthEndpointLog
{
}

/// <summary>HTTP routes for OAuth login, session status and the OAuth-authorized data endpoints.</summary>
public static class OAuthEndpoints
{
    public static void MapOAuthEndpoints(this WebApplication app)
    {
        app.MapGet("/api/oauth/status", (OAuthSessionService session) => Json(session.GetStatus()));

        app.MapGet("/api/oauth/accounts", (OAuthSessionService session) => Json(session.GetAccounts()));

        app.MapPost("/api/oauth/start", (HttpContext context, OAuthSessionService session, ILogger<OAuthEndpointLog> log) =>
        {
            if (HostDenied(context) is { } denied) return Task.FromResult(denied);
            return RunAsync(() => Task.FromResult(session.Start()), log, "OAuth start");
        });

        app.MapGet("/oauth/callback", async (HttpContext context, OAuthSessionService session) =>
        {
            var query = context.Request.Query;
            var result = await session.HandleCallbackAsync(
                query["code"].ToString(),
                query["state"].ToString(),
                query["error"].ToString(),
                context.RequestAborted).ConfigureAwait(false);
            return Results.Content(result.Html, "text/html; charset=utf-8", statusCode: result.Success ? 200 : 400);
        });

        app.MapPost("/api/oauth/exchange", async (HttpContext context, OAuthSessionService session, ILogger<OAuthEndpointLog> log) =>
        {
            if (HostDenied(context) is { } denied) return denied;
            OAuthExchangeRequest? request;
            try
            {
                request = await JsonSerializer
                    .DeserializeAsync<OAuthExchangeRequest>(context.Request.Body, BackendJson.Options, context.RequestAborted)
                    .ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return Error(OAuthErrors.InvalidRequest("请求体不是有效的 JSON，需要 { \"code\": \"...\" }"));
            }
            catch (BadHttpRequestException)
            {
                return Error(OAuthErrors.InvalidRequest("请求体格式不正确，需要 { \"code\": \"...\" }"));
            }

            if (request is null)
            {
                return Error(OAuthErrors.InvalidRequest("请求体不能为空，需要 { \"code\": \"...\" }"));
            }

            return await RunAsync(() => session.ExchangeManuallyAsync(request.Code, context.RequestAborted), log, "OAuth exchange").ConfigureAwait(false);
        });

        app.MapPost("/api/oauth/switch", async (HttpContext context, OAuthSessionService session, ILogger<OAuthEndpointLog> log) =>
        {
            if (HostDenied(context) is { } denied) return denied;
            OAuthSwitchRequest? request;
            try
            {
                request = await JsonSerializer
                    .DeserializeAsync<OAuthSwitchRequest>(context.Request.Body, BackendJson.Options, context.RequestAborted)
                    .ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return Error(OAuthErrors.InvalidRequest("请求体不是有效的 JSON，需要 { \"accountId\": \"...\" }"));
            }
            catch (BadHttpRequestException)
            {
                return Error(OAuthErrors.InvalidRequest("请求体格式不正确，需要 { \"accountId\": \"...\" }"));
            }

            if (request is null)
            {
                return Error(OAuthErrors.InvalidRequest("请求体不能为空，需要 { \"accountId\": \"...\" }"));
            }

            if (string.IsNullOrWhiteSpace(request.AccountId))
            {
                return Error(OAuthErrors.InvalidRequest("accountId 不能为空"));
            }

            return await RunAsync(() => Task.FromResult(session.SwitchAccount(request.AccountId)), log, "OAuth switch").ConfigureAwait(false);
        });

        app.MapPost("/api/oauth/logout", async (HttpContext context, OAuthSessionService session, ILogger<OAuthEndpointLog> log) =>
        {
            if (HostDenied(context) is { } denied) return denied;
            try
            {
                await session.LogoutAsync().ConfigureAwait(false);
                return Json(new OAuthOkResponse(true));
            }
            catch (Exception ex)
            {
                log.LogError("OAuth logout failed with unexpected error type {ErrorType}", ex.GetType().Name);
                return Error(OAuthErrors.Internal());
            }
        });

        app.MapPost("/api/oauth/refresh", (HttpContext context, OAuthSessionService session, ILogger<OAuthEndpointLog> log) =>
        {
            if (HostDenied(context) is { } denied) return Task.FromResult(denied);
            return RunAsync(() => session.ForceRefreshAsync(context.RequestAborted), log, "OAuth refresh");
        });

        app.MapGet("/api/oauth/maimai/snapshot", (HttpContext context, OAuthDataService data, ILogger<OAuthEndpointLog> log)
            => RunAsync(() => data.GetMaimaiSnapshotAsync(context.RequestAborted), log, "OAuth maimai snapshot"));

        app.MapGet("/api/oauth/chunithm/snapshot", (HttpContext context, OAuthDataService data, ILogger<OAuthEndpointLog> log)
            => RunAsync(() => data.GetChunithmSnapshotAsync(context.RequestAborted), log, "OAuth chunithm snapshot"));

        app.MapGet("/api/oauth/scores", (HttpContext context, OAuthDataService data, ILogger<OAuthEndpointLog> log)
            => RunAsync(() => data.GetScoresAsync(context.Request.Query["game"].ToString(), context.RequestAborted), log, "OAuth scores"));

        app.MapGet("/api/oauth/friends", (HttpContext context, OAuthDataService data, ILogger<OAuthEndpointLog> log)
            => RunAsync(() => data.GetFriendsAsync(context.RequestAborted), log, "OAuth friends"));

        app.MapGet("/api/oauth/friends/ranking", (HttpContext context, OAuthDataService data, ILogger<OAuthEndpointLog> log) =>
        {
            var game = context.Request.Query["game"].ToString();
            var songIdRaw = context.Request.Query["song_id"].ToString();
            var levelRaw = context.Request.Query["level_index"].ToString();
            var songType = context.Request.Query["song_type"].ToString();
            if (!int.TryParse(songIdRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var songId) || songId <= 0)
            {
                return Task.FromResult(Error(OAuthErrors.InvalidRequest("song_id 必须是正整数")));
            }

            if (!int.TryParse(levelRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var levelIndex) || levelIndex is < 0 or > 5)
            {
                return Task.FromResult(Error(OAuthErrors.InvalidRequest("level_index 必须在 0 到 5 之间")));
            }

            return RunAsync(() => data.GetFriendRankingAsync(game, songId, levelIndex, songType, context.RequestAborted), log, "OAuth ranking");
        });

        app.MapGet("/api/oauth/maimai/history", (HttpContext context, OAuthDataService data, ILogger<OAuthEndpointLog> log) =>
        {
            var songIdRaw = context.Request.Query["song_id"].ToString();
            var levelRaw = context.Request.Query["level_index"].ToString();
            var songType = context.Request.Query["song_type"].ToString();
            if (!int.TryParse(songIdRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var songId) || songId <= 0)
            {
                return Task.FromResult(Error(OAuthErrors.InvalidRequest("song_id 必须是正整数")));
            }

            if (!int.TryParse(levelRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var levelIndex) || levelIndex is < 0 or > 5)
            {
                return Task.FromResult(Error(OAuthErrors.InvalidRequest("level_index 必须在 0 到 5 之间")));
            }

            return RunAsync(() => data.GetMaimaiHistoryAsync(songId, levelIndex, songType, context.RequestAborted), log, "OAuth maimai history");
        });

        app.MapGet("/api/oauth/chunithm/history", (HttpContext context, OAuthDataService data, ILogger<OAuthEndpointLog> log) =>
        {
            var songIdRaw = context.Request.Query["song_id"].ToString();
            var levelRaw = context.Request.Query["level_index"].ToString();
            if (!int.TryParse(songIdRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var songId) || songId <= 0)
            {
                return Task.FromResult(Error(OAuthErrors.InvalidRequest("song_id 必须是正整数")));
            }

            if (!int.TryParse(levelRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var levelIndex) || levelIndex is < 0 or > 5)
            {
                return Task.FromResult(Error(OAuthErrors.InvalidRequest("level_index 必须在 0 到 5 之间")));
            }

            return RunAsync(() => data.GetChuniHistoryAsync(songId, levelIndex, context.RequestAborted), log, "OAuth chuni history");
        });

        app.MapGet("/api/oauth/collections", (HttpContext context, OAuthDataService data, ILogger<OAuthEndpointLog> log)
            => RunAsync(
                () => data.GetCollectionsAsync(
                    context.Request.Query["game"].ToString(),
                    context.Request.Query["type"].ToString(),
                    context.RequestAborted),
                log,
                "OAuth collections"));
    }

    private static async Task<IResult> RunAsync<T>(Func<Task<T>> action, ILogger log, string label)
    {
        try
        {
            return Json(await action().ConfigureAwait(false));
        }
        catch (ApiException ex)
        {
            return Error(ex.Error);
        }
        catch (OperationCanceledException)
        {
            return Results.Empty;
        }
        catch (Exception ex)
        {
            // Only the exception type is logged: raw messages could contain upstream details.
            log.LogError("{Label} failed with unexpected error type {ErrorType}", label, ex.GetType().Name);
            return Error(OAuthErrors.Internal());
        }
    }

    private static IResult Json(object? value) => Results.Json(value, BackendJson.Options);

    /// <summary>Checks the host-app token in constant time. An empty expected token keeps standalone/dev hosts usable.</summary>
    public static bool IsAuthorizedHostToken(string? expected, string? supplied)
    {
        if (string.IsNullOrEmpty(expected)) return true;
        if (string.IsNullOrEmpty(supplied)) return false;
        var left = Encoding.UTF8.GetBytes(expected);
        var right = Encoding.UTF8.GetBytes(supplied);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }

    private static IResult? HostDenied(HttpContext context)
    {
        var expected = Environment.GetEnvironmentVariable("FLEXSCOREBOARD_HOST_TOKEN");
        var supplied = context.Request.Headers["X-FlexScoreboard-Token"].ToString();
        var host = context.Request.Host.Host;
        var loopbackHost = host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.Equals("::1", StringComparison.OrdinalIgnoreCase);
        if (!IsAuthorizedHostToken(expected, supplied) || !loopbackHost || context.Request.Headers.ContainsKey("Origin"))
            return Error(new ApiError(403, "host_auth_required", "请求未通过 Flex Scoreboard 宿主应用验证。"));
        return null;
    }

    private static IResult Error(ApiError error)
        => Results.Json(new ErrorResponse(error.Code, error.Message), BackendJson.Options, statusCode: error.StatusCode);
}

/// <summary>
/// Loopback host for the mapped OAuth routes. The test project does not reference the ASP.NET
/// shared framework, so the server stays in this assembly and callers only see <see cref="HttpClient"/>.
/// </summary>
public sealed class OAuthRouteHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private OAuthRouteHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public static async Task<OAuthRouteHost> StartAsync(
        OAuthSessionService session,
        OAuthDataService data,
        CancellationToken cancellationToken = default)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = Array.Empty<string>(),
            ApplicationName = typeof(OAuthRouteHost).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environments.Production,
        });
        builder.WebHost.PreferHostingUrls(false);
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(session);
        builder.Services.AddSingleton(data);
        var app = builder.Build();
        try
        {
            app.MapOAuthEndpoints();
            await app.StartAsync(cancellationToken).ConfigureAwait(false);
            var address = BoundAddress(app);
            var client = new HttpClient { BaseAddress = new Uri(address) };
            return new OAuthRouteHost(app, client);
        }
        catch
        {
            await app.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }

    private static string BoundAddress(WebApplication app)
    {
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses
            ?? (ICollection<string>)app.Urls;
        var address = addresses.FirstOrDefault(item => !item.EndsWith(":0", StringComparison.Ordinal));
        if (string.IsNullOrWhiteSpace(address))
        {
            throw new InvalidOperationException("OAuth route host did not bind a concrete address: " + string.Join(", ", addresses));
        }

        return address;
    }
}
