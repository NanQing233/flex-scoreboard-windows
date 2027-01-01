using System.Text.Json;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Core.Tests;

public class NativeScoreRuleTests
{
    private static IReadOnlyList<NativeScoreRule> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return NativeScoreRule.Parse(doc.RootElement);
    }

    [Fact]
    public void CalculatesFromRealInputsAndHonoursThresholds()
    {
        var rules = Parse("""{"contributions":{"nativeScoreRules":[{"game":"maimai","enabledSetting":"active","ratingScale":0,"constantFactor":20,"scoreFactor":0.1,"minScore":100,"ratingColor":"#112233"}]}}""");
        var rule = Assert.Single(rules);
        Assert.Equal(284.05, rule.Apply(300, 13.7, 100.5), 5);
        Assert.Equal(300, rule.Apply(300, 13.7, 99));
        Assert.Equal(300, rule.Apply(300, 13.7, null));
        Assert.Equal("#112233", rule.RatingColor);
    }

    [Fact]
    public void AcceptsChuniInputAndRejectsInvalidRulesIndependently()
    {
        var rules = Parse("""{"contributions":{"nativeScoreRules":[{"game":"chunithm","enabledSetting":"on","ratingScale":0,"scoreFactor":0.00001},{"game":"maimai","enabledSetting":"on","ratingColor":"red"},{"game":"maimai","enabledSetting":"on","ratingScale":100}]}}""");
        Assert.Equal(10.1, Assert.Single(rules).Apply(15, 14, 1010000), 5);
        Assert.Empty(Parse("""{"contributions":{}}"""));
    }

    [Fact]
    public void BoundedResultsAndImpossibleIntervals()
    {
        Assert.Empty(Parse("""{"contributions":{"nativeScoreRules":[{"game":"maimai","enabledSetting":"on","minScore":2,"maxScore":1}]}}"""));
        var rule = Assert.Single(Parse("""{"contributions":{"nativeScoreRules":[{"game":"maimai","enabledSetting":"on","ratingOffset":-10000}]}}"""));
        Assert.Equal(0, rule.Apply(10, 0, 100));
    }

    [Fact]
    public void MaimaiProjectionChangesOrderWithoutChangingOriginalAndRestoresWhenDisabled()
    {
        var a = new ChartScore(1, "A", "", ChartType.Dx, ChartDifficulty.Master, "13", 13, 99, 0, 0, 300, FcType.None, FsType.None);
        var b = new ChartScore(2, "B", "", ChartType.Dx, ChartDifficulty.Master, "14", 14, 100, 0, 0, 200, FcType.None, FsType.None);
        var scores = new[] { a, b };
        var rules = Parse("""{"contributions":{"nativeScoreRules":[{"game":"maimai","enabledSetting":"on","ratingScale":0,"constantFactor":20}]}}""");
        Assert.Equal(new[] { 1, 2 }, NativeScoreProjection.Sort(scores, "rating", Array.Empty<NativeScoreRule>()).Select(s => s.SongId));
        Assert.Equal(new[] { 2, 1 }, NativeScoreProjection.Sort(scores, "rating", rules).Select(s => s.SongId));
        Assert.Equal(280, NativeScoreProjection.Rating(b, rules));
        Assert.Equal(200, b.DxRating);
        Assert.Equal(new[] { 1, 2 }, NativeScoreProjection.Sort(scores, "rating", Array.Empty<NativeScoreRule>()).Select(s => s.SongId));
        Assert.Equal(300, NativeScoreProjection.Rating(a with { MetricsAvailable = false }, rules));
    }

    [Fact]
    public void ChuniProjectionUsesScoreForBothOrderAndDisplayValue()
    {
        var a = new ChuniChartScore(1, "A", "", 3, "MASTER", "14", 14, 900000, 16, 0, "", null, null, "", null);
        var b = a with { SongId = 2, Score = 1010000, Rating = 14 };
        var rules = Parse("""{"contributions":{"nativeScoreRules":[{"game":"chunithm","enabledSetting":"on","ratingScale":0,"scoreFactor":0.00001}]}}""");
        Assert.Equal(new[] { 2, 1 }, NativeScoreProjection.Sort(new[] { a, b }, "rating", rules).Select(s => s.SongId));
        Assert.Equal(10.1, NativeScoreProjection.Rating(b, rules), 5);
        Assert.Equal(14, b.Rating);
    }

    [Fact]
    public void StylesAreValidatedCombinedAndRemovedWithRules()
    {
        var rules = Parse("""{"contributions":{"nativeScoreRules":[{"game":"maimai","enabledSetting":"on","achievementColor":"#112233","ratingBackground":"#80123456"},{"game":"maimai","enabledSetting":"on","ratingColor":"#FFFFFF","achievementColor":"#AABBCC"},{"game":"maimai","enabledSetting":"on","achievementColor":"red"},{"game":"chunithm","enabledSetting":"on","ratingBackground":"#12345G"}]}}""");
        Assert.Equal(2, rules.Count);
        var style = NativeScoreStyle.Resolve(rules, hasScore: true, hasRating: true);
        Assert.Equal("#AABBCC", style.AchievementColor);
        Assert.Equal("#FFFFFF", style.RatingColor);
        Assert.Equal("#80123456", style.RatingBackground);
        Assert.Equal(new NativeScoreStyle(null, null, null), NativeScoreStyle.Resolve(rules, false, false));
        Assert.Equal(new NativeScoreStyle(null, null, null), NativeScoreStyle.Resolve(Array.Empty<NativeScoreRule>(), true, true));
        Assert.Equal(new NativeScoreStyle("#AABBCC", null, null), NativeScoreStyle.Resolve(rules, true, false));
    }

    [Fact]
    public void Expression_rules_support_conditionals_helpers_and_level_input()
    {
        var rules = Parse("""{"contributions":{"nativeScoreRules":[{"game":"maimai","enabledSetting":"on","ratingExpression":"score >= 100 ? round(rating * 0.8 + constant * 12) : min(rating, 300)"}]}}""");
        var rule = Assert.Single(rules);
        Assert.Equal(404, rule.Apply(300, 13.7, 100.5));
        Assert.Equal(300, rule.Apply(350, 13.7, 99));

        var levelRule = Assert.Single(Parse("""{"contributions":{"nativeScoreRules":[{"game":"chunithm","enabledSetting":"on","ratingExpression":"if(level >= 14, rating * 1.1, rating)"}]}}"""));
        Assert.Equal(16.5, levelRule.Apply(15, 14, 1010000, 14.5), 5);
        Assert.Equal(15, levelRule.Apply(15, 14, 1010000, 13.0), 5);
    }

    [Fact]
    public void Invalid_or_unsafe_expressions_are_ignored_without_affecting_valid_rules()
    {
        var rules = Parse("""{"contributions":{"nativeScoreRules":[{"game":"maimai","enabledSetting":"on","ratingExpression":"System.IO.File.ReadAllText(1)"},{"game":"maimai","enabledSetting":"on","ratingExpression":"rating + 1"}]}}""");
        var rule = Assert.Single(rules);
        Assert.Equal(301, rule.Apply(300, 13.7, 100));
    }
}
