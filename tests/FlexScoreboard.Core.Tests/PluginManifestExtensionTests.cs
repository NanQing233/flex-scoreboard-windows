using System.Text.Json;
using FlexScoreboard.Plugins;

public sealed class PluginManifestExtensionTests
{
    [Fact]
    public void PackageManifestConversionPreservesNativeScoreRules()
    {
        const string json = """
            {"id":"example", "contributions": {"nativeScoreRules": [
              {"game":"maimai", "enabledSetting":"custom", "ratingScale":1.2}
            ]}}
            """;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var manifest = JsonSerializer.Deserialize<PluginManifest>(json, options)!;
        var converted = JsonSerializer.Serialize(manifest, options);
        using var document = JsonDocument.Parse(converted);
        var rule = document.RootElement.GetProperty("contributions")
            .GetProperty("nativeScoreRules")[0];
        Assert.Equal("maimai", rule.GetProperty("game").GetString());
        Assert.Equal(1.2, rule.GetProperty("ratingScale").GetDouble());
    }
}
