using System.Text.Json;
using FlexScoreboard.Core.Plugins;

namespace FlexScoreboard.Plugins;

internal static class NativeScoreRules
{
    public static IReadOnlyList<NativeScoreRule> Active(string game)
    {
        var active = new List<NativeScoreRule>();
        foreach (var plugin in PluginManager.Installed.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            try
            {
                var path = Path.Combine(plugin.RootPath, PluginManifestIO.FileName);
                if (new FileInfo(path).Length > 1_000_000) continue;
                using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip,
                });
                foreach (var rule in NativeScoreRule.Parse(document.RootElement))
                {
                    if (rule.Game != game) continue;
                    var setting = plugin.Manifest.Contributions.Settings.FirstOrDefault(s =>
                        s.Type == "toggle" && string.Equals(s.Key, rule.EnabledSetting, StringComparison.OrdinalIgnoreCase));
                    var enabled = setting is null ? null : PluginManager.GetEffectiveSetting(plugin.Id, setting);
                    if (enabled?.ValueKind == JsonValueKind.True) active.Add(rule);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // An invalid or removed manifest must not break the native page.
            }
        }
        return active;
    }
}
