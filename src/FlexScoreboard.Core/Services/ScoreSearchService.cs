using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Core.Services;

public static class ScoreSearchService
{
    /// <summary>Filters the cached local sample scores used by the prototype's search page.</summary>
    public static IReadOnlyList<ChartScore> Filter(IEnumerable<ChartScore> scores, ScoreQuery query)
    {
        ArgumentNullException.ThrowIfNull(scores);
        ArgumentNullException.ThrowIfNull(query);

        var keyword = query.Keyword?.Trim() ?? string.Empty;
        IEnumerable<ChartScore> matches = scores.Where(score => MatchesKeyword(score, keyword));

        if (query.Type is ChartType type)
        {
            matches = matches.Where(score => score.Type == type);
        }

        if (query.Difficulty is ChartDifficulty difficulty)
        {
            matches = matches.Where(score => score.Difficulty == difficulty);
        }

        matches = query.FcFilter switch
        {
            ScoreFcFilter.FullCombo => matches.Where(score => score.IsFullCombo),
            ScoreFcFilter.AllPerfect => matches.Where(score => score.IsAllPerfect),
            ScoreFcFilter.NotFullCombo => matches.Where(score => !score.IsFullCombo),
            _ => matches,
        };

        matches = query.Sort switch
        {
            ScoreSortMode.AchievementDescending => matches
                .OrderByDescending(score => score.Achievements)
                .ThenByDescending(score => score.DxRating)
                .ThenBy(score => score.Title, StringComparer.OrdinalIgnoreCase),
            ScoreSortMode.TitleAscending => matches
                .OrderBy(score => score.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(score => score.Type)
                .ThenBy(score => score.Difficulty),
            ScoreSortMode.ConstantDescending => matches
                .OrderByDescending(score => score.Constant)
                .ThenByDescending(score => score.DxRating)
                .ThenByDescending(score => score.Difficulty)
                .ThenBy(score => score.SongId),
            ScoreSortMode.DifficultyDescending => matches
                .OrderByDescending(score => score.Difficulty)
                .ThenByDescending(score => score.Constant)
                .ThenByDescending(score => score.DxRating)
                .ThenBy(score => score.SongId),
            _ => matches
                .OrderByDescending(score => score.DxRating)
                .ThenByDescending(score => score.Achievements)
                .ThenBy(score => score.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(score => score.Type)
                .ThenBy(score => score.Difficulty),
        };

        return matches.ToList();
    }

    private static bool MatchesKeyword(ChartScore score, string keyword)
    {
        if (keyword.Length == 0)
        {
            return true;
        }

        return score.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || score.Artist.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || score.Difficulty.ToShortCode().Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || score.Difficulty.ToDisplayName().Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || score.Type.ToDisplayName().Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }
}
