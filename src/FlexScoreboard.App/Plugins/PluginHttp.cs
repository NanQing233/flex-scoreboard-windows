using System.Net.Http.Headers;
using FlexScoreboard.Services;

namespace FlexScoreboard.Plugins;

internal static class PluginHttp
{
    public static HttpClient CreateClient(bool allowAutoRedirect = true)
    {
        var handler = ProxySettings.Current.PluginDownload.CreateHandler();
        handler.UseCookies = false;
        handler.AllowAutoRedirect = allowAutoRedirect;
        var client = new HttpClient(handler)
        {
            // Each public request below applies one total deadline covering both headers and body.
            Timeout = Timeout.InfiniteTimeSpan,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FlexScoreboard/0.22 (+https://github.com/NanQing233/flex-scoreboard-windows)");
        return client;
    }

    public static HttpRequestMessage Request(HttpMethod method, string url, string? accept = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrWhiteSpace(accept))
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        return request;
    }

    public static async Task<string> GetStringAsync(HttpClient client, string url, string? accept, CancellationToken ct)
    {
        using var timeout = CreateRequestTimeout(ct);
        var token = timeout.Token;
        using var request = Request(HttpMethod.Get, url, accept);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
        return await response.Content.ReadAsStringAsync(token);
    }

    public static async Task<byte[]> GetBytesAsync(HttpClient client, string url, string? accept, CancellationToken ct, int maxBytes = 64 * 1024 * 1024)
    {
        using var timeout = CreateRequestTimeout(ct);
        var token = timeout.Token;
        using var request = Request(HttpMethod.Get, url, accept);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer, token)) > 0)
        {
            if (memory.Length + read > maxBytes) throw new PluginInstallException("插件包超过 64 MB 限制。");
            memory.Write(buffer, 0, read);
        }
        return memory.ToArray();
    }

    private static CancellationTokenSource CreateRequestTimeout(CancellationToken ct)
    {
        var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        return timeout;
    }
}
