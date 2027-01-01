namespace FlexScoreboard.Backend.Lxns;

/// <summary>CHUNITHM upstream developer API surface used by the Chunithm snapshot service.</summary>
public interface IChuniApi
{
    Task<LxnsChuniPlayer> GetChuniPlayerByFriendCodeAsync(string friendCode, CancellationToken ct);

    Task<LxnsChuniPlayer> GetChuniPlayerByQqAsync(string qq, CancellationToken ct);

    Task<LxnsChuniBests> GetChuniBestsAsync(string friendCode, CancellationToken ct);

    Task<List<LxnsChuniScore>> GetChuniRecentsAsync(string friendCode, CancellationToken ct);

    Task<List<LxnsChuniSimpleScore>> GetChuniSimpleScoresAsync(string friendCode, CancellationToken ct);

    Task<List<LxnsChuniRatingTrendPoint>> GetChuniRatingTrendAsync(string friendCode, CancellationToken ct);

    Task<Dictionary<string, int>> GetChuniUploadHeatmapAsync(string friendCode, CancellationToken ct);

    Task<List<LxnsChuniScore>> GetChuniScoreHistoryAsync(string friendCode, int songId, int levelIndex, CancellationToken ct);

    Task<LxnsChuniSongListResponse> GetChuniSongListAsync(CancellationToken ct);
}
