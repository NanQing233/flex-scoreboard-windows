using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FlexScoreboard.Backend.Configuration;

namespace FlexScoreboard.Backend.Lxns;

/// <summary>
/// Thin HTTP client for the lxns developer API. The developer key is attached per request
/// as the raw <c>Authorization</c> header value (not a Bearer token) and is never logged.
/// Safe logging only records endpoint names, status codes, elapsed time and exception types.
/// </summary>
public sealed class LxnsApiClient : ILxnsApi, IChuniApi, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _http;
    private readonly string _key;
    private readonly ILogger<LxnsApiClient>? _logger;

    public LxnsApiClient(
        string key,
        string? baseUrl = null,
        ILogger<LxnsApiClient>? logger = null,
        HttpMessageHandler? handler = null,
        TimeSpan? timeout = null)
    {
        _key = key;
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
        _http.BaseAddress = new Uri((baseUrl ?? LxnsOptions.DefaultUpstreamBaseUrl).TrimEnd('/') + "/");
        _http.Timeout = timeout ?? TimeSpan.FromSeconds(20);
    }

    public Task<LxnsPlayer> GetPlayerByFriendCodeAsync(string friendCode, CancellationToken ct)
        => GetAsync<LxnsPlayer>(
            $"/api/v0/maimai/player/{Uri.EscapeDataString(friendCode)}",
            authenticated: true,
            endpointName: "player",
            envelope: true,
            ct);

    public Task<LxnsPlayer> GetPlayerByQqAsync(string qq, CancellationToken ct)
        => GetAsync<LxnsPlayer>(
            $"/api/v0/maimai/player/qq/{Uri.EscapeDataString(qq)}",
            authenticated: true,
            endpointName: "player_qq",
            envelope: true,
            ct);

    public Task<LxnsBestScores> GetBestsAsync(string friendCode, CancellationToken ct)
        => GetAsync<LxnsBestScores>(
            $"/api/v0/maimai/player/{Uri.EscapeDataString(friendCode)}/bests",
            authenticated: true,
            endpointName: "bests",
            envelope: true,
            ct);

    public Task<LxnsBestScores> GetApBestsAsync(string friendCode, CancellationToken ct)
        => GetAsync<LxnsBestScores>(
            $"/api/v0/maimai/player/{Uri.EscapeDataString(friendCode)}/bests/ap",
            authenticated: true,
            endpointName: "bests_ap",
            envelope: true,
            ct);

    public Task<List<LxnsScore>> GetRecentsAsync(string friendCode, CancellationToken ct)
        => GetAsync<List<LxnsScore>>(
            $"/api/v0/maimai/player/{Uri.EscapeDataString(friendCode)}/recents",
            authenticated: true,
            endpointName: "recents",
            envelope: true,
            ct);

    public Task<List<LxnsSimpleScore>> GetSimpleScoresAsync(string friendCode, CancellationToken ct)
        => GetAsync<List<LxnsSimpleScore>>(
            $"/api/v0/maimai/player/{Uri.EscapeDataString(friendCode)}/scores",
            authenticated: true,
            endpointName: "scores",
            envelope: true,
            ct);

    public Task<List<LxnsRatingTrendPoint>> GetRatingTrendAsync(string friendCode, string? version, CancellationToken ct)
    {
        var path = $"/api/v0/maimai/player/{Uri.EscapeDataString(friendCode)}/trend";
        if (!string.IsNullOrWhiteSpace(version))
        {
            path += $"?version={Uri.EscapeDataString(version.Trim())}";
        }

        return GetAsync<List<LxnsRatingTrendPoint>>(path, authenticated: true, endpointName: "trend", envelope: true, ct);
    }

    public Task<Dictionary<string, int>> GetUploadHeatmapAsync(string friendCode, CancellationToken ct)
        => GetAsync<Dictionary<string, int>>(
            $"/api/v0/maimai/player/{Uri.EscapeDataString(friendCode)}/heatmap",
            authenticated: true,
            endpointName: "heatmap",
            envelope: true,
            ct);

    public Task<List<LxnsScore>> GetScoreHistoryAsync(string friendCode, int songId, string songType, int levelIndex, CancellationToken ct)
        => GetAsync<List<LxnsScore>>(
            $"/api/v0/maimai/player/{Uri.EscapeDataString(friendCode)}/score/history?song_id={songId.ToString(CultureInfo.InvariantCulture)}&song_type={Uri.EscapeDataString(songType)}&level_index={levelIndex.ToString(CultureInfo.InvariantCulture)}",
            authenticated: true,
            endpointName: "score_history",
            envelope: true,
            ct);

    public Task<LxnsSongListResponse> GetSongListAsync(CancellationToken ct)
        => GetAsync<LxnsSongListResponse>(
            "/api/v0/maimai/song/list?notes=false",
            authenticated: false,
            endpointName: "song_list",
            envelope: false,
            ct);

    public Task<LxnsCourseListResponse> GetCourseListAsync(CancellationToken ct)
        => GetAsync<LxnsCourseListResponse>(
            "/api/v0/maimai/course/list",
            authenticated: false,
            endpointName: "course_list",
            envelope: false,
            ct);

    // ---------- CHUNITHM ----------

    public Task<LxnsChuniPlayer> GetChuniPlayerByFriendCodeAsync(string friendCode, CancellationToken ct)
        => GetAsync<LxnsChuniPlayer>(
            $"/api/v0/chunithm/player/{Uri.EscapeDataString(friendCode)}",
            authenticated: true,
            endpointName: "chuni_player",
            envelope: true,
            ct);

    public Task<LxnsChuniPlayer> GetChuniPlayerByQqAsync(string qq, CancellationToken ct)
        => GetAsync<LxnsChuniPlayer>(
            $"/api/v0/chunithm/player/qq/{Uri.EscapeDataString(qq)}",
            authenticated: true,
            endpointName: "chuni_player_qq",
            envelope: true,
            ct);

    public Task<LxnsChuniBests> GetChuniBestsAsync(string friendCode, CancellationToken ct)
        => GetAsync<LxnsChuniBests>(
            $"/api/v0/chunithm/player/{Uri.EscapeDataString(friendCode)}/bests",
            authenticated: true,
            endpointName: "chuni_bests",
            envelope: true,
            ct);

    public Task<List<LxnsChuniScore>> GetChuniRecentsAsync(string friendCode, CancellationToken ct)
        => GetAsync<List<LxnsChuniScore>>(
            $"/api/v0/chunithm/player/{Uri.EscapeDataString(friendCode)}/recents",
            authenticated: true,
            endpointName: "chuni_recents",
            envelope: true,
            ct);

    public Task<List<LxnsChuniSimpleScore>> GetChuniSimpleScoresAsync(string friendCode, CancellationToken ct)
        => GetAsync<List<LxnsChuniSimpleScore>>(
            $"/api/v0/chunithm/player/{Uri.EscapeDataString(friendCode)}/scores",
            authenticated: true,
            endpointName: "chuni_scores",
            envelope: true,
            ct);

    public Task<List<LxnsChuniRatingTrendPoint>> GetChuniRatingTrendAsync(string friendCode, CancellationToken ct)
        => GetAsync<List<LxnsChuniRatingTrendPoint>>(
            $"/api/v0/chunithm/player/{Uri.EscapeDataString(friendCode)}/trend",
            authenticated: true,
            endpointName: "chuni_trend",
            envelope: true,
            ct);

    public Task<Dictionary<string, int>> GetChuniUploadHeatmapAsync(string friendCode, CancellationToken ct)
        => GetAsync<Dictionary<string, int>>(
            $"/api/v0/chunithm/player/{Uri.EscapeDataString(friendCode)}/heatmap",
            authenticated: true,
            endpointName: "chuni_heatmap",
            envelope: true,
            ct);

    public Task<List<LxnsChuniScore>> GetChuniScoreHistoryAsync(string friendCode, int songId, int levelIndex, CancellationToken ct)
        => GetAsync<List<LxnsChuniScore>>(
            $"/api/v0/chunithm/player/{Uri.EscapeDataString(friendCode)}/score/history?song_id={songId.ToString(CultureInfo.InvariantCulture)}&level_index={levelIndex.ToString(CultureInfo.InvariantCulture)}",
            authenticated: true,
            endpointName: "chuni_score_history",
            envelope: true,
            ct);

    public Task<LxnsChuniSongListResponse> GetChuniSongListAsync(CancellationToken ct)
        => GetAsync<LxnsChuniSongListResponse>(
            "/api/v0/chunithm/song/list?notes=false",
            authenticated: false,
            endpointName: "chuni_song_list",
            envelope: false,
            ct);

    public static UpstreamFailureKind FromHttpStatus(int status) => status switch
    {
        400 => UpstreamFailureKind.BadRequest,
        401 => UpstreamFailureKind.Unauthorized,
        403 => UpstreamFailureKind.Forbidden,
        404 => UpstreamFailureKind.NotFound,
        408 or 504 => UpstreamFailureKind.Timeout,
        429 => UpstreamFailureKind.RateLimited,
        >= 500 => UpstreamFailureKind.ServerError,
        _ => UpstreamFailureKind.BadResponse,
    };

    public void Dispose() => _http.Dispose();

    private async Task<T> GetAsync<T>(string path, bool authenticated, string endpointName, bool envelope, CancellationToken ct)
        where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (authenticated)
        {
            // Raw key value, NOT "Bearer <key>".
            request.Headers.TryAddWithoutValidation("Authorization", _key);
        }

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var stopwatch = Stopwatch.StartNew();
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            LogFailure(endpointName, UpstreamFailureKind.Timeout, null, null, stopwatch.ElapsedMilliseconds);
            throw new UpstreamException(UpstreamFailureKind.Timeout, null);
        }
        catch (HttpRequestException ex)
        {
            LogFailure(endpointName, UpstreamFailureKind.Network, ex.GetType().Name, null, stopwatch.ElapsedMilliseconds);
            throw new UpstreamException(UpstreamFailureKind.Network, null);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                var kind = FromHttpStatus(status);
                LogFailure(endpointName, kind, null, status, stopwatch.ElapsedMilliseconds);
                throw new UpstreamException(kind, status);
            }

            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                T? value;
                if (envelope)
                {
                    var wrapped = await JsonSerializer.DeserializeAsync<LxnsEnvelope<T>>(stream, JsonOptions, ct).ConfigureAwait(false);
                    if (wrapped is null)
                    {
                        LogFailure(endpointName, UpstreamFailureKind.BadResponse, null, status, stopwatch.ElapsedMilliseconds);
                        throw new UpstreamException(UpstreamFailureKind.BadResponse, status);
                    }

                    if (!wrapped.Success)
                    {
                        // Some API revisions report failures inside an HTTP 200 envelope.
                        var code = wrapped.Code != 0 ? wrapped.Code : status;
                        var kind = FromHttpStatus(code);
                        LogFailure(endpointName, kind, null, status, stopwatch.ElapsedMilliseconds);
                        throw new UpstreamException(kind, code);
                    }

                    value = wrapped.Data;
                }
                else
                {
                    value = await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, ct).ConfigureAwait(false);
                }

                if (value is null)
                {
                    LogFailure(endpointName, UpstreamFailureKind.BadResponse, null, status, stopwatch.ElapsedMilliseconds);
                    throw new UpstreamException(UpstreamFailureKind.BadResponse, status);
                }

                _logger?.LogInformation(
                    "Upstream GET {Endpoint} -> {Status} in {ElapsedMs} ms",
                    endpointName,
                    status,
                    stopwatch.ElapsedMilliseconds);
                return value;
            }
            catch (UpstreamException)
            {
                throw;
            }
            catch (JsonException ex)
            {
                LogFailure(endpointName, UpstreamFailureKind.BadResponse, ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                throw new UpstreamException(UpstreamFailureKind.BadResponse, status);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                LogFailure(endpointName, UpstreamFailureKind.Timeout, null, status, stopwatch.ElapsedMilliseconds);
                throw new UpstreamException(UpstreamFailureKind.Timeout, status);
            }
            catch (HttpRequestException ex)
            {
                LogFailure(endpointName, UpstreamFailureKind.Network, ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                throw new UpstreamException(UpstreamFailureKind.Network, status);
            }
            catch (IOException ex)
            {
                LogFailure(endpointName, UpstreamFailureKind.Network, ex.GetType().Name, status, stopwatch.ElapsedMilliseconds);
                throw new UpstreamException(UpstreamFailureKind.Network, status);
            }
        }
    }

    private void LogFailure(string endpointName, UpstreamFailureKind kind, string? errorType, int? status, long elapsedMs)
        => _logger?.LogWarning(
            "Upstream GET {Endpoint} failed: kind={Kind}, status={Status}, errorType={ErrorType}, elapsedMs={ElapsedMs}",
            endpointName,
            kind,
            status ?? 0,
            errorType ?? "-",
            elapsedMs);
}
