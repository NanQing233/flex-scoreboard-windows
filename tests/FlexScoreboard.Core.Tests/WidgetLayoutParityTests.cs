using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;
using FlexScoreboard.Widgets;

namespace FlexScoreboard.Core.Tests;

public class WidgetLayoutParityTests
{
    private static readonly B15WidgetState Maimai = WidgetStateFactory.FromStore(FlexScoreboardStore.CreateSample());
    private static readonly ChuniWidgetState Chuni = ChuniWidgetStateFactory.CreateSample();
    private static readonly string[] Sizes = ["small", "medium", "large"];

    private static JsonDocument Parse(string json) => JsonDocument.Parse(json);

    private static string HeaderTitle(JsonDocument card) =>
        card.RootElement.GetProperty("body")[0].GetProperty("columns")[0].GetProperty("items")[0].GetProperty("text").GetString()!;

    private static int[] Grid(JsonDocument card, int skip, int count)
    {
        var body = card.RootElement.GetProperty("body");
        var result = new int[count];
        for (var i = 0; i < count; i++)
        {
            var item = body[skip + i];
            Assert.Equal("ColumnSet", item.GetProperty("type").GetString());
            result[i] = item.GetProperty("columns").GetArrayLength();
        }
        return result;
    }

    private static string Footer(JsonDocument card)
    {
        var body = card.RootElement.GetProperty("body");
        var last = body[body.GetArrayLength() - 1];
        Assert.Equal("TextBlock", last.GetProperty("type").GetString());
        return last.GetProperty("text").GetString()!;
    }

    [Fact]
    public void Profile_and_overview_use_the_same_titles_and_grid_for_both_games()
    {
        foreach (var size in Sizes)
        {
            using var maimaiProfile = Parse(WidgetCards.BuildProfile(size, Maimai));
            using var chuniProfile = Parse(ChuniWidgetCards.BuildProfile(size, Chuni));
            Assert.Equal("PLAYER", HeaderTitle(maimaiProfile));
            Assert.Equal("PLAYER", HeaderTitle(chuniProfile));
            var expectedProfileGrid = size == "small" ? new[] { 3 } : new[] { 3, 3 };
            Assert.Equal(expectedProfileGrid, Grid(maimaiProfile, 2, expectedProfileGrid.Length));
            Assert.Equal(expectedProfileGrid, Grid(chuniProfile, 2, expectedProfileGrid.Length));
            Assert.Contains("· 玩家名片 · ", Footer(maimaiProfile));
            Assert.Contains("· 玩家名片 · ", Footer(chuniProfile));

            using var maimaiOverview = Parse(WidgetCards.BuildOverview(size, Maimai));
            using var chuniOverview = Parse(ChuniWidgetCards.BuildOverview(size, Chuni));
            Assert.Equal("OVERVIEW", HeaderTitle(maimaiOverview));
            Assert.Equal("OVERVIEW", HeaderTitle(chuniOverview));
            Assert.Equal(new[] { 3, 4 }, Grid(maimaiOverview, 1, 2));
            Assert.Equal(new[] { 3, 4 }, Grid(chuniOverview, 1, 2));
            Assert.EndsWith("· 概览", Footer(maimaiOverview));
            Assert.EndsWith("· 概览", Footer(chuniOverview));
        }
    }

    [Fact]
    public void Paired_cards_use_matching_header_titles_and_footer_shape()
    {
        var pairs = new (string Name, Func<string, string> Maimai, Func<string, string> Chuni, bool SameTitle)[]
        {
            ("profile", s => WidgetCards.BuildProfile(s, Maimai), s => ChuniWidgetCards.BuildProfile(s, Chuni), true),
            ("overview", s => WidgetCards.BuildOverview(s, Maimai), s => ChuniWidgetCards.BuildOverview(s, Chuni), true),
            ("all scores", s => WidgetCards.BuildAllScores(s, Maimai), s => ChuniWidgetCards.BuildAllScores(s, Chuni), true),
            ("selection", s => WidgetCards.BuildSelection(s, Maimai), s => ChuniWidgetCards.BuildSelection(s, Chuni), true),
            ("trend", s => WidgetCards.BuildTrend(s, Maimai), s => ChuniWidgetCards.BuildTrend(s, Chuni), true),
            ("heatmap", s => WidgetCards.BuildHeatmap(s, Maimai), s => ChuniWidgetCards.BuildHeatmap(s, Chuni), true),
            ("song", s => WidgetCards.BuildSong(s, Maimai), s => ChuniWidgetCards.BuildSong(s, Chuni), true),
            ("collections", s => WidgetCards.BuildCollections(s, Maimai), s => ChuniWidgetCards.BuildCollections(s, Chuni), true),
            ("fc", s => WidgetCards.BuildFc(s, Maimai), s => ChuniWidgetCards.BuildFc(s, Chuni), true),
            ("ap/aj", s => WidgetCards.BuildAp(s, Maimai), s => ChuniWidgetCards.BuildAj(s, Chuni), false),
            ("ap-fc/aj-fc", s => WidgetCards.BuildApFc(s, Maimai), s => ChuniWidgetCards.BuildAjFc(s, Chuni), false),
        };

        foreach (var size in Sizes)
        {
            foreach (var pair in pairs)
            {
                using var m = Parse(pair.Maimai(size));
                using var c = Parse(pair.Chuni(size));
                if (pair.SameTitle) Assert.Equal(HeaderTitle(m), HeaderTitle(c));
                Assert.False(string.IsNullOrWhiteSpace(HeaderTitle(m)));
                Assert.False(string.IsNullOrWhiteSpace(HeaderTitle(c)));
                Assert.StartsWith("离线旅人", Footer(m));
                Assert.StartsWith("离线旅人", Footer(c));
            }
        }
    }

    [Fact]
    public void Achievement_cards_use_the_same_three_and_four_column_stats_rows()
    {
        foreach (var size in Sizes)
        {
            using var mAp = Parse(WidgetCards.BuildAp(size, Maimai));
            using var cAj = Parse(ChuniWidgetCards.BuildAj(size, Chuni));
            Assert.Equal(new[] { 3 }, Grid(mAp, 1, 1));
            Assert.Equal(new[] { 3 }, Grid(cAj, 1, 1));

            using var mApFc = Parse(WidgetCards.BuildApFc(size, Maimai));
            using var cAjFc = Parse(ChuniWidgetCards.BuildAjFc(size, Chuni));
            Assert.Equal(new[] { 4 }, Grid(mApFc, 1, 1));
            Assert.Equal(new[] { 4 }, Grid(cAjFc, 1, 1));

            using var mFc = Parse(WidgetCards.BuildFc(size, Maimai));
            using var cFc = Parse(ChuniWidgetCards.BuildFc(size, Chuni));
            Assert.Equal(new[] { 3 }, Grid(mFc, 1, 1));
            Assert.Equal(new[] { 3 }, Grid(cFc, 1, 1));
        }
    }

    [Fact]
    public void Best_list_cards_share_row_shape_full_footer_and_parallel_subtitles()
    {
        foreach (var size in Sizes)
        {
            using var b15 = Parse(B15WidgetCard.Build(size, Maimai));
            using var b35 = Parse(WidgetCards.BuildB35(size, Maimai));
            using var b30 = Parse(ChuniWidgetCards.BuildBest30(size, Chuni));
            using var n20 = Parse(ChuniWidgetCards.BuildNew20(size, Chuni));

            Assert.Equal("BEST 15", HeaderTitle(b15));
            Assert.Equal("BEST 35", HeaderTitle(b35));
            Assert.Equal("BEST 30", HeaderTitle(b30));
            Assert.Equal("NEW 20", HeaderTitle(n20));
            if (size != "small")
            {
                Assert.Contains("当前版本 DX Rating", b15.RootElement.GetRawText());
                Assert.Contains("旧版本 DX Rating", b35.RootElement.GetRawText());
                Assert.Contains("旧版本平均 Rating", b30.RootElement.GetRawText());
                Assert.Contains("当前版本平均 Rating", n20.RootElement.GetRawText());
            }

            Assert.Equal("离线旅人", Footer(b15));
            Assert.Equal("离线旅人", Footer(b35));
            Assert.Equal("离线旅人", Footer(b30));
            Assert.Equal("离线旅人", Footer(n20));

            var rows = size == "small" ? 1 : size == "medium" ? 3 : 7;
            Assert.Equal(rows + 2, b15.RootElement.GetProperty("body").GetArrayLength());
            Assert.Equal(rows + 2, b30.RootElement.GetProperty("body").GetArrayLength());
            Assert.Equal(rows + 2, b35.RootElement.GetProperty("body").GetArrayLength());
            Assert.Equal(rows + 2, n20.RootElement.GetProperty("body").GetArrayLength());
            Assert.Equal(Grid(b15, 1, rows), Grid(b30, 1, rows));
            Assert.Equal(Grid(b35, 1, rows), Grid(n20, 1, rows));
        }
    }

    [Fact]
    public void Chuni_overview_shows_frame_averages_not_list_counts()
    {
        using var overview = Parse(ChuniWidgetCards.BuildOverview("large", Chuni));
        var firstRow = overview.RootElement.GetProperty("body")[1].GetProperty("columns");
        string Value(int index) => firstRow[index].GetProperty("items")[0].GetProperty("text").GetString()!;

        Assert.Equal(Chuni.Best30Average!.Value.ToString("0.00"), Value(0));
        Assert.Equal(Chuni.New20Average!.Value.ToString("0.00"), Value(1));
        Assert.Equal(Chuni.ScoresTotal.ToString(), Value(2));
        Assert.NotEqual(Chuni.Best30Total.ToString(), Value(0));
        Assert.NotEqual(Chuni.New20Total.ToString(), Value(1));
    }
}
