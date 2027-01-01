using System.Diagnostics;
using System.Globalization;
using System.Net;
using Windows.Foundation.Collections;
using Windows.Storage;

namespace FlexScoreboard.Services;

/// <summary>
/// 应用设置与插件下载各自的出站代理。应用设置同时控制图片和本地服务；缺省都是系统代理。
/// </summary>
internal sealed class ProxySettings
{
    public const string ModeVariable = "FLEXSCOREBOARD_PROXY_MODE";
    public const string UrlVariable = "FLEXSCOREBOARD_PROXY_URL";

    private const string ApplicationModeKey = "ProxyApplicationMode";
    private const string ApplicationAddressKey = "ProxyApplicationAddress";
    private const string PluginDownloadModeKey = "ProxyPluginDownloadMode";
    private const string PluginDownloadAddressKey = "ProxyPluginDownloadAddress";

    private readonly object _gate = new();
    private Choice _application;
    private Choice _pluginDownload;
    private string? _applicationDraft;
    private string? _pluginDownloadDraft;

    private ProxySettings(Choice application, Choice pluginDownload, string? applicationDraft, string? pluginDownloadDraft)
    {
        _application = application;
        _pluginDownload = pluginDownload;
        _applicationDraft = applicationDraft;
        _pluginDownloadDraft = pluginDownloadDraft;
    }

    public static ProxySettings Current { get; } = Load();

    public Choice Application
    {
        get
        {
            lock (_gate) return _application;
        }
    }

    public Choice PluginDownload
    {
        get
        {
            lock (_gate) return _pluginDownload;
        }
    }

    /// <summary>上次填写且校验通过的自定义地址，模式不是自定义时也保留，方便再切回来。</summary>
    public string? ApplicationCustomAddress
    {
        get
        {
            lock (_gate) return _applicationDraft;
        }
    }

    public string? PluginDownloadCustomAddress
    {
        get
        {
            lock (_gate) return _pluginDownloadDraft;
        }
    }

    /// <summary>自定义地址不合法时不改已保存的值，并返回 false。</summary>
    public bool TryUpdateApplication(string? mode, string? addressText)
    {
        lock (_gate)
        {
            if (!TryBuild(mode, addressText, _applicationDraft, out var choice, out var draft)) return false;
            var changed = !_application.Matches(choice.Mode, choice.Address);
            if (!changed && string.Equals(_applicationDraft, draft, StringComparison.Ordinal)) return false;
            _application = choice;
            _applicationDraft = draft;
            Persist();
            return changed;
        }
    }

    public bool TryUpdatePluginDownload(string? mode, string? addressText)
    {
        lock (_gate)
        {
            if (!TryBuild(mode, addressText, _pluginDownloadDraft, out var choice, out var draft)) return false;
            var changed = !_pluginDownload.Matches(choice.Mode, choice.Address);
            if (!changed && string.Equals(_pluginDownloadDraft, draft, StringComparison.Ordinal)) return false;
            _pluginDownload = choice;
            _pluginDownloadDraft = draft;
            Persist();
            return changed;
        }
    }

    private static ProxySettings Load()
    {
        try
        {
            var values = ApplicationData.Current.LocalSettings.Values;
            return new ProxySettings(
                ReadChoice(values, ApplicationModeKey, ApplicationAddressKey, out var applicationDraft),
                ReadChoice(values, PluginDownloadModeKey, PluginDownloadAddressKey, out var pluginDownloadDraft),
                applicationDraft,
                pluginDownloadDraft);
        }
        catch
        {
            return new ProxySettings(Choice.System, Choice.System, null, null);
        }
    }

    private static Choice ReadChoice(IPropertySet values, string modeKey, string addressKey, out string? draft)
    {
        draft = null;
        if (values.TryGetValue(addressKey, out var rawAddress)
            && rawAddress is string address
            && Choice.TryParseAddress(address, out var normalized))
        {
            draft = normalized;
        }

        var mode = values.TryGetValue(modeKey, out var rawMode) ? rawMode as string : null;
        if (string.Equals(mode, Choice.DirectMode, StringComparison.Ordinal)) return Choice.Direct;
        if (string.Equals(mode, Choice.CustomMode, StringComparison.Ordinal) && draft is not null)
            return Choice.ForCustom(draft);
        return Choice.System;
    }

    private static bool TryBuild(string? mode, string? addressText, string? existingDraft, out Choice choice, out string? draft)
    {
        choice = Choice.System;
        draft = existingDraft;
        if (Choice.TryParseAddress(addressText, out var parsed)) draft = parsed;

        if (string.Equals(mode, Choice.DirectMode, StringComparison.Ordinal))
        {
            choice = Choice.Direct;
            return true;
        }

        if (string.Equals(mode, Choice.SystemMode, StringComparison.Ordinal) || string.IsNullOrWhiteSpace(mode))
        {
            choice = Choice.System;
            return true;
        }

        if (!string.Equals(mode, Choice.CustomMode, StringComparison.Ordinal)) return false;
        if (!Choice.TryParseAddress(addressText, out var normalized)) return false;
        choice = Choice.ForCustom(normalized);
        draft = normalized;
        return true;
    }

    private void Persist()
    {
        try
        {
            var values = ApplicationData.Current.LocalSettings.Values;
            values[ApplicationModeKey] = _application.Mode;
            WriteAddress(values, ApplicationAddressKey, _applicationDraft);
            values[PluginDownloadModeKey] = _pluginDownload.Mode;
            WriteAddress(values, PluginDownloadAddressKey, _pluginDownloadDraft);
        }
        catch
        {
            // 未打包运行时没有本地设置容器。这次会话里的内存值仍然有效。
        }
    }

    private static void WriteAddress(IPropertySet values, string key, string? address)
    {
        if (string.IsNullOrEmpty(address)) values.Remove(key);
        else values[key] = address;
    }

    internal sealed class Choice
    {
        public const string SystemMode = "system";
        public const string DirectMode = "direct";
        public const string CustomMode = "custom";

        private Choice(string mode, string? address)
        {
            Mode = mode;
            Address = address;
        }

        public static Choice System { get; } = new(SystemMode, null);
        public static Choice Direct { get; } = new(DirectMode, null);

        public string Mode { get; }
        public string? Address { get; }

        public static Choice ForCustom(string normalizedAddress) => new(CustomMode, normalizedAddress);

        public HttpClientHandler CreateHandler()
        {
            var handler = new HttpClientHandler { UseCookies = false, Credentials = null };
            if (string.Equals(Mode, DirectMode, StringComparison.Ordinal))
            {
                handler.UseProxy = false;
                return handler;
            }

            if (string.Equals(Mode, CustomMode, StringComparison.Ordinal)
                && TryParseAddress(Address, out var normalized))
            {
                handler.UseProxy = true;
                handler.Proxy = new WebProxy(new Uri(normalized)) { Credentials = null };
                return handler;
            }

            // 不设置 Proxy：交给系统代理，和原来 new HttpClientHandler() 的行为一致。
            handler.UseProxy = true;
            return handler;
        }

        /// <summary>
        /// system 与 direct 只写模式并清掉地址；custom 两个都写。调用方不得把地址打进日志。
        /// </summary>
        public void ApplyTo(ProcessStartInfo startInfo)
        {
            startInfo.Environment[ModeVariable] = Mode;
            if (string.Equals(Mode, CustomMode, StringComparison.Ordinal) && Address is not null)
                startInfo.Environment[UrlVariable] = Address;
            else
                startInfo.Environment.Remove(UrlVariable);
        }

        public bool Matches(string? mode, string? address)
            => string.Equals(Mode, mode, StringComparison.Ordinal)
               && string.Equals(Address ?? string.Empty, address ?? string.Empty, StringComparison.Ordinal);

        /// <summary>
        /// 只接受 http、https、socks5 的「协议://主机:端口」。必须写明端口。
        /// 用户名、密码、路径、查询、片段和缺端口都拒绝。
        /// </summary>
        public static bool TryParseAddress(string? text, out string normalized)
        {
            normalized = string.Empty;
            var value = text?.Trim();
            if (string.IsNullOrEmpty(value) || value.AsSpan().ContainsAny(" \t\r\n")) return false;
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme is not ("http" or "https" or "socks5")) return false;
            if (!value.StartsWith(uri.Scheme + "://", StringComparison.OrdinalIgnoreCase)) return false;
            if (uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6))
                return false;
            if (!uri.IsWellFormedOriginalString() || uri.UserInfo.Length != 0 || uri.Host.Length == 0)
                return false;

            var authority = value.AsSpan(uri.Scheme.Length + 3);
            if (authority.ContainsAny("@/?#\\")) return false;
            var separator = authority.LastIndexOf(':');
            if (separator <= 0) return false;
            var host = authority[..separator];
            var portText = authority[(separator + 1)..];
            if (host.Length == 0 || portText.Length is 0 or > 5) return false;
            if (host[0] == '[')
            {
                if (host.Length < 3 || host[^1] != ']') return false;
            }
            else if (host.Contains(':'))
            {
                return false;
            }

            if (portText[0] == '0' && portText.Length > 1) return false;
            if (!ushort.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var port))
                return false;
            if (port is < 1 or > 65535 || port != uri.Port) return false;

            normalized = string.Concat(uri.Scheme, "://", authority);
            return true;
        }
    }
}
