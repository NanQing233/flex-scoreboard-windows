using System.Text.Json;
using FlexScoreboard.Backend.Lxns;

namespace FlexScoreboard.Backend.Services;

/// <summary>Identity of one CHUNITHM chart: song + difficulty index (0..5).</summary>
public readonly record struct ChuniChartKey(int SongId, int DifficultyIndex);

/// <summary>Catalog data for one CHUNITHM chart, taken from the public song list.</summary>
public sealed record ChuniChartMetadata(string Title, string Artist, string Level, double Constant);

/// <summary>
/// In-memory lookup built from GET /api/v0/chunithm/song/list. Unlike maimai, each song carries a
/// plain difficulties array (0..5) whose level_value is the chart constant.
/// </summary>
public sealed class ChuniSongCatalog
{
    private readonly IReadOnlyDictionary<ChuniChartKey, ChuniChartMetadata> _charts;

    public ChuniSongCatalog(IEnumerable<LxnsChuniSong>? songs)
    {
        var charts = new Dictionary<ChuniChartKey, ChuniChartMetadata>();
        var songIds = new HashSet<int>();

        foreach (var song in songs ?? Enumerable.Empty<LxnsChuniSong>())
        {
            if (song is null)
            {
                continue;
            }

            songIds.Add(song.Id);
            var title = song.Title ?? string.Empty;
            var artist = song.Artist ?? string.Empty;

            foreach (var difficulty in song.Difficulties ?? new List<LxnsChuniDifficulty>())
            {
                if (difficulty is null || difficulty.Difficulty is < 0 or > 5)
                {
                    continue;
                }

                charts.TryAdd(
                    new ChuniChartKey(song.Id, difficulty.Difficulty),
                    new ChuniChartMetadata(title, artist, difficulty.Level ?? string.Empty, difficulty.LevelValue));
            }
        }

        _charts = charts;
        SongCount = songIds.Count;
    }

    public static ChuniSongCatalog Empty { get; } = new(Array.Empty<LxnsChuniSong>());

    /// <summary>Number of distinct songs known to this catalog. Zero means the catalog is unavailable.</summary>
    public int SongCount { get; }

    /// <summary>Looks up a chart by the raw API level_index (0..5); out-of-range indexes never hit the catalog.</summary>
    public bool TryGetChart(int songId, int difficultyIndex, out ChuniChartMetadata metadata)
    {
        if (difficultyIndex is >= 0 and <= 5
            && _charts.TryGetValue(new ChuniChartKey(songId, difficultyIndex), out metadata!))
        {
            return true;
        }

        metadata = null!;
        return false;
    }
}

public interface IChuniMetadataSource
{
    Task<ChuniSongCatalog> LoadAsync(CancellationToken ct);
}

/// <summary>Loads the public CHUNITHM song list from lxns.</summary>
public sealed class LxnsChuniMetadataSource : IChuniMetadataSource
{
    private readonly IChuniApi _api;

    public LxnsChuniMetadataSource(IChuniApi api)
    {
        _api = api;
    }

    public async Task<ChuniSongCatalog> LoadAsync(CancellationToken ct)
    {
        var response = await _api.GetChuniSongListAsync(ct).ConfigureAwait(false);
        return new ChuniSongCatalog(response.Songs);
    }
}

/// <summary>
/// Process-wide in-memory cache for the public CHUNITHM catalog (~6 hours). Concurrent callers
/// share a single refresh; a failed refresh falls back to the stale catalog, and a cold failure
/// returns an empty catalog that is retried after a short delay. Nothing is persisted to disk.
/// </summary>
public sealed class ChuniMetadataProvider
{
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromHours(6);
    public static readonly TimeSpan DefaultFailureTtl = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan DefaultStaleRetryDelay = TimeSpan.FromSeconds(60);

    private readonly IChuniMetadataSource _source;
    private readonly TimeSpan _ttl;
    private readonly TimeSpan _failureTtl;
    private readonly TimeSpan _staleRetryDelay;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ChuniMetadataProvider>? _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile CacheEntry? _current;

    public ChuniMetadataProvider(
        IChuniMetadataSource source,
        TimeSpan? ttl = null,
        TimeProvider? timeProvider = null,
        ILogger<ChuniMetadataProvider>? logger = null,
        TimeSpan? failureTtl = null,
        TimeSpan? staleRetryDelay = null)
    {
        _source = source;
        _ttl = ttl ?? DefaultTtl;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
        _failureTtl = failureTtl ?? DefaultFailureTtl;
        _staleRetryDelay = staleRetryDelay ?? DefaultStaleRetryDelay;
    }

    public async Task<ChuniSongCatalog> GetAsync(CancellationToken ct)
    {
        var entry = _current;
        if (entry is not null && entry.ExpiresAt > _timeProvider.GetUtcNow())
        {
            return entry.Catalog;
        }

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            entry = _current;
            if (entry is not null && entry.ExpiresAt > _timeProvider.GetUtcNow())
            {
                return entry.Catalog;
            }

            try
            {
                var catalog = await _source.LoadAsync(ct).ConfigureAwait(false);
                _current = new CacheEntry(catalog, _timeProvider.GetUtcNow().Add(_ttl));
                _logger?.LogInformation("Chunithm metadata catalog refreshed: songs={SongCount}", catalog.SongCount);
                return catalog;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Only the exception type is logged; upstream bodies/messages never are.
                _logger?.LogWarning("Chunithm metadata refresh failed ({ErrorType})", ex.GetType().Name);
                if (entry is not null)
                {
                    _current = new CacheEntry(entry.Catalog, _timeProvider.GetUtcNow().Add(_staleRetryDelay));
                    return entry.Catalog;
                }

                _current = new CacheEntry(ChuniSongCatalog.Empty, _timeProvider.GetUtcNow().Add(_failureTtl));
                return ChuniSongCatalog.Empty;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed record CacheEntry(ChuniSongCatalog Catalog, DateTimeOffset ExpiresAt);
}
