namespace FlexScoreboard.Core.Models;

/// <summary>
/// CHUNITHM VERSE player rating: the average of 50 slots,
/// Best 30 (old charts) plus New 20 (current-version charts). Empty slots count as 0.
/// World's End is not a rating chart. The same chart is counted once, at its higher rating.
/// </summary>
public static class ChuniRating
{
    public const int BestFrame = 30;
    public const int NewFrame = 20;
    public const int TotalSlots = BestFrame + NewFrame;

    public static double FrameAverage(IEnumerable<ChuniChartScore>? charts, int frameSize)
        => frameSize <= 0 ? 0 : FrameSum(charts, frameSize) / frameSize;

    public static double PlayerRating(IEnumerable<ChuniChartScore>? best30, IEnumerable<ChuniChartScore>? new20)
        => (FrameSum(best30, BestFrame) + FrameSum(new20, NewFrame)) / TotalSlots;

    public static double FrameSum(IEnumerable<ChuniChartScore>? charts, int frameSize)
    {
        if (charts is null || frameSize <= 0)
        {
            return 0;
        }

        var best = new Dictionary<(int SongId, int Difficulty), double>();
        foreach (var chart in charts)
        {
            var rating = SongRating(chart);
            if (chart is null)
            {
                continue;
            }

            var key = (chart.SongId, chart.DifficultyIndex);
            if (!best.TryGetValue(key, out var current) || rating > current)
            {
                best[key] = rating;
            }
        }

        return best.Values.OrderByDescending(value => value).Take(frameSize).Sum();
    }

    private static double SongRating(ChuniChartScore? chart)
    {
        if (chart is null || !chart.MetricsAvailable || chart.DifficultyIndex >= 5)
        {
            return 0;
        }

        var rating = chart.Rating;
        return double.IsFinite(rating) && rating > 0 ? rating : 0;
    }
}
