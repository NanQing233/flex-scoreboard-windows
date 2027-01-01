namespace FlexScoreboard.Backend.Configuration;

/// <summary>Raised when the developer key file is missing, empty or malformed. Messages never contain key material.</summary>
public sealed class DeveloperKeyException : Exception
{
    public DeveloperKeyException(string message) : base(message)
    {
    }
}

/// <summary>
/// Backend configuration. The developer key is only ever read from a file at runtime
/// (LXNS_API_KEY_FILE, default C:\secrets\lxns-developer.key); it is never stored in
/// appsettings, source, logs or responses.
/// </summary>
public static class LxnsOptions
{
    public const string DefaultKeyFile = @"C:\secrets\lxns-developer.key";
    public const string KeyFileEnvironmentVariable = "LXNS_API_KEY_FILE";
    public const string ListenUrlEnvironmentVariable = "FLEXSCOREBOARD_BACKEND_URL";
    public const string DefaultListenUrl = "http://127.0.0.1:5188";
    public const string DefaultUpstreamBaseUrl = "https://maimai.lxns.net";

    public static string ResolveKeyFilePath(string? configured)
        => string.IsNullOrWhiteSpace(configured) ? DefaultKeyFile : configured.Trim();

    public static string ResolveListenUrl(string? configured)
        => string.IsNullOrWhiteSpace(configured) ? DefaultListenUrl : configured.Trim();

    public static string GetKeyFilePath()
        => ResolveKeyFilePath(Environment.GetEnvironmentVariable(KeyFileEnvironmentVariable));

    public static string GetListenUrl()
        => ResolveListenUrl(Environment.GetEnvironmentVariable(ListenUrlEnvironmentVariable));

    /// <summary>Reads the key file and returns the trimmed single-line key. Throws <see cref="DeveloperKeyException"/> on any problem.</summary>
    public static string LoadDeveloperKey(string keyFilePath)
    {
        string raw;
        try
        {
            raw = File.ReadAllText(keyFilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Only the exception type and the (non-secret) path are surfaced.
            throw new DeveloperKeyException($"无法读取落雪开发者密钥文件（{ex.GetType().Name}）：{keyFilePath}");
        }

        var key = raw.Trim();
        if (key.Length == 0)
        {
            throw new DeveloperKeyException($"落雪开发者密钥文件为空：{keyFilePath}");
        }

        foreach (var ch in key)
        {
            if (char.IsControl(ch) || char.IsWhiteSpace(ch))
            {
                throw new DeveloperKeyException($"落雪开发者密钥文件格式无效（应为单行文本）：{keyFilePath}");
            }
        }

        return key;
    }
}
