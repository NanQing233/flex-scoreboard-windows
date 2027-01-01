using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FlexScoreboard.Backend.Lxns;

namespace FlexScoreboard.Backend.OAuth;

public enum OAuthUpstreamKind
{
    Unauthorized,
    Forbidden,
    NotFound,
    BadRequest,
    RateLimited,
    Timeout,
    Network,
    ServerError,
    BadResponse,
}

/// <summary>Sanitized OAuth API failure. Carries no body, URL, header, token or inner exception.</summary>
public sealed class OAuthUpstreamException : Exception
{
    public OAuthUpstreamException(OAuthUpstreamKind kind, int? statusCode)
        : base($"OAuth upstream request failed: {kind}")
    {
        Kind = kind;
        StatusCode = statusCode;
    }

    public OAuthUpstreamKind Kind { get; }

    public int? StatusCode { get; }
}

public enum OAuthTokenErrorKind
{
    InvalidGrant,
    InvalidClient,
    Other,
}

/// <summary>Sanitized token endpoint failure (flat {error,error_description} bodies are never surfaced).</summary>
public sealed class OAuthTokenException : Exception
{
    public OAuthTokenException(OAuthTokenErrorKind kind, int statusCode)
        : base($"OAuth token request failed: {kind}")
    {
        Kind = kind;
        StatusCode = statusCode;
    }

    public OAuthTokenErrorKind Kind { get; }

    public int StatusCode { get; }
}

/// <summary>
/// HTTP client for the lxns OAuth token endpoint and the OAuth-authorized /api/v0/user/* endpoints.
/// The access token is attached as "Authorization: Bearer &lt;token&gt;"; no token, response body,
/// username, user id, friend code or full URL is ever logged.
/// </summary>
public sealed class LxnsOAuthApiClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _http;
    private readonly OAuthConfig _config;
    private readonly ILogger<LxnsOAuthApiClient>? _logger;

    public LxnsOAuthApiClient(
        OAuthConfig config,
        ILogger<LxnsOAuthApiClient>? logger = null,
        HttpMessageHandler? handler = null,
        TimeSpan? timeout = null)
    {
        _config = config;
        _logger = logger;
        _http = handler is null
            ? new HttpClient(
                new SocketsHttpHandler
                {
                    AutomaticDecompression = DecompressionMethods.All,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                },
                disposeHandler: true)
            : new HttpClient(handler, disposeHandler: false);
        _http.BaseAddress = new Uri(config.BaseUrl.TrimEnd('/') + "/");
        _http.Timeout = timeout ?? TimeSpan.FromSeconds(20);
    }

    // ---------- token endpoint ----------

    public Task<OAuthTokenResponse> ExchangeCodeAsync(string code, string codeVerifier, string redirectUri, CancellationToken ct)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = _config.ClientId,
            ["code_verifier"] = codeVerifier,
        };
        if (_config.HasClientSecret)
        {
            form["client_secret"] = _config.ClientSecret!;
        }

        return PostTokenAsync(form, "token_exchange", ct);
    }

    public Task<OAuthTokenResponse> RefreshTokenAsync(string refreshToken, CancellationToken ct)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = _config.ClientId,
        };
        if (_config.HasClientSecret)
        {
            form["client_secret"] = _config.ClientSecret!;
        }

        return PostTokenAsync(form, "token_refresh", ct);
    }

    private async Task<OAuthTokenResponse> PostTokenAsync(Dictionary<string, string> form, string endpointName, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, OAuthConfig.TokenPath.TrimStart('/'))
        {
            Content = new FormUrlEncodedContent(form),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var stopwatch = Stopwatch.StartNew();
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            LogFailure("token", endpointName, "Timeout", null, null, stopwatch.ElapsedMilliseconds);
            throw new OAuthUpstreamException(OAuthUpstreamKind.Timeout, null);
        }
        catch (HttpRequestException ex)
        {
            LogFailure("token", endpointName, "Network", ex.GetType().Name, null, stopwatch.ElapsedMilliseconds);
            throw new OAuthUpstreamException(OAuthUpstreamKind.Network, null);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                try
                {
                    await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                    var token = await JsonSerializer.DeserializeAsync<OAuthTokenResponse>(stream, JsonOptions, ct).ConfigureAwait(false);
                    if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
                    {
                        LogFailure("token", endpointName, nameof(OAuthTokenErrorKind.Other), null, status, stopwatch.ElapsedMilliseconds);
                        throw new OAuthTokenException(OAuthTokenErrorKind.Other, status);
                    }

                    return token;
                }
                catch (OAuthTokenException)
                {
                    throw;
                }
                catch (JsonException ex)
                {
                    LogFailure("token", endpointName, nameof(OAuthTokenErrorKind.Other), ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                    throw new OAuthTokenException(OAuthTokenErrorKind.Other, status);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    LogFailure("token", endpointName, "Timeout", null, status, stopwatch.ElapsedMilliseconds);
                    throw new OAuthUpstreamException(OAuthUpstreamKind.Timeout, status);
                }
                catch (HttpRequestException ex)
                {
                    LogFailure("token", endpointName, "Network", ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                    throw new OAuthUpstreamException(OAuthUpstreamKind.Network, status);
                }
                catch (IOException ex)
                {
                    LogFailure("token", endpointName, "Network", ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                    throw new OAuthUpstreamException(OAuthUpstreamKind.Network, status);
                }
            }

            // Error bodies are flat {error, error_description}; only the whitelisted error code is inspected.
            string? errorCode = null;
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
                if (document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty("error", out var errorElement)
                    && errorElement.ValueKind == JsonValueKind.String)
                {
                    errorCode = errorElement.GetString();
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or HttpRequestException or OperationCanceledException)
            {
                // Ignore malformed error bodies; never surface or log them.
            }

            var kind = (errorCode ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "invalid_grant" => OAuthTokenErrorKind.InvalidGrant,
                "invalid_client" => OAuthTokenErrorKind.InvalidClient,
                _ => OAuthTokenErrorKind.Other,
            };
            LogFailure("token", endpointName, kind.ToString(), null, status, stopwatch.ElapsedMilliseconds);
            throw new OAuthTokenException(kind, status);
        }
    }

    // ---------- /api/v0/user/profile ----------

    public Task<LxnsOAuthUserProfile> GetUserProfileAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<LxnsOAuthUserProfile>(accessToken, "api/v0/user/profile", "user_profile", ct);

    // ---------- maimai ----------

    public Task<LxnsPlayer> GetMaimaiPlayerAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<LxnsPlayer>(accessToken, "api/v0/user/maimai/player", "maimai_player", ct);

    public Task<LxnsBestScores> GetMaimaiBestsAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<LxnsBestScores>(accessToken, "api/v0/user/maimai/player/bests", "maimai_bests", ct);

    public Task<List<LxnsScore>> GetMaimaiScoresAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<List<LxnsScore>>(accessToken, "api/v0/user/maimai/player/scores", "maimai_scores", ct);

    public Task<Dictionary<string, int>> GetMaimaiHeatmapAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<Dictionary<string, int>>(accessToken, "api/v0/user/maimai/player/heatmap", "maimai_heatmap", ct);

    public Task<List<LxnsScore>> GetMaimaiScoreHistoryAsync(string accessToken, int songId, int difficultyIndex, string? songType, CancellationToken ct)
    {
        var path = $"api/v0/user/maimai/player/score/history?song_id={songId.ToString(CultureInfo.InvariantCulture)}&level_index={difficultyIndex.ToString(CultureInfo.InvariantCulture)}";
        if (!string.IsNullOrWhiteSpace(songType))
        {
            path += $"&song_type={Uri.EscapeDataString(songType.Trim())}";
        }

        return GetUserAsync<List<LxnsScore>>(accessToken, path, "maimai_history", ct);
    }

    // ---------- chunithm ----------

    public Task<LxnsChuniPlayer> GetChuniPlayerAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<LxnsChuniPlayer>(accessToken, "api/v0/user/chunithm/player", "chuni_player", ct);

    public Task<LxnsChuniBests> GetChuniBestsAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<LxnsChuniBests>(accessToken, "api/v0/user/chunithm/player/bests", "chuni_bests", ct);

    public Task<List<LxnsChuniScore>> GetChuniScoresAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<List<LxnsChuniScore>>(accessToken, "api/v0/user/chunithm/player/scores", "chuni_scores", ct);

    public Task<Dictionary<string, int>> GetChuniHeatmapAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<Dictionary<string, int>>(accessToken, "api/v0/user/chunithm/player/heatmap", "chuni_heatmap", ct);

    public Task<List<LxnsChuniScore>> GetChuniScoreHistoryAsync(string accessToken, int songId, int difficultyIndex, CancellationToken ct)
        => GetUserAsync<List<LxnsChuniScore>>(
            accessToken,
            $"api/v0/user/chunithm/player/score/history?song_id={songId.ToString(CultureInfo.InvariantCulture)}&level_index={difficultyIndex.ToString(CultureInfo.InvariantCulture)}",
            "chuni_history",
            ct);

    // ---------- friends / rankings / collections ----------

    public Task<LxnsOAuthFriendsResponse> GetFriendsAsync(string accessToken, CancellationToken ct)
        => GetUserAsync<LxnsOAuthFriendsResponse>(accessToken, "api/v0/user/friends", "friends", ct);

    public Task<List<LxnsOAuthFriendRankingEntry>> GetFriendRankingAsync(
        string accessToken,
        string game,
        int songId,
        int levelIndex,
        string? songType,
        CancellationToken ct)
    {
        var path = $"api/v0/user/friends/{Uri.EscapeDataString(game)}/score/ranking?song_id={songId.ToString(CultureInfo.InvariantCulture)}&level_index={levelIndex.ToString(CultureInfo.InvariantCulture)}";
        if (!string.IsNullOrWhiteSpace(songType))
        {
            path += $"&song_type={Uri.EscapeDataString(songType.Trim())}";
        }

        return GetUserAsync<List<LxnsOAuthFriendRankingEntry>>(accessToken, path, "ranking", ct);
    }

    public Task<List<LxnsOAuthCollectionProp>> GetCollectionsAsync(string accessToken, string game, string type, CancellationToken ct)
        => GetUserAsync<List<LxnsOAuthCollectionProp>>(
            accessToken,
            $"api/v0/user/{Uri.EscapeDataString(game)}/player/{Uri.EscapeDataString(type)}",
            "collections",
            ct);

    // ---------- plumbing ----------

    private static OAuthUpstreamKind FromHttpStatus(int status) => status switch
    {
        400 => OAuthUpstreamKind.BadRequest,
        401 => OAuthUpstreamKind.Unauthorized,
        403 => OAuthUpstreamKind.Forbidden,
        404 => OAuthUpstreamKind.NotFound,
        408 or 504 => OAuthUpstreamKind.Timeout,
        429 => OAuthUpstreamKind.RateLimited,
        >= 500 => OAuthUpstreamKind.ServerError,
        _ => OAuthUpstreamKind.BadResponse,
    };

    private async Task<T> GetUserAsync<T>(string accessToken, string path, string endpointName, CancellationToken ct)
        where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var stopwatch = Stopwatch.StartNew();
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            LogFailure("data", endpointName, "Timeout", null, null, stopwatch.ElapsedMilliseconds);
            throw new OAuthUpstreamException(OAuthUpstreamKind.Timeout, null);
        }
        catch (HttpRequestException ex)
        {
            LogFailure("data", endpointName, "Network", ex.GetType().Name, null, stopwatch.ElapsedMilliseconds);
            throw new OAuthUpstreamException(OAuthUpstreamKind.Network, null);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                var kind = FromHttpStatus(status);
                LogFailure("data", endpointName, kind.ToString(), null, status, stopwatch.ElapsedMilliseconds);
                throw new OAuthUpstreamException(kind, status);
            }

            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                var options = endpointName is "maimai_scores" or "chuni_scores" ? ScoreJson.Options : JsonOptions;
                var wrapped = await JsonSerializer.DeserializeAsync<LxnsEnvelope<T>>(stream, options, ct).ConfigureAwait(false);
                if (wrapped is null)
                {
                    LogFailure("data", endpointName, nameof(OAuthUpstreamKind.BadResponse), null, status, stopwatch.ElapsedMilliseconds);
                    throw new OAuthUpstreamException(OAuthUpstreamKind.BadResponse, status);
                }

                if (!wrapped.Success)
                {
                    var code = wrapped.Code != 0 ? wrapped.Code : status;
                    var kind = FromHttpStatus(code);
                    LogFailure("data", endpointName, kind.ToString(), null, status, stopwatch.ElapsedMilliseconds);
                    throw new OAuthUpstreamException(kind, code);
                }

                if (wrapped.Data is null)
                {
                    LogFailure("data", endpointName, nameof(OAuthUpstreamKind.BadResponse), null, status, stopwatch.ElapsedMilliseconds);
                    throw new OAuthUpstreamException(OAuthUpstreamKind.BadResponse, status);
                }

                _logger?.LogInformation("OAuth GET {Endpoint} -> {Status} in {ElapsedMs} ms", endpointName, status, stopwatch.ElapsedMilliseconds);
                return wrapped.Data;
            }
            catch (OAuthUpstreamException)
            {
                throw;
            }
            catch (JsonException ex)
            {
                LogFailure("data", endpointName, nameof(OAuthUpstreamKind.BadResponse), ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                throw new OAuthUpstreamException(OAuthUpstreamKind.BadResponse, status);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                LogFailure("data", endpointName, "Timeout", null, status, stopwatch.ElapsedMilliseconds);
                throw new OAuthUpstreamException(OAuthUpstreamKind.Timeout, status);
            }
            catch (HttpRequestException ex)
            {
                LogFailure("data", endpointName, "Network", ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                throw new OAuthUpstreamException(OAuthUpstreamKind.Network, status);
            }
            catch (IOException ex)
            {
                LogFailure("data", endpointName, "Network", ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                throw new OAuthUpstreamException(OAuthUpstreamKind.Network, status);
            }
        }
    }

    private void LogFailure(string category, string endpointName, string kind, string? errorType, int? status, long elapsedMs)
        => _logger?.LogWarning(
            "OAuth {Category} request failed: endpoint={Endpoint}, kind={Kind}, status={Status}, errorType={ErrorType}, elapsedMs={ElapsedMs}",
            category,
            endpointName,
            kind,
            status ?? 0,
            errorType ?? "-",
            elapsedMs);

    public void Dispose() => _http.Dispose();
}
