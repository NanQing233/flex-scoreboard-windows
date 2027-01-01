using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.SampleData;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Core.Tests;

public class SampleScoreStoreTests
{
    [Fact]
    public void BestLists_HaveRequiredCounts_Types_AndOrdering()
    {
        var store = SampleScoreStore.Create();

        Assert.Equal(60, store.AllScores.Count);
        Assert.Equal(15, store.Best15.Count);
        Assert.Equal(35, store.Best35.Count);
        Assert.All(store.Best15, score => Assert.Equal(ChartType.Dx, score.Type));
        Assert.All(store.Best35, score => Assert.Equal(ChartType.Standard, score.Type));
        Assert.Equal(store.Best15.Select(s => s.DxRating).OrderByDescending(x => x), store.Best15.Select(s => s.DxRating));
        Assert.Equal(store.Best35.Select(s => s.DxRating).OrderByDescending(x => x), store.Best35.Select(s => s.DxRating));
    }

    [Fact]
    public void Rating_EqualsSumOfBest15AndBest35()
    {
        var store = SampleScoreStore.Create();
        var expected = store.Best15.Sum(s => s.DxRating) + store.Best35.Sum(s => s.DxRating);

        Assert.Equal(expected, store.Best15Total + store.Best35Total);
        Assert.Equal(expected, store.TotalRating);
        Assert.Equal(expected, store.Player.Rating);
    }

    [Fact]
    public void EveryScore_HasAUniqueChartIdentity_AndSampleCover()
    {
        var store = SampleScoreStore.Create();
        var keys = store.AllScores.Select(s => (s.SongId, s.Type, s.Difficulty)).ToList();

        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(store.AllScores, score =>
        {
            Assert.False(string.IsNullOrWhiteSpace(score.Title));
            Assert.False(string.IsNullOrWhiteSpace(score.Artist));
            Assert.False(string.IsNullOrWhiteSpace(score.Level));
            Assert.InRange(score.Achievements, 0, 101.0);
            Assert.Matches(@"^cover_\d+\.png$", score.CoverAssetName);
        });
    }

    [Fact]
    public void AllPerfectList_UsesApAndApPlus_AndIsSubsetOfFullComboList()
    {
        var store = SampleScoreStore.Create();
        var documentedAp = store.AllScores.Where(s => s.Fc is FcType.Ap or FcType.ApPlus).ToList();

        Assert.NotEmpty(store.AllPerfectScores);
        Assert.All(store.AllPerfectScores, score => Assert.True(score.Fc is FcType.Ap or FcType.ApPlus));
        Assert.Contains(documentedAp, s => s.Fc == FcType.ApPlus);
        Assert.Equal(documentedAp.Count, store.AllPerfectScores.Count);
        Assert.All(documentedAp, score => Assert.Contains(store.AllPerfectScores, s => s == score));
        Assert.Equal(store.AllScores.Count(s => s.Fc != FcType.None), store.FullComboScores.Count);
        Assert.All(documentedAp, score => Assert.Contains(store.FullComboScores, s => s == score));
        Assert.Contains(store.FullComboScores, s => s.Fc == FcType.Fc);
        Assert.Contains(store.FullComboScores, s => s.Fc == FcType.FcPlus);
        Assert.Contains(store.FullComboScores, s => s.Fc == FcType.Ap);
        Assert.Contains(store.FullComboScores, s => s.Fc == FcType.ApPlus);
    }

    [Fact]
    public void Recents_AreNewestFirst_AndRespectConfiguredCount()
    {
        var store = SampleScoreStore.Create();

        Assert.Equal(50, store.Recents.Count);
        Assert.Equal(store.Recents.Select(r => r.PlayedAt).OrderByDescending(x => x), store.Recents.Select(r => r.PlayedAt));
        Assert.Equal(10, store.GetVisibleRecents().Count);
        Assert.Equal(store.Recents.Take(10), store.GetVisibleRecents());

        store.Settings.RecentCount = 3;
        Assert.Equal(store.Recents.Take(3), store.GetVisibleRecents());

        store.Settings.RecentCount = 50;
        Assert.Equal(store.Recents, store.GetVisibleRecents());

        store.Settings.RecentCount = 0;
        Assert.Single(store.GetVisibleRecents());

        store.Settings.RecentCount = 99;
        Assert.Equal(50, store.GetVisibleRecents().Count);
    }
}

public class AppSettingsTests
{
    [Fact]
    public void Defaults_FollowTheAgreedPrototypeSettings()
    {
        var settings = new AppSettings();

        Assert.Equal(10, settings.RecentCount);
        Assert.False(settings.AutoRefreshEnabled);
        Assert.Equal(10, settings.AutoRefreshMinutes);
        Assert.Equal(1, AppSettings.MinRecentCount);
        Assert.Equal(50, AppSettings.MaxRecentCount);
    }

    [Theory]
    [InlineData(int.MinValue, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(10, 10)]
    [InlineData(50, 50)]
    [InlineData(51, 50)]
    [InlineData(int.MaxValue, 50)]
    public void RecentCount_ClampsToSupportedRange(int requested, int expected)
    {
        var settings = new AppSettings { RecentCount = requested };

        Assert.Equal(expected, settings.RecentCount);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 5)]
    [InlineData(30, 30)]
    [InlineData(1440, 1440)]
    [InlineData(2000, 1440)]
    public void AutoRefreshMinutes_ClampsToFiveThroughOneDay(int requested, int expected)
    {
        var settings = new AppSettings { AutoRefreshMinutes = requested };

        Assert.Equal(expected, settings.AutoRefreshMinutes);
    }
}

public class ScoreSearchServiceTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankKeyword_ReturnsEveryCachedScore(string keyword)
    {
        var store = SampleScoreStore.Create();

        Assert.Equal(store.AllScores.Count, store.Search(new ScoreQuery(Keyword: keyword)).Count);
    }

    [Fact]
    public void Keyword_IsCaseInsensitive_AndSearchesTitleArtistAndDifficulty()
    {
        var store = SampleScoreStore.Create();

        var byTitle = store.Search(new ScoreQuery(Keyword: "pandora"));
        Assert.Contains(byTitle, s => s.Title == "PANDORA PARADOXXX");
        Assert.All(byTitle, s => Assert.Contains("pandora", s.Title, StringComparison.OrdinalIgnoreCase));

        var byArtist = store.Search(new ScoreQuery(Keyword: "team grimoire"));
        Assert.NotEmpty(byArtist);
        Assert.All(byArtist, s => Assert.Contains("Team Grimoire", s.Artist, StringComparison.OrdinalIgnoreCase));

        var byDifficulty = store.Search(new ScoreQuery(Keyword: "Re:Master"));
        Assert.NotEmpty(byDifficulty);
        Assert.All(byDifficulty, s => Assert.Equal(ChartDifficulty.ReMaster, s.Difficulty));

        Assert.Empty(store.Search(new ScoreQuery(Keyword: "definitely-not-a-sample-song")));
    }

    [Fact]
    public void Filters_CanBeCombined()
    {
        var store = SampleScoreStore.Create();
        var query = new ScoreQuery(Type: ChartType.Dx, Difficulty: ChartDifficulty.Master, FcFilter: ScoreFcFilter.AllPerfect);

        var results = store.Search(query);

        Assert.NotEmpty(results);
        Assert.All(results, s =>
        {
            Assert.Equal(ChartType.Dx, s.Type);
            Assert.Equal(ChartDifficulty.Master, s.Difficulty);
            Assert.True(s.IsAllPerfect);
        });
        Assert.True(results.Count < store.AllScores.Count);
    }

    [Theory]
    [InlineData(ScoreFcFilter.FullCombo)]
    [InlineData(ScoreFcFilter.AllPerfect)]
    [InlineData(ScoreFcFilter.NotFullCombo)]
    public void ComboFilters_ReturnExactlyTheMatchingScores(ScoreFcFilter filter)
    {
        var store = SampleScoreStore.Create();
        var expected = store.AllScores.Where(s => filter switch
        {
            ScoreFcFilter.FullCombo => s.IsFullCombo,
            ScoreFcFilter.AllPerfect => s.IsAllPerfect,
            ScoreFcFilter.NotFullCombo => !s.IsFullCombo,
            _ => true,
        }).Select(s => s.DxRating).OrderByDescending(x => x).ToList();

        var results = store.Search(new ScoreQuery(FcFilter: filter));

        Assert.NotEmpty(results);
        Assert.Equal(expected, results.Select(s => s.DxRating).ToList());
    }

    [Fact]
    public void SortModes_OrderTheReturnedList()
    {
        var store = SampleScoreStore.Create();

        var byRating = store.Search(new ScoreQuery(Sort: ScoreSortMode.RatingDescending));
        Assert.Equal(byRating.Select(s => s.DxRating).OrderByDescending(x => x), byRating.Select(s => s.DxRating));

        var byAchievement = store.Search(new ScoreQuery(Sort: ScoreSortMode.AchievementDescending));
        Assert.Equal(byAchievement.Select(s => s.Achievements).OrderByDescending(x => x), byAchievement.Select(s => s.Achievements));

        var byTitle = store.Search(new ScoreQuery(Sort: ScoreSortMode.TitleAscending));
        Assert.Equal(byTitle.Select(s => s.Title).OrderBy(x => x, StringComparer.OrdinalIgnoreCase), byTitle.Select(s => s.Title));
    }

    [Fact]
    public void ConstantDescending_OrdersByConstantThenRatingDifficultyAndSongId()
    {
        var store = SampleScoreStore.Create();
        var expected = store.AllScores
            .OrderByDescending(score => score.Constant)
            .ThenByDescending(score => score.DxRating)
            .ThenByDescending(score => score.Difficulty)
            .ThenBy(score => score.SongId)
            .Select(score => score.SongId);

        var results = store.Search(new ScoreQuery(Sort: ScoreSortMode.ConstantDescending));

        Assert.Equal(expected, results.Select(score => score.SongId));
    }

    [Fact]
    public void DifficultyDescending_OrdersByDifficultyThenConstantRatingAndSongId()
    {
        var store = SampleScoreStore.Create();
        var expected = store.AllScores
            .OrderByDescending(score => score.Difficulty)
            .ThenByDescending(score => score.Constant)
            .ThenByDescending(score => score.DxRating)
            .ThenBy(score => score.SongId)
            .Select(score => score.SongId);

        var results = store.Search(new ScoreQuery(Sort: ScoreSortMode.DifficultyDescending));

        Assert.Equal(expected, results.Select(score => score.SongId));
    }
}

public class ChartModelTests
{
    [Theory]
    [InlineData(101.0, "SSS+")]
    [InlineData(100.5, "SSS+")]
    [InlineData(100.4999, "SSS")]
    [InlineData(100.0, "SSS")]
    [InlineData(99.5, "SS+")]
    [InlineData(99.0, "SS")]
    [InlineData(98.0, "S+")]
    [InlineData(97.0, "S")]
    [InlineData(94.0, "AAA")]
    [InlineData(90.0, "AA")]
    [InlineData(80.0, "A")]
    public void Rate_UsesExpectedThresholds(double achievement, string expected)
    {
        Assert.Equal(expected, ChartScore.RateFor(achievement));
    }

    [Theory]
    [InlineData(FcType.None, "")]
    [InlineData(FcType.Fc, "FC")]
    [InlineData(FcType.FcPlus, "FC+")]
    [InlineData(FcType.Ap, "AP")]
    [InlineData(FcType.ApPlus, "AP+")]
    public void FcBadge_MatchesDocumentedApiValues(FcType fc, string badge)
    {
        Assert.Equal(badge, fc.ToBadgeText());
        Assert.Equal(fc != FcType.None, fc.IsFullCombo());
        Assert.Equal(fc is FcType.Ap or FcType.ApPlus, fc.IsAllPerfect());
    }

    [Fact]
    public void BadgeText_ForSyncTypesAndChartTypes_IsHumanReadable()
    {
        Assert.Equal("FDX+", FsType.FdxPlus.ToBadgeText());
        Assert.Equal("SYNC", FsType.Sync.ToBadgeText());
        Assert.Equal(string.Empty, FsType.None.ToBadgeText());
        Assert.Equal("DX", ChartType.Dx.ToDisplayName());
        Assert.Equal("标准", ChartType.Standard.ToDisplayName());
        Assert.Equal("Re:MASTER", ChartDifficulty.ReMaster.ToShortCode());
    }
}
