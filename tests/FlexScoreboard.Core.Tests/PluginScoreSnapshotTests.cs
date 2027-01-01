using System.Text.Json;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Core.Tests;

public class PluginScoreSnapshotTests
{
    [Fact]
    public void Pages_preserve_raw_fields_and_reject_stale_account_or_revision()
    {
        using var input = JsonDocument.Parse("[{\"lxns\":{\"id\":1,\"dx_rating\":338.68,\"extra\":{\"notes\":4}}},{\"lxns\":{\"id\":2}}]");
        var store = FlexScoreboardStore.CreateSample();
        var snapshot = new PluginScoreSnapshot("maimai", "account-a", store.SnapshotVersion, input.RootElement.EnumerateArray());
        var first = JsonSerializer.SerializeToElement(snapshot.Page("account-a", store.SnapshotVersion, "maimai", snapshot.Token, 0, 1));
        Assert.Equal(2, first.GetProperty("total").GetInt32());
        Assert.Equal(1, first.GetProperty("nextOffset").GetInt32());
        var raw = first.GetProperty("items")[0].GetProperty("lxns");
        Assert.Equal(338.68, raw.GetProperty("dx_rating").GetDouble());
        Assert.Equal(4, raw.GetProperty("extra").GetProperty("notes").GetInt32());
        var last = JsonSerializer.SerializeToElement(snapshot.Page("account-a", store.SnapshotVersion, "maimai", snapshot.Token, 1, 1));
        Assert.Equal(2, last.GetProperty("items")[0].GetProperty("lxns").GetProperty("id").GetInt32());
        Assert.Equal(JsonValueKind.Null, last.GetProperty("nextOffset").ValueKind);
        var invalidAccount = Assert.Throws<InvalidOperationException>(() => snapshot.Page("account-b", store.SnapshotVersion, "maimai", snapshot.Token, 0, 1));
        Assert.Contains("账号已切换", invalidAccount.Message);
        var wrongGame = Assert.Throws<InvalidOperationException>(() => snapshot.Page("account-a", store.SnapshotVersion, "chunithm", snapshot.Token, 0, 1));
        Assert.Contains("chunithm", wrongGame.Message);
        Assert.Contains("maimai", wrongGame.Message);
        store.Clear();
        var resynced = Assert.Throws<InvalidOperationException>(() => snapshot.Page("account-a", store.SnapshotVersion, "maimai", snapshot.Token, 0, 1));
        Assert.Contains("重新同步", resynced.Message);
        var badToken = Assert.Throws<InvalidOperationException>(() => snapshot.Page("account-a", snapshot.Version, "maimai", "old", 0, 1));
        Assert.Contains("snapshot 标识", badToken.Message);
        var badOffset = Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.Page("account-a", snapshot.Version, "maimai", snapshot.Token, -1, 1));
        Assert.Contains("offset", badOffset.Message);
        Assert.Contains("非负整数", badOffset.Message);
        var badLimit = Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.Page("account-a", snapshot.Version, "maimai", snapshot.Token, 0, 301));
        Assert.Contains("limit", badLimit.Message);
        Assert.Contains("1 到 300", badLimit.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.Page("account-a", snapshot.Version, "maimai", snapshot.Token, 0, 0));
    }

    [Theory]
    [InlineData("https://plugin.local/page.html", true)]
    [InlineData("http://plugin.local/page.html", false)]
    [InlineData("https://plugin.local.evil.test/", false)]
    [InlineData("https://plugin.local:444/", false)]
    [InlineData("https://user@plugin.local/", false)]
    [InlineData("https://example.com/", false)]
    public void Only_plugin_origin_can_access_bridge(string source, bool trusted)
        => Assert.Equal(trusted, PluginScoreSnapshot.IsTrustedOrigin(source));
}
