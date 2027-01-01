using System.Text.Json;
using System.Text.RegularExpressions;

namespace FlexScoreboard.Plugins;

public static class PluginManager
{
    internal const string InstallSourceFileName = ".fsw-install-source";
    private static readonly object Gate = new();
    private static readonly object SettingsGate = new();
    private static IReadOnlyList<InstalledPlugin> _installed = Array.Empty<InstalledPlugin>();
    private static Dictionary<string, Dictionary<string, JsonElement>>? _settings;
    private static IReadOnlyList<string> _loadErrors = Array.Empty<string>();

    static PluginManager()
    {
        Refresh();
    }

    public static event Action? Changed;

    public static IReadOnlyList<InstalledPlugin> Installed
    {
        get
        {
            lock (Gate) return _installed;
        }
    }

    public static IReadOnlyList<string> LoadErrors
    {
        get
        {
            lock (Gate) return _loadErrors;
        }
    }

    public static string PluginsRoot => PluginPaths.PluginsRoot;

    public static void Refresh()
    {
        var plugins = new List<InstalledPlugin>();
        var errors = new List<string>();
        try
        {
            var root = PluginPaths.EnsurePluginsRoot();
            foreach (var directory in Directory.EnumerateDirectories(root))
            {
                var manifestFile = Path.Combine(directory, PluginManifestIO.FileName);
                if (!File.Exists(manifestFile)) continue;
                try
                {
                    var manifest = PluginManifestIO.ReadFile(manifestFile);
                    var validation = Validate(manifest, directory);
                    if (validation is not null)
                    {
                        errors.Add($"{Path.GetFileName(directory)}：{validation}");
                        continue;
                    }

                    var sourceFile = Path.Combine(directory, InstallSourceFileName);
                    var installSource = string.Empty;
                    try
                    {
                        if (File.Exists(sourceFile)) installSource = File.ReadAllText(sourceFile).Trim();
                    }
                    catch
                    {
                    }
                    plugins.Add(new InstalledPlugin { Manifest = manifest, RootPath = directory, InstallSource = installSource });
                }
                catch (Exception ex)
                {
                    errors.Add($"{Path.GetFileName(directory)}：{ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            errors.Add(ex.Message);
        }

        lock (Gate)
        {
            _installed = plugins.OrderBy(p => p.Manifest.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
            _loadErrors = errors;
        }
        Changed?.Invoke();
    }

    public static InstalledPlugin? Find(string? id) =>
        Installed.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    public static InstalledPlugin? FindByRoot(string root) =>
        Installed.FirstOrDefault(p => string.Equals(Path.GetFullPath(p.RootPath).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase));

    public static bool IsInstalled(string pluginId) => Find(pluginId) is not null;

    public static string? Validate(PluginManifest manifest, string root)
    {
        if (!Regex.IsMatch(manifest.Id ?? string.Empty, "^[a-z0-9][a-z0-9._-]{0,79}$"))
            return "id 只能包含小写字母、数字、点、下划线和连字符，且不超过 80 个字符。";
        if (string.IsNullOrWhiteSpace(manifest.Name)) return "缺少 name。";
        if (string.IsNullOrWhiteSpace(manifest.Version)) return "缺少 version。";
        if (!TryResolveExisting(root, manifest.Entry, out _)) return $"入口文件不存在：{manifest.Entry}";
        if (manifest.Runtime is not ("sandbox" or "native" or "script")) return "runtime 只能是 sandbox、native 或 script。";
        if (manifest.Native is { } native)
        {
            if (string.IsNullOrWhiteSpace(native.Assembly) && string.IsNullOrWhiteSpace(native.Library))
                return "native 需要 assembly 或 library。";
            if (!string.IsNullOrWhiteSpace(native.Assembly) && !string.IsNullOrWhiteSpace(native.Library))
                return "native 只能声明 assembly 或 library 之一。";
            if (!string.IsNullOrWhiteSpace(native.Assembly))
            {
                if (!TryResolveExisting(root, native.Assembly, out _)) return $"native 程序集不存在：{native.Assembly}";
                if (string.IsNullOrWhiteSpace(native.Type) || string.IsNullOrWhiteSpace(native.Method))
                    return "托管 native 需要 type 和 method。";
            }
            if (!string.IsNullOrWhiteSpace(native.Library))
            {
                if (!TryResolveExisting(root, native.Library, out _)) return $"native 库不存在：{native.Library}";
                if (string.IsNullOrWhiteSpace(native.Export)) return "非托管 native 需要 export。";
            }
        }
        foreach (var script in manifest.Scripts)
        {
            if (!TryResolveExisting(root, script, out _)) return $"脚本文件不存在：{script}";
        }

        var pageIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var page in manifest.Contributions.Pages)
        {
            if (string.IsNullOrWhiteSpace(page.Id) || !pageIds.Add(page.Id)) return "pages 中存在空的或重复的 id。";
            if (string.IsNullOrWhiteSpace(page.Title)) return $"页面 {page.Id} 缺少 title。";
            if (!TryResolveExisting(root, page.Entry, out _)) return $"页面文件不存在：{page.Entry}";
        }

        var cardIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in manifest.Contributions.OverviewCards)
        {
            if (string.IsNullOrWhiteSpace(card.Id) || !cardIds.Add(card.Id)) return "overviewCards 中存在空的或重复的 id。";
            if (string.IsNullOrWhiteSpace(card.Title)) return $"概览卡片 {card.Id} 缺少 title。";
            if (!TryResolveExisting(root, card.Entry, out _)) return $"概览卡片文件不存在：{card.Entry}";
            if (card.DefaultSize is not ("small" or "medium" or "large")) return $"概览卡片 {card.Id} 的 defaultSize 只能是 small、medium 或 large。";
        }

        var settingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var setting in manifest.Contributions.Settings)
        {
            if (string.IsNullOrWhiteSpace(setting.Key) || !settingKeys.Add(setting.Key)) return "settings 中存在空的或重复的 key。";
            if (string.IsNullOrWhiteSpace(setting.Title)) return $"设置项 {setting.Key} 缺少 title。";
            if (setting.Type is not ("text" or "toggle" or "number" or "select")) return $"设置项 {setting.Key} 的 type 不受支持。";
            if (setting.Type == "select" && setting.Options.Count == 0) return $"设置项 {setting.Key} 需要 options。";
        }

        foreach (var menu in manifest.Contributions.Menus)
        {
            if (string.IsNullOrWhiteSpace(menu.Id) || string.IsNullOrWhiteSpace(menu.Label) || string.IsNullOrWhiteSpace(menu.Action))
                return "menus 中的项需要 id、label 和 action。";
        }

        foreach (var ui in manifest.Contributions.Ui)
        {
            if (string.IsNullOrWhiteSpace(ui.Id) || string.IsNullOrWhiteSpace(ui.Slot)) return "ui 中的项需要 id 和 slot。";
            if (!TryResolveExisting(root, ui.Entry, out _)) return $"UI 文件不存在：{ui.Entry}";
        }

        return null;
    }

    public static bool TryResolveExisting(string root, string? relativePath, out string fullPath)
    {
        fullPath = string.Empty;
        try
        {
            var candidate = PluginManifestIO.ResolveFile(root, relativePath);
            if (!File.Exists(candidate)) return false;
            fullPath = candidate;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool RequiresHighTrust(PluginManifest manifest) =>
        manifest.Native is not null
        || manifest.Scripts.Count > 0
        || manifest.Runtime is "native" or "script";

    public static string HighTrustLabel(PluginManifest manifest) =>
        manifest.Native is not null || manifest.Runtime == "native"
            ? "高风险 · 原生代码"
            : manifest.Scripts.Count > 0 || manifest.Runtime == "script"
                ? "需确认 · 扩展脚本"
                : string.Empty;

    public static void Uninstall(string pluginId)
    {
        var plugin = Find(pluginId);
        if (plugin is null) return;
        var root = Path.GetFullPath(PluginPaths.PluginsRoot);
        var target = Path.GetFullPath(plugin.RootPath);
        var prefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new PluginInstallException("拒绝删除插件目录之外的路径。");
        PluginNativeRuntime.ReleaseForRoot(target);
        Directory.CreateDirectory(PluginPaths.StagingRoot);
        var trash = Path.Combine(PluginPaths.StagingRoot, "uninstall-" + Guid.NewGuid().ToString("N"));
        Directory.Move(target, trash);
        Dictionary<string, JsonElement>? removedSettings = null;
        try
        {
            lock (SettingsGate)
            {
                var data = LoadSettings();
                if (data.Remove(plugin.Id, out var removed))
                {
                    removedSettings = removed;
                    PersistSettings();
                }
            }
        }
        catch
        {
            // Do not leave a half-uninstalled plugin: put its files back when settings could not be saved.
            if (removedSettings is not null)
            {
                lock (SettingsGate) LoadSettings()[plugin.Id] = removedSettings;
            }
            try
            {
                if (!Directory.Exists(target) && Directory.Exists(trash)) Directory.Move(trash, target);
            }
            catch
            {
            }
            Refresh();
            throw;
        }
        try { Directory.Delete(trash, recursive: true); } catch { }
        Refresh();
    }

    /// <summary>
    /// Removes settings belonging to a replaced plugin when the new package comes from a different
    /// origin. A best-effort backup is kept beside plugin-settings.json so the old values are recoverable.
    /// </summary>
    internal static void IsolateReplacedSettings(string pluginId)
    {
        lock (SettingsGate)
        {
            var data = LoadSettings();
            if (!data.TryGetValue(pluginId, out var removed)) return;
            try
            {
                Directory.CreateDirectory(PluginPaths.DataRoot);
                var safeId = string.Concat(pluginId.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '_'));
                var backup = Path.Combine(PluginPaths.DataRoot, $"replaced-settings-{safeId}-{DateTime.UtcNow:yyyyMMddHHmmssfff}.json");
                File.WriteAllText(backup, JsonSerializer.Serialize(removed, PluginManifestIO.Options));
            }
            catch
            {
                // The backup is a convenience; failure to write it must not keep stale settings active.
            }
            data.Remove(pluginId);
            try
            {
                PersistSettings();
            }
            catch
            {
                data[pluginId] = removed;
                throw;
            }
        }
    }

    // ------------------------------------------------------------------- settings

    public static JsonElement? GetSetting(string pluginId, string key)
    {
        lock (SettingsGate)
        {
            var data = LoadSettings();
            return data.TryGetValue(pluginId, out var values) && values.TryGetValue(key, out var value)
                ? value.Clone()
                : null;
        }
    }

    public static JsonElement? GetEffectiveSetting(string pluginId, PluginSettingContribution definition)
    {
        var saved = GetSetting(pluginId, definition.Key);
        if (saved is not null) return saved;
        return definition.DefaultValue?.Clone();
    }

    public static void SetSetting(string pluginId, string key, JsonElement value)
    {
        var plugin = Find(pluginId) ?? throw new PluginInstallException("插件不存在。");
        var declared = plugin.Manifest.Contributions.Settings.FirstOrDefault(s =>
            string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
        if (declared is null) throw new PluginInstallException("插件没有声明这个设置项。");
        var error = ValidateSettingValue(declared, value);
        if (error is not null) throw new PluginInstallException(error);

        lock (SettingsGate)
        {
            var data = LoadSettings();
            if (!data.TryGetValue(pluginId, out var values))
            {
                values = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                data[pluginId] = values;
            }
            values[declared.Key] = value.Clone();
            PersistSettings();
        }
        Changed?.Invoke();
    }

    public static IReadOnlyDictionary<string, JsonElement> GetEffectiveSettings(string pluginId)
    {
        var result = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        var plugin = Find(pluginId);
        if (plugin is null) return result;
        foreach (var setting in plugin.Manifest.Contributions.Settings)
        {
            var value = GetEffectiveSetting(pluginId, setting);
            if (value is not null) result[setting.Key] = value.Value;
        }
        return result;
    }

    public static void SetHostSetting(string key, JsonElement value)
    {
        lock (SettingsGate)
        {
            var data = LoadSettings();
            if (!data.TryGetValue("__host", out var values))
            {
                values = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                data["__host"] = values;
            }
            values[key] = value.Clone();
            PersistSettings();
        }
    }

    private static Dictionary<string, Dictionary<string, JsonElement>> LoadSettings()
    {
        if (_settings is not null) return _settings;
        try
        {
            if (File.Exists(PluginPaths.SettingsFile))
            {
                var raw = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, JsonElement>>>(
                    File.ReadAllText(PluginPaths.SettingsFile), PluginManifestIO.Options);
                if (raw is not null)
                {
                    var normalized = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var pair in raw)
                    {
                        normalized[pair.Key] = pair.Value is null
                            ? new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase)
                            : new Dictionary<string, JsonElement>(pair.Value, StringComparer.OrdinalIgnoreCase);
                    }
                    _settings = normalized;
                    return _settings;
                }
            }
        }
        catch
        {
        }
        _settings = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.OrdinalIgnoreCase);
        return _settings;
    }

    private static void PersistSettings()
    {
        if (_settings is null) return;
        try
        {
            Directory.CreateDirectory(PluginPaths.DataRoot);
            var temp = PluginPaths.SettingsFile + ".tmp-" + Guid.NewGuid().ToString("N");
            File.WriteAllText(temp, JsonSerializer.Serialize(_settings, PluginManifestIO.Options));
            File.Move(temp, PluginPaths.SettingsFile, overwrite: true);
        }
        catch (Exception ex)
        {
            throw new PluginInstallException("保存插件设置失败：" + ex.Message, ex);
        }
    }

    private static string? ValidateSettingValue(PluginSettingContribution definition, JsonElement value)
    {
        switch (definition.Type.ToLowerInvariant())
        {
            case "text":
                return value.ValueKind == JsonValueKind.String ? null : "text 设置必须是字符串。";
            case "toggle":
                return value.ValueKind is JsonValueKind.True or JsonValueKind.False ? null : "toggle 设置必须是布尔值。";
            case "number":
                return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && double.IsFinite(number)
                    ? null
                    : "number 设置必须是有限数字。";
            case "select":
                if (value.ValueKind != JsonValueKind.String) return "select 设置必须是字符串。";
                var selected = value.GetString();
                return definition.Options.Count == 0 || definition.Options.Any(option => string.Equals(option.Value, selected, StringComparison.Ordinal))
                    ? null
                    : "select 设置值不在允许的选项中。";
            default:
                return "不支持的设置类型。";
        }
    }

    // ------------------------------------------------------------------- contributions

    public static IEnumerable<(InstalledPlugin Plugin, PluginMenuContribution Menu)> Menus(string location) =>
        Installed.SelectMany(p => p.Manifest.Contributions.Menus
            .Where(m => string.Equals(m.Location, location, StringComparison.OrdinalIgnoreCase))
            .Select(m => (p, m)));

    public static IEnumerable<(InstalledPlugin Plugin, PluginUiContribution Ui)> Ui(string slot) =>
        Installed.SelectMany(p => p.Manifest.Contributions.Ui
            .Where(u => string.Equals(u.Slot, slot, StringComparison.OrdinalIgnoreCase))
            .Select(u => (p, u)));
}
