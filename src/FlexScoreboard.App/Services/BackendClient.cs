using System.Net.Http.Json;
using System.Text.Json;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Services;

public sealed class BackendException : Exception
{
    public BackendException(string message, int? statusCode = null, Exception? inner = null, string? errorCode = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }

    public int? StatusCode { get; }

    public string? ErrorCode { get; }

    /// <summary>HTTP 409 <c>account_changed</c>: the body is not data for the account still on screen.</summary>
    public bool IsAccountChanged =>
        StatusCode == 409 && string.Equals(ErrorCode, "account_changed", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Client for the local Flex Scoreboard backend. It deliberately has no knowledge of the lxns
/// developer key; the backend is the only process that reads the secret file.
/// </summary>
public sealed class BackendClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _http;

    public BackendClient(Uri baseAddress)
    {
        BaseAddress = baseAddress;
        _http = new HttpClient
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(45),
        };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("X-FlexScoreboard-Token", LocalBackendHost.HostToken);
    }

    public Uri BaseAddress { get; }

    public async Task<PlayerSnapshot> GetSnapshotAsync(string mode, string value, CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/player/snapshot")
            {
                Content = JsonContent.Create(new SnapshotRequest(mode, value), options: JsonOptions),
            };
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateErrorAsync(response, cancellationToken);
            }

            var snapshot = await response.Content.ReadFromJsonAsync<PlayerSnapshot>(JsonOptions, cancellationToken);
            if (snapshot is null || snapshot.Player is null)
            {
                throw new BackendException("本地后端返回了空数据，请查看后端日志。");
            }

            return snapshot;
        }
        catch (BackendException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BackendException("本地后端响应超时，请稍后重试。", inner: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new BackendException(
                $"无法连接本地后端 {BaseAddress}。请先启动 {AppBrand.Name} 服务，再点「获取玩家信息」。",
                inner: ex);
        }
        catch (JsonException ex)
        {
            throw new BackendException("本地后端返回的数据格式不正确。", inner: ex);
        }
    }

    public async Task<ChuniSnapshot> GetChuniSnapshotAsync(string mode, string value, CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/chunithm/snapshot")
            {
                Content = JsonContent.Create(new SnapshotRequest(mode, value), options: JsonOptions),
            };
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateErrorAsync(response, cancellationToken);
            }

            var snapshot = await response.Content.ReadFromJsonAsync<ChuniSnapshot>(JsonOptions, cancellationToken);
            if (snapshot is null || snapshot.Player is null)
            {
                throw new BackendException("本地后端返回了空的中二节奏数据，请查看后端日志。");
            }

            return snapshot;
        }
        catch (BackendException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BackendException("本地后端响应超时，请稍后重试。", inner: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new BackendException(
                $"无法连接本地后端 {BaseAddress}。请先启动 {AppBrand.Name} 服务，再点「获取中二节奏数据」。",
                inner: ex);
        }
        catch (JsonException ex)
        {
            throw new BackendException("本地后端返回的中二节奏数据格式不正确。", inner: ex);
        }
    }

    // ------------------------------------------------------------ OAuth (own account only)

    public Task<JsonElement> GetOAuthStatusAsync(CancellationToken cancellationToken = default) =>
        GetJsonAsync("api/oauth/status", cancellationToken);

    public Task<JsonElement> StartOAuthAsync(CancellationToken cancellationToken = default) =>
        PostJsonAsync("api/oauth/start", null, cancellationToken);

    public Task<JsonElement> ExchangeOAuthCodeAsync(string code, CancellationToken cancellationToken = default) =>
        PostJsonAsync("api/oauth/exchange", new { code }, cancellationToken);

    public Task<JsonElement> RefreshOAuthAsync(CancellationToken cancellationToken = default) =>
        PostJsonAsync("api/oauth/refresh", null, cancellationToken);

    public Task<JsonElement> LogoutOAuthAsync(CancellationToken cancellationToken = default) =>
        PostJsonAsync("api/oauth/logout", null, cancellationToken);

    public Task<JsonElement> GetOAuthAccountsAsync(CancellationToken cancellationToken = default) =>
        GetJsonAsync("api/oauth/accounts", cancellationToken);

    public Task<JsonElement> SwitchOAuthAccountAsync(string accountId, CancellationToken cancellationToken = default) =>
        PostJsonAsync("api/oauth/switch", new { accountId }, cancellationToken);

    public Task<PlayerSnapshot> GetOAuthMaimaiSnapshotAsync(CancellationToken cancellationToken = default) =>
        GetSnapshotFromAsync<PlayerSnapshot>("api/oauth/maimai/snapshot", "舞萌 DX", cancellationToken);

    public Task<ChuniSnapshot> GetOAuthChuniSnapshotAsync(CancellationToken cancellationToken = default) =>
        GetSnapshotFromAsync<ChuniSnapshot>("api/oauth/chunithm/snapshot", "中二节奏", cancellationToken);

    public Task<JsonElement> GetOAuthScoresAsync(string game, CancellationToken cancellationToken = default) =>
        GetJsonAsync($"api/oauth/scores?game={Uri.EscapeDataString(game)}", cancellationToken, TimeSpan.FromSeconds(90));

    public Task<JsonElement> GetOAuthFriendsAsync(CancellationToken cancellationToken = default) =>
        GetJsonAsync("api/oauth/friends", cancellationToken, TimeSpan.FromSeconds(60));

    public Task<JsonElement> GetOAuthFriendRankingAsync(string game, int songId, int levelIndex, string? songType = null, CancellationToken cancellationToken = default)
    {
        var query = $"game={Uri.EscapeDataString(game)}&song_id={songId}&level_index={levelIndex}";
        if (!string.IsNullOrWhiteSpace(songType))
        {
            query += $"&song_type={Uri.EscapeDataString(songType.Trim())}";
        }

        return GetJsonAsync($"api/oauth/friends/ranking?{query}", cancellationToken, TimeSpan.FromSeconds(45));
    }

    public async Task<IReadOnlyList<PlayedChart>> GetOAuthMaimaiHistoryAsync(int songId, int difficultyIndex, string? songType, CancellationToken cancellationToken = default)
    {
        var query = $"song_id={songId}&level_index={difficultyIndex}";
        if (!string.IsNullOrWhiteSpace(songType))
        {
            query += $"&song_type={Uri.EscapeDataString(songType.Trim())}";
        }

        return await GetListFromAsync<PlayedChart>($"api/oauth/maimai/history?{query}", "舞萌 DX", cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ChuniPlayedChart>> GetOAuthChuniHistoryAsync(int songId, int difficultyIndex, CancellationToken cancellationToken = default)
    {
        var query = $"song_id={songId}&level_index={difficultyIndex}";
        return await GetListFromAsync<ChuniPlayedChart>($"api/oauth/chunithm/history?{query}", "中二节奏", cancellationToken).ConfigureAwait(false);
    }

    public Task<JsonElement> GetOAuthCollectionsAsync(string game, string type, CancellationToken cancellationToken = default) =>
        GetJsonAsync($"api/oauth/collections?game={Uri.EscapeDataString(game)}&type={Uri.EscapeDataString(type)}", cancellationToken, TimeSpan.FromSeconds(60));

    private async Task<IReadOnlyList<T>> GetListFromAsync<T>(string path, string gameName, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var json = await GetJsonAsync(path, cancellationToken, TimeSpan.FromSeconds(45)).ConfigureAwait(false);
            return json.Deserialize<List<T>>(JsonOptions) ?? throw new BackendException($"{gameName}数据为空，请重新登录后再试。");
        }
        catch (JsonException ex)
        {
            throw new BackendException($"{gameName}数据格式不正确。", inner: ex);
        }
    }

    private async Task<T> GetSnapshotFromAsync<T>(string path, string gameName, CancellationToken cancellationToken) where T : class
    {
        try
        {
            using var response = await _http.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateErrorAsync(response, cancellationToken);
            }

            var snapshot = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
            return snapshot ?? throw new BackendException($"{gameName}数据为空，请重新登录后再试。");
        }
        catch (BackendException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BackendException($"{gameName}数据加载超时，请稍后重试。", inner: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new BackendException($"无法连接 {AppBrand.Name} 服务，请确认本地服务正在运行。", inner: ex);
        }
        catch (JsonException ex)
        {
            throw new BackendException($"{gameName}数据格式不正确。", inner: ex);
        }
    }

    private async Task<JsonElement> GetJsonAsync(string path, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            using var cts = timeout is null ? null : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (cts is not null) cts.CancelAfter(timeout!.Value);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts?.Token ?? cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateErrorAsync(response, cancellationToken);
            }

            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return document.RootElement.Clone();
        }
        catch (BackendException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BackendException("请求超时，请稍后重试。", inner: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new BackendException($"无法连接 {AppBrand.Name} 服务，请确认本地服务正在运行。", inner: ex);
        }
        catch (JsonException ex)
        {
            throw new BackendException("服务返回的数据格式不正确。", inner: ex);
        }
    }

    private async Task<JsonElement> PostJsonAsync(string path, object? body, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            if (body is not null)
            {
                request.Content = JsonContent.Create(body, options: JsonOptions);
            }

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateErrorAsync(response, cancellationToken);
            }

            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return document.RootElement.Clone();
        }
        catch (BackendException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BackendException("请求超时，请稍后重试。", inner: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new BackendException($"无法连接 {AppBrand.Name} 服务，请确认本地服务正在运行。", inner: ex);
        }
        catch (JsonException ex)
        {
            throw new BackendException("服务返回的数据格式不正确。", inner: ex);
        }
    }

    private static async Task<BackendException> CreateErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string? code = null;
        string? message = null;
        try
        {
            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                code = ReadString(document.RootElement, "error") ?? ReadString(document.RootElement, "code");
                message = ReadString(document.RootElement, "message");
            }
        }
        catch (JsonException)
        {
        }

        // A 409 account_changed body is an error, never a snapshot or score list.
        return new BackendException(
            string.IsNullOrWhiteSpace(message) ? $"本地后端请求失败（HTTP {(int)response.StatusCode}）。" : message,
            (int)response.StatusCode,
            errorCode: code);
    }

    private static string? ReadString(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
            return property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Number => property.Value.GetRawText(),
                _ => null,
            };
        }

        return null;
    }

    private sealed record SnapshotRequest(string Mode, string Value);
}
