using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Presentation;

public static class ScoreSort
{
    public static IReadOnlyList<ChartScore> Apply(IEnumerable<ChartScore> source, string mode)
    {
        if (source is null) return Array.Empty<ChartScore>();

        var scores = source.Where(score => score is not null);
        return mode switch
        {
            "score" => scores.OrderByDescending(score => score.Achievements)
                .ThenByDescending(score => score.DxRating)
                .ThenByDescending(score => score.Constant)
                .ThenBy(score => score.SongId)
                .ToList(),
            "constant" => scores.OrderByDescending(score => score.Constant)
                .ThenByDescending(score => score.DxRating)
                .ThenByDescending(score => (int)score.Difficulty)
                .ThenBy(score => score.SongId)
                .ToList(),
            "difficulty" => scores.OrderByDescending(score => (int)score.Difficulty)
                .ThenByDescending(score => score.Constant)
                .ThenByDescending(score => score.DxRating)
                .ThenBy(score => score.SongId)
                .ToList(),
            _ => scores.OrderByDescending(score => score.DxRating)
                .ThenByDescending(score => score.Achievements)
                .ThenByDescending(score => score.Constant)
                .ThenBy(score => score.SongId)
                .ToList(),
        };
    }

    public static IReadOnlyList<ChuniChartScore> Apply(IEnumerable<ChuniChartScore> source, string mode)
    {
        if (source is null) return Array.Empty<ChuniChartScore>();

        var scores = source.Where(score => score is not null);
        return mode switch
        {
            "score" => scores.OrderByDescending(score => score.Score)
                .ThenByDescending(score => score.Rating)
                .ThenByDescending(score => score.Constant)
                .ThenBy(score => score.SongId)
                .ToList(),
            "constant" => scores.OrderByDescending(score => score.Constant)
                .ThenByDescending(score => score.Rating)
                .ThenByDescending(score => score.DifficultyIndex)
                .ThenBy(score => score.SongId)
                .ToList(),
            "difficulty" => scores.OrderByDescending(score => score.DifficultyIndex)
                .ThenByDescending(score => score.Constant)
                .ThenByDescending(score => score.Rating)
                .ThenBy(score => score.SongId)
                .ToList(),
            _ => scores.OrderByDescending(score => score.Rating)
                .ThenByDescending(score => score.Score)
                .ThenByDescending(score => score.Constant)
                .ThenBy(score => score.SongId)
                .ToList(),
        };
    }
}
