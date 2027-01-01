using System.Text.Json;

namespace FlexScoreboard.Plugins;

public static class PluginManifestIO
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    public const string FileName = "fsw-plugin.json";

    public static PluginManifest ReadFile(string path)
    {
        using var stream = File.OpenRead(path);
        var manifest = JsonSerializer.Deserialize<PluginManifest>(stream, Options)
            ?? throw new PluginInstallException("插件清单为空。");
        manifest.Normalize();
        return manifest;
    }

    public static void WriteFile(string path, PluginManifest manifest)
    {
        manifest.Normalize();
        File.WriteAllText(path, JsonSerializer.Serialize(manifest, Options));
    }

    /// <summary>Returns the shallowest directory containing fsw-plugin.json, or null.</summary>
    public static string? FindManifestRoot(string extractedRoot)
    {
        var candidates = Directory.EnumerateFiles(extractedRoot, FileName, SearchOption.AllDirectories)
            .Select(path => Path.GetDirectoryName(path)!)
            .OrderBy(path => path.Count(ch => ch == Path.DirectorySeparatorChar || ch == Path.AltDirectorySeparatorChar))
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return candidates.FirstOrDefault();
    }

    public static bool IsSafeRelativePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var normalized = path.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.Contains(':') || normalized.Contains('\0')) return false;
        if (normalized.Split('/').Any(part => part is ".." or ".")) return false;
        return true;
    }

    public static string ResolveFile(string root, string? relativePath)
    {
        if (!IsSafeRelativePath(relativePath)) throw new PluginInstallException("插件包含不安全的文件路径。");
        var fullRoot = Path.GetFullPath(root);
        var candidate = Path.GetFullPath(Path.Combine(fullRoot, relativePath!.Replace('\\', Path.DirectorySeparatorChar)));
        var prefix = fullRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new PluginInstallException("插件文件路径超出插件目录。");
        return candidate;
    }
}
