using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.System;

namespace FlexScoreboard.Plugins;

/// <summary>
/// Loads one installed plugin into an isolated WebView2 and exposes a small, explicit host API
/// through postMessage. Plugin JavaScript never gets filesystem or .NET access.
/// </summary>
public static class PluginWebHost
{
    private const string HostName = "plugin.local";
    private const string NotificationTag = "fsw-plugin-notification";
    private const int MaxNotificationLength = 500;
    private const string NavigationCancelledMessage = "页面已导航或重新加载，请求已取消，请在新页面重新读取。";

    // Record-typed payloads (trend, heatmap) must use the same camelCase contract as the
    // hand-written anonymous payloads used by the other bridge methods.
    private static readonly JsonSerializerOptions ResponseJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static async Task AttachAsync(WebView2 webView, InstalledPlugin plugin, string entry, string context)
    {
        await webView.EnsureCoreWebView2Async();
        var core = webView.CoreWebView2 ?? throw new InvalidOperationException("WebView2 没有初始化。");
        core.SetVirtualHostNameToFolderMapping(HostName, plugin.RootPath, CoreWebView2HostResourceAccessKind.Allow);
        var session = new HostSession(core, plugin);
        await core.AddScriptToExecuteOnDocumentCreatedAsync(BuildBridgeScript(plugin.Id, context));
        core.NavigationStarting += (_, _) => session.OnNavigationStarting();
        core.WebMessageReceived += async (_, args) => await session.OnWebMessageReceivedAsync(args.Source, args.WebMessageAsJson);
        var safeEntry = (entry ?? plugin.Manifest.Entry).Replace('\\', '/').TrimStart('/');
        var url = $"https://{HostName}/" + string.Join("/", safeEntry.Split('/').Select(Uri.EscapeDataString));
        core.Navigate(url);
    }

    private static string BuildBridgeScript(string pluginId, string context)
    {
        var id = JsonSerializer.Serialize(pluginId);
        var ctx = JsonSerializer.Serialize(context);
        return $$"""
            (() => {
              if (location.origin !== 'https://plugin.local') return;
              const pluginId = {{id}};
              const context = {{ctx}};
              // Every document gets its own channel. Responses for a previous document (for
              // example the error sent when navigation cancels an in-flight request) must never
              // settle a request whose numeric id happens to be the same in the new document.
              const channel = (() => {
                try {
                  if (typeof crypto !== 'undefined' && crypto && typeof crypto.randomUUID === 'function') return crypto.randomUUID();
                } catch (_) { }
                return 'bridge-' + Date.now().toString(36) + '-' + Math.random().toString(36).slice(2) + Math.random().toString(36).slice(2);
              })();
              const pending = new Map();
              let sequence = 0;
              window.chrome.webview.addEventListener('message', event => {
                let message = event.data;
                if (typeof message === 'string') {
                  try { message = JSON.parse(message); } catch (_) { return; }
                }
                if (!message || !message.fswResponse) return;
                if (message.channel !== undefined && message.channel !== channel) return;
                const waiter = pending.get(message.id);
                if (!waiter) return;
                if (message.ok) {
                  waiter.resolve(message.result);
                } else {
                  const error = new Error(message.error || '插件接口调用失败');
                  if (message.code) error.code = message.code;
                  waiter.reject(error);
                }
              });
              function call(method, args, options) {
                return new Promise((resolve, reject) => {
                  const opts = options && typeof options === 'object' ? options : {};
                  const signal = opts.signal;
                  if (signal !== undefined && signal !== null &&
                      (typeof signal !== 'object' || typeof signal.aborted !== 'boolean' ||
                       typeof signal.addEventListener !== 'function' || typeof signal.removeEventListener !== 'function')) {
                    throw new TypeError('options.signal 必须是 AbortSignal。');
                  }
                  const timeoutMs = opts.timeoutMs;
                  if (timeoutMs !== undefined && timeoutMs !== null &&
                      (typeof timeoutMs !== 'number' || !Number.isFinite(timeoutMs) || timeoutMs <= 0)) {
                    throw new TypeError('options.timeoutMs 必须是正数（毫秒）。');
                  }
                  const abortError = () => {
                    const error = new Error('请求已通过 AbortSignal 取消。');
                    error.name = 'AbortError';
                    error.code = 'aborted';
                    return error;
                  };
                  if (signal && signal.aborted) { reject(abortError()); return; }
                  const id = ++sequence;
                  let timer = null;
                  let settled = false;
                  const onAbort = () => finish(false, abortError());
                  const cleanup = () => {
                    if (timer !== null) { clearTimeout(timer); timer = null; }
                    if (signal) signal.removeEventListener('abort', onAbort);
                  };
                  const waiter = {
                    resolve: (value) => finish(true, value),
                    reject: (error) => finish(false, error)
                  };
                  const finish = (ok, value) => {
                    if (settled) return;
                    settled = true;
                    if (pending.get(id) === waiter) pending.delete(id);
                    cleanup();
                    if (ok) resolve(value); else reject(value);
                  };
                  pending.set(id, waiter);
                  if (signal) signal.addEventListener('abort', onAbort, { once: true });
                  if (timeoutMs !== undefined && timeoutMs !== null) {
                    timer = setTimeout(() => {
                      const error = new Error('插件接口调用超时（' + timeoutMs + ' 毫秒）。');
                      error.name = 'TimeoutError';
                      error.code = 'timeout';
                      finish(false, error);
                    }, timeoutMs);
                  }
                  try {
                    window.chrome.webview.postMessage({ fswRequest: true, id, channel, method, args: args || {} });
                  } catch (error) {
                    finish(false, error);
                  }
                });
              }
              const optionalLimit = (limit) => (limit === undefined || limit === null) ? {} : { limit: limit };
              window.fsw = Object.freeze({
                pluginId,
                context,
                getPlayer: (options) => call('getPlayer', {}, options),
                getScores: (limit, options) => call('getScores', optionalLimit(limit), options),
                getChuniScores: (limit, options) => call('getChuniScores', optionalLimit(limit), options),
                getLxnsScores: (game, options = {}, requestOptions) => call('getLxnsScores', { game, ...(options || {}) }, requestOptions),
                getBests: (game, options) => call('getBests', { game }, options),
                getTrend: (game, options) => call('getTrend', { game }, options),
                getHeatmap: (game, options) => call('getHeatmap', { game }, options),
                getSettings: (options) => call('getSettings', {}, options),
                setSetting: (key, value, options) => call('setSetting', { key, value }, options),
                openPage: (pageId, options) => call('openPage', { pageId }, options),
                openUrl: (url, options) => call('openUrl', { url }, options),
                callNative: (hook, payload, options) => call('callNative', { hook: String(hook || ''), payload: payload ?? {} }, options),
                notify: (message, options) => call('notify', { message: String(message || '') }, options),
              });
            })();
            """;
    }

    private static string DisplayName(string game) => game == "chunithm" ? "中二节奏" : "舞萌";

    private static string ReadGame(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty("game", out var value) || value.ValueKind == JsonValueKind.Null)
            throw new PluginApiException("invalidArgument", "缺少 game 参数：请传入 \"maimai\" 或 \"chunithm\"。");
        if (value.ValueKind != JsonValueKind.String)
            throw new PluginApiException("invalidArgument", "game 必须是字符串 \"maimai\" 或 \"chunithm\"。");
        var game = value.GetString();
        if (game is not ("maimai" or "chunithm"))
            throw new PluginApiException("invalidArgument", $"game 仅支持 \"maimai\" 或 \"chunithm\"，收到 \"{game}\"。");
        return game;
    }

    private static void EnsureGameAvailable(string game)
    {
        if (!App.IsAuthenticated)
            throw new PluginApiException("notAuthenticated", $"当前未登录落雪账号，无法读取{DisplayName(game)}数据；请先登录并同步成绩。");
        var available = game == "chunithm" ? App.ChuniAvailable : App.MaimaiAvailable;
        if (!available)
            throw new PluginApiException("gameUnavailable", $"当前账号的{DisplayName(game)}数据不可用：可能尚未绑定该游戏，或成绩同步尚未完成；请重新同步后再试。");
    }

    private static string? ReadOptionalString(JsonElement args, string name)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new PluginApiException("invalidArgument", $"{name} 必须是字符串。");
        return value.GetString();
    }

    private static int ReadLimit(JsonElement args, int fallback)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty("limit", out var value) || value.ValueKind == JsonValueKind.Null)
            return fallback;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var parsed))
            throw new PluginApiException("invalidArgument", $"limit 必须是 1 到 {PluginScoreSnapshot.MaxPageSize} 之间的整数（省略时默认为 {fallback}）。");
        if (parsed < 1 || parsed > PluginScoreSnapshot.MaxPageSize)
            throw new PluginApiException("invalidArgument", $"limit 超出范围：必须是 1 到 {PluginScoreSnapshot.MaxPageSize} 之间的整数，收到 {parsed}。");
        return parsed;
    }

    private static int ReadOffset(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty("offset", out var value) || value.ValueKind == JsonValueKind.Null)
            return 0;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var parsed))
            throw new PluginApiException("invalidArgument", "offset 必须是非负整数。");
        if (parsed < 0)
            throw new PluginApiException("invalidArgument", $"offset 超出范围：必须是非负整数，收到 {parsed}。");
        return parsed;
    }

    private static string Actionable(Exception exception, string fallback) =>
        string.IsNullOrWhiteSpace(exception.Message) ? fallback : exception.Message;

    private static string ErrorCode(Exception exception) => exception switch
    {
        PluginApiException api => api.Code,
        ArgumentOutOfRangeException => "invalidArgument",
        PluginInstallException => "rejected",
        _ => "requestFailed",
    };

    private static async Task<object?> DispatchAsync(InstalledPlugin plugin, string method, JsonElement args)
    {
        switch (method)
        {
            case "getPlayer":
                return BuildPlayerPayload();
            case "getScores":
                EnsureGameAvailable("maimai");
                return BuildMaimaiScores(ReadLimit(args, 50));
            case "getChuniScores":
                EnsureGameAvailable("chunithm");
                return BuildChuniScores(ReadLimit(args, 50));
            case "getBests":
            {
                var game = ReadGame(args);
                EnsureGameAvailable(game);
                return BuildBestsPayload(game);
            }
            case "getTrend":
            {
                var game = ReadGame(args);
                EnsureGameAvailable(game);
                return BuildTrendPayload(game);
            }
            case "getHeatmap":
            {
                var game = ReadGame(args);
                EnsureGameAvailable(game);
                return BuildHeatmapPayload(game);
            }
            case "getSettings":
                return PluginManager.GetEffectiveSettings(plugin.Id);
            case "setSetting":
            {
                var key = ReadOptionalString(args, "key");
                if (string.IsNullOrWhiteSpace(key))
                    throw new PluginApiException("invalidArgument", "缺少设置项 key（必须是非空字符串）。");
                if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty("value", out var value))
                    throw new PluginApiException("invalidArgument", "缺少设置值 value。");
                try
                {
                    PluginManager.SetSetting(plugin.Id, key, value);
                }
                catch (PluginInstallException ex)
                {
                    throw new PluginApiException("settingRejected", Actionable(ex, "设置值未通过校验。"));
                }
                return true;
            }
            case "openPage":
            {
                var pageId = ReadOptionalString(args, "pageId");
                if (string.IsNullOrWhiteSpace(pageId))
                    throw new PluginApiException("invalidArgument", "缺少插件页面 pageId。");
                var page = plugin.Manifest.Contributions.Pages.FirstOrDefault(p =>
                    string.Equals(p.Id, pageId, StringComparison.OrdinalIgnoreCase));
                if (page is null)
                    throw new PluginApiException("pageNotFound", $"插件页面不存在：插件 {plugin.Id} 没有声明 id 为 \"{pageId}\" 的页面。");
                var window = App.Window ?? throw new PluginApiException("windowUnavailable", "主窗口尚未打开，无法打开插件页面。");
                window.OpenPluginPage(plugin.Id, page.Id);
                return true;
            }
            case "openUrl":
            {
                var url = ReadOptionalString(args, "url");
                if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
                    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    throw new PluginApiException("invalidArgument", "url 必须是非空的 http 或 https 地址。");
                bool launched;
                try
                {
                    launched = await Launcher.LaunchUriAsync(uri);
                }
                catch (Exception ex)
                {
                    throw new PluginApiException("launchFailed", "未能打开链接：" + Actionable(ex, "系统启动浏览器时出错。"));
                }
                if (!launched)
                    throw new PluginApiException("launchFailed", "未能打开链接：系统未接受该地址，或没有可用的浏览器。");
                return true;
            }
            case "notify":
            {
                var message = ReadOptionalString(args, "message") ?? "";
                return ShowNotification(plugin, message);
            }
            default:
                throw new PluginApiException("unknownMethod", "未知的插件接口：" + method + "。");
        }
    }

    private static bool ShowNotification(InstalledPlugin plugin, string message)
    {
        var text = message.Trim();
        if (text.Length == 0)
            throw new PluginApiException("invalidArgument", "通知内容不能为空（message 必须是非空字符串）。");
        if (text.Length > MaxNotificationLength)
            throw new PluginApiException("invalidArgument", $"通知内容过长：最多 {MaxNotificationLength} 个字符，收到 {text.Length} 个。");
        var window = App.Window ?? throw new PluginApiException("windowUnavailable", "宿主通知不可用：主窗口尚未打开。");
        if (window.Content is not Grid root || root.XamlRoot is null)
            throw new PluginApiException("notificationsUnavailable", "宿主通知不可用：主窗口尚未准备好显示通知。");
        foreach (var old in root.Children.OfType<InfoBar>().ToList())
        {
            if (Equals(old.Tag, NotificationTag)) root.Children.Remove(old);
        }
        var bar = new InfoBar
        {
            Title = "插件通知 · " + plugin.Manifest.DisplayName,
            Message = text,
            Severity = InfoBarSeverity.Informational,
            IsOpen = true,
            IsClosable = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(24, 56, 24, 0),
            Tag = NotificationTag,
        };
        Grid.SetRowSpan(bar, 2);
        Canvas.SetZIndex(bar, 10000);
        bar.Closed += (_, _) => root.Children.Remove(bar);
        root.Children.Add(bar);
        return true;
    }

    private static object BuildPlayerPayload()
    {
        var authenticated = App.IsAuthenticated;
        var maimaiAvailable = authenticated && App.MaimaiAvailable;
        var chuniAvailable = authenticated && App.ChuniAvailable;
        var currentGame = App.CurrentGame == GameKind.Chunithm ? "chunithm" : "maimai";
        var gameAvailable = currentGame == "chunithm" ? chuniAvailable : maimaiAvailable;
        var games = new List<string>(2);
        if (maimaiAvailable) games.Add("maimai");
        if (chuniAvailable) games.Add("chunithm");

        object player;
        if (maimaiAvailable)
        {
            var store = App.Store;
            player = new
            {
                name = store.Player.Name,
                rating = store.Player.Rating,
                best15Total = store.Best15Total,
                best35Total = store.Best35Total,
                totalRating = store.TotalRating,
                scoresCount = store.AllScores.Count,
                best15Count = store.Best15.Count,
                best35Count = store.Best35.Count,
                apCount = store.AllPerfectScores.Count,
                fcCount = store.FullComboScores.Count,
            };
        }
        else
        {
            // Never expose the bundled sample store or a previous account's rows through getPlayer().
            player = new
            {
                name = "",
                rating = 0,
                best15Total = 0,
                best35Total = 0,
                totalRating = 0,
                scoresCount = 0,
                best15Count = 0,
                best35Count = 0,
                apCount = 0,
                fcCount = 0,
            };
        }

        object chunithm;
        if (chuniAvailable)
        {
            var state = App.ChuniState;
            var best30Count = state.Best30?.Count ?? 0;
            var new20Count = state.New20?.Count ?? 0;
            chunithm = new
            {
                name = state.PlayerName,
                rating = state.Rating,
                best30Count,
                new20Count,
                // Deprecated aliases kept for existing plugins; these have always been counts.
                best30Total = best30Count,
                new20Total = new20Count,
                scoresTotal = state.ScoresTotal,
                ajcCount = state.AjcCount,
                ajCount = state.AjCount,
                fcTotalCount = state.FcTotalCount,
                fullChainCount = state.FullChainCount,
            };
        }
        else
        {
            chunithm = new
            {
                name = "",
                rating = 0.0,
                best30Count = 0,
                new20Count = 0,
                best30Total = 0,
                new20Total = 0,
                scoresTotal = 0,
                ajcCount = 0,
                ajCount = 0,
                fcTotalCount = 0,
                fullChainCount = 0,
            };
        }

        return new
        {
            authenticated,
            game = currentGame,
            gameAvailable,
            games = games.ToArray(),
            account = authenticated ? new { id = App.ActiveAccountId, name = App.AccountName(App.ActiveAccountId) } : null,
            player,
            chunithm,
        };
    }

    private static object BuildMaimaiScores(int limit) => App.Store.AllScores.Take(limit).Select(BuildMaimaiRow).ToArray();

    private static object BuildMaimaiRow(ChartScore score) => new
    {
        songId = score.SongId,
        title = score.Title,
        artist = score.Artist,
        type = score.Type.ToString(),
        difficulty = score.Difficulty.ToString(),
        level = score.Level,
        constant = score.Constant,
        achievements = score.Achievements,
        dxRating = score.DxRating,
        dxScore = score.DxScore,
        dxStar = score.DxStar,
        metricsAvailable = score.MetricsAvailable,
        fc = score.Fc.ToString(),
        fs = score.Fs.ToString(),
        rate = score.Rate,
        coverUrl = score.CoverUrl,
    };

    private static object BuildChuniScores(int limit)
    {
        var state = App.ChuniState;
        var scores = (state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
            .GroupBy(s => (s.SongId, s.DifficultyIndex)).Select(g => g.First())
            .Take(limit)
            .Select(BuildChuniRow).ToArray();
        return scores;
    }

    private static object BuildChuniRow(ChuniChartScore score) => new
    {
        songId = score.SongId,
        title = score.Title,
        artist = score.Artist,
        difficulty = score.DifficultyName,
        difficultyIndex = score.DifficultyIndex,
        level = score.Level,
        constant = score.Constant,
        score = score.Score,
        rating = score.Rating,
        overPower = score.OverPower,
        clear = score.Clear,
        metricsAvailable = score.MetricsAvailable,
        fullCombo = score.FullCombo,
        fullChain = score.FullChain,
        rank = score.Rank,
        coverUrl = score.CoverUrl,
    };

    private static object BuildBestsPayload(string game)
    {
        if (game == "maimai")
        {
            var store = App.Store;
            return new
            {
                game,
                source = "host-snapshot",
                best15Total = store.Best15Total,
                best35Total = store.Best35Total,
                best15 = store.Best15.Select(BuildMaimaiRow).ToArray(),
                best35 = store.Best35.Select(BuildMaimaiRow).ToArray(),
            };
        }
        if (game == "chunithm")
        {
            var state = App.ChuniState;
            var best30 = state.Best30 ?? Array.Empty<ChuniChartScore>();
            var new20 = state.New20 ?? Array.Empty<ChuniChartScore>();
            return new
            {
                game,
                source = "host-snapshot",
                best30Count = best30.Count,
                new20Count = new20.Count,
                // Deprecated aliases kept for existing plugins; these have always been counts.
                best30Total = best30.Count,
                new20Total = new20.Count,
                best30 = best30.Select(BuildChuniRow).ToArray(),
                new20 = new20.Select(BuildChuniRow).ToArray(),
            };
        }
        throw new PluginApiException("invalidArgument", "game 仅支持 maimai 或 chunithm。");
    }

    private static object BuildTrendPayload(string game)
    {
        if (game == "maimai")
            return App.Store.RatingTrend ?? Array.Empty<RatingTrendPoint>();
        if (game == "chunithm")
            return App.ChuniState.RatingTrend ?? Array.Empty<ChuniRatingTrendPoint>();
        throw new PluginApiException("invalidArgument", "game 仅支持 maimai 或 chunithm。");
    }

    private static object BuildHeatmapPayload(string game)
    {
        if (game == "maimai")
            return App.Store.UploadHeatmap ?? Array.Empty<UploadHeatmapDay>();
        if (game == "chunithm")
            return App.ChuniState.UploadHeatmap ?? Array.Empty<UploadHeatmapDay>();
        throw new PluginApiException("invalidArgument", "game 仅支持 maimai 或 chunithm。");
    }

    private sealed class PluginApiException : Exception
    {
        public PluginApiException(string code, string message) : base(message)
        {
            Code = code;
        }

        public string Code { get; }
    }

    private sealed record PendingRequest(long Id, string Channel);

    private sealed class ScoreSlot
    {
        public ScoreSlot(PluginScoreSnapshot snapshot, ChuniWidgetState? stateReference, DateTimeOffset stateUpdatedAt)
        {
            Snapshot = snapshot;
            StateReference = stateReference;
            StateUpdatedAt = stateUpdatedAt;
        }

        public PluginScoreSnapshot Snapshot { get; }
        public ChuniWidgetState? StateReference { get; }
        public DateTimeOffset StateUpdatedAt { get; }
    }

    /// <summary>
    /// Per-WebView bridge state: trusted origin check, pending-request tracking for navigation
    /// cancellation, and independent maimai/chunithm snapshot slots with per-game first-page locks.
    /// </summary>
    private sealed class HostSession
    {
        private readonly CoreWebView2 _core;
        private readonly InstalledPlugin _plugin;
        private readonly object _gate = new();
        private readonly Dictionary<long, PendingRequest> _pending = new();
        private readonly Dictionary<string, ScoreSlot> _scoreSlots = new(StringComparer.Ordinal);
        private readonly SemaphoreSlim _maimaiFetchGate = new(1, 1);
        private readonly SemaphoreSlim _chuniFetchGate = new(1, 1);
        private long _navigationVersion;

        public HostSession(CoreWebView2 core, InstalledPlugin plugin)
        {
            _core = core;
            _plugin = plugin;
        }

        public void OnNavigationStarting()
        {
            List<PendingRequest> cancelled;
            lock (_gate)
            {
                _navigationVersion++;
                _scoreSlots.Clear();
                cancelled = _pending.Values.ToList();
                _pending.Clear();
            }
            foreach (var pending in cancelled)
                PostError(pending.Id, pending.Channel, "navigationCancelled", NavigationCancelledMessage);
        }

        public async Task OnWebMessageReceivedAsync(string source, string json)
        {
            PendingRequest? pending = null;
            var recognized = false;
            long id = 0;
            var channel = "";
            try
            {
                if (!PluginScoreSnapshot.IsTrustedOrigin(source) || !PluginScoreSnapshot.IsTrustedOrigin(_core.Source) || source != _core.Source) return;
                using var document = JsonDocument.Parse(json);
                var request = document.RootElement;
                if (request.ValueKind != JsonValueKind.Object || !request.TryGetProperty("fswRequest", out var marker) || marker.ValueKind != JsonValueKind.True) return;
                recognized = true;
                if (request.TryGetProperty("id", out var idElement) && idElement.TryGetInt64(out var parsedId)) id = parsedId;
                if (request.TryGetProperty("channel", out var channelElement) && channelElement.ValueKind == JsonValueKind.String)
                    channel = channelElement.GetString() ?? "";
                var method = request.TryGetProperty("method", out var methodElement) && methodElement.ValueKind == JsonValueKind.String
                    ? methodElement.GetString() ?? ""
                    : "";
                var parameters = request.TryGetProperty("args", out var argsElement) && argsElement.ValueKind == JsonValueKind.Object ? argsElement : default;

                pending = new PendingRequest(id, channel);
                long requestNavigation;
                lock (_gate)
                {
                    requestNavigation = _navigationVersion;
                    _pending[id] = pending;
                }
                if (string.IsNullOrWhiteSpace(method))
                    throw new PluginApiException("invalidArgument", "缺少接口方法名 method。");

                object? result;
                if (method == "getLxnsScores")
                {
                    result = await GetLxnsScoresAsync(parameters, requestNavigation);
                }
                else if (method == "callNative")
                {
                    var hook = ReadOptionalString(parameters, "hook") ?? "";
                    var payload = parameters.ValueKind == JsonValueKind.Object && parameters.TryGetProperty("payload", out var payloadValue)
                        ? payloadValue.Clone()
                        : default;
                    try
                    {
                        result = await Task.Run(() => PluginNativeRuntime.Invoke(_plugin, hook, payload));
                    }
                    catch (Exception ex) when (ex is not PluginApiException)
                    {
                        throw new PluginApiException("nativeCallFailed", Actionable(ex, "原生扩展调用失败。"));
                    }
                }
                else
                {
                    result = await DispatchAsync(_plugin, method, parameters);
                }
                CompleteSuccess(pending, result);
            }
            catch (Exception ex)
            {
                if (pending is not null) CompleteError(pending, ex);
                else if (recognized) PostError(id, channel, ErrorCode(ex), Actionable(ex, "插件接口调用失败；请检查参数、账号状态或重新读取。"));
            }
        }

        private void CompleteSuccess(PendingRequest pending, object? result)
        {
            string json;
            try
            {
                json = JsonSerializer.Serialize(new { fswResponse = true, id = pending.Id, channel = pending.Channel, ok = true, result }, ResponseJsonOptions);
            }
            catch (Exception ex)
            {
                // A result that cannot be serialized must reject the caller instead of leaving its
                // Promise pending because the old Respond() swallowed the serialization exception.
                CompleteError(pending, new PluginApiException("serializationFailed", "插件接口返回结果无法序列化为 JSON：" + ex.Message));
                return;
            }
            if (!TakePending(pending)) return;
            Post(json);
        }

        private void CompleteError(PendingRequest pending, Exception exception)
        {
            if (!TakePending(pending)) return;
            PostError(pending.Id, pending.Channel, ErrorCode(exception), Actionable(exception, "插件接口调用失败；请检查参数、账号状态或重新读取。"));
        }

        private bool TakePending(PendingRequest pending)
        {
            lock (_gate)
            {
                if (!_pending.TryGetValue(pending.Id, out var current) || !ReferenceEquals(current, pending)) return false;
                _pending.Remove(pending.Id);
                return true;
            }
        }

        private void Post(string json)
        {
            try
            {
                _core.PostWebMessageAsJson(json);
            }
            catch
            {
                // The WebView was disposed or replaced; there is no live document left to notify.
            }
        }

        private void PostError(long id, string channel, string code, string message)
        {
            string json;
            try
            {
                json = JsonSerializer.Serialize(new { fswResponse = true, id, channel, ok = false, code, error = message }, ResponseJsonOptions);
            }
            catch
            {
                json = "{\"fswResponse\":true,\"id\":" + id.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + ",\"channel\":" + JsonSerializer.Serialize(channel) + ",\"ok\":false,\"code\":" + JsonSerializer.Serialize(code)
                    + ",\"error\":" + JsonSerializer.Serialize(message) + "}";
            }
            Post(json);
        }

        private async Task<object> GetLxnsScoresAsync(JsonElement args, long requestNavigation)
        {
            var game = ReadGame(args);
            EnsureGameAvailable(game);
            var token = ReadOptionalString(args, "snapshot");
            var offset = ReadOffset(args);
            var limit = ReadLimit(args, 100);
            var account = App.ActiveAccountId ?? "";

            if (!string.IsNullOrEmpty(token))
            {
                ScoreSlot slot;
                lock (_gate)
                {
                    if (!_scoreSlots.TryGetValue(game, out var found) || !IsSlotValid(game, found) || found.Snapshot.Token != token)
                        throw SnapshotExpired(game);
                    slot = found;
                }
                return Page(slot, account, game, token, offset, limit);
            }

            if (offset != 0)
                throw new PluginApiException("invalidArgument", "读取后续页面需要快照标识 snapshot；请先以 offset: 0 调用 getLxnsScores 获取第一页。");

            var gate = game == "maimai" ? _maimaiFetchGate : _chuniFetchGate;
            await gate.WaitAsync();
            try
            {
                EnsureNavigation(requestNavigation);
                EnsureGameAvailable(game);

                ScoreSlot? existing = null;
                lock (_gate)
                {
                    if (_scoreSlots.TryGetValue(game, out var found))
                    {
                        if (IsSlotValid(game, found)) existing = found;
                        else _scoreSlots.Remove(game);
                    }
                }
                if (existing is not null)
                    return Page(existing, existing.Snapshot.AccountId, game, existing.Snapshot.Token, 0, limit);

                var capturedAccount = App.ActiveAccountId ?? "";
                if (string.IsNullOrEmpty(capturedAccount)) throw NotAuthenticated(game);
                var capturedMaimaiVersion = App.Store.SnapshotVersion;
                var capturedChuniState = App.ChuniState;
                var capturedChuniUpdatedAt = capturedChuniState.UpdatedAt;
                EnsureGameAvailable(game);

                JsonElement root;
                try
                {
                    root = await App.Backend.GetOAuthScoresAsync(game);
                }
                catch (Exception ex) when (ex is not PluginApiException)
                {
                    throw new PluginApiException("backendUnavailable", "读取" + DisplayName(game) + "成绩失败：" + Actionable(ex, "后端没有返回数据，请稍后重试。"));
                }

                EnsureNavigation(requestNavigation);
                if (!IsFetchStillCurrent(game, capturedAccount, capturedMaimaiVersion, capturedChuniState, capturedChuniUpdatedAt))
                    throw new PluginApiException("accountChanged", "读取成绩期间账号、游戏数据或同步状态发生变化，请重新读取第一页。");
                if (!root.TryGetProperty("scores", out var scoresElement) || scoresElement.ValueKind != JsonValueKind.Array)
                    throw new PluginApiException("scoresUnavailable", "成绩数据不可用：后端响应缺少 scores 数组。");

                PluginScoreSnapshot snapshot;
                try
                {
                    snapshot = new PluginScoreSnapshot(game, capturedAccount, game == "maimai" ? capturedMaimaiVersion : 0, scoresElement.EnumerateArray());
                }
                catch (InvalidOperationException ex)
                {
                    throw new PluginApiException("snapshotTooLarge", ex.Message);
                }
                var slot = new ScoreSlot(snapshot, game == "chunithm" ? capturedChuniState : null, capturedChuniUpdatedAt);
                lock (_gate)
                {
                    if (_navigationVersion != requestNavigation)
                        throw new PluginApiException("navigationCancelled", NavigationCancelledMessage);
                    if (!IsFetchStillCurrent(game, capturedAccount, capturedMaimaiVersion, capturedChuniState, capturedChuniUpdatedAt))
                        throw new PluginApiException("accountChanged", "读取成绩期间账号、游戏数据或同步状态发生变化，请重新读取第一页。");
                    _scoreSlots[game] = slot;
                }
                return Page(slot, capturedAccount, game, snapshot.Token, 0, limit);
            }
            finally
            {
                gate.Release();
            }
        }

        private void EnsureNavigation(long requestNavigation)
        {
            lock (_gate)
            {
                if (_navigationVersion != requestNavigation)
                    throw new PluginApiException("navigationCancelled", NavigationCancelledMessage);
            }
        }

        private bool IsSlotValid(string game, ScoreSlot slot)
        {
            if (!App.IsAuthenticated || string.IsNullOrEmpty(App.ActiveAccountId)) return false;
            if (!string.Equals(slot.Snapshot.Game, game, StringComparison.Ordinal) || slot.Snapshot.AccountId != App.ActiveAccountId) return false;
            if (game == "maimai")
                return App.MaimaiAvailable && slot.Snapshot.Version == App.Store.SnapshotVersion;
            var state = App.ChuniState;
            return App.ChuniAvailable && ReferenceEquals(state, slot.StateReference) && state.UpdatedAt == slot.StateUpdatedAt;
        }

        private static bool IsFetchStillCurrent(string game, string account, long maimaiVersion, ChuniWidgetState chuniState, DateTimeOffset chuniUpdatedAt)
        {
            if (!App.IsAuthenticated || string.IsNullOrEmpty(App.ActiveAccountId) || App.ActiveAccountId != account) return false;
            if (game == "maimai")
                return App.MaimaiAvailable && App.Store.SnapshotVersion == maimaiVersion;
            var state = App.ChuniState;
            return App.ChuniAvailable && ReferenceEquals(state, chuniState) && state.UpdatedAt == chuniUpdatedAt;
        }

        private static object Page(ScoreSlot slot, string account, string game, string token, int offset, int limit)
        {
            try
            {
                return slot.Snapshot.Page(account, slot.Snapshot.Version, game, token, offset, limit);
            }
            catch (InvalidOperationException ex)
            {
                throw new PluginApiException("snapshotExpired", ex.Message);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                throw new PluginApiException("invalidArgument", ex.Message);
            }
        }

        private static PluginApiException SnapshotExpired(string game) =>
            new("snapshotExpired", $"成绩快照已失效或不属于 {game}：页面已导航、账号已切换、该游戏数据已重新同步或当前不可用；请从 offset: 0 重新读取第一页。");

        private static PluginApiException NotAuthenticated(string game) =>
            new("notAuthenticated", $"当前未登录落雪账号，无法读取{DisplayName(game)}数据；请先登录并同步成绩。");
    }
}
