using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Core.Tests;

public class FlexScoreboardStoreTests
{
    private static ChartScore Score(int id, ChartType type, int rating, bool detailed = true) => new(
        id,
        $"Song {id}",
        "Artist",
        type,
        ChartDifficulty.Master,
        "14+",
        14.7,
        detailed ? 100.5 : 0,
        detailed ? 2000 : 0,
        detailed ? 4 : 0,
        rating,
        FcType.FcPlus,
        FsType.Fs,
        $"https://assets2.lxns.net/maimai/jacket/{id}.png",
        detailed);

    private static PlayerSnapshot Snapshot() => new(
        new PlayerProfile("真实测试", 1234, 123456789012345, 23, "里皆传", 25, "Class 25", 3, "测试称号", "avatar.png",
            new DateTimeOffset(2026, 12, 19, 9, 0, 0, TimeSpan.Zero), "https://assets2.lxns.net/maimai/icon/1.png"),
        new[] { Score(1, ChartType.Dx, 700) },
        new[] { Score(2, ChartType.Standard, 534) },
        new[] { Score(1, ChartType.Dx, 700) },
        new[] { Score(1, ChartType.Dx, 700), Score(3, ChartType.Standard, 0, detailed: false) },
        new[] { Score(1, ChartType.Dx, 700), Score(2, ChartType.Standard, 534), Score(3, ChartType.Standard, 0, detailed: false) },
        Array.Empty<PlayedChart>(),
        new[] { "Recent 缓存不可用" },
        new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.FromHours(8)));

    [Fact]
    public void StartsAsSample_ThenSwitchesToRealSnapshot_WithoutLosingPreferences()
    {
        var store = FlexScoreboardStore.CreateSample();
        Assert.True(store.IsSampleData);
        Assert.Equal("本地示例数据", store.DataSourceLabel);
        Assert.Equal(14732, store.TotalRating);
        store.Settings.RecentCount = 5;

        store.ApplySnapshot(Snapshot());

        Assert.False(store.IsSampleData);
        Assert.Equal("真实测试", store.Player.Name);
        Assert.Equal("https://assets2.lxns.net/maimai/icon/1.png", store.Player.AvatarUrl);
        Assert.Equal(700, store.Best15Total);
        Assert.Equal(534, store.Best35Total);
        Assert.Equal(1234, store.TotalRating);
        Assert.Single(store.AllPerfectScores);
        Assert.Equal(2, store.FullComboScores.Count);
        Assert.Equal(3, store.AllScores.Count);
        Assert.Empty(store.Recents);
        Assert.Equal(new[] { "Recent 缓存不可用" }, store.Warnings);
        Assert.Equal(5, store.Settings.RecentCount);
        Assert.Equal("落雪开发者 API · 玩家 123456789012345", store.DataSourceLabel);

        store.ResetToSample();
        Assert.True(store.IsSampleData);
        Assert.Equal(14732, store.TotalRating);
        Assert.Equal(5, store.Settings.RecentCount);
        Assert.Empty(store.Warnings);
    }

    [Fact]
    public void SnapshotWithoutSearchScores_FallsBackToUnionOfDetailedLists()
    {
        var baseSnapshot = Snapshot();
        var snapshot = baseSnapshot with { SearchScores = Array.Empty<ChartScore>() };
        var store = FlexScoreboardStore.CreateSample();

        store.ApplySnapshot(snapshot);

        Assert.Equal(2, store.AllScores.Count);
        Assert.Contains(store.AllScores, s => s.SongId == 1);
        Assert.Contains(store.AllScores, s => s.SongId == 2);
        Assert.DoesNotContain(store.AllScores, s => s.SongId == 3);
    }

    [Fact]
    public void RealSnapshot_SearchFindsSimplifiedFcChart_WithMetricsUnavailable()
    {
        var store = FlexScoreboardStore.CreateSample();
        store.ApplySnapshot(Snapshot());

        var result = store.Search(new ScoreQuery(Keyword: "Song 3", FcFilter: ScoreFcFilter.FullCombo));

        var item = Assert.Single(result);
        Assert.False(item.MetricsAvailable);
        Assert.True(item.IsFullCombo);
        Assert.NotNull(item.CoverUrl);
    }

    [Fact]
    public void Snapshot_JsonRoundTrip_PreservesRealDataFields()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        var snapshot = Snapshot();

        var json = JsonSerializer.Serialize(snapshot, options);
        var restored = JsonSerializer.Deserialize<PlayerSnapshot>(json, options);

        Assert.NotNull(restored);
        Assert.Equal("真实测试", restored!.Player.Name);
        Assert.Equal("https://assets2.lxns.net/maimai/icon/1.png", restored.Player.AvatarUrl);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/1.png", restored.Best15[0].CoverUrl);
        Assert.True(restored.Best15[0].MetricsAvailable);
        var simplified = Assert.Single(restored.SearchScores, s => s.SongId == 3);
        Assert.False(simplified.MetricsAvailable);
        Assert.Equal(FcType.FcPlus, simplified.Fc);
    }

    [Fact]
    public void ChartType_Utage_IsDisplayableAndDoesNotBreakSearch()
    {
        var utage = Score(99, ChartType.Utage, 0, detailed: false);
        var results = ScoreSearchService.Filter(new[] { utage }, new ScoreQuery(Keyword: "宴会"));

        Assert.Equal("宴会", ChartType.Utage.ToDisplayName());
        Assert.Single(results);
    }

    [Fact]
    public void WidgetState_JsonRoundTrip_PreservesRealB15AndMode()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        var state = new B15WidgetState(
            false,
            "真实测试",
            1234,
            700,
            new[] { Score(1, ChartType.Dx, 700) },
            new DateTimeOffset(2026, 12, 19, 18, 30, 0, TimeSpan.FromHours(8)));

        var restored = JsonSerializer.Deserialize<B15WidgetState>(JsonSerializer.Serialize(state, options), options);

        Assert.NotNull(restored);
        Assert.False(restored!.IsSampleData);
        Assert.Equal("真实测试", restored.PlayerName);
        Assert.Equal(700, restored.Best15Total);
        var score = Assert.Single(restored.Best15);
        Assert.Equal(1, score.SongId);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/1.png", score.CoverUrl);
        Assert.True(score.MetricsAvailable);
    }

    [Fact]
    public void SampleStore_HasCoherentWidgetExtras_AndFactoryMapsThem()
    {
        var store = FlexScoreboardStore.CreateSample();
        var fixedTime = new DateTimeOffset(2026, 12, 19, 19, 30, 0, TimeSpan.FromHours(8));

        Assert.NotEmpty(store.DxSelections);
        Assert.NotEmpty(store.StandardSelections);
        Assert.Equal(7, store.RatingTrend.Count);
        Assert.NotEmpty(store.UploadHeatmap);
        Assert.NotNull(store.FeaturedSongProgress);

        var state = WidgetStateFactory.FromStore(store, fixedTime);
        Assert.True(state.IsSampleData);
        Assert.Equal(fixedTime, state.UpdatedAt);
        Assert.Equal("离线旅人", state.PlayerName);
        Assert.Equal(store.TotalRating, state.Rating);
        // Complete lists are kept for plugin projection and widget pagination; the cards take
        // only the rows their page can show.
        Assert.Equal(store.Best15.Count, state.Best15.Count);
        Assert.Equal(store.Best35.Count, state.Best35!.Count);
        Assert.True(state.Best15.Count > 8);
        Assert.True(state.Best35!.Count > 8);
        Assert.Equal(store.Best35Total, state.Best35Total);
        Assert.Equal(store.AllPerfectScores.Count, state.ApCount);
        Assert.Equal(store.FullComboScores.Count, state.FcCount);
        Assert.Equal(store.Recents.Count, state.RecentsTotal);
        Assert.Equal(store.Recents.Count, state.Recents!.Count);
        Assert.Equal(state.ApCount, state.ApPlusCount + state.ApExactCount);
        Assert.NotNull(state.Profile);
        Assert.Equal("真皆传", state.Profile!.CourseRankName);
        Assert.Equal(store.RatingTrend.Count, state.RatingTrend!.Count);
        Assert.Equal(store.UploadHeatmap.Count, state.UploadHeatmap!.Count);
        Assert.Equal(2, state.FeaturedSongProgress!.History.Count);
        Assert.True(state.FeaturedSongProgress.History[0].PlayedAt < state.FeaturedSongProgress.History[1].PlayedAt);
    }

    [Fact]
    public void SnapshotExtras_AreStored_AndMappedIntoWidgetState()
    {
        var baseSnapshot = Snapshot();
        var trend = new[]
        {
            new RatingTrendPoint("2026-12-17", 1200, 500, 700),
            new RatingTrendPoint("2026-12-18", 1234, 534, 700),
        };
        var heatmap = new[] { new UploadHeatmapDay("2026-12-18", 3) };
        var progress = new SongProgress(Score(1, ChartType.Dx, 700), new[] { new PlayedChart(Score(1, ChartType.Dx, 690), baseSnapshot.FetchedAt.AddDays(-1)) });
        var snapshot = baseSnapshot with
        {
            DxSelections = new[] { Score(1, ChartType.Dx, 700) },
            StandardSelections = new[] { Score(2, ChartType.Standard, 534) },
            RatingTrend = trend,
            UploadHeatmap = heatmap,
            FeaturedSongProgress = progress,
        };

        var store = FlexScoreboardStore.CreateSample();
        store.ApplySnapshot(snapshot);
        var state = WidgetStateFactory.FromStore(store, baseSnapshot.FetchedAt);

        Assert.Single(store.DxSelections);
        Assert.Single(store.StandardSelections);
        Assert.Equal(2, store.RatingTrend.Count);
        Assert.Single(store.UploadHeatmap);
        Assert.NotNull(store.FeaturedSongProgress);
        Assert.False(state.IsSampleData);
        Assert.Equal("真实测试", state.Profile!.Name);
        Assert.Equal(1, state.ApCount);
        Assert.Equal(2, state.FcCount);
        Assert.Equal(2, state.RatingTrend!.Count);
        Assert.Single(state.UploadHeatmap!);
        Assert.NotNull(state.FeaturedSongProgress);
        Assert.Equal(1, state.FeaturedSongProgress!.Chart.SongId);
        Assert.Single(state.FeaturedSongProgress.History);

        store.ResetToSample();
        Assert.NotEmpty(store.RatingTrend);
        Assert.NotNull(store.FeaturedSongProgress);
    }
}
