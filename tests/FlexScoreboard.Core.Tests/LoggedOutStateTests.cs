using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Core.Tests;

public sealed class LoggedOutStateTests
{
    [Fact]
    public void Maimai_logged_out_state_has_no_sample_player_or_scores()
    {
        var state = WidgetStateFactory.CreateLoggedOut();

        Assert.True(state.IsLoggedOut);
        Assert.False(state.IsSampleData);
        Assert.Equal("未登录", state.PlayerName);
        Assert.Equal(0, state.Rating);
        Assert.Empty(state.Best15);
        Assert.Empty(state.Best35 ?? Array.Empty<ChartScore>());
        Assert.Empty(state.ApScores ?? Array.Empty<ChartScore>());
        Assert.Empty(state.FcScores ?? Array.Empty<ChartScore>());
        Assert.Empty(state.Recents ?? Array.Empty<PlayedChart>());
        Assert.Null(state.Profile);
        Assert.Equal(0, state.Best15Total);
        Assert.Equal(0, state.RecentsTotal);
    }

    [Fact]
    public void Chunithm_logged_out_state_has_no_sample_player_or_scores()
    {
        var state = ChuniWidgetStateFactory.CreateLoggedOut();

        Assert.True(state.IsLoggedOut);
        Assert.False(state.IsSampleData);
        Assert.Equal("未登录", state.PlayerName);
        Assert.Equal(0, state.Rating);
        Assert.Null(state.Profile);
        Assert.Empty(state.Best30 ?? Array.Empty<ChuniChartScore>());
        Assert.Empty(state.New20 ?? Array.Empty<ChuniChartScore>());
        Assert.Empty(state.Selections ?? Array.Empty<ChuniChartScore>());
        Assert.Empty(state.Recents ?? Array.Empty<ChuniPlayedChart>());
        Assert.Equal(0, state.AjCount + state.FcTotalCount + state.ScoresTotal);
    }

    [Fact]
    public void Logged_out_flag_survives_json_roundtrip_and_old_state_defaults_to_false()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var state = WidgetStateFactory.CreateLoggedOut();
        var json = JsonSerializer.Serialize(state, options);
        Assert.Contains("\"isLoggedOut\":true", json, StringComparison.Ordinal);
        var restored = JsonSerializer.Deserialize<B15WidgetState>(json, options);
        Assert.NotNull(restored);
        Assert.True(restored!.IsLoggedOut);
        Assert.Equal("未登录", restored.PlayerName);

        var legacyJson = json.Replace("\"isLoggedOut\":true,", string.Empty, StringComparison.Ordinal)
            .Replace(",\"isLoggedOut\":true", string.Empty, StringComparison.Ordinal);
        var legacy = JsonSerializer.Deserialize<B15WidgetState>(legacyJson, options);
        Assert.NotNull(legacy);
        Assert.False(legacy!.IsLoggedOut);
    }
}
