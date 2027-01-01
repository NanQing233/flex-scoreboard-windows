using System.Text.Json;
using System.Text.Json.Serialization;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.OAuth;

/// <summary>
/// OAuth application configuration. Values come from environment variables first and the JSON
/// config file second. The client secret is never logged, returned by status endpoints, or
/// included in error messages.
/// </summary>
public sealed class OAuthConfig
{
    public const string ClientIdEnvironmentVariable = "LXNS_OAUTH_CLIENT_ID";
    public const string ClientSecretEnvironmentVariable = "LXNS_OAUTH_CLIENT_SECRET";
    public const string RedirectUriEnvironmentVariable = "LXNS_OAUTH_REDIRECT_URI";
    public const string ConfigFileEnvironmentVariable = "LXNS_OAUTH_CONFIG_FILE";
    public const string BaseUrlEnvironmentVariable = "LXNS_OAUTH_BASE_URL";
    public const string TokenFileEnvironmentVariable = "LXNS_OAUTH_TOKEN_FILE";

    public const string DefaultConfigFile = @"C:\secrets\lxns-oauth.json";
    public const string DefaultRedirectUri = "http://127.0.0.1:5188/oauth/callback";
    public const string DefaultBaseUrl = "https://maimai.lxns.net";
    public const string TokenPath = "/api/v0/oauth/token";
    public const string AuthorizePath = "/oauth/authorize";
    public const string DefaultScope = "read_player read_user_profile openid profile";

    public string ClientId { get; init; } = string.Empty;

    public string? ClientSecret { get; init; }

    public string RedirectUri { get; init; } = DefaultRedirectUri;

    public string BaseUrl { get; init; } = DefaultBaseUrl;

    public string ConfigFile { get; init; } = DefaultConfigFile;

    public string TokenFile { get; init; } = DefaultTokenFile;

    public string Scope { get; init; } = DefaultScope;

    /// <summary>Safe, user-facing configuration error (never contains secret material).</summary>
    public string? LoadError { get; init; }

    public bool HasClientSecret => !string.IsNullOrWhiteSpace(ClientSecret);

    public bool IsConfigured => string.IsNullOrWhiteSpace(LoadError) && !string.IsNullOrWhiteSpace(ClientId);

    public static string DefaultTokenFile
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlexScoreboard", "oauth-tokens.bin");

    public static OAuthConfig LoadFromEnvironment()
        => Resolve(
            Environment.GetEnvironmentVariable(ClientIdEnvironmentVariable),
            Environment.GetEnvironmentVariable(ClientSecretEnvironmentVariable),
            Environment.GetEnvironmentVariable(RedirectUriEnvironmentVariable),
            Environment.GetEnvironmentVariable(ConfigFileEnvironmentVariable),
            Environment.GetEnvironmentVariable(BaseUrlEnvironmentVariable),
            Environment.GetEnvironmentVariable(TokenFileEnvironmentVariable));

    public static OAuthConfig Resolve(
        string? envClientId,
        string? envClientSecret,
        string? envRedirectUri,
        string? envConfigFile,
        string? envBaseUrl,
        string? envTokenFile)
    {
        var configFile = string.IsNullOrWhiteSpace(envConfigFile) ? DefaultConfigFile : envConfigFile.Trim();
        string? fileClientId = null;
        string? fileClientSecret = null;
        string? fileRedirectUri = null;
        string? loadError = null;

        if (File.Exists(configFile))
        {
            try
            {
                var json = File.ReadAllText(configFile);
                var parsed = JsonSerializer.Deserialize<OAuthConfigFile>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                fileClientId = parsed?.ClientId;
                fileClientSecret = parsed?.ClientSecret;
                fileRedirectUri = parsed?.RedirectUri;
            }
            catch (JsonException)
            {
                loadError = $"OAuth 配置文件格式不正确，请检查 {configFile}";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                loadError = $"无法读取 OAuth 配置文件（{ex.GetType().Name}）：{configFile}";
            }
        }

        var clientId = FirstNonBlank(envClientId, fileClientId) ?? string.Empty;
        var clientSecret = FirstNonBlank(envClientSecret, fileClientSecret);
        var redirectUri = FirstNonBlank(envRedirectUri, fileRedirectUri) ?? DefaultRedirectUri;
        var baseUrl = string.IsNullOrWhiteSpace(envBaseUrl) ? DefaultBaseUrl : envBaseUrl.Trim();
        baseUrl = baseUrl.TrimEnd('/');
        var tokenFile = string.IsNullOrWhiteSpace(envTokenFile) ? DefaultTokenFile : envTokenFile.Trim();

        if (loadError is null
            && (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var parsedBase)
                || (parsedBase.Scheme != Uri.UriSchemeHttp && parsedBase.Scheme != Uri.UriSchemeHttps)))
        {
            loadError = "LXNS_OAUTH_BASE_URL 不是有效的 http/https 地址";
        }

        if (loadError is null
            && (!Uri.TryCreate(redirectUri, UriKind.Absolute, out var parsedRedirect)
                || (parsedRedirect.Scheme != Uri.UriSchemeHttp && parsedRedirect.Scheme != Uri.UriSchemeHttps)))
        {
            loadError = "OAuth 回调地址（LXNS_OAUTH_REDIRECT_URI / redirect_uri）不是有效的 http/https 地址";
        }

        return new OAuthConfig
        {
            ClientId = clientId,
            ClientSecret = clientSecret,
            RedirectUri = redirectUri,
            BaseUrl = baseUrl,
            ConfigFile = configFile,
            TokenFile = tokenFile,
            Scope = DefaultScope,
            LoadError = loadError,
        };
    }

    private static string? FirstNonBlank(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private sealed class OAuthConfigFile
    {
        [JsonPropertyName("client_id")]
        public string? ClientId { get; set; }

        [JsonPropertyName("client_secret")]
        public string? ClientSecret { get; set; }

        [JsonPropertyName("redirect_uri")]
        public string? RedirectUri { get; set; }
    }
}

/// <summary>Fixed Chinese error shapes for the OAuth surface. Messages never echo upstream bodies or tokens.</summary>
public static class OAuthErrors
{
    public const string NotConfiguredMessage =
        "尚未配置落雪 OAuth 应用。请先创建 OAuth 应用，并在 C:\\secrets\\lxns-oauth.json 中配置 client_id 和 client_secret（redirect_uri 可填 http://127.0.0.1:5188/oauth/callback），然后重启 Flex Scoreboard 后端。";

    public static ApiError NotConfigured(string? detail = null) => new(
        400,
        "oauth_not_configured",
        string.IsNullOrWhiteSpace(detail) ? NotConfiguredMessage : detail + " " + NotConfiguredMessage);

    public static ApiError Required() => new(401, "oauth_required", "登录已失效，请重新登录");

    public static ApiError Forbidden() => new(403, "oauth_forbidden", "当前落雪账号未获得读取该数据的权限，请重新登录并同意授权");

    public static ApiError Upstream() => new(502, "oauth_upstream_error", "落雪服务暂时不可用，请稍后重试");

    public static ApiError UpstreamConfig() => new(502, "oauth_upstream_error", "落雪登录服务拒绝了应用配置，请检查 OAuth 应用的 client_id 与 client_secret");

    public static ApiError PlayerNotBound(string game) => game == "chunithm"
        ? new ApiError(404, "oauth_player_not_bound", "该落雪账号尚未绑定中二节奏")
        : new ApiError(404, "oauth_player_not_bound", "该落雪账号尚未绑定舞萌 DX");

    public static ApiError FriendsUnavailable() => new(
        501,
        "oauth_friends_unavailable",
        "落雪 OAuth API 当前未提供好友接口（/api/v0/user/friends 返回 404），无法获取好友或好友排行数据。");

    public static ApiError StateMissing() => new(400, "oauth_state_missing", "没有进行中的登录请求，请先在 Flex Scoreboard 中点击登录");

    public static ApiError ExchangeFailed() => new(400, "oauth_exchange_failed", "授权码无效或已过期，请重新发起登录");

    public static ApiError InvalidRequest(string message) => new(400, "invalid_request", message);

    public static ApiError Storage() => new(500, "oauth_storage_error", "无法保存登录状态，请检查本机用户目录权限");

    public static ApiError Internal() => new(500, "internal_error", "本地后端发生内部错误，请稍后重试");
}
