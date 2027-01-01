using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;
using Microsoft.Extensions.Logging;

namespace FlexScoreboard.Backend.Tests;

internal sealed record ChartDef(int Id, string Title, string Artist, ChartType Type, int Index, string Level, double Constant);

internal static class TestData
{
    private static readonly Lazy<SongCatalog> FullCatalogLazy = new(BuildFullCatalog);

    /// <summary>Catalog with songs 1..400, each having all 5 standard and 5 DX difficulties (constant 13.7).</summary>
    public static SongCatalog FullCatalog => FullCatalogLazy.Value;

    public static readonly DateTimeOffset FetchedAt = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    public static SongCatalog Catalog(params ChartDef[] defs)
    {
        var songs = defs.GroupBy(d => d.Id).Select(group =>
        {
            var first = group.First();
            var difficulties = new LxnsSongDifficulties();
            foreach (var def in group)
            {
                var entry = new LxnsDifficulty { Difficulty = def.Index, Level = def.Level, LevelValue = def.Constant };
                switch (def.Type)
                {
                    case ChartType.Standard:
                        (difficulties.Standard ??= new List<LxnsDifficulty>()).Add(entry);
                        break;
                    case ChartType.Dx:
                        (difficulties.Dx ??= new List<LxnsDifficulty>()).Add(entry);
                        break;
                    case ChartType.Utage:
                        (difficulties.Utage ??= new List<LxnsDifficulty>()).Add(entry);
                        break;
                }
            }

            return new LxnsSong { Id = group.Key, Title = first.Title, Artist = first.Artist, Difficulties = difficulties };
        }).ToList();

        return new SongCatalog(songs, Array.Empty<LxnsCourse>());
    }

    public static SongCatalog CourseCatalog(params (int Rank, string Name)[] courses)
        => new(Array.Empty<LxnsSong>(), courses.Select(c => new LxnsCourse { CourseRank = c.Rank, Name = c.Name }));

    public static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static LxnsPlayer Player() => new()
    {
        Name = "理论值",
        Rating = 16633,
        FriendCode = 888888888888888,
        CourseRank = 23,
        ClassRank = 25,
        Star = 0,
        Trophy = new LxnsTrophy { Name = "理论值" },
        Icon = new LxnsIcon { Id = 1 },
        UploadTime = Json("\"2026-12-19T09:57:59Z\""),
    };

    public static LxnsScore Score(
        int id,
        string type = "dx",
        int levelIndex = 3,
        double achievements = 100.5,
        double dxRating = 300.0,
        string? fc = "app",
        string? fs = "fsdp",
        int dxScore = 2000,
        int dxStar = 4) => new()
    {
        Id = id,
        SongName = $"Raw Song {id}",
        Level = "raw",
        LevelIndex = levelIndex,
        Achievements = achievements,
        Fc = fc,
        Fs = fs,
        DxScore = dxScore,
        DxStar = dxStar,
        DxRating = dxRating,
        Type = type,
    };

    public static LxnsSimpleScore Simple(int id, string type = "dx", int levelIndex = 3, string? fc = "fc", string? fs = "fsd") => new()
    {
        Id = id,
        SongName = $"Raw Simple {id}",
        Level = "raw",
        LevelIndex = levelIndex,
        Fc = fc,
        Fs = fs,
        Type = type,
    };

    public static LxnsBestScores Bests(IEnumerable<LxnsScore> dx, IEnumerable<LxnsScore> standard)
    {
        var dxList = dx.ToList();
        var standardList = standard.ToList();
        return new LxnsBestScores
        {
            Dx = dxList,
            Standard = standardList,
            DxTotal = dxList.Sum(score => (int)Math.Floor(score.DxRating)),
            StandardTotal = standardList.Sum(score => (int)Math.Floor(score.DxRating)),
        };
    }

    /// <summary>
    /// Sample-like fixture: 15 DX (floored ratings sum 4921) + 35 standard (sum 11712), all AP+.
    /// </summary>
    public static LxnsBestScores SampleBests()
    {
        var dxRatings = new[] { 339, 338, 337, 336, 335, 334, 332, 330, 328, 326, 324, 322, 320, 318, 302 };
        var standardRatings = new[] { 342, 341, 341 }.Concat(Enumerable.Repeat(334, 32)).ToArray();

        var dx = dxRatings.Select((rating, index) => Score(
            id: index + 1,
            type: "dx",
            levelIndex: 3,
            achievements: 101,
            dxRating: rating + 0.68,
            fc: "app",
            fs: "fsdp",
            dxScore: 2500,
            dxStar: 5)).ToList();
        dx[0] = Score(1, "dx", levelIndex: 4, achievements: 101, dxRating: 339.68, fc: "app", fs: "fsdp", dxScore: 2666, dxStar: 5);

        var standard = standardRatings.Select((rating, index) => Score(
            id: 101 + index,
            type: "standard",
            levelIndex: 4,
            achievements: 101,
            dxRating: rating + 0.68,
            fc: "app",
            fs: "fsdp",
            dxScore: 2600,
            dxStar: 5)).ToList();

        return Bests(dx, standard);
    }

    private static SongCatalog BuildFullCatalog()
    {
        var songs = new List<LxnsSong>();
        for (var id = 1; id <= 400; id++)
        {
            songs.Add(new LxnsSong
            {
                Id = id,
                Title = $"Song {id}",
                Artist = $"Artist {id}",
                Difficulties = new LxnsSongDifficulties
                {
                    Standard = Enumerable.Range(0, 5).Select(i => new LxnsDifficulty { Difficulty = i, Level = "13+", LevelValue = 13.7 }).ToList(),
                    Dx = Enumerable.Range(0, 5).Select(i => new LxnsDifficulty { Difficulty = i, Level = "13+", LevelValue = 13.7 }).ToList(),
                },
            });
        }

        return new SongCatalog(songs, new[] { new LxnsCourse { CourseRank = 23, Name = "里皆传" } });
    }
}

internal sealed class CapturingLogger<T> : ILogger<T>
{
    private readonly ConcurrentQueue<string> _messages = new();

    public IReadOnlyList<string> Messages => _messages.ToArray();

    public string AllText => string.Join("\n", _messages);

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => _messages.Enqueue(formatter(state, exception));
}

internal sealed class FakeMetadataSource : IMetadataSource
{
    private readonly Func<CancellationToken, Task<SongCatalog>> _load;
    private int _loadCount;

    public FakeMetadataSource(Func<CancellationToken, Task<SongCatalog>> load)
    {
        _load = load;
    }

    public int LoadCount => Volatile.Read(ref _loadCount);

    public Task<SongCatalog> LoadAsync(CancellationToken ct)
    {
        Interlocked.Increment(ref _loadCount);
        return _load(ct);
    }

    public static FakeMetadataSource Returning(SongCatalog catalog) => new(_ => Task.FromResult(catalog));

    public static FakeMetadataSource Throwing(Exception exception) => new(_ => Task.FromException<SongCatalog>(exception));
}

internal sealed class MutableTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public MutableTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

internal sealed class FakeLxnsApi : ILxnsApi
{
    private readonly object _sync = new();
    private readonly List<string> _calls = new();

    public FakeLxnsApi()
    {
        PlayerByFriendCode = (_, _) => Task.FromResult(TestData.Player());
        PlayerByQq = (_, _) => Task.FromResult(new LxnsPlayer
        {
            Name = "QQ 玩家",
            Rating = 15000,
            FriendCode = 888888888888888,
            CourseRank = 22,
            ClassRank = 20,
            Star = 0,
            Trophy = new LxnsTrophy { Name = "测试称号" },
            Icon = new LxnsIcon { Id = 2 },
        });
        Bests = (_, _) => Task.FromResult(TestData.SampleBests());
        ApBests = (_, _) => Task.FromException<LxnsBestScores>(new UpstreamException(UpstreamFailureKind.NotFound, 404));
        Recents = (_, _) => Task.FromException<List<LxnsScore>>(new UpstreamException(UpstreamFailureKind.NotFound, 404));
        SimpleScores = (_, _) => Task.FromException<List<LxnsSimpleScore>>(new UpstreamException(UpstreamFailureKind.NotFound, 404));
        Trend = (_, _, _) => Task.FromResult(new List<LxnsRatingTrendPoint>());
        Heatmap = (_, _) => Task.FromResult(new Dictionary<string, int>());
        History = (_, _, _, _, _) => Task.FromResult(new List<LxnsScore>());
        Songs = _ => Task.FromResult(new LxnsSongListResponse());
        Courses = _ => Task.FromResult(new LxnsCourseListResponse());
    }

    public Func<string, CancellationToken, Task<LxnsPlayer>> PlayerByFriendCode { get; set; }

    public Func<string, CancellationToken, Task<LxnsPlayer>> PlayerByQq { get; set; }

    public Func<string, CancellationToken, Task<LxnsBestScores>> Bests { get; set; }

    public Func<string, CancellationToken, Task<LxnsBestScores>> ApBests { get; set; }

    public Func<string, CancellationToken, Task<List<LxnsScore>>> Recents { get; set; }

    public Func<string, CancellationToken, Task<List<LxnsSimpleScore>>> SimpleScores { get; set; }

    public Func<string, string?, CancellationToken, Task<List<LxnsRatingTrendPoint>>> Trend { get; set; }

    public Func<string, CancellationToken, Task<Dictionary<string, int>>> Heatmap { get; set; }

    public Func<string, int, string, int, CancellationToken, Task<List<LxnsScore>>> History { get; set; }

    public Func<CancellationToken, Task<LxnsSongListResponse>> Songs { get; set; }

    public Func<CancellationToken, Task<LxnsCourseListResponse>> Courses { get; set; }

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

    public Task<LxnsPlayer> GetPlayerByFriendCodeAsync(string friendCode, CancellationToken ct)
    {
        Record("player_friendCode:" + friendCode);
        return PlayerByFriendCode(friendCode, ct);
    }

    public Task<LxnsPlayer> GetPlayerByQqAsync(string qq, CancellationToken ct)
    {
        Record("player_qq:" + qq);
        return PlayerByQq(qq, ct);
    }

    public Task<LxnsBestScores> GetBestsAsync(string friendCode, CancellationToken ct)
    {
        Record("bests:" + friendCode);
        return Bests(friendCode, ct);
    }

    public Task<LxnsBestScores> GetApBestsAsync(string friendCode, CancellationToken ct)
    {
        Record("bests_ap:" + friendCode);
        return ApBests(friendCode, ct);
    }

    public Task<List<LxnsScore>> GetRecentsAsync(string friendCode, CancellationToken ct)
    {
        Record("recents:" + friendCode);
        return Recents(friendCode, ct);
    }

    public Task<List<LxnsSimpleScore>> GetSimpleScoresAsync(string friendCode, CancellationToken ct)
    {
        Record("scores:" + friendCode);
        return SimpleScores(friendCode, ct);
    }

    public Task<List<LxnsRatingTrendPoint>> GetRatingTrendAsync(string friendCode, string? version, CancellationToken ct)
    {
        Record("trend:" + friendCode);
        return Trend(friendCode, version, ct);
    }

    public Task<Dictionary<string, int>> GetUploadHeatmapAsync(string friendCode, CancellationToken ct)
    {
        Record("heatmap:" + friendCode);
        return Heatmap(friendCode, ct);
    }

    public Task<List<LxnsScore>> GetScoreHistoryAsync(string friendCode, int songId, string songType, int levelIndex, CancellationToken ct)
    {
        Record($"score_history:{friendCode}:{songId}:{songType}:{levelIndex}");
        return History(friendCode, songId, songType, levelIndex, ct);
    }

    public Task<LxnsSongListResponse> GetSongListAsync(CancellationToken ct)
    {
        Record("song_list");
        return Songs(ct);
    }

    public Task<LxnsCourseListResponse> GetCourseListAsync(CancellationToken ct)
    {
        Record("course_list");
        return Courses(ct);
    }

    private void Record(string call)
    {
        lock (_sync)
        {
            _calls.Add(call);
        }
    }
}

internal sealed record CapturedRequest(string Method, string Url, bool HasAuthorization, string[] AuthorizationValues);

internal sealed class StubHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;
    private readonly List<CapturedRequest> _requests = new();

    public StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        _handler = handler;
    }

    public StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        : this((request, _) => Task.FromResult(handler(request)))
    {
    }

    public IReadOnlyList<CapturedRequest> Requests
    {
        get
        {
            lock (_requests)
            {
                return _requests.ToArray();
            }
        }
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var hasAuthorization = request.Headers.TryGetValues("Authorization", out var values);
        lock (_requests)
        {
            _requests.Add(new CapturedRequest(
                request.Method.Method,
                request.RequestUri!.ToString(),
                hasAuthorization,
                hasAuthorization ? values!.ToArray() : Array.Empty<string>()));
        }

        return _handler(request, cancellationToken);
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Ok(string json) => Json(HttpStatusCode.OK, json);
}
