using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Core.Tests;

public class ChuniRatingTests
{
    [Fact]
    public void PlayerRating_averages_fifty_slots_and_counts_empty_slots_as_zero()
    {
        var best = new[]
        {
            Chart(1, 3, 17.00),
            Chart(2, 3, 16.00),
        };
        var fresh = new[] { Chart(9, 3, 15.00) };

        Assert.Equal(33.00, ChuniRating.FrameSum(best, ChuniRating.BestFrame), 6);
        Assert.Equal(33.00 / 30, ChuniRating.FrameAverage(best, ChuniRating.BestFrame), 6);
        Assert.Equal((33.00 + 15.00) / 50, ChuniRating.PlayerRating(best, fresh), 6);
    }

    [Fact]
    public void FrameSum_keeps_one_chart_and_drops_worlds_end()
    {
        var charts = new[]
        {
            Chart(1, 3, 15.00),
            Chart(1, 3, 16.50),
            Chart(1, 4, 17.00),
            Chart(2, 5, 20.00),
        };

        Assert.Equal(16.50 + 17.00, ChuniRating.FrameSum(charts, 30), 6);
    }

    private static ChuniChartScore Chart(int songId, int difficulty, double rating) => new(
        songId, "t", "a", difficulty, "Master", "15", 15, 1_009_000, rating, 0, "", null, null, "sssp", null);
}
