using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FlexScoreboard.Plugins;

public enum PluginInstallSource
{
    Npm,
    GitHub,
    LocalFolder,
}

public sealed record PluginInstallInput(PluginInstallSource Source, string Value);

public static class PluginInstaller
{
    private const long MaxExtractedBytes = 128L * 1024 * 1024;
    private const int MaxFiles = 4000;
    private const string InputFormatHint = "请输入插件的包名、GitHub 仓库地址或本地目录路径。";
    private const string InvalidInputMessage = "无法识别输入。请输入插件的包名、GitHub 仓库地址或本地目录路径。";
    private static readonly Regex NpmSpecPattern = new(
        @"^(?:@[A-Za-z0-9][A-Za-z0-9._~-]*/)?[A-Za-z0-9][A-Za-z0-9._~-]*(?:@[A-Za-z0-9][A-Za-z0-9._+-]*)?$",
        RegexOptions.CultureInvariant);
    private static readonly Regex GitHubAddressPrefix = new(
        @"^(?:(?:git\+)?https?://(?:www\.)?github\.com/|(?:git\+)?ssh://(?:git@)?(?:www\.)?github\.com/|git@github\.com:|(?:www\.)?github\.com/)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex OtherUrlSchemePattern = new(
        @"^[A-Za-z][A-Za-z0-9+.-]*://",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// Classifies one install-box value as an npm package spec, a GitHub repository address, or a local folder path.
    /// Local paths win when the text has an unambiguous path shape or names an existing directory.
    /// </summary>
    public static PluginInstallInput ResolveInstallInput(string? raw, Func<string, bool>? directoryExists = null)
    {
        var value = raw?.Trim() ?? "";
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"') value = value[1..^1].Trim();
        if (value.Length == 0) throw new PluginInstallException(InputFormatHint);

        if (value.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.IsFile && !string.IsNullOrWhiteSpace(uri.LocalPath)
                && uri.LocalPath.Trim('\\', '/').Length > 0 && value.Length > "file://".Length)
                return new PluginInstallInput(PluginInstallSource.LocalFolder, uri.LocalPath);
            throw new PluginInstallException("本地目录路径格式不正确。");
        }

        if (LooksLikeLocalPath(value))
            return new PluginInstallInput(PluginInstallSource.LocalFolder, value);

        if (value.StartsWith("github:", StringComparison.OrdinalIgnoreCase) || GitHubAddressPrefix.IsMatch(value))
        {
            ParseGitHubRepository(value);
            return new PluginInstallInput(PluginInstallSource.GitHub, value);
        }

        if (OtherUrlSchemePattern.IsMatch(value) || value.StartsWith("git@", StringComparison.OrdinalIgnoreCase))
            throw new PluginInstallException(InvalidInputMessage);

        var exists = directoryExists ?? Directory.Exists;
        if (IsExistingDirectory(value, exists))
            return new PluginInstallInput(PluginInstallSource.LocalFolder, value);

        if (Regex.IsMatch(value, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+/?$", RegexOptions.CultureInvariant))
        {
            ParseGitHubRepository(value);
            return new PluginInstallInput(PluginInstallSource.GitHub, value);
        }

        if (value.StartsWith("npm:", StringComparison.OrdinalIgnoreCase)) value = value[4..].Trim();
        if (NpmSpecPattern.IsMatch(value))
            return new PluginInstallInput(PluginInstallSource.Npm, value);

        throw new PluginInstallException(InvalidInputMessage);
    }

    private static bool LooksLikeLocalPath(string value)
    {
        if (value is "." or "..") return true;
        if (value.StartsWith('/') || value.StartsWith("./", StringComparison.Ordinal) || value.StartsWith("../", StringComparison.Ordinal)) return true;
        if (value.Contains('\\')) return true;
        return Regex.IsMatch(value, @"^[A-Za-z]:[\\/]", RegexOptions.CultureInvariant);
    }

    private static bool IsExistingDirectory(string value, Func<string, bool> exists)
    {
        try
        {
            return exists(Path.GetFullPath(value));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    public static async Task<InstalledPlugin> InstallFromNpmAsync(string packageSpec, CancellationToken cancellationToken = default, Func<PluginManifest, Task<bool>>? confirmInstall = null)
    {
        var spec = packageSpec.Trim();
        if (spec.StartsWith("npm:", StringComparison.OrdinalIgnoreCase)) spec = spec[4..].Trim();
        if (string.IsNullOrWhiteSpace(spec)) throw new PluginInstallException("请输入 npm 包名。");

        var (name, requestedVersion) = SplitNpmSpec(spec);
        var registryUrl = "https://registry.npmjs.org/" + Uri.EscapeDataString(name).Replace("%40", "@").Replace("%2F", "%2f");
        using var client = PluginHttp.CreateClient();
        string metadataJson;
        try
        {
            metadataJson = await PluginHttp.GetStringAsync(client, registryUrl, "application/json", cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new PluginInstallException($"无法读取 npm 包「{name}」：{ex.Message}", ex);
        }

        string tarball;
        try
        {
            using var doc = JsonDocument.Parse(metadataJson);
            var root = doc.RootElement;
            var version = requestedVersion;
            if (string.IsNullOrWhiteSpace(version))
            {
                if (!root.TryGetProperty("dist-tags", out var tags) || !tags.TryGetProperty("latest", out var latest))
                    throw new PluginInstallException("npm 包没有 latest 版本。");
                version = latest.GetString();
            }
            if (string.IsNullOrWhiteSpace(version)) throw new PluginInstallException("npm 包版本为空。");
            if (!root.TryGetProperty("versions", out var versions) || !versions.TryGetProperty(version, out var versionInfo)
                || !versionInfo.TryGetProperty("dist", out var dist) || !dist.TryGetProperty("tarball", out var tarballValue))
                throw new PluginInstallException($"npm 包「{name}」没有版本 {version}。");
            tarball = tarballValue.GetString() ?? throw new PluginInstallException("npm 包缺少下载地址。");
        }
        catch (JsonException ex)
        {
            throw new PluginInstallException("npm 返回的数据格式不正确。", ex);
        }

        byte[] bytes;
        try
        {
            bytes = await PluginHttp.GetBytesAsync(client, tarball, "application/octet-stream", cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new PluginInstallException($"下载 npm 包「{name}」失败：{ex.Message}", ex);
        }

        var temp = CreateTempDirectory("npm");
        try
        {
            await using var compressed = new MemoryStream(bytes, writable: false);
            await using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
            await ExtractTarAsync(gzip, temp, cancellationToken);
            var root = FindManifestRoot(temp) ?? throw new PluginInstallException("npm 包不是 Flex 查分板插件：缺少 fsw-plugin.json。");
            return await InstallPreparedAsync(root, temp, cancellationToken, confirmInstall, "npm:" + name);
        }
        finally
        {
            TryDelete(temp);
        }
    }

    public static async Task<InstalledPlugin> InstallFromGitHubAsync(string repository, CancellationToken cancellationToken = default, Func<PluginManifest, Task<bool>>? confirmInstall = null)
    {
        var (owner, repo) = ParseGitHubRepository(repository);
        using var client = PluginHttp.CreateClient();
        var repoUrl = $"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}";
        string repoJson;
        try
        {
            repoJson = await PluginHttp.GetStringAsync(client, repoUrl, "application/vnd.github+json", cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new PluginInstallException($"无法读取 GitHub 仓库「{owner}/{repo}」：{ex.Message}", ex);
        }

        string branch;
        try
        {
            using var doc = JsonDocument.Parse(repoJson);
            branch = doc.RootElement.TryGetProperty("default_branch", out var value)
                ? value.GetString() ?? "main"
                : "main";
        }
        catch (JsonException ex)
        {
            throw new PluginInstallException("GitHub 返回的数据格式不正确。", ex);
        }

        var archiveUrl = $"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}/zipball/{Uri.EscapeDataString(branch)}";
        byte[] bytes;
        try
        {
            bytes = await PluginHttp.GetBytesAsync(client, archiveUrl, "application/vnd.github+json", cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new PluginInstallException($"下载 GitHub 仓库「{owner}/{repo}」失败：{ex.Message}", ex);
        }

        var temp = CreateTempDirectory("github");
        try
        {
            await ExtractZipAsync(bytes, temp, cancellationToken);
            var root = FindManifestRoot(temp) ?? throw new PluginInstallException("GitHub 仓库不是 Flex 查分板插件：缺少 fsw-plugin.json。");
            return await InstallPreparedAsync(root, temp, cancellationToken, confirmInstall, "GitHub:" + owner + "/" + repo);
        }
        finally
        {
            TryDelete(temp);
        }
    }

    public static async Task<InstalledPlugin> InstallFromLocalFolderAsync(string folder, CancellationToken cancellationToken = default, Func<PluginManifest, Task<bool>>? confirmInstall = null)
    {
        var source = Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder.Trim()));
        if (!Directory.Exists(source)) throw new PluginInstallException("插件目录不存在。");
        var temp = CreateTempDirectory("local");
        try
        {
            // First look for an already explicit manifest without writing anything to the user's folder.
            var manifestRoot = PluginManifestIO.FindManifestRoot(source);
            string preparedRoot;
            if (manifestRoot is not null)
            {
                await CopyDirectoryAsync(manifestRoot, temp, cancellationToken);
                preparedRoot = temp;
            }
            else
            {
                // A package.json-embedded manifest is converted only inside our staging copy.
                await CopyDirectoryAsync(source, temp, cancellationToken);
                preparedRoot = FindManifestRoot(temp)
                    ?? throw new PluginInstallException("目录中缺少 fsw-plugin.json，package.json 中也没有内嵌 fsw-plugin 清单。");
            }
            return await InstallPreparedAsync(preparedRoot, temp, cancellationToken, confirmInstall, "local:" + source);
        }
        finally
        {
            TryDelete(temp);
        }
    }

    private static async Task<InstalledPlugin> InstallPreparedAsync(
        string root,
        string temp,
        CancellationToken cancellationToken,
        Func<PluginManifest, Task<bool>>? confirmInstall,
        string installSource)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var manifest = PluginManifestIO.ReadFile(Path.Combine(root, PluginManifestIO.FileName));
        manifest.Normalize();
        var validation = PluginManager.Validate(manifest, root);
        if (validation is not null) throw new PluginInstallException("插件清单无效：" + validation);
        var previous = PluginManager.Find(manifest.Id);
        if (confirmInstall is not null && !await confirmInstall(manifest))
            throw new PluginInstallDeclinedException();

        var id = manifest.Id.ToLowerInvariant();
        var isolateOldSettings = previous is not null
            && !string.Equals(previous.InstallSource, installSource, StringComparison.OrdinalIgnoreCase);
        var finalRoot = Path.Combine(PluginPaths.EnsurePluginsRoot(), id);
        var stageRoot = Path.Combine(PluginPaths.StagingRoot, "install-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stageRoot);
        var prepared = Path.Combine(stageRoot, id);
        try
        {
            await CopyDirectoryAsync(root, prepared, cancellationToken);
        }
        catch
        {
            TryDelete(stageRoot);
            throw;
        }

        try
        {
            return SwapInstalledPlugin(prepared, finalRoot, PluginPaths.StagingRoot, () =>
            {
                File.WriteAllText(
                    Path.Combine(finalRoot, PluginManager.InstallSourceFileName),
                    installSource.ReplaceLineEndings(" "));
                if (isolateOldSettings) PluginManager.IsolateReplacedSettings(id);
                PluginManager.Refresh();
                return PluginManager.Find(id) ?? throw new PluginInstallException("插件安装后无法读取清单。");
            });
        }
        catch
        {
            try { PluginManager.Refresh(); } catch { }
            throw;
        }
        finally
        {
            TryDelete(stageRoot);
            TryDelete(temp);
        }
    }

    internal static InstalledPlugin SwapInstalledPlugin(string prepared, string finalRoot, string stagingRoot, Func<InstalledPlugin> refresh)
    {
        string? backup = null;
        var installedNew = false;
        try
        {
            if (Directory.Exists(finalRoot))
            {
                PluginNativeRuntime.ReleaseForRoot(finalRoot);
                backup = Path.Combine(stagingRoot, "backup-" + Guid.NewGuid().ToString("N"));
                Directory.Move(finalRoot, backup);
            }
            Directory.Move(prepared, finalRoot);
            installedNew = true;
            var installed = refresh();
            if (backup is not null) TryDelete(backup);
            return installed;
        }
        catch (Exception installError)
        {
            try
            {
                if (installedNew && Directory.Exists(finalRoot))
                    Directory.Move(finalRoot, Path.Combine(stagingRoot, "failed-install-" + Guid.NewGuid().ToString("N")));
                if (backup is not null && Directory.Exists(backup)) Directory.Move(backup, finalRoot);
            }
            catch (Exception rollbackError)
            {
                throw new PluginInstallException($"插件安装失败且恢复旧版本失败。旧版本备份路径：{backup ?? "无"}。恢复错误：{rollbackError.Message}", installError);
            }
            throw;
        }
    }

    private static (string Name, string? Version) SplitNpmSpec(string spec)
    {
        var at = spec.LastIndexOf('@');
        if (at > 0)
        {
            var version = spec[(at + 1)..].Trim();
            if (string.IsNullOrWhiteSpace(version)) throw new PluginInstallException("npm 版本不能为空。");
            return (spec[..at].Trim(), string.IsNullOrWhiteSpace(version) ? null : version);
        }
        return (spec, null);
    }

    public static (string Owner, string Repo) ParseGitHubRepository(string input)
    {
        var value = input.Trim();
        if (value.StartsWith("github:", StringComparison.OrdinalIgnoreCase)) value = value[7..];
        else
        {
            var prefix = GitHubAddressPrefix.Match(value);
            if (prefix.Success) value = value[prefix.Length..];
        }
        var cut = value.IndexOfAny(['?', '#']);
        if (cut >= 0) value = value[..cut];
        value = value.TrimEnd('/');
        if (value.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) value = value[..^4];
        var parts = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || parts[0] is "." or ".." || parts[1] is "." or ".."
            || !Regex.IsMatch(parts[0], "^[A-Za-z0-9_.-]+$") || !Regex.IsMatch(parts[1], "^[A-Za-z0-9_.-]+$"))
            throw new PluginInstallException("GitHub 仓库格式应为 owner/repo，例如 NanQing233/flex-plugin-example。");
        return (parts[0], parts[1]);
    }

    private static string? FindManifestRoot(string extractedRoot)
    {
        var manifestRoot = PluginManifestIO.FindManifestRoot(extractedRoot);
        if (manifestRoot is not null) return manifestRoot;

        foreach (var packageJson in Directory.EnumerateFiles(extractedRoot, "package.json", SearchOption.AllDirectories)
                     .OrderBy(p => p.Length))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(packageJson));
                var root = doc.RootElement;
                if (!root.TryGetProperty("fsw-plugin", out var plugin) && !root.TryGetProperty("fswPlugin", out plugin))
                    continue;
                if (plugin.ValueKind != JsonValueKind.Object) continue;
                var manifest = plugin.Deserialize<PluginManifest>(PluginManifestIO.Options) ?? new PluginManifest();
                if (string.IsNullOrWhiteSpace(manifest.Name) && root.TryGetProperty("name", out var name)) manifest.Name = name.GetString() ?? "";
                if (string.IsNullOrWhiteSpace(manifest.Version) && root.TryGetProperty("version", out var version)) manifest.Version = version.GetString() ?? "";
                if (string.IsNullOrWhiteSpace(manifest.Description) && root.TryGetProperty("description", out var desc)) manifest.Description = desc.GetString() ?? "";
                manifest.Normalize();
                var dir = Path.GetDirectoryName(packageJson)!;
                PluginManifestIO.WriteFile(Path.Combine(dir, PluginManifestIO.FileName), manifest);
                return dir;
            }
            catch
            {
            }
        }
        return null;
    }

    private static string CreateTempDirectory(string prefix)
    {
        var path = Path.Combine(PluginPaths.StagingRoot, prefix + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static async Task ExtractTarAsync(Stream input, string destination, CancellationToken ct)
    {
        var totalBytes = 0L;
        var count = 0;
        using var reader = new TarReader(input, leaveOpen: true);
        while (await reader.GetNextEntryAsync(copyData: false, cancellationToken: ct) is { } entry)
        {
            if (entry.DataStream is null) continue;
            var relative = entry.Name.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(relative) || relative.EndsWith('/')) continue;
            if (++count > MaxFiles) throw new PluginInstallException("插件包文件数量过多。");
            var path = SafeExtractionPath(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (entry.Length > MaxExtractedBytes - totalBytes) throw new PluginInstallException("插件包解压后超过大小限制。");
            await using var output = File.Create(path);
            totalBytes += await CopyWithLimitAsync(entry.DataStream, output, MaxExtractedBytes - totalBytes, ct);
        }
    }

    private static async Task ExtractZipAsync(byte[] bytes, string destination, CancellationToken ct)
    {
        var totalBytes = 0L;
        var count = 0;
        using var archive = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var relative = entry.FullName.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(relative) || relative.EndsWith('/')) continue;
            if (++count > MaxFiles) throw new PluginInstallException("插件包文件数量过多。");
            var path = SafeExtractionPath(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (entry.Length > MaxExtractedBytes - totalBytes) throw new PluginInstallException("插件包解压后超过大小限制。");
            await using var source = entry.Open();
            await using var output = File.Create(path);
            totalBytes += await CopyWithLimitAsync(source, output, MaxExtractedBytes - totalBytes, ct);
        }
    }

    private static string SafeExtractionPath(string root, string relative)
    {
        var normalized = relative.Replace('\\', '/');
        while (normalized.StartsWith("./", StringComparison.Ordinal)) normalized = normalized[2..];
        normalized = normalized.TrimStart('/');
        if (normalized.Length == 0 || normalized.StartsWith('/') || normalized.Contains(':') || normalized.Contains('\0')
            || normalized.Split('/').Any(part => part == ".."))
            throw new PluginInstallException("插件包包含不安全的路径。");
        var fullRoot = Path.GetFullPath(root);
        var path = Path.GetFullPath(Path.Combine(fullRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = fullRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new PluginInstallException("插件包包含越界路径。");
        return path;
    }

    private static async Task<long> CopyWithLimitAsync(Stream source, Stream destination, long budget, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long written = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer, ct);
            if (read == 0) break;
            if (written + read > budget) throw new PluginInstallException("插件包解压后超过大小限制。");
            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
            written += read;
        }
        return written;
    }

    private static async Task CopyDirectoryAsync(string source, string destination, CancellationToken ct)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, directory);
            Directory.CreateDirectory(Path.Combine(destination, relative));
        }
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            ct.ThrowIfCancellationRequested();
            var relative = Path.GetRelativePath(source, file);
            var target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using var input = File.OpenRead(file);
            await using var output = File.Create(target);
            await input.CopyToAsync(output, ct);
        }
    }

    private static void TryDelete(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
        try { Directory.Delete(path, recursive: true); } catch { }
    }
}
