using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Core.Services;
using FlexScoreboard.Widgets;

namespace FlexScoreboard.Core.Tests;

public class WidgetAuditRegressionTests
{
    private static IReadOnlyList<NativeScoreRule> ParseRules(string rulesJson)
    {
        var manifest = "{\"contributions\":{\"nativeScoreRules\":" + rulesJson + "}}";
        using var doc = JsonDocument.Parse(manifest);
        return NativeScoreRule.Parse(doc.RootElement);
    }

    private static ChartScore MaimaiScore(int id, double constant, double achievements, int dxRating, string level = "14+") =>
        new(id, $"S{id}", "A", ChartType.Dx, ChartDifficulty.Master, level, constant,
            achievements, 0, 0, dxRating, FcType.None, FsType.None);

    private static ChuniChartScore ChuniScore(int id, int score, double rating, double constant = 14.0, string level = "14+") =>
        new(id, $"C{id}", "", 3, "MASTER", level, constant, score, rating, 0, "", null, null, "", null);

    private static PlayerSnapshot Snapshot(
        IReadOnlyList<ChartScore> best15,
        IReadOnlyList<ChartScore> best35) => new(
        new PlayerProfile("真实测试", 1234, 123456789012345, 23, "里皆传", 25, "Class 25", 3, "测试称号", "avatar.png",
            new DateTimeOffset(2026, 12, 19, 9, 0, 0, TimeSpan.Zero)),
        best15,
        best35,
        Array.Empty<ChartScore>(),
        Array.Empty<ChartScore>(),
        Array.Empty<ChartScore>(),
        Array.Empty<PlayedChart>(),
        Array.Empty<string>(),
        new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.FromHours(8)));

    private static ChuniSnapshot ChuniSnapshot(
        IReadOnlyList<ChuniChartScore> best30,
        IReadOnlyList<ChuniChartScore> new20) => new(
        new ChuniPlayerProfile("中二测试", 50, 15.0, "normal", 1, 1, 1, 1, 1000, 0.5, 0, 0, 0, "t", 0, 0, null, DateTimeOffset.Now),
        best30,
        new20,
        Array.Empty<ChuniChartScore>(),
        Array.Empty<ChuniPlayedChart>(),
        Array.Empty<ChuniRatingTrendPoint>(),
        Array.Empty<UploadHeatmapDay>(),
        null,
        0, 0, 0, 0, 0, 0,
        Array.Empty<string>(),
        DateTimeOffset.Now);

    private static List<JsonElement> TextBlocks(JsonElement node)
    {
        var blocks = new List<JsonElement>();
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
                && type.GetString() == "TextBlock"
                && node.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            {
                blocks.Add(node);
            }
            foreach (var property in node.EnumerateObject()) blocks.AddRange(TextBlocks(property.Value));
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in node.EnumerateArray()) blocks.AddRange(TextBlocks(item));
        }
        return blocks;
    }

    private static List<JsonElement> Containers(JsonElement node)
    {
        var containers = new List<JsonElement>();
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
                && type.GetString() == "Container")
            {
                containers.Add(node);
            }
            foreach (var property in node.EnumerateObject()) containers.AddRange(Containers(property.Value));
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in node.EnumerateArray()) containers.AddRange(Containers(item));
        }
        return containers;
    }

    private static string? TextOf(JsonElement block) =>
        block.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;

    [Fact]
    public void Rows_beyond_eight_can_be_promoted_by_rules_and_reach_the_widget_in_page_order()
    {
        // Original order: 1..15 (falling DxRating). Under the rule, rating = constant * 20, so
        // rows 9..15 jump above 1..8. The old factory Take(8) made them invisible.
        var best15 = Enumerable.Range(1, 15)
            .Select(i => MaimaiScore(i, 10 + i * 0.1, 100.5, 1000 - i * 10))
            .ToList();
        var best35 = Enumerable.Range(101, 12)
            .Select(i => MaimaiScore(i, 10 + (i - 100) * 0.2, 100.5, 800 - (i - 100)))
            .ToList();
        var store = FlexScoreboardStore.CreateSample();
        store.ApplySnapshot(Snapshot(best15, best35));
        var state = WidgetStateFactory.FromStore(store);

        Assert.Equal(15, state.Best15.Count);
        Assert.Equal(12, state.Best35!.Count);
        Assert.Equal(1, state.Best15[0].SongId);
        Assert.Equal(best15.Sum(s => s.DxRating), state.Best15Total);
        Assert.Equal(best35.Sum(s => s.DxRating), state.Best35Total);

        var rules = ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingScale":0,"constantFactor":20}]""");
        var pageOrder15 = NativeScoreProjection.Sort(best15, "rating", rules).Select(s => s.SongId).ToList();
        var pageOrder35 = NativeScoreProjection.Sort(best35, "rating", rules).Select(s => s.SongId).ToList();
        var projected = WidgetProjection.Apply(state, rules);

        Assert.Equal(pageOrder15, projected.Best15.Select(s => s.SongId).ToList());
        Assert.Equal(pageOrder35, projected.Best35!.Select(s => s.SongId).ToList());
        Assert.Equal(15, projected.Best15.Count);
        Assert.Equal(12, projected.Best35!.Count);
        Assert.Equal(15, projected.Best15[0].SongId);
        Assert.Contains(projected.Best15.Take(7), s => s.SongId >= 9);
        Assert.Equal(230, projected.Best15[0].DxRating); // round(11.5 * 20)
        Assert.Equal(state.Best15Total, projected.Best15Total);
        Assert.Equal(state.Best35Total, projected.Best35Total);

        // The source state is untouched.
        Assert.Equal(1, state.Best15[0].SongId);
        Assert.Equal(990, state.Best15[0].DxRating);

        using var card = JsonDocument.Parse(B15WidgetCard.Build("medium", projected));
        var titles = TextBlocks(card.RootElement).Select(TextOf).Where(t => t is not null).ToList();
        Assert.Contains("01  S15", titles);
        Assert.Contains("02  S14", titles);
        Assert.Contains("03  S13", titles);
    }

    [Fact]
    public void Projection_ranks_by_unrounded_projected_rating_before_rounding_display_values()
    {
        // A -> 100.49, B -> 100.3; both display as 100. The page order is [A, B] (double),
        // while sorting the already-rounded display fields would tie and reverse them via the
        // achievements tie-breaker.
        var a = MaimaiScore(1, 10.049, 99, 300);
        var b = MaimaiScore(2, 10.03, 100, 290);
        var rule = ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingExpression":"constant * 10"}]""");
        var state = new B15WidgetState(false, "P", 590, 300, new[] { a, b }, DateTimeOffset.Now);

        var pageOrder = NativeScoreProjection.Sort(new[] { a, b }, "rating", rule).Select(s => s.SongId).ToList();
        var projected = WidgetProjection.Apply(state, rule);

        Assert.Equal(new[] { 1, 2 }, pageOrder);
        Assert.Equal(pageOrder, projected.Best15.Select(s => s.SongId).ToList());
        Assert.All(projected.Best15, score => Assert.Equal(100, score.DxRating));
        Assert.Equal(new[] { 1, 2 }, state.Best15.Select(s => s.SongId).ToList());

        using var card = JsonDocument.Parse(B15WidgetCard.Build("medium", projected));
        var titles = TextBlocks(card.RootElement).Select(TextOf).Where(t => t is not null).ToList();
        Assert.Contains("01  S1", titles);
        Assert.Contains("02  S2", titles);
    }

    [Fact]
    public void Chuni_official_averages_survive_projection_and_drive_best30_new20_titles()
    {
        var best30 = new[] { ChuniScore(1, 1010000, 15.0), ChuniScore(2, 1005000, 14.0) };
        var new20 = new[] { ChuniScore(3, 1000000, 14.0) };
        var state = ChuniWidgetStateFactory.FromSnapshot(ChuniSnapshot(best30, new20));
        var officialBest30 = ChuniRating.FrameAverage(best30, ChuniRating.BestFrame);
        var officialNew20 = ChuniRating.FrameAverage(new20, ChuniRating.NewFrame);

        Assert.Equal(officialBest30, state.Best30Average!.Value, 8);
        Assert.Equal(officialNew20, state.New20Average!.Value, 8);

        var rules = ParseRules("""[{"game":"chunithm","enabledSetting":"on","ratingScale":1.1}]""");
        var projected = WidgetProjection.Apply(state, rules);
        var pollutedBest30 = ChuniRating.FrameAverage(projected.Best30, ChuniRating.BestFrame);
        var pollutedNew20 = ChuniRating.FrameAverage(projected.New20, ChuniRating.NewFrame);

        Assert.Equal(16.5, projected.Best30![0].Rating, 6);
        Assert.Equal(15.4, projected.New20![0].Rating, 6);
        Assert.NotEqual(officialBest30, pollutedBest30, 6);
        Assert.Equal(officialBest30, projected.Best30Average!.Value, 8);
        Assert.Equal(officialNew20, projected.New20Average!.Value, 8);
        Assert.Equal(officialBest30, ChuniRating.FrameAverage(state.Best30, ChuniRating.BestFrame), 8);

        using var best30Card = JsonDocument.Parse(ChuniWidgetCards.BuildBest30("medium", projected));
        var best30Values = TextBlocks(best30Card.RootElement).Select(TextOf).ToList();
        Assert.Contains(officialBest30.ToString("0.00"), best30Values);
        Assert.DoesNotContain(pollutedBest30.ToString("0.00"), best30Values);

        using var new20Card = JsonDocument.Parse(ChuniWidgetCards.BuildNew20("medium", projected));
        var new20Values = TextBlocks(new20Card.RootElement).Select(TextOf).ToList();
        Assert.Contains(officialNew20.ToString("0.00"), new20Values);
        Assert.DoesNotContain(pollutedNew20.ToString("0.00"), new20Values);
    }

    [Fact]
    public void Level_and_original_rating_are_shared_with_full_scores_application()
    {
        var score = MaimaiScore(1, 13.7, 100.5, 300, level: "14+");
        var rules = ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingExpression":"level * 100 + rating"}]""");
        var level = NativeScoreProjection.ParseLevel(score.Level);

        Assert.Equal(14, level);
        Assert.Equal(13.5, NativeScoreProjection.ParseLevel("13.5"));
        Assert.Equal(0, NativeScoreProjection.ParseLevel(""));
        // This is the exact call FullScoresPage uses after parsing the row's level.
        Assert.Equal(1700, NativeScoreProjection.ApplyRules(300, score.Constant, score.Achievements, level, rules), 6);
        var projected = WidgetProjection.Apply(
            new B15WidgetState(false, "P", 300, 300, new[] { score }, DateTimeOffset.Now), rules);
        Assert.Equal(1700, projected.Best15[0].DxRating);
    }

    [Fact]
    public void Non_string_rating_expression_ignores_the_whole_rule()
    {
        Assert.Empty(ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingScale":0,"constantFactor":20,"ratingExpression":123}]"""));
        Assert.Empty(ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingExpression":null}]"""));
        Assert.Empty(ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingExpression":true}]"""));
        Assert.Empty(ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingExpression":{"value":"rating + 1"}}]"""));
        Assert.Empty(ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingExpression":[]}]"""));

        // A broken rule must not prevent a later valid rule from working.
        var valid = Assert.Single(ParseRules("""
            [
            {"game":"maimai","enabledSetting":"on","ratingScale":0,"constantFactor":20,"ratingExpression":123},
            {"game":"maimai","enabledSetting":"on","ratingExpression":"rating + 1"}
            ]
            """));
        Assert.Equal(301, valid.Apply(300, 13.7, 100.5, 14));
    }

    [Fact]
    public void TryCompile_validates_syntax_not_placeholder_evaluation_and_reports_errors()
    {
        Assert.True(NativeScoreExpression.TryCompile("rating / (score - 1) + 100", out var expression, out var error));
        Assert.Null(error);
        Assert.NotNull(expression);
        Assert.Equal(300d / 99.5d + 100d, expression!.Evaluate(300, 13.7, 100.5, 14), 6);
        Assert.Single(ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingExpression":"rating / (score - 1) + 100"}]"""));

        Assert.False(NativeScoreExpression.TryCompile("missingVariable + 1", out var invalid, out var badError));
        Assert.Null(invalid);
        Assert.NotNull(badError);
        Assert.Contains("missingVariable", badError!);
        Assert.False(NativeScoreExpression.TryCompile("bogus(1)", out _, out var badFunction));
        Assert.Contains("bogus", badFunction!);

        using var manifest = JsonDocument.Parse("""
            {"contributions":{"nativeScoreRules":[
                {"game":"maimai","enabledSetting":"on","ratingExpression":123},
                {"game":"maimai","enabledSetting":"on","ratingExpression":"foo + 1"},
                {"game":"maimai","enabledSetting":"on","ratingExpression":"rating + 1"}
            ]}}
            """);
        var diagnostics = new List<string>();
        var rules = NativeScoreRule.Parse(manifest.RootElement, diagnostics.Add);
        Assert.Single(rules);
        Assert.Equal(2, diagnostics.Count);
        Assert.Contains(diagnostics, message => message.Contains("nativeScoreRules[0]") && message.Contains("must be a string"));
        Assert.Contains(diagnostics, message => message.Contains("nativeScoreRules[1]") && message.Contains("foo"));
    }

    [Fact]
    public void Original_rating_is_the_chain_input_while_rating_is_the_current_value()
    {
        var score = MaimaiScore(1, 13.7, 100.5, 300);
        var reset = ParseRules("""
            [
            {"game":"maimai","enabledSetting":"on","ratingExpression":"rating + 10"},
            {"game":"maimai","enabledSetting":"on","ratingExpression":"originalRating"}
            ]
            """);
        var chained = ParseRules("""
            [
            {"game":"maimai","enabledSetting":"on","ratingExpression":"rating + 10"},
            {"game":"maimai","enabledSetting":"on","ratingExpression":"rating"}
            ]
            """);
        var originalChain = ParseRules("""
            [
            {"game":"maimai","enabledSetting":"on","ratingExpression":"originalRating + 10"},
            {"game":"maimai","enabledSetting":"on","ratingExpression":"originalRating"}
            ]
            """);
        var affineBeforeExpression = ParseRules("""
            [
            {"game":"maimai","enabledSetting":"on","ratingScale":2},
            {"game":"maimai","enabledSetting":"on","ratingExpression":"originalRating"}
            ]
            """);

        Assert.Equal(300, NativeScoreProjection.Rating(score, reset), 6);
        Assert.Equal(310, NativeScoreProjection.Rating(score, chained), 6);
        Assert.Equal(300, NativeScoreProjection.Rating(score, originalChain), 6);
        Assert.Equal(300, NativeScoreProjection.Rating(score, affineBeforeExpression), 6);
        Assert.Equal(300, NativeScoreProjection.ApplyRules(300, 13.7, 100.5, 14, reset), 6);
        Assert.Equal(300, reset[1].Apply(310, 13.7, 100.5, 14, originalRating: 300), 6);
        Assert.Equal(310, reset[1].Apply(310, 13.7, 100.5, 14), 6);
    }

    [Fact]
    public void Resolved_rule_colours_reach_widget_state_and_adapt_to_adaptive_card_semantics()
    {
        var score = MaimaiScore(1, 13.7, 100.5, 300);
        var state = new B15WidgetState(false, "P", 300, 300, new[] { score }, DateTimeOffset.Now);
        var rules = ParseRules("""[{"game":"maimai","enabledSetting":"on","ratingExpression":"rating + 10","ratingColor":"#00FF00","achievementColor":"#FF0000","ratingBackground":"#0000FF"}]""");
        var projected = WidgetProjection.Apply(state, rules);

        Assert.Equal(new NativeScoreStyle("#FF0000", "#00FF00", "#0000FF"), projected.ScoreStyle);
        Assert.Null(state.ScoreStyle);
        Assert.Equal("Attention", B15WidgetCard.AdaptiveColor("#FF0000"));
        Assert.Equal("Good", B15WidgetCard.AdaptiveColor("#00FF00"));
        Assert.Equal("accent", B15WidgetCard.AdaptiveBackgroundStyle("#0000FF"));

        using var card = JsonDocument.Parse(B15WidgetCard.Build("medium", projected));
        var blocks = TextBlocks(card.RootElement);
        var ratingBlock = Assert.Single(blocks, b => TextOf(b) == "+310");
        Assert.Equal("Good", ratingBlock.GetProperty("color").GetString());
        var scoreBlock = Assert.Single(blocks, b => TextOf(b) == "100.50%");
        Assert.Equal("Attention", scoreBlock.GetProperty("color").GetString());
        var difficultyBlock = Assert.Single(blocks, b => TextOf(b) == "MAS 14+");
        Assert.Equal("Accent", difficultyBlock.GetProperty("color").GetString());
        var background = Assert.Single(Containers(card.RootElement), c =>
            c.TryGetProperty("items", out var items)
            && TextBlocks(items).Any(b => TextOf(b) == "+310"));
        Assert.Equal("accent", background.GetProperty("style").GetString());

        // Rows without cached metrics never receive plugin colours or backgrounds.
        var unavailable = score with { MetricsAvailable = false };
        var unavailableState = projected with { Best15 = new[] { unavailable } };
        using var plainCard = JsonDocument.Parse(B15WidgetCard.Build("medium", unavailableState));
        var plainBlocks = TextBlocks(plainCard.RootElement);
        var plainRating = Assert.Single(plainBlocks, b => TextOf(b) == "—"
            && b.TryGetProperty("color", out var color) && color.GetString() == "Accent");
        Assert.Equal("Accent", plainRating.GetProperty("color").GetString());
        Assert.DoesNotContain(Containers(plainCard.RootElement), c => c.TryGetProperty("style", out var s) && s.GetString() == "accent");
    }

    [Fact]
    public void Chuni_widget_rows_apply_colour_style_from_projected_state()
    {
        var chart = ChuniScore(1, 1010000, 15.0);
        var state = new ChuniWidgetState(false, "P", 15, DateTimeOffset.Now, Best30: new[] { chart });
        var rules = ParseRules("""[{"game":"chunithm","enabledSetting":"on","ratingExpression":"rating + 1","ratingColor":"#0000FF","achievementColor":"#00FF00","ratingBackground":"#FF0000"}]""");
        var projected = WidgetProjection.Apply(state, rules);

        Assert.Equal(new NativeScoreStyle("#00FF00", "#0000FF", "#FF0000"), projected.ScoreStyle);
        using var card = JsonDocument.Parse(ChuniWidgetCards.BuildBest30("medium", projected));
        var blocks = TextBlocks(card.RootElement);
        var ratingBlock = Assert.Single(blocks, b => TextOf(b) == "16.00");
        Assert.Equal("Accent", ratingBlock.GetProperty("color").GetString());
        var scoreBlock = Assert.Single(blocks, b => (TextOf(b) ?? "").Contains("1,010,000"));
        Assert.Equal("Good", scoreBlock.GetProperty("color").GetString());
        var background = Assert.Single(Containers(card.RootElement), c =>
            c.TryGetProperty("items", out var items)
            && TextBlocks(items).Any(b => TextOf(b) == "16.00"));
        Assert.Equal("attention", background.GetProperty("style").GetString());
    }

    [Fact]
    public void Widget_state_json_round_trip_keeps_official_averages_and_resolved_style()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        var score = MaimaiScore(1, 13.7, 100.5, 300);
        var style = new NativeScoreStyle("#FF0000", "#00FF00", "#0000FF");
        var mai = new B15WidgetState(false, "P", 300, 300, new[] { score }, DateTimeOffset.Now, ScoreStyle: style);
        var maiRestored = JsonSerializer.Deserialize<B15WidgetState>(JsonSerializer.Serialize(mai, options), options);
        Assert.NotNull(maiRestored);
        Assert.Equal(style, maiRestored!.ScoreStyle);

        var chart = ChuniScore(1, 1010000, 15.0);
        var chuni = new ChuniWidgetState(false, "P", 15, DateTimeOffset.Now, Best30: new[] { chart },
            Best30Average: 0.5, New20Average: 0.7, ScoreStyle: style);
        var chuniRestored = JsonSerializer.Deserialize<ChuniWidgetState>(JsonSerializer.Serialize(chuni, options), options);
        Assert.NotNull(chuniRestored);
        Assert.Equal(0.5, chuniRestored!.Best30Average!.Value, 8);
        Assert.Equal(0.7, chuniRestored.New20Average!.Value, 8);
        Assert.Equal(style, chuniRestored.ScoreStyle);
    }
}
