using System.Net;
using System.Text;
using System.Text.Json;
using FlexScoreboard.Plugins;

namespace FlexScoreboard.Plugins
{
    // Exercise the production marketplace resolver with a deterministic HTTP transport.
    internal static class PluginHttp
    {
        public static Func<string, byte[]?> Reply = _ => null;
        public static readonly List<string> Requests = new();
        public static HttpClient CreateClient(bool allowAutoRedirect = true) => new();
        public static Task<string> GetStringAsync(HttpClient client, string url, string? accept, CancellationToken ct) =>
            Task.FromResult(Encoding.UTF8.GetString(Get(url)));
        public static Task<byte[]> GetBytesAsync(HttpClient client, string url, string? accept, CancellationToken ct, int maxBytes = 64 * 1024 * 1024)
        {
            var bytes = Get(url);
            if (bytes.Length > maxBytes) throw new PluginInstallException("too large");
            return Task.FromResult(bytes);
        }
        private static byte[] Get(string url)
        {
            Requests.Add(url);
            return Reply(url) ?? throw new HttpRequestException("missing", null, HttpStatusCode.NotFound);
        }
    }
    internal static class PluginManager
    {
        internal const string InstallSourceFileName = ".fsw-install-source";
        public static IReadOnlyList<InstalledPlugin> Installed => Array.Empty<InstalledPlugin>();
        public static void Refresh() { }
        public static InstalledPlugin? Find(string id) => null;
        public static string? Validate(PluginManifest manifest, string root) => null;
        internal static void IsolateReplacedSettings(string pluginId) { }
    }
}

public class MarketplaceIconTests
{
    private static readonly byte[] Png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];
    private static byte[] Json(string value) => Encoding.UTF8.GetBytes(value);

    [Fact]
    public async Task Marketplace_github_official_label_uses_owner_login_only()
    {
        PluginHttp.Reply = _ => Json("""
            {"items":[
              {"full_name":"NanQing233/one","owner":{"login":"NanQing233"}},
              {"full_name":"other/two","owner":{"login":"nanqing233"}},
              {"full_name":"nanqing233/spoof","owner":{"login":"someone-else"}},
              {"full_name":"NanQing233/missing"}
            ]}
            """);
        using var client = new HttpClient();
        var items = await PluginMarketplace.SearchGitHubAsync(client, default);
        Assert.Equal(new[] { true, true, false, false }, items.Select(p => p.IsOfficial));
    }

    [Fact]
    public async Task Marketplace_npm_official_label_uses_registry_publisher_only()
    {
        PluginHttp.Reply = _ => Json("""
            {"objects":[
              {"package":{"name":"official","publisher":{"username":"NanQing233"}}},
              {"package":{"name":"lowercase","publisher":{"username":"nanqing233"}}},
              {"package":{"name":"spoof","publisher":{"username":"someone-else"},"author":{"name":"nanqing233"},"maintainers":[{"username":"nanqing233"}],"description":"nanqing233 official","links":{"repository":"https://github.com/nanqing233/demo"}}},
              {"package":{"name":"missing","links":{"homepage":"https://github.com/nanqing233/demo"}}},
              {"package":{"name":"substring","publisher":{"username":"nanqing233-fake"}}}
            ]}
            """);
        using var client = new HttpClient();
        var items = await PluginMarketplace.SearchNpmAsync(client, default);
        Assert.Equal(new[] { true, true, false, false, false }, items.Select(p => p.IsOfficial));
    }

    [Fact]
    public async Task GitHub_resolves_icon_relative_to_shallowest_manifest()
    {
        PluginHttp.Requests.Clear();
        PluginHttp.Reply = url => url switch
        {
            "https://api.github.com/repos/alice/demo/git/trees/main?recursive=1" => Json("{\"tree\":[{\"type\":\"blob\",\"path\":\"deep/x/fsw-plugin.json\"},{\"type\":\"blob\",\"path\":\"plugin/fsw-plugin.json\"}]}"),
            "https://raw.githubusercontent.com/alice/demo/main/plugin/fsw-plugin.json" => Json("{\"icon\":\"images/icon.png\"}"),
            "https://raw.githubusercontent.com/alice/demo/main/plugin/images/icon.png" => Png,
            _ => null,
        };
        var result = await PluginMarketplace.GetIconAsync(new MarketplacePlugin { Source = "github", FullName = "alice/demo", DefaultBranch = "main" }, default);
        Assert.Equal(Png, result);
    }

    [Fact]
    public async Task Npm_uses_latest_version_and_embedded_manifest_when_file_missing()
    {
        PluginHttp.Requests.Clear();
        PluginHttp.Reply = url => url switch
        {
            "https://registry.npmjs.org/%40alice%2Fdemo/latest" => Json("{\"version\":\"1.2.3\",\"fsw-plugin\":{\"icon\":\"icon.png\"}}"),
            "https://cdn.jsdelivr.net/npm/%40alice/demo@1.2.3/icon.png" => Png,
            _ => null,
        };
        var result = await PluginMarketplace.GetIconAsync(new MarketplacePlugin { Source = "npm", PackageName = "@alice/demo" }, default);
        Assert.Equal(Png, result);
        Assert.Contains("https://cdn.jsdelivr.net/npm/%40alice/demo@1.2.3/fsw-plugin.json", PluginHttp.Requests);
    }

    [Fact]
    public async Task Npm_package_manifest_takes_precedence_over_embedded_metadata()
    {
        PluginHttp.Reply = url => url switch
        {
            "https://registry.npmjs.org/demo/latest" => Json("{\"version\":\"2.0.0\",\"fswPlugin\":{\"icon\":\"old.png\"}}"),
            "https://cdn.jsdelivr.net/npm/demo@2.0.0/fsw-plugin.json" => Json("{\"icon\":\"new.png\"}"),
            "https://cdn.jsdelivr.net/npm/demo@2.0.0/new.png" => Png,
            _ => null,
        };
        Assert.Equal(Png, await PluginMarketplace.GetIconAsync(new MarketplacePlugin { Source = "npm", PackageName = "demo" }, default));
    }

    [Fact]
    public async Task Invalid_image_bytes_are_rejected()
    {
        PluginHttp.Reply = url => url.Contains("git/trees") ? Json("{\"tree\":[]}")
            : url.EndsWith("fsw-plugin.json") ? Json("{\"icon\":\"icon.png\"}") : Json("<svg></svg>");
        Assert.Null(await PluginMarketplace.GetIconAsync(new MarketplacePlugin { Source = "github", FullName = "alice/demo" }, default));
    }

    [Theory]
    [InlineData("../secret.png")]
    [InlineData("https://localhost/icon.png")]
    [InlineData("%2e%2e/icon.png")]
    public async Task Unsafe_manifest_path_never_requests_image(string path)
    {
        PluginHttp.Requests.Clear();
        PluginHttp.Reply = url => url.Contains("git/trees") ? Json("{\"tree\":[]}") : Json("{\"icon\":\"" + path + "\"}");
        var result = await PluginMarketplace.GetIconAsync(new MarketplacePlugin { Source = "github", FullName = "alice/demo" }, default);
        Assert.Null(result);
        Assert.Equal(2, PluginHttp.Requests.Count);
    }

    [Fact]
    public void Risk_labels_cover_native_and_script_manifests()
    {
        using var native = JsonDocument.Parse("""{"runtime":"native","native":{"assembly":"plugin.dll","type":"Entry","method":"Invoke"}}""");
        using var script = JsonDocument.Parse("""{"runtime":"script","scripts":["hooks.js"]}""");
        using var embedded = JsonDocument.Parse("""{"fsw-plugin":{"scripts":["hooks.js"]}}""");
        using var upper = JsonDocument.Parse("""{"Runtime":"sandbox","Native":{"assembly":"plugin.dll","type":"Entry","method":"Invoke"}}""");
        using var safe = JsonDocument.Parse("""{"runtime":"sandbox"}""");
        Assert.Equal("高风险 · 原生代码", PluginMarketplace.ReadRisk(native.RootElement, false));
        Assert.Equal("需确认 · 扩展脚本", PluginMarketplace.ReadRisk(script.RootElement, false));
        Assert.Equal("需确认 · 扩展脚本", PluginMarketplace.ReadRisk(embedded.RootElement, true));
        Assert.Equal("高风险 · 原生代码", PluginMarketplace.ReadRisk(upper.RootElement, false));
        Assert.Equal(string.Empty, PluginMarketplace.ReadRisk(safe.RootElement, false));
    }
}
