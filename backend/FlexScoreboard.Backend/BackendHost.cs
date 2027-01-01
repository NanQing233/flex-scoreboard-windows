using System.Text.Json;
using FlexScoreboard.Backend.Configuration;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.OAuth;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend;

/// <summary>Body of POST /api/player/snapshot.</summary>
public sealed class SnapshotRequest
{
    public string? Mode { get; set; }
    public string? Value { get; set; }
}

public sealed record HealthResponse(string Status, DateTimeOffset Time, int Pid);

/// <summary>ASP.NET Core host wiring: loopback listener, key loading and the snapshot endpoints.</summary>
public sealed class BackendHost
{
    public static async Task<int> RunAsync(string[] args)
    {
        // Set the process default before either the developer or OAuth client creates a handler.
        if (!BackendProxy.TryCreate(
                Environment.GetEnvironmentVariable(BackendProxy.ModeEnvironmentVariable),
                Environment.GetEnvironmentVariable(BackendProxy.UrlEnvironmentVariable),
                HttpClient.DefaultProxy, out var proxy))
        {
    Console.Error.WriteLine("[FlexScoreboard.Backend] 启动失败：请检查 FLEXSCOREBOARD_PROXY_MODE 和 FLEXSCOREBOARD_PROXY_URL。");
            return 1;
        }
        HttpClient.DefaultProxy = proxy;

        // The key is read from disk once at startup. It is never placed in configuration,
        // logs, exceptions or responses. The legacy developer API is optional now that OAuth is
        // the primary data source: without a key the server still starts and only the old
        // /api/player/snapshot and /api/chunithm/snapshot routes answer 503.
        var keyFilePath = LxnsOptions.GetKeyFilePath();
        string? developerKey = null;
        try
        {
            developerKey = LxnsOptions.LoadDeveloperKey(keyFilePath);
        }
        catch (DeveloperKeyException)
        {
    Console.Error.WriteLine("[FlexScoreboard.Backend] 旧版开发者密钥不可用，旧版开发者接口已停用。");
        }

        var legacyDeveloperApiEnabled = developerKey is not null;

        var listenUrl = LxnsOptions.GetListenUrl();
        if (!Uri.TryCreate(listenUrl, UriKind.Absolute, out var listenUri)
            || (listenUri.Scheme != Uri.UriSchemeHttp && listenUri.Scheme != Uri.UriSchemeHttps))
        {
    Console.Error.WriteLine("[FlexScoreboard.Backend] 启动失败：FLEXSCOREBOARD_BACKEND_URL 不是有效的 http/https 地址。");
            return 1;
        }

        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.UseUrls(listenUrl);

        // Console logging only. The default Windows EventLog provider throws "access denied" in
        // this environment and would replace real errors with a logging AggregateException.
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();

        // Defense in depth: framework HTTP logging can include request URLs (player identifiers),
        // so keep it off. Our own logs only carry endpoint names, status codes, durations and
        // exception types.
        builder.Logging.AddFilter("System.Net.Http", LogLevel.Warning);
        builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);

        builder.Services.AddSingleton(services => new LxnsApiClient(
            developerKey ?? string.Empty,
            LxnsOptions.DefaultUpstreamBaseUrl,
            services.GetRequiredService<ILogger<LxnsApiClient>>()));
        builder.Services.AddSingleton<ILxnsApi>(services => services.GetRequiredService<LxnsApiClient>());
        builder.Services.AddSingleton<IChuniApi>(services => services.GetRequiredService<LxnsApiClient>());
        builder.Services.AddSingleton<IMetadataSource, LxnsMetadataSource>();
        builder.Services.AddSingleton(services => new MetadataProvider(
            services.GetRequiredService<IMetadataSource>(),
            MetadataProvider.DefaultTtl,
            TimeProvider.System,
            services.GetRequiredService<ILogger<MetadataProvider>>()));
        builder.Services.AddSingleton(services => new SnapshotService(
            services.GetRequiredService<ILxnsApi>(),
            services.GetRequiredService<MetadataProvider>(),
            services.GetRequiredService<ILogger<SnapshotService>>(),
            TimeProvider.System));
        builder.Services.AddSingleton<IChuniMetadataSource, LxnsChuniMetadataSource>();
        builder.Services.AddSingleton(services => new ChuniMetadataProvider(
            services.GetRequiredService<IChuniMetadataSource>(),
            ChuniMetadataProvider.DefaultTtl,
            TimeProvider.System,
            services.GetRequiredService<ILogger<ChuniMetadataProvider>>()));
        builder.Services.AddSingleton(services => new ChuniSnapshotService(
            services.GetRequiredService<IChuniApi>(),
            services.GetRequiredService<ChuniMetadataProvider>(),
            services.GetRequiredService<ILogger<ChuniSnapshotService>>(),
            TimeProvider.System));

        // ---- lxns OAuth (authorization code + PKCE) ----
        var oauthConfig = OAuthConfig.LoadFromEnvironment();
        builder.Services.AddSingleton(oauthConfig);
        builder.Services.AddSingleton<ITokenProtector>(_ => OperatingSystem.IsWindows()
            ? new DpapiTokenProtector()
            : new PlaintextTokenProtector());
        builder.Services.AddSingleton(services => new OAuthTokenStore(oauthConfig, services.GetRequiredService<ITokenProtector>()));
        builder.Services.AddSingleton(services => new LxnsOAuthApiClient(oauthConfig, services.GetRequiredService<ILogger<LxnsOAuthApiClient>>()));
        builder.Services.AddSingleton(services => new OAuthSessionService(
            oauthConfig,
            services.GetRequiredService<LxnsOAuthApiClient>(),
            services.GetRequiredService<OAuthTokenStore>(),
            TimeProvider.System,
            services.GetRequiredService<ILogger<OAuthSessionService>>()));
        builder.Services.AddSingleton(services => new OAuthDataService(
            services.GetRequiredService<OAuthSessionService>(),
            services.GetRequiredService<LxnsOAuthApiClient>(),
            services.GetRequiredService<MetadataProvider>(),
            services.GetRequiredService<ChuniMetadataProvider>(),
            services.GetRequiredService<ILogger<OAuthDataService>>(),
            TimeProvider.System));

        var app = builder.Build();

        // Note: neither the key nor the key file path is logged.
        app.Logger.LogInformation(
    "Flex Scoreboard backend starting: listenUrl={ListenUrl}, upstream={Upstream}, oauthConfigured={OAuthConfigured}",
            listenUrl,
            LxnsOptions.DefaultUpstreamBaseUrl,
            oauthConfig.IsConfigured);

        app.MapGet("/health", () => Results.Json(new HealthResponse("ok", DateTimeOffset.UtcNow, Environment.ProcessId), BackendJson.Options));

        app.MapPost("/api/player/snapshot", async (HttpContext context, SnapshotService snapshots, ILogger<BackendHost> log) =>
        {
            if (!legacyDeveloperApiEnabled)
            {
                return Error(LegacyDeveloperApiUnavailable());
            }

            var (request, parseError) = await ReadRequestAsync(context).ConfigureAwait(false);
            if (parseError is not null || request is null)
            {
                return parseError ?? Error(ErrorMapper.InvalidRequest("请求体格式不正确，需要 { \"mode\": \"friendCode\" 或 \"qq\", \"value\": \"...\" }"));
            }

            try
            {
                var snapshot = await snapshots.GetSnapshotAsync(request.Mode, request.Value, context.RequestAborted).ConfigureAwait(false);
                IResult ok = Results.Json(snapshot, BackendJson.Options);
                return ok;
            }
            catch (ApiException ex)
            {
                return Error(ex.Error);
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                IResult empty = Results.Empty;
                return empty;
            }
            catch (Exception ex)
            {
                // Only the exception type is logged: raw messages could contain upstream details.
                log.LogError("Snapshot request failed with unexpected error type {ErrorType}", ex.GetType().Name);
                return Error(ErrorMapper.Internal());
            }
        });

        app.MapPost("/api/chunithm/snapshot", async (HttpContext context, ChuniSnapshotService snapshots, ILogger<BackendHost> log) =>
        {
            if (!legacyDeveloperApiEnabled)
            {
                return Error(LegacyDeveloperApiUnavailable());
            }

            var (request, parseError) = await ReadRequestAsync(context).ConfigureAwait(false);
            if (parseError is not null || request is null)
            {
                return parseError ?? Error(ErrorMapper.InvalidRequest("请求体格式不正确，需要 { \"mode\": \"friendCode\" 或 \"qq\", \"value\": \"...\" }"));
            }

            try
            {
                var snapshot = await snapshots.GetSnapshotAsync(request.Mode, request.Value, context.RequestAborted).ConfigureAwait(false);
                IResult ok = Results.Json(snapshot, BackendJson.Options);
                return ok;
            }
            catch (ApiException ex)
            {
                return Error(ex.Error);
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                IResult empty = Results.Empty;
                return empty;
            }
            catch (Exception ex)
            {
                // Only the exception type is logged: raw messages could contain upstream details.
                log.LogError("Chunithm snapshot request failed with unexpected error type {ErrorType}", ex.GetType().Name);
                return Error(ErrorMapper.Internal());
            }
        });

        app.MapOAuthEndpoints();

        await app.RunAsync().ConfigureAwait(false);
        return 0;
    }

    private static ApiError LegacyDeveloperApiUnavailable() => new(
        503,
        "developer_api_unavailable",
        "旧版开发者 API 已停用或未配置密钥，请使用落雪 OAuth 登录");

    private static async Task<(SnapshotRequest? Request, IResult? ErrorResult)> ReadRequestAsync(HttpContext context)
    {
        SnapshotRequest? request;
        try
        {
            request = await JsonSerializer
                .DeserializeAsync<SnapshotRequest>(context.Request.Body, BackendJson.Options, context.RequestAborted)
                .ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return (null, Error(ErrorMapper.InvalidRequest("请求体不是有效的 JSON，需要 { \"mode\": \"friendCode\" 或 \"qq\", \"value\": \"...\" }")));
        }
        catch (BadHttpRequestException)
        {
            return (null, Error(ErrorMapper.InvalidRequest("请求体格式不正确，需要 { \"mode\": \"friendCode\" 或 \"qq\", \"value\": \"...\" }")));
        }

        if (request is null)
        {
            return (null, Error(ErrorMapper.InvalidRequest("请求体不能为空，需要 { \"mode\": \"friendCode\" 或 \"qq\", \"value\": \"...\" }")));
        }

        return (request, null);
    }

    private static IResult Error(ApiError error)
        => Results.Json(new ErrorResponse(error.Code, error.Message), BackendJson.Options, statusCode: error.StatusCode);
}
