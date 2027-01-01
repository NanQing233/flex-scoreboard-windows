using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Core.Tests;

public class ChuniWidgetTests
{
    [Fact]
    public void SampleState_HasAllNineWidgetSections()
    {
        var state = ChuniWidgetStateFactory.CreateSample();

        Assert.True(state.IsSampleData);
        Assert.NotNull(state.Profile);
        Assert.Equal(8, state.Best30!.Count);
        Assert.Equal(8, state.New20!.Count);
        Assert.Equal(8, state.Selections!.Count);
        Assert.Equal(8, state.Recents!.Count);
        Assert.Equal(7, state.RatingTrend!.Count);
        Assert.NotEmpty(state.UploadHeatmap!);
        Assert.NotNull(state.FeaturedSongProgress);
        Assert.Equal(2, state.FeaturedSongProgress!.History.Count);
        Assert.True(state.FeaturedSongProgress.History[0].PlayedAt < state.FeaturedSongProgress.History[1].PlayedAt);
        Assert.Equal(30, state.Best30Total);
        Assert.Equal(20, state.New20Total);
        Assert.Equal(10, state.SelectionTotal);
        Assert.Equal(50, state.RecentsTotal);
        Assert.Equal(state.AjcCount + state.AjCount + state.FcOnlyCount, state.FcTotalCount);
    }

    [Fact]
    public void FromSnapshot_KeepsFullListsForAppPagesAndCounts()
    {
        var sample = ChuniWidgetStateFactory.CreateSample();
        var best30 = Enumerable.Range(1, 30)
            .Select(i => sample.Best30![0] with { SongId = 1000 + i, Title = $"Best {i}" })
            .ToList();
        var new20 = Enumerable.Range(1, 20)
            .Select(i => sample.New20![0] with { SongId = 2000 + i, Title = $"New {i}" })
            .ToList();
        var selections = Enumerable.Range(1, 10)
            .Select(i => sample.Selections![0] with { SongId = 3000 + i, Title = $"Sel {i}" })
            .ToList();
        var snapshot = new ChuniSnapshot(
            sample.Profile! with { Name = "真实中二" },
            best30,
            new20,
            selections,
            sample.Recents!,
            sample.RatingTrend!,
            sample.UploadHeatmap!,
            sample.FeaturedSongProgress,
            AjcCount: 12,
            AjCount: 9,
            FcOnlyCount: 5,
            FcTotalCount: 26,
            FullChainCount: 8,
            ScoresTotal: 88,
            Warnings: Array.Empty<string>(),
            FetchedAt: new DateTimeOffset(2026, 12, 19, 22, 0, 0, TimeSpan.FromHours(8)));

        var state = ChuniWidgetStateFactory.FromSnapshot(snapshot);

        Assert.False(state.IsSampleData);
        Assert.Equal("真实中二", state.PlayerName);
        Assert.Equal(30, state.Best30!.Count);
        Assert.Equal(20, state.New20!.Count);
        Assert.Equal(30, state.Best30Total);
        Assert.Equal(20, state.New20Total);
        Assert.Equal(10, state.SelectionTotal);
        Assert.Equal(10, state.Selections!.Count);
        Assert.Equal(12, state.AjcCount);
        Assert.Equal(26, state.FcTotalCount);
        Assert.Equal(88, state.ScoresTotal);
    }

    [Fact]
    public void WidgetState_JsonRoundTrip_PreservesChuniData()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        var state = ChuniWidgetStateFactory.CreateSample();

        var restored = JsonSerializer.Deserialize<ChuniWidgetState>(JsonSerializer.Serialize(state, options), options);

        Assert.NotNull(restored);
        Assert.True(restored!.IsSampleData);
        Assert.Equal("离线旅人", restored.PlayerName);
        Assert.Equal(state.Best30!.Count, restored.Best30!.Count);
        Assert.Equal(state.AjcCount, restored.AjcCount);
        Assert.NotNull(state.Best30Average);
        Assert.NotNull(state.New20Average);
        Assert.Equal(state.Best30Average!.Value, restored.Best30Average!.Value, 8);
        Assert.Equal(state.New20Average!.Value, restored.New20Average!.Value, 8);
        Assert.NotNull(restored.FeaturedSongProgress);
        Assert.Equal(state.FeaturedSongProgress!.History.Count, restored.FeaturedSongProgress!.History.Count);
    }
}
