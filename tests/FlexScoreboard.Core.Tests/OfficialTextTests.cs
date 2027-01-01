using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Core.Tests;

/// <summary>
/// Guards the words printed on score badges. Expected strings are the cabinet text,
/// not a dump of the current implementation.
/// </summary>
public class OfficialTextTests
{
    [Theory]
    [InlineData(ChartDifficulty.Basic, "BASIC")]
    [InlineData(ChartDifficulty.Advanced, "ADVANCED")]
    [InlineData(ChartDifficulty.Expert, "EXPERT")]
    [InlineData(ChartDifficulty.Master, "MASTER")]
    [InlineData(ChartDifficulty.ReMaster, "Re:MASTER")]
    public void Maimai_difficulty_badges_match_the_cabinet(ChartDifficulty difficulty, string expected)
        => Assert.Equal(expected, difficulty.ToShortCode());

    [Fact]
    public void Maimai_lamps_match_the_cabinet()
    {
        Assert.Equal("FC", FcType.Fc.ToBadgeText());
        Assert.Equal("FC+", FcType.FcPlus.ToBadgeText());
        Assert.Equal("AP", FcType.Ap.ToBadgeText());
        Assert.Equal("AP+", FcType.ApPlus.ToBadgeText());
        Assert.Equal("SYNC", FsType.Sync.ToBadgeText());
        Assert.Equal("FS", FsType.Fs.ToBadgeText());
        Assert.Equal("FS+", FsType.FsPlus.ToBadgeText());
        Assert.Equal("FDX", FsType.Fdx.ToBadgeText());
        Assert.Equal("FDX+", FsType.FdxPlus.ToBadgeText());
        Assert.Equal("DX", ChartType.Dx.ToDisplayName());
        Assert.Equal("标准", ChartType.Standard.ToDisplayName());
    }

    [Theory]
    [InlineData(0, "BASIC")]
    [InlineData(1, "ADVANCED")]
    [InlineData(2, "EXPERT")]
    [InlineData(3, "MASTER")]
    [InlineData(4, "ULTIMA")]
    [InlineData(5, "WORLD'S END")]
    public void Chuni_difficulty_badges_match_the_cabinet(int index, string expected)
        => Assert.Equal(expected, OfficialText.ChuniDifficulty(index));

    [Theory]
    [InlineData("Master", 3, "MASTER")]
    [InlineData("Ultima", 4, "ULTIMA")]
    [InlineData("World's End", 5, "WORLD'S END")]
    [InlineData("Re:MASTER", 4, "ULTIMA")]
    public void Chuni_stored_difficulty_names_are_shown_as_cabinet_badges(string stored, int index, string expected)
        => Assert.Equal(expected, OfficialText.ChuniDifficulty(stored, index));

    [Theory]
    [InlineData("alljusticecritical", "AJC")]
    [InlineData("alljustice", "AJ")]
    [InlineData("fullcombo", "FC")]
    [InlineData("fullchain", "FULL CHAIN")]
    [InlineData("fullchain2", "FULL CHAIN")]
    [InlineData("fullchain3", "FULL CHAIN")]
    public void Chuni_lamps_match_the_cabinet(string raw, string expected)
    {
        var shown = raw.StartsWith("fullchain", StringComparison.Ordinal)
            ? OfficialText.ChuniChain(raw)
            : OfficialText.ChuniCombo(raw);
        Assert.Equal(expected, shown);
    }

    [Theory]
    [InlineData("re:master", "Re:MASTER")]
    [InlineData("MASTER", "MASTER")]
    public void Maimai_loose_difficulty_text_is_normalized(string raw, string expected)
        => Assert.Equal(expected, OfficialText.MaimaiDifficulty(raw, 3));
}
