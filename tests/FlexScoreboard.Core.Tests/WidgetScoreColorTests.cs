using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Widgets;

namespace FlexScoreboard.Core.Tests;

public class WidgetScoreColorTests
{
    private static JsonElement Block(string cardJson, string text)
    {
        using var card = JsonDocument.Parse(cardJson);
        var blocks = new List<JsonElement>();
        Collect(card.RootElement, blocks);
        return blocks.Single(block => block.GetProperty("text").GetString() == text
            && block.TryGetProperty("color", out _) && block.TryGetProperty("weight", out _)).Clone();
    }

    private static void Collect(JsonElement node, List<JsonElement> blocks)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("type", out var type) && type.GetString() == "TextBlock"
                && node.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                blocks.Add(node);
            foreach (var property in node.EnumerateObject()) Collect(property.Value, blocks);
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in node.EnumerateArray()) Collect(item, blocks);
        }
    }

    private static ChartScore Mai(int id, ChartDifficulty difficulty, double achievements) =>
        new(id, $"M{id}", "A", ChartType.Dx, difficulty, $"L{id}", 15.0, achievements, 0, 0, 300, FcType.None, FsType.None);

    private static ChuniChartScore Chuni(int id, int difficultyIndex, int score) =>
        new(id, $"C{id}", "", difficultyIndex, "MASTER", $"L{id}", 15.0, score, 15.0, 0, "", null, null, "", null);

    [Fact]
    public void Maimai_widget_rows_color_difficulty_and_achievement_independently()
    {
        var scores = new[]
        {
            Mai(1, ChartDifficulty.Basic, 100.5),
            Mai(2, ChartDifficulty.Advanced, 99.5),
            Mai(3, ChartDifficulty.Expert, 95.0),
            Mai(4, ChartDifficulty.Master, 80.0),
            Mai(5, ChartDifficulty.ReMaster, 40.0),
        };
        var state = new B15WidgetState(false, "离线旅人", 14732, 300, scores, DateTimeOffset.Now, Best35: scores, Best35Total: 300);

        var b15 = B15WidgetCard.Build("large", state);
        Assert.Equal("Good", Block(b15, "BASIC L1").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(b15, "ADV L2").GetProperty("color").GetString());
        Assert.Equal("Attention", Block(b15, "EXP L3").GetProperty("color").GetString());
        Assert.Equal("Accent", Block(b15, "MAS L4").GetProperty("color").GetString());
        Assert.Equal("Accent", Block(b15, "Re:M L5").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(b15, "100.50%").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(b15, "99.50%").GetProperty("color").GetString());
        Assert.Equal("Attention", Block(b15, "95.00%").GetProperty("color").GetString());
        Assert.Equal("Accent", Block(b15, "80.00%").GetProperty("color").GetString());
        Assert.Equal("Default", Block(b15, "40.00%").GetProperty("color").GetString());

        var b35 = WidgetCards.BuildB35("large", state);
        Assert.Equal("Accent", Block(b35, "MAS L4").GetProperty("color").GetString());
        Assert.Equal("Attention", Block(b35, "95.00%").GetProperty("color").GetString());
    }

    [Fact]
    public void Chuni_widget_rows_color_difficulty_and_score_independently()
    {
        var scores = new[]
        {
            Chuni(1, 0, 1_010_000),
            Chuni(2, 1, 995_000),
            Chuni(3, 2, 950_000),
            Chuni(4, 3, 800_000),
            Chuni(5, 4, 400_000),
            Chuni(6, 5, 1_008_000),
        };
        var state = new ChuniWidgetState(false, "离线旅人", 14.25, DateTimeOffset.Now, Best30: scores, Best30Average: 15.0);

        var card = ChuniWidgetCards.BuildBest30("large", state);
        Assert.Equal("Good", Block(card, "BASIC L1").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(card, "ADV L2").GetProperty("color").GetString());
        Assert.Equal("Attention", Block(card, "EXP L3").GetProperty("color").GetString());
        Assert.Equal("Accent", Block(card, "MAS L4").GetProperty("color").GetString());
        Assert.Equal("Default", Block(card, "ULT L5").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(card, "WE L6").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(card, "1,010,000").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(card, "995,000").GetProperty("color").GetString());
        Assert.Equal("Attention", Block(card, "950,000").GetProperty("color").GetString());
        Assert.Equal("Accent", Block(card, "800,000").GetProperty("color").GetString());
        Assert.Equal("Default", Block(card, "400,000").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(card, "1,008,000").GetProperty("color").GetString());
    }

    [Fact]
    public void Plugin_achievement_color_still_overrides_grade_color()
    {
        var score = Mai(1, ChartDifficulty.Master, 100.5) with { Fc = FcType.Ap };
        var state = new B15WidgetState(false, "P", 300, 300, new[] { score }, DateTimeOffset.Now,
            ScoreStyle: new NativeScoreStyle("#FF0000", "#00FF00", "#0000FF"));

        var card = WidgetCards.BuildAp("large", state with { ApScores = new[] { score }, ApCount = 1, ApExactCount = 1 });

        Assert.Equal("Accent", Block(card, "MAS L1").GetProperty("color").GetString());
        Assert.Equal("Attention", Block(card, "100.50%").GetProperty("color").GetString());
        Assert.Equal("Warning", Block(B15WidgetCard.Build("large", state), "AP").GetProperty("color").GetString());
        Assert.Equal("Good", Block(card, "+300").GetProperty("color").GetString());
    }

    private static JsonElement Stat(string json, string caption)
    {
        using var card = JsonDocument.Parse(json);
        var blocks = new List<JsonElement>();
        Collect(card.RootElement, blocks);
        var i = blocks.FindIndex(b => b.GetProperty("text").GetString() == caption && b.GetProperty("size").GetString() == "ExtraSmall");
        Assert.True(i > 0, caption);
        return blocks[i - 1].Clone();
    }

    [Fact]
    public void Overview_distinguishes_higher_awards_and_counts_each_combo_from_its_own_pool()
    {
        var fc = Mai(1, ChartDifficulty.Master, 100) with { Fc = FcType.Fc };
        var plus = fc with { SongId = 2, Fc = FcType.FcPlus };
        var state = new B15WidgetState(false, "P", 0, 0, [], DateTimeOffset.Now,
            FcScores: [fc, plus], ApCount: 5, ApPlusCount: 3, ApExactCount: 2, FcCount: 2, FcPlusCount: 1);
        var card = WidgetCards.BuildOverview("large", state);
        Assert.Equal("1", Stat(card, "FC").GetProperty("text").GetString());
        Assert.Equal("2", Stat(card, "AP").GetProperty("text").GetString());
        Assert.Equal("3", Stat(card, "AP+").GetProperty("text").GetString());
        AssertDistinctAwards(card, "AP+", "AP");
        AssertDistinctAwards(card, "FC+", "FC");
        var chuni = new ChuniWidgetState(false, "P", 0, DateTimeOffset.Now, AjcCount: 2, AjCount: 1, FcOnlyCount: 3, FullChainCount: 4);
        var overview = ChuniWidgetCards.BuildOverview("large", chuni);
        AssertDistinctAwards(overview, "AJC", "AJ");
        AssertDistinctAwards(overview, "CHAIN", "FC");
    }

    private static void AssertDistinctAwards(string card, string higher, string ordinary)
    {
        Assert.NotEqual(Stat(card, higher).GetProperty("color").GetString(), Stat(card, ordinary).GetProperty("color").GetString());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("7")]
    [InlineData("1234")]
    public void Award_numbers_have_identical_pixel_bounds_in_every_column(string digits)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return;
        var count = int.Parse(digits);
        var masks = new List<byte[]>();
        foreach (var label in new[] { "AP", "AP+", "FC", "FC+", "AJ", "AJC", "CHAIN", "总计" })
        {
            var value = B15WidgetCard.AwardColumn(label, count)["items"]![0]!;
            Assert.Equal("Image", value["type"]!.GetValue<string>());
            Assert.Equal("16px", value["height"]!.GetValue<string>());
            using var stream = new MemoryStream(Convert.FromBase64String(value["url"]!.GetValue<string>().Split(',')[1]));
            using var bitmap = new System.Drawing.Bitmap(stream);
            var mask = new List<byte>();
            for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++) mask.Add(bitmap.GetPixel(x, y).A);
            Assert.Contains((byte)255, mask);
            masks.Add(mask.ToArray());
        }
        Assert.All(masks, mask => Assert.Equal(masks[0], mask));
    }

    [Theory]
    [InlineData("AP+", true)]
    [InlineData("AJC", true)]
    [InlineData("FC+", false)]
    public void Positive_award_has_readable_gradient_and_zero_remains_plain(string label, bool gold)
    {
        var zero = B15WidgetCard.AwardColumn(label, 0)["items"]![0]!;
        zero = zero["fallback"] ?? zero;
        Assert.Equal("0", zero["text"]!.GetValue<string>());
        Assert.Null(zero["color"]);
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return;

        var image = B15WidgetCard.AwardColumn(label, 1234)["items"]![0]!;
        Assert.Equal("1234", image["altText"]!.GetValue<string>());
        Assert.Equal("1234", image["fallback"]!["text"]!.GetValue<string>());
        var url = image["url"]!.GetValue<string>();
        Assert.StartsWith("data:image/png;base64,", url);
        using var stream = new MemoryStream(Convert.FromBase64String(url.Split(',')[1]));
        using var bitmap = new System.Drawing.Bitmap(stream);
        var pixels = new List<System.Drawing.Color>();
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var pixel = bitmap.GetPixel(x, y);
            if (pixel.A == 255) pixels.Add(pixel);
        }
        Assert.Contains(pixels, p => p.R > 220 && p.G > 240 && p.B > 190);
        Assert.Contains(pixels, p => gold
            ? p.R > 250 && p.G > 235 && p.B is > 170 and < 220
            : p.G > 230 && p.B > 190 && p.G >= p.R);
        Assert.True(bitmap.Width * 16.0 / bitmap.Height < 58);
    }

    [Theory]
    [InlineData("AJC", "1,009,500")]
    [InlineData("AJ", "1,007,000")]
    [InlineData("AP+", "101.00%")]
    [InlineData("AP", "100.00%")]
    [InlineData("FC+", "100.35%")]
    [InlineData("FC", "99.00%")]
    public void Grade_and_combo_share_a_native_baseline(string badge, string score)
    {
        var row = B15WidgetCard.ScoreMetaLine("MAS 14+", "Accent", score, "Warning", badge);
        var columns = row["columns"]!.AsArray();
        Assert.Equal(3, columns.Count);
        Assert.Equal("31px", columns[2]!["width"]!.GetValue<string>());
        Assert.Equal(score, columns[1]!["items"]![0]!["text"]!.GetValue<string>());
        var mark = columns[2]!["items"]![0]!;
        if (badge is "AP+" or "AJC" or "AP" or "AJ" or "FC+" or "FC")
        {
            Assert.Equal("Image", mark["type"]!.GetValue<string>());
            Assert.Equal(badge, mark["altText"]!.GetValue<string>());
            Assert.Equal("31px", mark["width"]!.GetValue<string>());
            Assert.Equal("22px", mark["height"]!.GetValue<string>());
            mark = mark["fallback"]!;
        }
        Assert.Equal(badge, mark["text"]!.GetValue<string>());
        foreach (var column in columns)
        {
            var text = column!["items"]![0]!;
            if (text["type"]!.GetValue<string>() == "Image")
            {
                Assert.Equal("22px", text["height"]!.GetValue<string>());
                text = text["fallback"]!;
            }
            Assert.Equal("TextBlock", text["type"]!.GetValue<string>());
            Assert.Equal("ExtraSmall", text["size"]!.GetValue<string>());
            Assert.Equal("Bolder", text["weight"]!.GetValue<string>());
            Assert.Equal("Center", column["verticalContentAlignment"]!.GetValue<string>());
        }
    }

    [Fact]
    public void Score_badges_step_paler_and_keep_accessible_fallback()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return;
        var ap = BadgePixels("AP");
        var apPlus = BadgePixels("AP+");
        var fc = BadgePixels("FC");
        var fcPlus = BadgePixels("FC+");
        Assert.Contains(ap, p => p.R > 250 && p.G > 236 && p.B is > 175 and < 215);
        Assert.Contains(apPlus, p => p.R > 250 && p.G > 246 && p.B > 215);
        Assert.True(Bright(apPlus) > Bright(ap) + 12);
        Assert.Contains(fc, p => p.G > 220 && p.G - p.R > 50 && p.B > 160);
        Assert.Contains(fcPlus, p => p.G > 240 && p.R > 200 && p.B > 210);
        Assert.True(Bright(fcPlus) > Bright(fc) + 15);
        Assert.Contains(BadgePixels("AJ"), p => p.R > 250 && p.G > 236 && p.B is > 175 and < 215);
        Assert.Contains(BadgePixels("AJC"), p => p.R > 250 && p.G > 246 && p.B > 215);
    }

    private static List<System.Drawing.Color> BadgePixels(string badge)
    {
        var row = B15WidgetCard.ScoreMetaLine("MAS 15+", "Accent", "101.00%", "Warning", badge);
        var image = row["columns"]![2]!["items"]![0]!;
        Assert.Equal("Image", image["type"]!.GetValue<string>());
        Assert.Equal("TextBlock", image["fallback"]!["type"]!.GetValue<string>());
        using var stream = new MemoryStream(Convert.FromBase64String(image["url"]!.GetValue<string>().Split(',')[1]));
        using var bitmap = new System.Drawing.Bitmap(stream);
        Assert.Equal(new System.Drawing.Size(124, 88), bitmap.Size);
        var pixels = new List<System.Drawing.Color>();
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var pixel = bitmap.GetPixel(x, y);
            if (pixel.A == 255) pixels.Add(pixel);
        }
        return pixels;
    }

    private static int Bright(List<System.Drawing.Color> pixels)
    {
        var fill = pixels.Where(p => p.R > 160 && p.G > 160).ToList();
        return (int)fill.Average(p => (p.R + p.G + p.B) / 3.0);
    }

    [Fact]
    public void Combo_marks_are_independent_of_grade_and_accept_short_names()
    {
        var fc = Mai(1, ChartDifficulty.Master, 100) with { Fc = FcType.FcPlus };
        var card = B15WidgetCard.Build("medium", new B15WidgetState(false, "P", 0, 0, [fc], DateTimeOffset.Now));
        Assert.Equal("Warning", Block(card, "100.00%").GetProperty("color").GetString());
        Assert.Equal("Accent", Block(card, "FC+").GetProperty("color").GetString());
        var chart = Chuni(1, 3, 1_010_000) with { FullCombo = "fc", FullChain = "fullchain2" };
        var state = new ChuniWidgetState(false, "P", 0, DateTimeOffset.Now, Best30: [chart]);
        var chuni = ChuniWidgetCards.BuildBest30("large", state);
        Assert.Equal("Good", Block(chuni, "FC").GetProperty("color").GetString());
        Assert.Equal("1", Stat(ChuniWidgetCards.BuildFc("large", state), "FC").GetProperty("text").GetString());
    }
}
