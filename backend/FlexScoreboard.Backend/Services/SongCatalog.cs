using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Services;

/// <summary>Identity of one chart: song + chart type + difficulty index.</summary>
public readonly record struct ChartKey(int SongId, ChartType Type, ChartDifficulty Difficulty);

/// <summary>Catalog data for one chart, taken from the public song list.</summary>
public sealed record ChartMetadata(string Title, string Artist, string Level, double Constant);

/// <summary>
/// In-memory lookup built from the public song list and course list. Chart constants come from
/// the song list's <c>level_value</c>; course rank names come from the first course for a rank.
/// </summary>
public sealed class SongCatalog
{
    private readonly IReadOnlyDictionary<ChartKey, ChartMetadata> _charts;
    private readonly IReadOnlyDictionary<int, string> _courseNamesByRank;

    public SongCatalog(IEnumerable<LxnsSong>? songs, IEnumerable<LxnsCourse>? courses)
    {
        var charts = new Dictionary<ChartKey, ChartMetadata>();
        var songIds = new HashSet<int>();

        foreach (var song in songs ?? Enumerable.Empty<LxnsSong>())
        {
            if (song is null)
            {
                continue;
            }

            songIds.Add(song.Id);
            var title = song.Title ?? string.Empty;
            var artist = song.Artist ?? string.Empty;
            AddDifficulties(charts, song.Id, ChartType.Standard, song.Difficulties?.Standard, title, artist);
            AddDifficulties(charts, song.Id, ChartType.Dx, song.Difficulties?.Dx, title, artist);
            AddDifficulties(charts, song.Id, ChartType.Utage, song.Difficulties?.Utage, title, artist);
        }

        _charts = charts;
        SongCount = songIds.Count;

        var courseNames = new Dictionary<int, string>();
        foreach (var course in courses ?? Enumerable.Empty<LxnsCourse>())
        {
            if (course?.CourseRank is int rank && rank > 0 && !string.IsNullOrWhiteSpace(course.Name))
            {
                // Several courses can share a rank; the first one wins.
                courseNames.TryAdd(rank, course.Name.Trim());
            }
        }

        _courseNamesByRank = courseNames;
    }

    public static SongCatalog Empty { get; } = new(Array.Empty<LxnsSong>(), Array.Empty<LxnsCourse>());

    /// <summary>Number of distinct songs known to this catalog. Zero means the catalog is unavailable.</summary>
    public int SongCount { get; }

    public bool TryGetChart(int songId, ChartType type, ChartDifficulty difficulty, out ChartMetadata metadata)
        => _charts.TryGetValue(new ChartKey(songId, type, difficulty), out metadata!);

    /// <summary>Looks up a chart by the raw API level_index (0..4); out-of-range indexes never hit the catalog.</summary>
    public bool TryGetChart(int songId, ChartType type, int levelIndex, out ChartMetadata metadata)
    {
        if (levelIndex is >= 0 and <= 4)
        {
            return _charts.TryGetValue(new ChartKey(songId, type, (ChartDifficulty)levelIndex), out metadata!);
        }

        metadata = null!;
        return false;
    }

    public string GetCourseRankName(int courseRank)
    {
        if (courseRank <= 0)
        {
            return "未设置";
        }

        return _courseNamesByRank.TryGetValue(courseRank, out var name) ? name : $"段位 {courseRank}";
    }

    public string GetClassRankName(int classRank)
    {
        // maimai DX friend-battle classes: 0..25 from B5 up to LEGEND.
        string[] classes =
        {
            "B5", "B4", "B3", "B2", "B1",
            "A5", "A4", "A3", "A2", "A1",
            "S5", "S4", "S3", "S2", "S1",
            "SS5", "SS4", "SS3", "SS2", "SS1",
            "SSS5", "SSS4", "SSS3", "SSS2", "SSS1", "LEGEND",
        };
        return classRank >= 0 && classRank < classes.Length ? classes[classRank] : "未设置";
    }

    private static void AddDifficulties(
        Dictionary<ChartKey, ChartMetadata> charts,
        int songId,
        ChartType type,
        List<LxnsDifficulty>? difficulties,
        string title,
        string artist)
    {
        if (difficulties is null)
        {
            return;
        }

        foreach (var difficulty in difficulties)
        {
            if (difficulty is null || difficulty.Difficulty is < 0 or > 4)
            {
                continue;
            }

            var key = new ChartKey(songId, type, (ChartDifficulty)difficulty.Difficulty);
            charts.TryAdd(key, new ChartMetadata(title, artist, difficulty.Level ?? string.Empty, difficulty.LevelValue));
        }
    }
}
