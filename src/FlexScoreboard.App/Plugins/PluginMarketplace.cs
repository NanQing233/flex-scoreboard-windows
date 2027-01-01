using System.Text.Json;
using System.Text.RegularExpressions;

namespace FlexScoreboard.Plugins;

/// <summary>
/// Live marketplace aggregation: GitHub topic fsw-plugin plus npm keyword fsw-plugin.
/// GitHub cards win when an npm package points at the same GitHub repository.
/// </summary>
public static class PluginMarketplace
{
    private const string GitHubSearchUrl = "https://api.github.com/search/repositories?q=topic%3Afsw-plugin&sort=updated&order=desc&per_page=18";
    private const string NpmSearchUrl = "https://registry.npmjs.org/-/v1/search?text=keywords%3Afsw-plugin&size=18";
    private static readonly Regex MarkdownImage = new(@"!\[[^\]]*\]\(\s*([^)\s]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex HtmlImage = new(@"<img\b[^>]*?\bsrc\s*=\s*[""']([^""']+)[""']", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ImageExtension = new(@"\.(png|jpe?g|gif|webp|bmp)(?:[?#].*)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex GitHubRepo = new(@"github\.com[/:]([^/\s]+)/([^/#?\s]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly SemaphoreSlim IconGate = new(6);

    // Only fetch files within the selected repository or npm package. Never follow
    // redirects to an arbitrary host supplied by a marketplace entry.
    internal static async Task<byte[]?> GetIconAsync(MarketplacePlugin item, CancellationToken ct)
    {
        await IconGate.WaitAsync(ct);
        try
        {
            using var client = PluginHttp.CreateClient(allowAutoRedirect: false);
            string baseUrl;
            string? embeddedIcon = null;
            string manifestPath = "fsw-plugin.json";
            if (item.Source == "github")
            {
                if (!Regex.IsMatch(item.FullName, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$") || item.FullName.Split('/').Any(p => p is "." or "..") || string.IsNullOrWhiteSpace(item.DefaultBranch)) return null;
                baseUrl = $"https://raw.githubusercontent.com/{item.FullName}/{Uri.EscapeDataString(item.DefaultBranch)}/";
                try
                {
                    var treeBytes = await PluginHttp.GetBytesAsync(client, $"https://api.github.com/repos/{item.FullName}/git/trees/{Uri.EscapeDataString(item.DefaultBranch)}?recursive=1", "application/vnd.github+json", ct, 4 * 1024 * 1024);
                    using var tree = JsonDocument.Parse(treeBytes);
                    if (tree.RootElement.TryGetProperty("tree", out var entries) && entries.ValueKind == JsonValueKind.Array)
                    {
                        var paths = entries.EnumerateArray().Where(e => e.TryGetProperty("type", out var t) && t.GetString() == "blob")
                            .Select(e => e.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "")
                            .Where(IsSafeIconPath).ToList();
                        manifestPath = paths.Where(p => p == "fsw-plugin.json" || p.EndsWith("/fsw-plugin.json", StringComparison.Ordinal))
                            .OrderBy(p => p.Count(c => c == '/')).ThenBy(p => p, StringComparer.OrdinalIgnoreCase).FirstOrDefault()
                            ?? paths.Where(p => p == "package.json" || p.EndsWith("/package.json", StringComparison.Ordinal))
                                .OrderBy(p => p.Length).FirstOrDefault() ?? manifestPath;
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or JsonException or PluginInstallException) { }
            }
            else if (item.Source == "npm")
            {
                if (!Regex.IsMatch(item.PackageName, @"^(?:@[a-z0-9._-]+/)?[a-z0-9._-]+$") || item.PackageName.Split('/').Any(p => p is "." or "..")) return null;
                var encoded = Uri.EscapeDataString(item.PackageName);
                var metadata = await PluginHttp.GetBytesAsync(client, "https://registry.npmjs.org/" + encoded + "/latest", "application/json", ct, 1024 * 1024);
                using var doc = JsonDocument.Parse(metadata);
                if (!doc.RootElement.TryGetProperty("version", out var versionElement) || versionElement.ValueKind != JsonValueKind.String) return null;
                var version = versionElement.GetString();
                if (string.IsNullOrWhiteSpace(version) || !Regex.IsMatch(version, @"^[A-Za-z0-9.+_-]+$")) return null;
                embeddedIcon = ReadManifestIcon(doc.RootElement, true);
                item.RiskLabel = ReadRisk(doc.RootElement, true);
                baseUrl = $"https://cdn.jsdelivr.net/npm/{EscapePath(item.PackageName)}@{Uri.EscapeDataString(version)}/";
            }
            else return null;

            string? path;
            try
            {
                var manifestBytes = await PluginHttp.GetBytesAsync(client, baseUrl + EscapePath(manifestPath), "application/json", ct, 256 * 1024);
                using var manifest = JsonDocument.Parse(manifestBytes, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                item.RiskLabel = ReadRisk(manifest.RootElement, manifestPath.EndsWith("package.json", StringComparison.Ordinal));
                path = ReadManifestIcon(manifest.RootElement, manifestPath.EndsWith("package.json", StringComparison.Ordinal));
            }
            catch (HttpRequestException) when (item.Source == "npm") { path = embeddedIcon; }
            if (!IsSafeIconPath(path)) return null;
            var slash = manifestPath.LastIndexOf('/');
            var directory = slash < 0 ? "" : manifestPath[..(slash + 1)];
            var bytes = await PluginHttp.GetBytesAsync(client, baseUrl + EscapePath(directory + path), null, ct, 256 * 1024);
            if (!IsRasterImage(bytes)) return null;
            item.IconBytes = bytes;
            return bytes;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or PluginInstallException or InvalidOperationException or TaskCanceledException)
        {
            return null;
        }
        finally { IconGate.Release(); }
    }

    private static bool IsSafeIconPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) && path.Length <= 512 && !path.Contains('\\') && !path.Contains('%')
        && !path.Contains(':') && !path.Contains('?') && !path.Contains('#') && !path.Contains('\0') && !path.StartsWith('/')
        && !path.Split('/').Any(part => part is "" or "." or "..");

    private static string? ReadManifestIcon(JsonElement root, bool embedded)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (embedded)
        {
            if (!TryGetPropertyIgnoreCase(root, "fsw-plugin", out var plugin) && !TryGetPropertyIgnoreCase(root, "fswPlugin", out plugin)) return null;
            if (plugin.ValueKind != JsonValueKind.Object) return null;
            root = plugin;
        }
        foreach (var property in root.EnumerateObject())
            if (property.Name.Equals("icon", StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String)
                return property.Value.GetString();
        return null;
    }

    internal static string ReadRisk(JsonElement root, bool embedded)
    {
        if (root.ValueKind != JsonValueKind.Object) return string.Empty;
        if (embedded)
        {
            if (!TryGetPropertyIgnoreCase(root, "fsw-plugin", out var plugin) && !TryGetPropertyIgnoreCase(root, "fswPlugin", out plugin)) return string.Empty;
            if (plugin.ValueKind != JsonValueKind.Object) return string.Empty;
            root = plugin;
        }
        var native = TryGetPropertyIgnoreCase(root, "native", out var nativeValue) && nativeValue.ValueKind is JsonValueKind.Object or JsonValueKind.True;
        var scripts = TryGetPropertyIgnoreCase(root, "scripts", out var scriptsValue)
            && (scriptsValue.ValueKind == JsonValueKind.Array && scriptsValue.GetArrayLength() > 0
                || scriptsValue.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(scriptsValue.GetString()));
        var runtime = TryGetPropertyIgnoreCase(root, "runtime", out var runtimeValue) && runtimeValue.ValueKind == JsonValueKind.String
            ? runtimeValue.GetString() ?? ""
            : "";
        if (native || runtime.Equals("native", StringComparison.OrdinalIgnoreCase)) return "高风险 · 原生代码";
        if (scripts || runtime.Equals("script", StringComparison.OrdinalIgnoreCase)) return "需确认 · 扩展脚本";
        return string.Empty;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in obj.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }
    private static bool IsRasterImage(byte[] data) =>
        data.Length >= 12 &&
        ((data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4e && data[3] == 0x47 && data[4] == 0x0d && data[5] == 0x0a && data[6] == 0x1a && data[7] == 0x0a)
         || (data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff)
         || (data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38)
         || (data[0] == 0x42 && data[1] == 0x4d)
         || (data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46 && data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50));

    public static async Task<IReadOnlyList<MarketplacePlugin>> SearchAsync(CancellationToken cancellationToken = default)
    {
        using var client = PluginHttp.CreateClient();
        var githubTask = SearchGitHubAsync(client, cancellationToken);
        var npmTask = SearchNpmAsync(client, cancellationToken);
        var github = new List<MarketplacePlugin>();
        var npm = new List<MarketplacePlugin>();
        Exception? githubError = null;
        Exception? npmError = null;
        try { github = await githubTask; }
        catch (Exception ex) when (ex is PluginInstallException or HttpRequestException or TaskCanceledException) { githubError = ex; }
        try { npm = await npmTask; }
        catch (Exception ex) when (ex is PluginInstallException or HttpRequestException or TaskCanceledException) { npmError = ex; }

        if (githubError is not null && npmError is not null)
            throw new PluginInstallException("暂时无法读取插件市场。GitHub 或 npm 网络不可用，或触发了 API 频率限制，请稍后重试。", githubError);

        var githubKeys = github.Where(p => !string.IsNullOrWhiteSpace(p.RepositoryKey))
            .Select(p => p.RepositoryKey.ToLowerInvariant()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seenNpm = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var npmFiltered = new List<MarketplacePlugin>();
        foreach (var package in npm)
        {
            if (!string.IsNullOrWhiteSpace(package.RepositoryKey) && githubKeys.Contains(package.RepositoryKey)) continue;
            var key = string.IsNullOrWhiteSpace(package.RepositoryKey)
                ? "npm:" + package.PackageName.ToLowerInvariant()
                : package.RepositoryKey.ToLowerInvariant();
            if (!seenNpm.Add(key)) continue;
            npmFiltered.Add(package);
        }

        using var gate = new SemaphoreSlim(6);
        await Task.WhenAll(
            github.Select(async repo =>
            {
                await gate.WaitAsync(cancellationToken);
                try { repo.Images = await FindGitHubImagesAsync(client, repo.FullName, repo.DefaultBranch, cancellationToken); }
                catch { repo.Images = new List<string>(); }
                finally { gate.Release(); }
            }).Concat(npmFiltered.Select(async package =>
            {
                await gate.WaitAsync(cancellationToken);
                try { package.Images = await FindNpmImagesAsync(client, package.PackageName, cancellationToken); }
                catch { package.Images = new List<string>(); }
                finally { gate.Release(); }
            })));

        var result = github.Concat(npmFiltered).ToList();
        await Task.WhenAll(result.Select(async item =>
        {
            try { await GetIconAsync(item, cancellationToken); }
            catch { }
        }));
        return result;
    }

    internal static async Task<List<MarketplacePlugin>> SearchGitHubAsync(HttpClient client, CancellationToken ct)
    {
        var repos = new List<MarketplacePlugin>();
        string json;
        try
        {
            json = await PluginHttp.GetStringAsync(client, GitHubSearchUrl, "application/vnd.github+json", ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new PluginInstallException("暂时无法读取 GitHub 插件市场。可能是网络或 GitHub API 频率限制，请稍后重试。", ex);
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return repos;
            foreach (var item in items.EnumerateArray())
            {
                var fullName = item.TryGetProperty("full_name", out var fullNameValue) ? fullNameValue.GetString() ?? "" : "";
                if (string.IsNullOrWhiteSpace(fullName)) continue;
                var owner = item.TryGetProperty("owner", out var ownerValue) && ownerValue.ValueKind == JsonValueKind.Object
                    && ownerValue.TryGetProperty("login", out var login) && login.ValueKind == JsonValueKind.String
                    ? login.GetString() ?? "" : "";
                repos.Add(new MarketplacePlugin
                {
                    Source = "github",
                    RepositoryKey = fullName,
                    FullName = fullName,
                    Owner = owner,
                    IsOfficial = IsOfficialAccount(owner),
                    Name = item.TryGetProperty("name", out var name) ? name.GetString() ?? fullName : fullName,
                    Description = item.TryGetProperty("description", out var desc) && desc.ValueKind == JsonValueKind.String
                        ? desc.GetString() ?? ""
                        : "",
                    Url = item.TryGetProperty("html_url", out var htmlUrl) ? htmlUrl.GetString() ?? "" : "",
                    AvatarUrl = item.TryGetProperty("owner", out var ownerInfo) && ownerInfo.TryGetProperty("avatar_url", out var avatar)
                        ? avatar.GetString() ?? ""
                        : "",
                    DefaultBranch = item.TryGetProperty("default_branch", out var defaultBranch)
                        ? defaultBranch.GetString() ?? "main"
                        : "main",
                    Stars = item.TryGetProperty("stargazers_count", out var stars) && stars.TryGetInt32(out var starCount) ? starCount : 0,
                    UpdatedAt = item.TryGetProperty("updated_at", out var updated) ? updated.GetString() ?? "" : "",
                    Installed = IsInstalledFromGitHub(fullName),
                });
            }
        }
        catch (JsonException ex)
        {
            throw new PluginInstallException("GitHub 插件市场返回的数据格式不正确。", ex);
        }
        return repos;
    }

    internal static async Task<List<MarketplacePlugin>> SearchNpmAsync(HttpClient client, CancellationToken ct)
    {
        var packages = new List<MarketplacePlugin>();
        string json;
        try
        {
            json = await PluginHttp.GetStringAsync(client, NpmSearchUrl, "application/json", ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new PluginInstallException("暂时无法读取 npm 插件市场，请稍后重试。", ex);
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("objects", out var objects) || objects.ValueKind != JsonValueKind.Array)
                return packages;
            foreach (var entry in objects.EnumerateArray())
            {
                if (!entry.TryGetProperty("package", out var pkg) || pkg.ValueKind != JsonValueKind.Object) continue;
                var name = pkg.TryGetProperty("name", out var nameValue) ? nameValue.GetString() ?? "" : "";
                if (string.IsNullOrWhiteSpace(name)) continue;
                var links = pkg.TryGetProperty("links", out var linksValue) && linksValue.ValueKind == JsonValueKind.Object
                    ? linksValue
                    : default;
                var repository = ReadLink(links, "repository");
                var homepage = ReadLink(links, "homepage");
                var npmUrl = ReadLink(links, "npm");
                var publisher = pkg.TryGetProperty("publisher", out var publisherValue) && publisherValue.ValueKind == JsonValueKind.Object
                    ? publisherValue.TryGetProperty("username", out var username) && username.ValueKind == JsonValueKind.String ? username.GetString() ?? "" : ""
                    : "";
                var repositoryKey = ExtractGitHubRepositoryKey(repository) ?? ExtractGitHubRepositoryKey(homepage) ?? string.Empty;
                packages.Add(new MarketplacePlugin
                {
                    Source = "npm",
                    PackageName = name,
                    RepositoryKey = repositoryKey,
                    FullName = name,
                    Name = name,
                    Owner = publisher,
                    IsOfficial = IsOfficialAccount(publisher),
                    Description = pkg.TryGetProperty("description", out var description) && description.ValueKind == JsonValueKind.String
                        ? description.GetString() ?? ""
                        : "",
                    Url = string.IsNullOrWhiteSpace(npmUrl) ? "https://www.npmjs.com/package/" + name : npmUrl,
                    UpdatedAt = pkg.TryGetProperty("date", out var date) ? date.GetString() ?? "" : "",
                    Installed = IsInstalledFromNpm(name),
                });
            }
        }
        catch (JsonException ex)
        {
            throw new PluginInstallException("npm 插件市场返回的数据格式不正确。", ex);
        }
        return packages;
    }

    // These fields are supplied by the registry/search service, not package-authored metadata.
    private static bool IsInstalledFromGitHub(string fullName) =>
        PluginManager.Installed.Any(p =>
            string.Equals(ExtractGitHubRepositoryKey(p.Manifest.Homepage), fullName, StringComparison.OrdinalIgnoreCase));

    private static bool IsInstalledFromNpm(string name) =>
        PluginManager.Installed.Any(p =>
            string.Equals(p.Manifest.Id, name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(p.Manifest.Homepage.TrimEnd('/'), "https://www.npmjs.com/package/" + name, StringComparison.OrdinalIgnoreCase));
    private static bool IsOfficialAccount(string? login) =>
        string.Equals(login, "nanqing233", StringComparison.OrdinalIgnoreCase);

    private static string ReadLink(JsonElement links, string name) =>
        links.ValueKind == JsonValueKind.Object && links.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static string? ExtractGitHubRepositoryKey(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var match = GitHubRepo.Match(url);
        if (!match.Success) return null;
        var owner = match.Groups[1].Value;
        var repo = match.Groups[2].Value;
        if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) repo = repo[..^4];
        if (repo.EndsWith("/", StringComparison.Ordinal)) repo = repo.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repo)) return null;
        return owner + "/" + repo;
    }

    private static async Task<List<string>> FindGitHubImagesAsync(HttpClient client, string fullName, string branch, CancellationToken ct)
    {
        var images = new List<string>();
        try
        {
            var readmeJson = await PluginHttp.GetStringAsync(client, $"https://api.github.com/repos/{fullName}/readme", "application/vnd.github+json", ct);
            using var doc = JsonDocument.Parse(readmeJson);
            var downloadUrl = doc.RootElement.TryGetProperty("download_url", out var url) ? url.GetString() : null;
            if (!string.IsNullOrWhiteSpace(downloadUrl))
            {
                var markdown = await PluginHttp.GetStringAsync(client, downloadUrl!, null, ct);
                ExtractMarkdownImages(markdown, $"https://raw.githubusercontent.com/{fullName}/{EscapePath(branch)}/", images);
            }
        }
        catch
        {
        }

        if (images.Count == 0)
        {
            try
            {
                var treeJson = await PluginHttp.GetStringAsync(
                    client,
                    $"https://api.github.com/repos/{fullName}/git/trees/{Uri.EscapeDataString(branch)}?recursive=1",
                    "application/vnd.github+json",
                    ct);
                using var doc = JsonDocument.Parse(treeJson);
                if (doc.RootElement.TryGetProperty("tree", out var tree))
                {
                    foreach (var item in tree.EnumerateArray())
                    {
                        var path = item.TryGetProperty("path", out var value) ? value.GetString() ?? "" : "";
                        if (string.IsNullOrWhiteSpace(path) || !ImageExtension.IsMatch(path)) continue;
                        var lower = path.ToLowerInvariant();
                        if (lower.StartsWith(".github/") || lower.StartsWith("node_modules/") || lower.Contains("/node_modules/")
                            || lower.Contains("favicon") || lower.Contains("logo") || lower.Contains("icon"))
                            continue;
                        images.Add(RawUrl(fullName, branch, path));
                        if (images.Count >= 3) break;
                    }
                }
            }
            catch
            {
            }
        }

        return images.Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToList();
    }

    private static async Task<List<string>> FindNpmImagesAsync(HttpClient client, string packageName, CancellationToken ct)
    {
        var images = new List<string>();
        try
        {
            var encoded = Uri.EscapeDataString(packageName).Replace("%40", "@").Replace("%2F", "%2f");
            var json = await PluginHttp.GetStringAsync(client, "https://registry.npmjs.org/" + encoded, "application/json", ct);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("readme", out var readme) && readme.ValueKind == JsonValueKind.String)
            {
                var markdown = readme.GetString() ?? "";
                ExtractMarkdownImages(markdown, $"https://unpkg.com/{EscapePath(packageName)}/", images);
            }
        }
        catch
        {
        }
        return images.Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToList();
    }

    private static void ExtractMarkdownImages(string markdown, string baseUrl, List<string> images)
    {
        foreach (Match match in MarkdownImage.Matches(markdown)) Add(match.Groups[1].Value);
        foreach (Match match in HtmlImage.Matches(markdown)) Add(match.Groups[1].Value);
        return;

        void Add(string raw)
        {
            var src = raw.Trim().Trim('"', '\'');
            if (string.IsNullOrWhiteSpace(src) || src.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                || src.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return;
            var lower = src.ToLowerInvariant();
            if (lower.Contains("shields.io") || lower.Contains("badgen.net") || lower.Contains("badge")
                || lower.Contains("visitor") || lower.Contains("/actions/workflows/")) return;
            if (src.StartsWith("//", StringComparison.Ordinal)) src = "https:" + src;
            if (src.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || src.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                images.Add(src);
                return;
            }
            src = src.TrimStart('/');
            if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri)
                && Uri.TryCreate(baseUri, src, out var resolved)
                && resolved.Scheme is "http" or "https")
                images.Add(resolved.AbsoluteUri);
        }
    }

    private static string RawUrl(string fullName, string branch, string path) =>
        $"https://raw.githubusercontent.com/{fullName}/{EscapePath(branch)}/{EscapePath(path)}";

    private static string EscapePath(string path) => string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
}
