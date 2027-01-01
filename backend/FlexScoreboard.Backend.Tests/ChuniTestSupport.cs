using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.Tests;

internal static class ChuniTestData
{
    private static readonly Lazy<ChuniSongCatalog> FullCatalogLazy = new(BuildFullCatalog);

    /// <summary>Catalog with songs 1..500, each having all six difficulty indexes (0..5).</summary>
    public static ChuniSongCatalog FullCatalog => FullCatalogLazy.Value;

    public static readonly DateTimeOffset FetchedAt = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    public static ChuniSongCatalog Catalog(params (int Id, string Title, string Artist, int Index, string Level, double Constant)[] defs)
    {
        var songs = defs.GroupBy(d => d.Id).Select(group =>
        {
            var first = group.First();
            return new LxnsChuniSong
            {
                Id = group.Key,
                Title = first.Title,
                Artist = first.Artist,
                Difficulties = group.Select(d => new LxnsChuniDifficulty
                {
                    Difficulty = d.Index,
                    Level = d.Level,
                    LevelValue = d.Constant,
                }).ToList(),
            };
        }).ToList();

        return new ChuniSongCatalog(songs);
    }

    public static LxnsChuniPlayer Player() => new()
    {
        Name = "理论值",
        Level = 99,
        Rating = 17.41,
        RatingPossession = "rainbow",
        FriendCode = 888888888888888,
        ClassEmblem = new LxnsChuniClassEmblem { Base = 6, Medal = 6 },
        RebornCount = 0,
        OverPower = 126001,
        OverPowerProgress = 100,
        Currency = 0,
        TotalCurrency = 0,
        TotalPlayCount = 0,
        Trophy = new LxnsChuniTrophy { Name = "理论值" },
        Character = new LxnsChuniCharacter { Id = 1, Level = 200 },
        UploadTime = TestData.Json("\"2026-12-19T14:36:10Z\""),
    };

    public static LxnsChuniScore Score(
        int id,
        int levelIndex = 3,
        double rating = 17.5,
        int score = 1010000,
        double overPower = 93.5,
        string? clear = "catastrophy",
        string? fullCombo = "alljusticecritical",
        string? fullChain = "fullchain",
        string? rank = "sssp",
        string? level = "15+",
        string? songName = null) => new()
    {
        Id = id,
        SongName = songName ?? $"Raw Chuni {id}",
        Level = level,
        LevelIndex = levelIndex,
        Score = score,
        Rating = rating,
        OverPower = overPower,
        Clear = clear,
        FullCombo = fullCombo,
        FullChain = fullChain,
        Rank = rank,
    };

    public static LxnsChuniSimpleScore Simple(
        int id,
        int levelIndex = 3,
        string? clear = "catastrophy",
        string? fullCombo = null,
        string? fullChain = null,
        string? rank = "sss") => new()
    {
        Id = id,
        SongName = $"Raw Simple {id}",
        Level = "15",
        LevelIndex = levelIndex,
        Clear = clear,
        FullCombo = fullCombo,
        FullChain = fullChain,
        Rank = rank,
    };

    public static LxnsChuniBests Bests(
        IEnumerable<LxnsChuniScore>? bests = null,
        IEnumerable<LxnsChuniScore>? selections = null,
        IEnumerable<LxnsChuniScore>? newBests = null) => new()
    {
        Bests = (bests ?? Array.Empty<LxnsChuniScore>()).ToList(),
        Selections = (selections ?? Array.Empty<LxnsChuniScore>()).ToList(),
        NewBests = (newBests ?? Array.Empty<LxnsChuniScore>()).ToList(),
    };

    public static LxnsChuniScore WithTimes(LxnsChuniScore score, string? playTime = null, string? uploadTime = null, string? lastPlayedTime = null)
    {
        if (playTime is not null)
        {
            score.PlayTime = TestData.Json("\"" + playTime + "\"");
        }

        if (uploadTime is not null)
        {
            score.UploadTime = TestData.Json("\"" + uploadTime + "\"");
        }

        if (lastPlayedTime is not null)
        {
            score.LastPlayedTime = TestData.Json("\"" + lastPlayedTime + "\"");
        }

        return score;
    }

    private static ChuniSongCatalog BuildFullCatalog()
    {
        var songs = new List<LxnsChuniSong>();
        for (var id = 1; id <= 500; id++)
        {
            songs.Add(new LxnsChuniSong
            {
                Id = id,
                Title = $"Chuni Song {id}",
                Artist = $"Chuni Artist {id}",
                Difficulties = Enumerable.Range(0, 6)
                    .Select(i => new LxnsChuniDifficulty { Difficulty = i, Level = (12 + i).ToString(), LevelValue = 12.0 + i })
                    .ToList(),
            });
        }

        return new ChuniSongCatalog(songs);
    }
}

internal sealed class FakeChuniMetadataSource : IChuniMetadataSource
{
    private readonly Func<CancellationToken, Task<ChuniSongCatalog>> _load;
    private int _loadCount;

    public FakeChuniMetadataSource(Func<CancellationToken, Task<ChuniSongCatalog>> load)
    {
        _load = load;
    }

    public int LoadCount => Volatile.Read(ref _loadCount);

    public Task<ChuniSongCatalog> LoadAsync(CancellationToken ct)
    {
        Interlocked.Increment(ref _loadCount);
        return _load(ct);
    }

    public static FakeChuniMetadataSource Returning(ChuniSongCatalog catalog) => new(_ => Task.FromResult(catalog));

    public static FakeChuniMetadataSource Throwing(Exception exception) => new(_ => Task.FromException<ChuniSongCatalog>(exception));
}

internal sealed class FakeChuniApi : IChuniApi
{
    private readonly object _sync = new();
    private readonly List<string> _calls = new();

    public FakeChuniApi()
    {
        PlayerByFriendCode = (_, _) => Task.FromResult(ChuniTestData.Player());
        PlayerByQq = (_, _) => Task.FromResult(new LxnsChuniPlayer
        {
            Name = "QQ 中二玩家",
            Level = 50,
            Rating = 15.25,
            RatingPossession = "gold",
            FriendCode = 777777777777777,
            ClassEmblem = new LxnsChuniClassEmblem { Base = 3, Medal = 2 },
            RebornCount = 1,
            OverPower = 12345.6,
            OverPowerProgress = 0.62,
            Currency = 3210,
            TotalCurrency = 9876,
            TotalPlayCount = 321,
            Trophy = new LxnsChuniTrophy { Name = "测试称号" },
            Character = new LxnsChuniCharacter { Id = 2, Level = 100 },
        });
        Bests = (_, _) => Task.FromResult(ChuniTestData.Bests(
            bests: new[] { ChuniTestData.Score(1, 3, 17.5) },
            newBests: new[] { ChuniTestData.Score(2, 3, 17.0) }));
        Recents = (_, _) => Task.FromResult(new List<LxnsChuniScore>());
        SimpleScores = (_, _) => Task.FromResult(new List<LxnsChuniSimpleScore>());
        Trend = (_, _) => Task.FromResult(new List<LxnsChuniRatingTrendPoint>());
        Heatmap = (_, _) => Task.FromResult(new Dictionary<string, int>());
        History = (_, songId, levelIndex, _) => Task.FromResult(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(songId, levelIndex, 17.0), playTime: "2026-12-18T10:00:00Z"),
        });
        Songs = _ => Task.FromResult(new LxnsChuniSongListResponse());
    }

    public Func<string, CancellationToken, Task<LxnsChuniPlayer>> PlayerByFriendCode { get; set; }

    public Func<string, CancellationToken, Task<LxnsChuniPlayer>> PlayerByQq { get; set; }

    public Func<string, CancellationToken, Task<LxnsChuniBests>> Bests { get; set; }

    public Func<string, CancellationToken, Task<List<LxnsChuniScore>>> Recents { get; set; }

    public Func<string, CancellationToken, Task<List<LxnsChuniSimpleScore>>> SimpleScores { get; set; }

    public Func<string, CancellationToken, Task<List<LxnsChuniRatingTrendPoint>>> Trend { get; set; }

    public Func<string, CancellationToken, Task<Dictionary<string, int>>> Heatmap { get; set; }

    public Func<string, int, int, CancellationToken, Task<List<LxnsChuniScore>>> History { get; set; }

    public Func<CancellationToken, Task<LxnsChuniSongListResponse>> Songs { get; set; }

    public IReadOnlyList<string> Calls
    {
        get
        {
            lock (_sync)
            {
                return _calls.ToArray();
            }
        }
    }

    public Task<LxnsChuniPlayer> GetChuniPlayerByFriendCodeAsync(string friendCode, CancellationToken ct)
    {
        Record("chuni_player:" + friendCode);
        return PlayerByFriendCode(friendCode, ct);
    }

    public Task<LxnsChuniPlayer> GetChuniPlayerByQqAsync(string qq, CancellationToken ct)
    {
        Record("chuni_player_qq:" + qq);
        return PlayerByQq(qq, ct);
    }

    public Task<LxnsChuniBests> GetChuniBestsAsync(string friendCode, CancellationToken ct)
    {
        Record("chuni_bests:" + friendCode);
        return Bests(friendCode, ct);
    }

    public Task<List<LxnsChuniScore>> GetChuniRecentsAsync(string friendCode, CancellationToken ct)
    {
        Record("chuni_recents:" + friendCode);
        return Recents(friendCode, ct);
    }

    public Task<List<LxnsChuniSimpleScore>> GetChuniSimpleScoresAsync(string friendCode, CancellationToken ct)
    {
        Record("chuni_scores:" + friendCode);
        return SimpleScores(friendCode, ct);
    }

    public Task<List<LxnsChuniRatingTrendPoint>> GetChuniRatingTrendAsync(string friendCode, CancellationToken ct)
    {
        Record("chuni_trend:" + friendCode);
        return Trend(friendCode, ct);
    }

    public Task<Dictionary<string, int>> GetChuniUploadHeatmapAsync(string friendCode, CancellationToken ct)
    {
        Record("chuni_heatmap:" + friendCode);
        return Heatmap(friendCode, ct);
    }

    public Task<List<LxnsChuniScore>> GetChuniScoreHistoryAsync(string friendCode, int songId, int levelIndex, CancellationToken ct)
    {
        Record($"chuni_score_history:{friendCode}:{songId}:{levelIndex}");
        return History(friendCode, songId, levelIndex, ct);
    }

    public Task<LxnsChuniSongListResponse> GetChuniSongListAsync(CancellationToken ct)
    {
        Record("chuni_song_list");
        return Songs(ct);
    }

    private void Record(string call)
    {
        lock (_sync)
        {
            _calls.Add(call);
        }
    }
}
