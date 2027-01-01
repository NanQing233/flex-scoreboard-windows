namespace FlexScoreboard.Backend.Lxns;

/// <summary>Upstream lxns developer API surface used by the snapshot service. Abstracted for offline tests.</summary>
public interface ILxnsApi
{
    Task<LxnsPlayer> GetPlayerByFriendCodeAsync(string friendCode, CancellationToken ct);

    Task<LxnsPlayer> GetPlayerByQqAsync(string qq, CancellationToken ct);

    Task<LxnsBestScores> GetBestsAsync(string friendCode, CancellationToken ct);

    Task<LxnsBestScores> GetApBestsAsync(string friendCode, CancellationToken ct);

    Task<List<LxnsScore>> GetRecentsAsync(string friendCode, CancellationToken ct);

    Task<List<LxnsSimpleScore>> GetSimpleScoresAsync(string friendCode, CancellationToken ct);

    Task<List<LxnsRatingTrendPoint>> GetRatingTrendAsync(string friendCode, string? version, CancellationToken ct);

    Task<Dictionary<string, int>> GetUploadHeatmapAsync(string friendCode, CancellationToken ct);

    Task<List<LxnsScore>> GetScoreHistoryAsync(string friendCode, int songId, string songType, int levelIndex, CancellationToken ct);

    Task<LxnsSongListResponse> GetSongListAsync(CancellationToken ct);

    Task<LxnsCourseListResponse> GetCourseListAsync(CancellationToken ct);
}
