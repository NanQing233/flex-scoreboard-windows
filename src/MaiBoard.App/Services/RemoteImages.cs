using System.IO;
using System.Net.Http;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MaiBoard.Services;

/// <summary>UI-thread image pool. Only packaged assets may use WinUI's URI loader.</summary>
internal static class RemoteImages
{
    private const int Capacity = 256;
    private static readonly Dictionary<(Uri Url, int Width, Uri? Fallback), BitmapImage> Cache = new();
    private static readonly SemaphoreSlim Downloads = new(8);
    private static HttpClient? _client;

    public static void Reset()
    {
        Cache.Clear();
        _client?.Dispose();
        _client = null;
    }

    public static BitmapImage Load(string? url, int decodeWidth, string? fallbackUrl = null, Action? onFailure = null)
    {
        Uri.TryCreate(fallbackUrl, UriKind.Absolute, out var fallback);
        if (fallback?.Scheme != "ms-appx") fallback = null;
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https" or "ms-appx") || uri.UserInfo.Length != 0)
        {
            onFailure?.Invoke();
            return new BitmapImage { DecodePixelWidth = decodeWidth, UriSource = fallback };
        }

        var key = (uri, decodeWidth, fallback);
        // A collapse callback belongs to one particular control, even when URLs repeat.
        if (onFailure is null && Cache.TryGetValue(key, out var cached)) return cached;

        var bitmap = new BitmapImage { DecodePixelWidth = decodeWidth };
        if (onFailure is null)
        {
            if (Cache.Count >= Capacity) Cache.Remove(Cache.Keys.First());
            Cache.Add(key, bitmap);
        }

        void Failed()
        {
            if (Cache.TryGetValue(key, out var current) && ReferenceEquals(current, bitmap)) Cache.Remove(key);
            if (fallback is not null && uri != fallback) bitmap.UriSource = fallback;
            onFailure?.Invoke();
        }

        if (uri.Scheme == "ms-appx")
        {
            bitmap.ImageFailed += (_, _) => Failed();
            bitmap.UriSource = uri;
        }
        else
        {
            _ = DownloadAsync(uri, bitmap, Failed);
        }
        return bitmap;
    }

    private static async Task DownloadAsync(Uri uri, BitmapImage bitmap, Action failed)
    {
        try
        {
            var client = _client ??= CreateClient();
            await Downloads.WaitAsync();
            try
            {
                var bytes = await client.GetByteArrayAsync(uri);
                using var data = new MemoryStream(bytes, writable: false);
                using var stream = data.AsRandomAccessStream();
                await bitmap.SetSourceAsync(stream);
            }
            finally
            {
                Downloads.Release();
            }
        }
        catch (Exception)
        {
            // Includes proxy changes, network errors and invalid image data.
            failed();
        }
    }

    private static HttpClient CreateClient()
    {
        var handler = ProxySettings.Current.Application.CreateHandler();
        handler.UseCookies = false;
        handler.Credentials = null;
        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 8 * 1024 * 1024,
        };
    }
}
