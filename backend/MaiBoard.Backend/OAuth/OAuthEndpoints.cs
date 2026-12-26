using System.Globalization;
using System.Text.Json;
using MaiBoard.Backend.Services;

namespace MaiBoard.Backend.OAuth;

public sealed class OAuthEndpointLog
{
}

/// <summary>HTTP routes for OAuth login, session status and the OAuth-authorized data endpoints.</summary>
public static class OAuthEndpoints
{
    public static void MapOAuthEndpoints(this WebApplication app)
    {
        app.MapGet("/api/oauth/status", (OAuthSessionService session) => Json(session.GetStatus()));

        app.MapPost("/api/oauth/start", (OAuthSessionService session, ILogger<OAuthEndpointLog> log)
            => RunAsync(() => Task.FromResult(session.Start()), log, "OAuth start"));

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

        app.MapPost("/api/oauth/logout", async (OAuthSessionService session, ILogger<OAuthEndpointLog> log) =>
        {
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

        app.MapPost("/api/oauth/refresh", (HttpContext context, OAuthSessionService session, ILogger<OAuthEndpointLog> log)
            => RunAsync(() => session.ForceRefreshAsync(context.RequestAborted), log, "OAuth refresh"));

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

    private static IResult Error(ApiError error)
        => Results.Json(new ErrorResponse(error.Code, error.Message), BackendJson.Options, statusCode: error.StatusCode);
}
