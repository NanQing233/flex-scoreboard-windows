using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class ChuniMappingTests
{
    private static readonly ChuniSongCatalog Catalog = ChuniTestData.Catalog(
        (982, "The Metaverse", "Artist X", 3, "catalog-level", 15.6),
        (2838, "神鳴", "Artist Y", 3, "15+", 15.5),
        (5001, "Ultima Song", "Artist U", 4, "14+", 14.9),
        (5002, "World Song", "Artist W", 5, "14", 14.0));

    [Theory]
    [InlineData(0, "Basic")]
    [InlineData(1, "Advanced")]
    [InlineData(2, "Expert")]
    [InlineData(3, "Master")]
    [InlineData(4, "Ultima")]
    [InlineData(5, "World's End")]
    [InlineData(6, "Unknown")]
    [InlineData(-1, "Unknown")]
    public void DifficultyName_maps_index_0_to_5_and_unknown_values(int index, string expected)
        => Assert.Equal(expected, ChuniMapper.DifficultyName(index));

    [Fact]
    public void MapPlayer_maps_all_profile_fields()
    {
        var player = ChuniTestData.Player();

        var profile = ChuniMapper.MapPlayer(player, 888888888888888);

        Assert.Equal("理论值", profile.Name);
        Assert.Equal(99, profile.Level);
        Assert.Equal(17.41, profile.Rating, 6);
        Assert.Equal("rainbow", profile.RatingPossession);
        Assert.Equal(888888888888888L, profile.FriendCode);
        Assert.Equal(6, profile.ClassBase);
        Assert.Equal(6, profile.ClassMedal);
        Assert.Equal(0, profile.RebornCount);
        Assert.Equal(126001d, profile.OverPower);
        Assert.Equal(100d, profile.OverPowerProgress);
        Assert.Equal(0, profile.Currency);
        Assert.Equal(0, profile.TotalCurrency);
        Assert.Equal(0, profile.TotalPlayCount);
        Assert.Equal("理论值", profile.Trophy);
        Assert.Equal(1, profile.CharacterId);
        Assert.Equal(200, profile.CharacterLevel);
        Assert.Equal("https://assets2.lxns.net/chunithm/character/1.png", profile.AvatarUrl);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 14, 36, 10, TimeSpan.Zero), profile.UploadedAt);
    }

    [Fact]
    public void MapPlayer_maps_every_custom_field_and_prefers_the_resolved_friend_code()
    {
        var player = new LxnsChuniPlayer
        {
            Name = "Player",
            Level = 42,
            Rating = 15.25,
            RatingPossession = "gold",
            FriendCode = 123456789012345,
            ClassEmblem = new LxnsChuniClassEmblem { Base = 3, Medal = 4 },
            RebornCount = 2,
            OverPower = 12345.6,
            OverPowerProgress = 0.62,
            Currency = 3210,
            TotalCurrency = 9876,
            TotalPlayCount = 321,
            Trophy = new LxnsChuniTrophy { Name = " 星海漫游者 " },
            Character = new LxnsChuniCharacter { Id = 12, Level = 50 },
            UploadTime = TestData.Json("\"2026-12-18T01:02:03Z\""),
        };

        var profile = ChuniMapper.MapPlayer(player, 777777777777777);

        Assert.Equal("Player", profile.Name);
        Assert.Equal(42, profile.Level);
        Assert.Equal(15.25, profile.Rating, 6);
        Assert.Equal("gold", profile.RatingPossession);
        Assert.Equal(777777777777777L, profile.FriendCode);
        Assert.Equal(3, profile.ClassBase);
        Assert.Equal(4, profile.ClassMedal);
        Assert.Equal(2, profile.RebornCount);
        Assert.Equal(12345.6, profile.OverPower, 6);
        Assert.Equal(0.62, profile.OverPowerProgress, 6);
        Assert.Equal(3210, profile.Currency);
        Assert.Equal(9876, profile.TotalCurrency);
        Assert.Equal(321, profile.TotalPlayCount);
        Assert.Equal("星海漫游者", profile.Trophy);
        Assert.Equal(12, profile.CharacterId);
        Assert.Equal(50, profile.CharacterLevel);
        Assert.Equal("https://assets2.lxns.net/chunithm/character/12.png", profile.AvatarUrl);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 1, 2, 3, TimeSpan.Zero), profile.UploadedAt);
    }

    [Fact]
    public void MapPlayer_missing_optional_fields_use_safe_fallbacks()
    {
        var player = new LxnsChuniPlayer
        {
            Name = null,
            RatingPossession = null,
            ClassEmblem = null,
            Trophy = null,
            Character = null,
            UploadTime = null,
        };

        var profile = ChuniMapper.MapPlayer(player, 12345);

        Assert.Equal(string.Empty, profile.Name);
        Assert.Equal(string.Empty, profile.RatingPossession);
        Assert.Equal(0, profile.ClassBase);
        Assert.Equal(0, profile.ClassMedal);
        Assert.Equal("无称号", profile.Trophy);
        Assert.Equal(0, profile.CharacterId);
        Assert.Equal(0, profile.CharacterLevel);
        Assert.Null(profile.AvatarUrl);
        Assert.Equal(DateTimeOffset.MinValue, profile.UploadedAt);
        Assert.Equal(12345L, profile.FriendCode);
    }

    [Fact]
    public void MapPlayer_zero_character_id_and_blank_trophy_use_fallbacks()
    {
        var player = new LxnsChuniPlayer
        {
            Name = "P",
            Trophy = new LxnsChuniTrophy { Name = "   " },
            Character = new LxnsChuniCharacter { Id = 0, Level = 10 },
        };

        var profile = ChuniMapper.MapPlayer(player, 1);

        Assert.Equal("无称号", profile.Trophy);
        Assert.Equal(0, profile.CharacterId);
        Assert.Equal(10, profile.CharacterLevel);
        Assert.Null(profile.AvatarUrl);
    }

    [Fact]
    public void MapScore_maps_all_fields_from_catalog_and_score()
    {
        var score = ChuniTestData.Score(
            id: 982,
            levelIndex: 3,
            rating: 17.85,
            score: 1010000,
            overPower: 93.5,
            clear: "catastrophy",
            fullCombo: "alljusticecritical",
            fullChain: "fullchain",
            rank: "sssp",
            level: "15+");

        var mapped = ChuniMapper.MapScore(score, Catalog);

        Assert.Equal(982, mapped.SongId);
        Assert.Equal("The Metaverse", mapped.Title);
        Assert.Equal("Artist X", mapped.Artist);
        Assert.Equal(3, mapped.DifficultyIndex);
        Assert.Equal("Master", mapped.DifficultyName);
        Assert.Equal("15+", mapped.Level);
        Assert.Equal(15.6, mapped.Constant, 6);
        Assert.Equal(1010000, mapped.Score);
        Assert.Equal(17.85, mapped.Rating, 6);
        Assert.Equal(93.5, mapped.OverPower, 6);
        Assert.Equal("catastrophy", mapped.Clear);
        Assert.Equal("alljusticecritical", mapped.FullCombo);
        Assert.Equal("fullchain", mapped.FullChain);
        Assert.Equal("sssp", mapped.Rank);
        Assert.Equal("https://assets2.lxns.net/chunithm/jacket/982.png", mapped.CoverUrl);
        Assert.True(mapped.MetricsAvailable);
        Assert.True(mapped.IsAllJusticeCritical);
        Assert.True(mapped.IsFullCombo);
        Assert.True(mapped.HasFullChain);
    }

    [Fact]
    public void MapScore_without_catalog_uses_score_text_and_zero_constant()
    {
        var score = ChuniTestData.Score(9999, levelIndex: 2, level: "13+", songName: "Unlisted Song", fullCombo: "alljustice", fullChain: "fullchain2");

        var mapped = ChuniMapper.MapScore(score, ChuniSongCatalog.Empty);

        Assert.Equal("Unlisted Song", mapped.Title);
        Assert.Equal(string.Empty, mapped.Artist);
        Assert.Equal(0d, mapped.Constant);
        Assert.Equal("13+", mapped.Level);
        Assert.Equal(2, mapped.DifficultyIndex);
        Assert.Equal("Expert", mapped.DifficultyName);
        Assert.Equal("https://assets2.lxns.net/chunithm/jacket/9999.png", mapped.CoverUrl);
        Assert.True(mapped.IsAllJustice);
        Assert.False(mapped.IsAllJusticeCritical);
        Assert.True(mapped.HasFullChain);
        Assert.True(mapped.MetricsAvailable);
    }

    [Theory]
    [InlineData(4, "Ultima", 5001, 14.9)]
    [InlineData(5, "World's End", 5002, 14.0)]
    public void MapScore_maps_ultima_and_worlds_end_from_catalog(int index, string expectedName, int songId, double expectedConstant)
    {
        var mapped = ChuniMapper.MapScore(ChuniTestData.Score(songId, levelIndex: index), Catalog);

        Assert.Equal(index, mapped.DifficultyIndex);
        Assert.Equal(expectedName, mapped.DifficultyName);
        Assert.Equal(expectedConstant, mapped.Constant, 6);
        Assert.Equal(songId == 5001 ? "Ultima Song" : "World Song", mapped.Title);
    }

    [Fact]
    public void MapScore_out_of_range_index_is_unknown_and_never_borrows_catalog_data()
    {
        var score = ChuniTestData.Score(982, levelIndex: 9, level: "raw level", songName: "Raw Song");

        var mapped = ChuniMapper.MapScore(score, Catalog);

        Assert.Equal(9, mapped.DifficultyIndex);
        Assert.Equal("Unknown", mapped.DifficultyName);
        Assert.Equal("Raw Song", mapped.Title);
        Assert.Equal(string.Empty, mapped.Artist);
        Assert.Equal(0d, mapped.Constant);
        Assert.Equal("raw level", mapped.Level);
        Assert.True(mapped.MetricsAvailable);
    }

    [Fact]
    public void MapScore_preserves_raw_full_combo_case_and_handles_null_clear_rank_chain()
    {
        var mapped = ChuniMapper.MapScore(
            ChuniTestData.Score(982, clear: null, fullCombo: "ALLJUSTICE", fullChain: null, rank: null),
            Catalog);

        Assert.Equal(string.Empty, mapped.Clear);
        Assert.Equal("ALLJUSTICE", mapped.FullCombo);
        Assert.Null(mapped.FullChain);
        Assert.Equal(string.Empty, mapped.Rank);
        Assert.True(mapped.IsAllJustice);
        Assert.False(mapped.IsAllJusticeCritical);
        Assert.True(mapped.IsFullCombo);
        Assert.False(mapped.HasFullChain);

        var none = ChuniMapper.MapScore(ChuniTestData.Score(982, fullCombo: null, fullChain: null), Catalog);
        Assert.Null(none.FullCombo);
        Assert.Null(none.FullChain);
        Assert.False(none.IsFullCombo);
        Assert.False(none.HasFullChain);
    }

    [Fact]
    public void MapSimpleScore_marks_metrics_unavailable_and_keeps_clear_chain_rank()
    {
        var simple = ChuniTestData.Simple(982, levelIndex: 3, clear: "hard", fullCombo: "fullcombo", fullChain: "fullchain2", rank: "sss");

        var mapped = ChuniMapper.MapSimpleScore(simple, Catalog);

        Assert.Equal(982, mapped.SongId);
        Assert.Equal("The Metaverse", mapped.Title);
        Assert.Equal("Artist X", mapped.Artist);
        Assert.Equal(3, mapped.DifficultyIndex);
        Assert.Equal("Master", mapped.DifficultyName);
        Assert.Equal("15", mapped.Level);
        Assert.Equal(15.6, mapped.Constant, 6);
        Assert.Equal(0, mapped.Score);
        Assert.Equal(0d, mapped.Rating);
        Assert.Equal(0d, mapped.OverPower);
        Assert.Equal("hard", mapped.Clear);
        Assert.Equal("fullcombo", mapped.FullCombo);
        Assert.Equal("fullchain2", mapped.FullChain);
        Assert.Equal("sss", mapped.Rank);
        Assert.Equal("https://assets2.lxns.net/chunithm/jacket/982.png", mapped.CoverUrl);
        Assert.False(mapped.MetricsAvailable);
        Assert.True(mapped.IsFullCombo);
        Assert.True(mapped.HasFullChain);
    }

    [Fact]
    public void MapSimpleScore_handles_null_clear_full_combo_full_chain_rank()
    {
        var mapped = ChuniMapper.MapSimpleScore(ChuniTestData.Simple(982, clear: null, fullCombo: null, fullChain: null, rank: null), Catalog);

        Assert.Equal(string.Empty, mapped.Clear);
        Assert.Null(mapped.FullCombo);
        Assert.Null(mapped.FullChain);
        Assert.Equal(string.Empty, mapped.Rank);
        Assert.False(mapped.MetricsAvailable);
        Assert.Equal(0, mapped.Score);
        Assert.Equal(0d, mapped.Rating);
        Assert.Equal(0d, mapped.OverPower);
    }

    [Fact]
    public void MapRatingTrend_sorts_by_date_ascending_and_maps_nullable_ratings()
    {
        var mapped = ChuniMapper.MapRatingTrend(new[]
        {
            new LxnsChuniRatingTrendPoint { Date = "2026-12-19", Rating = 17.41, BestsRating = 17.85, SelectionsRating = 16.5, RecentsRating = null, NewBestsRating = 17.2 },
            new LxnsChuniRatingTrendPoint { Date = "2026-12-17", Rating = 17.10, BestsRating = 17.50, SelectionsRating = null, RecentsRating = 16.1, NewBestsRating = null },
            new LxnsChuniRatingTrendPoint { Date = "2026-12-18", Rating = 17.25, BestsRating = 17.70, SelectionsRating = 16.3, RecentsRating = 16.0, NewBestsRating = 17.0 },
        });

        Assert.Equal(new[] { "2026-12-17", "2026-12-18", "2026-12-19" }, mapped.Select(p => p.Date).ToArray());
        Assert.Equal(new ChuniRatingTrendPoint("2026-12-19", 17.41, 17.85, 16.5, null, 17.2), mapped[2]);
        Assert.Equal(17.10, mapped[0].Rating, 6);
        Assert.Equal(17.50, mapped[0].BestsRating, 6);
        Assert.Equal(0d, mapped[0].SelectionsRating);
        Assert.Equal(16.1, mapped[0].RecentsRating);
        Assert.Null(mapped[0].NewBestsRating);
    }

    [Fact]
    public void MapRatingTrend_handles_single_empty_null_and_unparseable_dates()
    {
        var single = ChuniMapper.MapRatingTrend(new[]
        {
            new LxnsChuniRatingTrendPoint { Date = "2026-12-19", Rating = 17.41, BestsRating = 17.85, SelectionsRating = 16.5 },
        });
        Assert.Equal("2026-12-19", Assert.Single(single).Date);
        Assert.Empty(ChuniMapper.MapRatingTrend(Array.Empty<LxnsChuniRatingTrendPoint>()));
        Assert.Empty(ChuniMapper.MapRatingTrend(null));

        var weird = ChuniMapper.MapRatingTrend(new[]
        {
            new LxnsChuniRatingTrendPoint { Date = "not-a-date", Rating = 1, BestsRating = 1 },
            new LxnsChuniRatingTrendPoint { Date = "2026-12-19", Rating = 2, BestsRating = 2 },
            new LxnsChuniRatingTrendPoint { Date = "also-not-a-date", Rating = 3, BestsRating = 3 },
        });
        Assert.Equal(new[] { "2026-12-19", "also-not-a-date", "not-a-date" }, weird.Select(p => p.Date).ToArray());
    }

    [Fact]
    public void MapHistory_maps_scores_and_orders_oldest_to_newest_using_played_at_precedence()
    {
        var newest = ChuniTestData.WithTimes(ChuniTestData.Score(1, 3, 17.85, 1010000, 93.5), playTime: "2026-12-19T07:55:00Z", uploadTime: "2026-12-19T10:23:31Z");
        var uploadOnly = ChuniTestData.WithTimes(ChuniTestData.Score(2, 2, 16.5, 1005000, 50.0, fullCombo: "fullcombo", fullChain: null), uploadTime: "2026-12-18T12:00:00Z", lastPlayedTime: "2026-12-17T00:00:00Z");
        var lastOnly = ChuniTestData.WithTimes(ChuniTestData.Score(3, 4, 16.0, 1000000, 40.0, fullCombo: null, fullChain: null), lastPlayedTime: "2026-12-17T08:00:00Z");
        var noTime = ChuniTestData.Score(4, 0, 15.0, 990000, 30.0, fullCombo: "alljustice", fullChain: "fullchain2");

        // API order is newest first; output must be oldest -> newest.
        var history = ChuniMapper.MapHistory(new[] { newest, uploadOnly, lastOnly, noTime }, ChuniTestData.FullCatalog);

        Assert.Equal(new[] { 4, 3, 2, 1 }, history.Select(h => h.Chart.SongId).ToArray());
        Assert.Equal(DateTimeOffset.MinValue, history[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 8, 0, 0, TimeSpan.Zero), history[1].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero), history[2].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 55, 0, TimeSpan.Zero), history[3].PlayedAt);

        var chart = history[3].Chart;
        Assert.Equal("Chuni Song 1", chart.Title);
        Assert.Equal("Chuni Artist 1", chart.Artist);
        Assert.Equal("15+", chart.Level);
        Assert.Equal(15.0, chart.Constant, 6);
        Assert.Equal(17.85, chart.Rating, 6);
        Assert.Equal(1010000, chart.Score);
        Assert.Equal(93.5, chart.OverPower, 6);
        Assert.Equal("Master", chart.DifficultyName);
        Assert.Equal("https://assets2.lxns.net/chunithm/jacket/1.png", chart.CoverUrl);
        Assert.True(chart.MetricsAvailable);
        Assert.True(chart.IsAllJusticeCritical);
        Assert.True(history[0].Chart.HasFullChain);
        Assert.True(history[0].Chart.IsAllJustice);
        Assert.Equal(990000, history[0].Chart.Score);
    }

    [Fact]
    public void MapHistory_handles_empty_and_null_inputs()
    {
        Assert.Empty(ChuniMapper.MapHistory(Array.Empty<LxnsChuniScore>(), ChuniTestData.FullCatalog));
        Assert.Empty(ChuniMapper.MapHistory(null, ChuniTestData.FullCatalog));
    }

    [Fact]
    public void ChuniSongCatalog_builds_from_difficulties_array_and_skips_invalid_entries()
    {
        var catalog = new ChuniSongCatalog(new[]
        {
            new LxnsChuniSong
            {
                Id = 10,
                Title = "Title A",
                Artist = "Artist A",
                Difficulties = new List<LxnsChuniDifficulty>
                {
                    new() { Difficulty = 0, Level = "4", LevelValue = 4 },
                    new() { Difficulty = 3, Level = "12+", LevelValue = 12.5 },
                    new() { Difficulty = 5, Level = "14", LevelValue = 14.0 },
                    new() { Difficulty = 7, Level = "bad", LevelValue = 99 },
                    new() { Difficulty = -1, Level = "bad", LevelValue = 98 },
                },
            },
            new LxnsChuniSong { Id = 11, Title = "Title B", Artist = "Artist B", Difficulties = null },
            new LxnsChuniSong
            {
                Id = 12,
                Title = "Title C",
                Artist = "Artist C",
                Difficulties = new List<LxnsChuniDifficulty>
                {
                    new() { Difficulty = 3, Level = "first", LevelValue = 13.7 },
                    new() { Difficulty = 3, Level = "second", LevelValue = 14.0 },
                },
            },
        });

        Assert.Equal(3, catalog.SongCount);
        Assert.True(catalog.TryGetChart(10, 0, out var basic));
        Assert.Equal(new ChuniChartMetadata("Title A", "Artist A", "4", 4), basic);
        Assert.True(catalog.TryGetChart(10, 3, out var master));
        Assert.Equal(new ChuniChartMetadata("Title A", "Artist A", "12+", 12.5), master);
        Assert.True(catalog.TryGetChart(10, 5, out var worldsEnd));
        Assert.Equal(14.0, worldsEnd.Constant);
        Assert.False(catalog.TryGetChart(10, 4, out _));
        Assert.False(catalog.TryGetChart(10, 7, out _));
        Assert.False(catalog.TryGetChart(10, -1, out _));
        Assert.False(catalog.TryGetChart(11, 3, out _));
        Assert.True(catalog.TryGetChart(12, 3, out var firstWins));
        Assert.Equal("first", firstWins.Level);
        Assert.Equal(13.7, firstWins.Constant);
    }

    [Fact]
    public void ChuniSongCatalog_empty_handles_nulls_and_zero_songs()
    {
        Assert.Equal(0, ChuniSongCatalog.Empty.SongCount);
        Assert.False(ChuniSongCatalog.Empty.TryGetChart(1, 3, out _));
        var catalog = new ChuniSongCatalog(null);
        Assert.Equal(0, catalog.SongCount);
        var withNullEntry = new ChuniSongCatalog(new LxnsChuniSong[] { null!, new() { Id = 1, Title = "T" } });
        Assert.Equal(1, withNullEntry.SongCount);
    }
}
