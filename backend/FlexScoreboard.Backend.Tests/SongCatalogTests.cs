using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class SongCatalogTests
{
    private static SongCatalog CreateCatalog() => new(
        new[]
        {
            new LxnsSong
            {
                Id = 10,
                Title = "Title A",
                Artist = "Artist A",
                Difficulties = new LxnsSongDifficulties
                {
                    Standard = new List<LxnsDifficulty> { new() { Difficulty = 0, Level = "5", LevelValue = 5 } },
                    Dx = new List<LxnsDifficulty> { new() { Difficulty = 3, Level = "14", LevelValue = 14.7 } },
                    Utage = new List<LxnsDifficulty> { new() { Difficulty = 0, Level = "12?", LevelValue = 0 } },
                },
            },
            new LxnsSong
            {
                Id = 11,
                Title = "Title B",
                Artist = "Artist B",
                Difficulties = new LxnsSongDifficulties
                {
                    Standard = new List<LxnsDifficulty>(),
                    Dx = new List<LxnsDifficulty>
                    {
                        new() { Difficulty = 7, Level = "weird", LevelValue = 99 },
                        new() { Difficulty = 4, Level = "15", LevelValue = 15.0 },
                    },
                },
            },
        },
        new[]
        {
            new LxnsCourse { CourseRank = 23, Name = "里皆传" },
            new LxnsCourse { CourseRank = 23, Name = "Second Course For Same Rank" },
            new LxnsCourse { CourseRank = 0, Name = "EXPERT初級" },
            new LxnsCourse { CourseRank = null, Name = "No Rank" },
            new LxnsCourse { CourseRank = 1, Name = "初段" },
        });

    [Fact]
    public void Catalog_maps_song_type_and_difficulty_index_to_level_and_constant()
    {
        var catalog = CreateCatalog();

        Assert.Equal(2, catalog.SongCount);
        Assert.True(catalog.TryGetChart(10, ChartType.Standard, ChartDifficulty.Basic, out var standard));
        Assert.Equal(new ChartMetadata("Title A", "Artist A", "5", 5), standard);
        Assert.True(catalog.TryGetChart(10, ChartType.Dx, ChartDifficulty.Master, out var dx));
        Assert.Equal(new ChartMetadata("Title A", "Artist A", "14", 14.7), dx);
        Assert.True(catalog.TryGetChart(10, ChartType.Utage, ChartDifficulty.Basic, out var utage));
        Assert.Equal("12?", utage.Level);
        Assert.Equal(0d, utage.Constant);
        Assert.False(catalog.TryGetChart(10, ChartType.Dx, ChartDifficulty.ReMaster, out _));
        Assert.False(catalog.TryGetChart(11, ChartType.Dx, ChartDifficulty.Basic, out _));
    }

    [Fact]
    public void Catalog_skips_out_of_range_difficulty_entries_and_raw_lookup_ignores_bad_indexes()
    {
        var catalog = CreateCatalog();

        Assert.False(catalog.TryGetChart(11, ChartType.Dx, 7, out _));
        Assert.True(catalog.TryGetChart(11, ChartType.Dx, 4, out var remaster));
        Assert.Equal(15.0, remaster.Constant);
        Assert.False(catalog.TryGetChart(11, ChartType.Dx, 99, out _));
        Assert.False(catalog.TryGetChart(11, ChartType.Dx, -1, out _));
    }

    [Fact]
    public void Catalog_handles_missing_or_empty_lists()
    {
        Assert.Equal(0, SongCatalog.Empty.SongCount);
        Assert.False(SongCatalog.Empty.TryGetChart(1, ChartType.Dx, ChartDifficulty.Master, out _));
        var catalog = new SongCatalog(new[] { new LxnsSong { Id = 1, Title = "No difficulties", Difficulties = null } }, null);
        Assert.Equal(1, catalog.SongCount);
        Assert.False(catalog.TryGetChart(1, ChartType.Dx, ChartDifficulty.Master, out _));
    }

    [Fact]
    public void Course_rank_uses_the_first_course_for_the_rank_and_ignores_rank_zero()
    {
        var catalog = CreateCatalog();

        Assert.Equal("里皆传", catalog.GetCourseRankName(23));
        Assert.Equal("初段", catalog.GetCourseRankName(1));
        Assert.Equal("未设置", catalog.GetCourseRankName(0));
        Assert.Equal("段位 99", catalog.GetCourseRankName(99));
    }

    [Fact]
    public void Class_rank_maps_friend_battle_classes()
    {
        var catalog = CreateCatalog();

        Assert.Equal("LEGEND", catalog.GetClassRankName(25));
        Assert.Equal("B4", catalog.GetClassRankName(1));
        Assert.Equal("B5", catalog.GetClassRankName(0));
    }
}
