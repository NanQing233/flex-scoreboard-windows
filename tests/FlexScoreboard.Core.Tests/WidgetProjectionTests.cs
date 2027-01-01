using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Widgets;

public class WidgetProjectionTests
{
    [Fact]
    public void Native_rules_project_widget_score_lists_without_mutating_official_sources()
    {
        var rule = Assert.Single(NativeScoreRule.Parse(System.Text.Json.JsonDocument.Parse("""
            {"contributions":{"nativeScoreRules":[{"game":"maimai","enabledSetting":"on","ratingScale":0,"scoreFactor":0.1,"ratingBackground":"#112233"}]}}
            """).RootElement));
        var a = new ChartScore(1, "A", "artist", ChartType.Dx, ChartDifficulty.Master, "13", 13, 99, 0, 0, 300, FcType.None, FsType.None);
        var b = a with { SongId = 2, Achievements = 100.5, DxRating = 200 };
        var state = new B15WidgetState(false, "P", 500, 500, new[] { a, b }, DateTimeOffset.Now);

        var projected = WidgetProjection.Apply(state, new[] { rule });

        Assert.Equal(new[] { 2, 1 }, projected.Best15.Select(s => s.SongId));
        Assert.Equal(300, state.Best15[0].DxRating);
        Assert.Equal(10, projected.Best15.Single(s => s.SongId == 1).DxRating);
        Assert.Equal(10, projected.Best15.Single(s => s.SongId == 2).DxRating);
        Assert.Equal(500, projected.Best15Total);
    }

    [Fact]
    public void Chuni_projection_preserves_order_fields_and_nested_history()
    {
        var rule = Assert.Single(NativeScoreRule.Parse(System.Text.Json.JsonDocument.Parse("""
            {"contributions":{"nativeScoreRules":[{"game":"chunithm","enabledSetting":"on","ratingScale":1.1,"ratingColor":"#ABCDEF"}]}}
            """).RootElement));
        var chart = new ChuniChartScore(1, "A", "", 3, "MASTER", "14", 14, 1000000, 15, 0, "", null, null, "", null);
        var state = new ChuniWidgetState(false, "P", 40, DateTimeOffset.Now,
            Best30: new[] { chart }, Recents: new[] { new ChuniPlayedChart(chart, DateTimeOffset.Now) });

        var projected = WidgetProjection.Apply(state, new[] { rule });

        Assert.Equal(16.5, projected.Best30![0].Rating, 5);
        Assert.Equal(16.5, projected.Recents![0].Chart.Rating, 5);
        Assert.Equal(15, state.Best30![0].Rating, 5);
    }
}
