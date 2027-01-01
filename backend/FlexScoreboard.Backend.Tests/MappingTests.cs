using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class MappingTests
{
    private static readonly SongCatalog Catalog = TestData.Catalog(
        new ChartDef(11451, "Test Song", "Test Artist", ChartType.Dx, 3, "14+", 14.8),
        new ChartDef(11451, "Test Song", "Test Artist", ChartType.Dx, 4, "15", 15.0),
        new ChartDef(11451, "Test Song", "Test Artist", ChartType.Standard, 3, "14", 14.0),
        new ChartDef(100018, "[協]Love You", "Q;indivi [cover]", ChartType.Utage, 0, "12?", 0));

    [Theory]
    [InlineData("dx", ChartType.Dx)]
    [InlineData("DX", ChartType.Dx)]
    [InlineData("standard", ChartType.Standard)]
    [InlineData("Standard", ChartType.Standard)]
    [InlineData("utage", ChartType.Utage)]
    [InlineData("UTAGE", ChartType.Utage)]
    [InlineData(" dx ", ChartType.Dx)]
    [InlineData(null, ChartType.Standard)]
    [InlineData("unknown", ChartType.Standard)]
    public void MapType_maps_known_values_and_defaults_to_standard(string? raw, ChartType expected)
        => Assert.Equal(expected, LxnsMapper.MapType(raw));

    [Theory]
    [InlineData(0, ChartDifficulty.Basic)]
    [InlineData(1, ChartDifficulty.Advanced)]
    [InlineData(2, ChartDifficulty.Expert)]
    [InlineData(3, ChartDifficulty.Master)]
    [InlineData(4, ChartDifficulty.ReMaster)]
    [InlineData(5, ChartDifficulty.Master)]
    [InlineData(-1, ChartDifficulty.Master)]
    [InlineData(99, ChartDifficulty.Master)]
    public void MapDifficulty_maps_index_and_tolerates_out_of_range(int index, ChartDifficulty expected)
        => Assert.Equal(expected, LxnsMapper.MapDifficulty(index));

    [Theory]
    [InlineData("app", FcType.ApPlus)]
    [InlineData("APP", FcType.ApPlus)]
    [InlineData("ap", FcType.Ap)]
    [InlineData("fcp", FcType.FcPlus)]
    [InlineData("fc", FcType.Fc)]
    [InlineData("FC", FcType.Fc)]
    [InlineData(null, FcType.None)]
    [InlineData("", FcType.None)]
    [InlineData("something-else", FcType.None)]
    public void MapFc_maps_known_values_and_unknown_to_none(string? raw, FcType expected)
        => Assert.Equal(expected, LxnsMapper.MapFc(raw));

    [Theory]
    [InlineData("fsdp", FsType.FdxPlus)]
    [InlineData("FSD", FsType.Fdx)]
    [InlineData("fsp", FsType.FsPlus)]
    [InlineData("fs", FsType.Fs)]
    [InlineData("sync", FsType.Sync)]
    [InlineData(null, FsType.None)]
    [InlineData("", FsType.None)]
    [InlineData("unknown", FsType.None)]
    public void MapFs_maps_known_values_and_unknown_to_none(string? raw, FsType expected)
        => Assert.Equal(expected, LxnsMapper.MapFs(raw));

    [Theory]
    [InlineData(338.68, 338)]
    [InlineData(15.0, 15)]
    [InlineData(0.99, 0)]
    [InlineData(325.999, 325)]
    [InlineData(101.0, 101)]
    [InlineData(0.0, 0)]
    public void MapDxRating_floors_fractional_rating(double raw, int expected)
        => Assert.Equal(expected, LxnsMapper.MapDxRating(raw));

    [Fact]
    public void MapDxRating_handles_non_finite_values_without_throwing()
    {
        Assert.Equal(0, LxnsMapper.MapDxRating(double.NaN));
        Assert.Equal(0, LxnsMapper.MapDxRating(double.PositiveInfinity));
    }

    [Fact]
    public void MapScore_maps_all_fields_from_catalog_and_score()
    {
        var score = new LxnsScore
        {
            Id = 11451,
            SongName = "raw name",
            Level = "raw level",
            LevelIndex = 3,
            Achievements = 100.5,
            Fc = "app",
            Fs = "fsdp",
            DxScore = 2500,
            DxStar = 3,
            DxRating = 325.9,
            Type = "dx",
        };

        var mapped = LxnsMapper.MapScore(score, Catalog);

        Assert.Equal(11451, mapped.SongId);
        Assert.Equal("Test Song", mapped.Title);
        Assert.Equal("Test Artist", mapped.Artist);
        Assert.Equal(ChartType.Dx, mapped.Type);
        Assert.Equal(ChartDifficulty.Master, mapped.Difficulty);
        Assert.Equal("14+", mapped.Level);
        Assert.Equal(14.8, mapped.Constant, 3);
        Assert.Equal(100.5, mapped.Achievements, 3);
        Assert.Equal(2500, mapped.DxScore);
        Assert.Equal(3, mapped.DxStar);
        Assert.Equal(325, mapped.DxRating);
        Assert.Equal(FcType.ApPlus, mapped.Fc);
        Assert.Equal(FsType.FdxPlus, mapped.Fs);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/11451.png", mapped.CoverUrl);
        Assert.True(mapped.MetricsAvailable);
        Assert.True(mapped.IsAllPerfect);
        Assert.True(mapped.IsFullCombo);
        Assert.Equal("SSS+", mapped.Rate);
    }

    [Fact]
    public void MapScore_floors_fractional_dx_rating()
    {
        var mapped = LxnsMapper.MapScore(TestData.Score(1, dxRating: 338.68), Catalog);

        Assert.Equal(338, mapped.DxRating);
    }

    [Fact]
    public void MapScore_without_catalog_uses_score_text_and_zero_constant()
    {
        var score = new LxnsScore
        {
            Id = 999,
            SongName = "Unlisted Song",
            Level = "13+",
            LevelIndex = 2,
            Achievements = 99.5,
            DxRating = 250.75,
            Type = "standard",
            Fc = "fc",
            Fs = "sync",
        };

        var mapped = LxnsMapper.MapScore(score, SongCatalog.Empty);

        Assert.Equal("Unlisted Song", mapped.Title);
        Assert.Equal(string.Empty, mapped.Artist);
        Assert.Equal("13+", mapped.Level);
        Assert.Equal(0d, mapped.Constant);
        Assert.Equal(ChartType.Standard, mapped.Type);
        Assert.Equal(ChartDifficulty.Expert, mapped.Difficulty);
        Assert.Equal(250, mapped.DxRating);
        Assert.Equal(FcType.Fc, mapped.Fc);
        Assert.Equal(FsType.Sync, mapped.Fs);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/999.png", mapped.CoverUrl);
        Assert.True(mapped.MetricsAvailable);
    }

    [Fact]
    public void MapScore_maps_utage_from_the_catalog()
    {
        var score = new LxnsScore
        {
            Id = 100018,
            SongName = "raw utage name",
            LevelIndex = 0,
            Type = "utage",
            Achievements = 100.0,
            DxRating = 0,
        };

        var mapped = LxnsMapper.MapScore(score, Catalog);

        Assert.Equal(ChartType.Utage, mapped.Type);
        Assert.Equal(ChartDifficulty.Basic, mapped.Difficulty);
        Assert.Equal("[協]Love You", mapped.Title);
        Assert.Equal("Q;indivi [cover]", mapped.Artist);
        Assert.Equal("12?", mapped.Level);
        Assert.Equal(0d, mapped.Constant);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/100018.png", mapped.CoverUrl);
    }

    [Fact]
    public void MapScore_with_out_of_range_level_index_does_not_borrow_another_difficulty()
    {
        var score = new LxnsScore
        {
            Id = 11451,
            SongName = "Weird Index Song",
            Level = "raw level",
            LevelIndex = 9,
            Type = "dx",
            Achievements = 100.0,
            DxRating = 250.1,
        };

        var mapped = LxnsMapper.MapScore(score, Catalog);

        Assert.Equal(ChartDifficulty.Master, mapped.Difficulty);
        Assert.Equal("Weird Index Song", mapped.Title);
        Assert.Equal(string.Empty, mapped.Artist);
        Assert.Equal(0d, mapped.Constant);
        Assert.Equal("raw level", mapped.Level);
    }

    [Fact]
    public void MapScore_null_fc_and_unknown_fs_become_none()
    {
        var score = new LxnsScore { Id = 1, Type = "dx", LevelIndex = 3, Fc = null, Fs = "bogus" };

        var mapped = LxnsMapper.MapScore(score, Catalog);

        Assert.Equal(FcType.None, mapped.Fc);
        Assert.Equal(FsType.None, mapped.Fs);
        Assert.False(mapped.IsFullCombo);
        Assert.False(mapped.IsAllPerfect);
    }

    [Fact]
    public void MapSimpleScore_marks_metrics_unavailable_and_never_invents_scores()
    {
        var simple = new LxnsSimpleScore
        {
            Id = 11451,
            SongName = "raw simple name",
            Level = "raw",
            LevelIndex = 3,
            Fc = "fcp",
            Fs = "fsp",
            Type = "dx",
        };

        var mapped = LxnsMapper.MapSimpleScore(simple, Catalog);

        Assert.Equal(11451, mapped.SongId);
        Assert.Equal("Test Song", mapped.Title);
        Assert.Equal("Test Artist", mapped.Artist);
        Assert.Equal(ChartType.Dx, mapped.Type);
        Assert.Equal(ChartDifficulty.Master, mapped.Difficulty);
        Assert.Equal("14+", mapped.Level);
        Assert.Equal(14.8, mapped.Constant, 3);
        Assert.Equal(0d, mapped.Achievements);
        Assert.Equal(0, mapped.DxScore);
        Assert.Equal(0, mapped.DxStar);
        Assert.Equal(0, mapped.DxRating);
        Assert.Equal(FcType.FcPlus, mapped.Fc);
        Assert.Equal(FsType.FsPlus, mapped.Fs);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/11451.png", mapped.CoverUrl);
        Assert.False(mapped.MetricsAvailable);
        Assert.True(mapped.IsFullCombo);
        Assert.False(mapped.IsAllPerfect);
    }

    [Fact]
    public void MapSimpleScore_with_null_fc_is_not_full_combo_and_keeps_zero_metrics()
    {
        var mapped = LxnsMapper.MapSimpleScore(new LxnsSimpleScore { Id = 11451, Type = "dx", LevelIndex = 3, Fc = null, Fs = null }, Catalog);

        Assert.Equal(FcType.None, mapped.Fc);
        Assert.Equal(FsType.None, mapped.Fs);
        Assert.False(mapped.IsFullCombo);
        Assert.False(mapped.MetricsAvailable);
        Assert.Equal(0, mapped.DxRating);
        Assert.Equal(14.8, mapped.Constant, 3);
    }

    [Fact]
    public void MapPlayer_maps_profile_fields_rank_names_avatar_and_upload_time()
    {
        var catalog = TestData.CourseCatalog((23, "里皆传"), (1, "初段"));

        var profile = LxnsMapper.MapPlayer(TestData.Player(), 888888888888888, catalog);

        Assert.Equal("理论值", profile.Name);
        Assert.Equal(16633, profile.Rating);
        Assert.Equal(888888888888888L, profile.FriendCode);
        Assert.Equal(23, profile.CourseRank);
        Assert.Equal("里皆传", profile.CourseRankName);
        Assert.Equal(25, profile.ClassRank);
        Assert.Equal("LEGEND", profile.ClassRankName);
        Assert.Equal(0, profile.Star);
        Assert.Equal("理论值", profile.Trophy);
        Assert.Equal("avatar.png", profile.AvatarAssetName);
        Assert.Equal("https://assets2.lxns.net/maimai/icon/1.png", profile.AvatarUrl);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 9, 57, 59, TimeSpan.Zero), profile.UploadedAt);
    }

    [Fact]
    public void MapPlayer_missing_trophy_icon_and_ranks_use_safe_fallbacks()
    {
        var player = new LxnsPlayer
        {
            Name = null,
            Rating = 0,
            FriendCode = 0,
            CourseRank = null,
            ClassRank = 0,
            Star = null,
            Trophy = null,
            Icon = null,
            UploadTime = null,
        };

        var profile = LxnsMapper.MapPlayer(player, 12345, SongCatalog.Empty);

        Assert.Equal(string.Empty, profile.Name);
        Assert.Equal(12345L, profile.FriendCode);
        Assert.Equal(0, profile.CourseRank);
        Assert.Equal("未设置", profile.CourseRankName);
        Assert.Equal(0, profile.ClassRank);
        Assert.Equal("B5", profile.ClassRankName);
        Assert.Equal(0, profile.Star);
        Assert.Equal("无称号", profile.Trophy);
        Assert.Equal("avatar.png", profile.AvatarAssetName);
        Assert.Null(profile.AvatarUrl);
        Assert.Equal(DateTimeOffset.MinValue, profile.UploadedAt);
    }

    [Fact]
    public void MapPlayer_unknown_course_rank_and_zero_or_blank_trophy_and_icon_are_handled()
    {
        var player = new LxnsPlayer
        {
            Name = "Player",
            Rating = 1000,
            FriendCode = 1,
            CourseRank = 99,
            ClassRank = 1,
            Star = 3,
            Trophy = new LxnsTrophy { Name = "   " },
            Icon = new LxnsIcon { Id = 0 },
        };

        var profile = LxnsMapper.MapPlayer(player, 1, TestData.CourseCatalog((23, "里皆传")));

        Assert.Equal("段位 99", profile.CourseRankName);
        Assert.Equal("B4", profile.ClassRankName);
        Assert.Equal(3, profile.Star);
        Assert.Equal("无称号", profile.Trophy);
        Assert.Null(profile.AvatarUrl);
    }

    [Fact]
    public void PickPlayedAt_prefers_play_time_then_upload_time_then_last_played_time_then_min_value()
    {
        var all = new LxnsScore
        {
            PlayTime = TestData.Json("\"2026-12-19T10:00:00Z\""),
            UploadTime = TestData.Json("\"2026-12-18T10:00:00Z\""),
            LastPlayedTime = TestData.Json("\"2026-12-17T10:00:00Z\""),
        };
        var uploadOnly = new LxnsScore
        {
            UploadTime = TestData.Json("\"2026-12-18T10:00:00Z\""),
            LastPlayedTime = TestData.Json("\"2026-12-17T10:00:00Z\""),
        };
        var lastOnly = new LxnsScore { LastPlayedTime = TestData.Json("\"2026-12-17T10:00:00Z\"") };
        var none = new LxnsScore();

        Assert.Equal(new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero), LxnsMapper.PickPlayedAt(all));
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero), LxnsMapper.PickPlayedAt(uploadOnly));
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero), LxnsMapper.PickPlayedAt(lastOnly));
        Assert.Equal(DateTimeOffset.MinValue, LxnsMapper.PickPlayedAt(none));
    }

    [Fact]
    public void TimeParser_accepts_iso_strings_unix_numbers_and_rejects_garbage()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 9, 57, 59, TimeSpan.Zero), TimeParser.Parse(TestData.Json("\"2026-12-19T09:57:59Z\"")));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1797679200), TimeParser.Parse(TestData.Json("1797679200")));
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1797679200123), TimeParser.Parse(TestData.Json("1797679200123")));
        Assert.Null(TimeParser.Parse(TestData.Json("\"not a time\"")));
        Assert.Null(TimeParser.Parse(TestData.Json("null")));
        Assert.Null(TimeParser.Parse(TestData.Json("0")));
        Assert.Null(TimeParser.Parse(null));
    }
}
