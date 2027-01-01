using System.Text.Json;
using FlexScoreboard.Backend.Lxns;

namespace FlexScoreboard.Backend.Services;

public interface IMetadataSource
{
    Task<SongCatalog> LoadAsync(CancellationToken ct);
}

/// <summary>Loads the public song/course lists from lxns. Course-list failure only drops rank names.</summary>
public sealed class LxnsMetadataSource : IMetadataSource
{
    private readonly ILxnsApi _api;
    private readonly ILogger<LxnsMetadataSource> _logger;

    public LxnsMetadataSource(ILxnsApi api, ILogger<LxnsMetadataSource> logger)
    {
        _api = api;
        _logger = logger;
    }

    public async Task<SongCatalog> LoadAsync(CancellationToken ct)
    {
        var songsTask = _api.GetSongListAsync(ct);
        var coursesTask = LoadCoursesBestEffortAsync(ct);

        var songs = await songsTask.ConfigureAwait(false);
        var courses = await coursesTask.ConfigureAwait(false);
        return new SongCatalog(songs.Songs, courses);
    }

    private async Task<List<LxnsCourse>> LoadCoursesBestEffortAsync(CancellationToken ct)
    {
        try
        {
            var response = await _api.GetCourseListAsync(ct).ConfigureAwait(false);
            return response.Courses ?? new List<LxnsCourse>();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Only the exception type is logged; upstream bodies/messages never are.
            _logger.LogWarning("Course catalog unavailable: errorType={ErrorType}", ex.GetType().Name);
            return new List<LxnsCourse>();
        }
    }
}

/// <summary>
/// Process-wide in-memory cache for the public catalog (~6 hours). Concurrent callers share a
/// single refresh; a failed refresh falls back to the stale catalog, and a cold failure returns
/// an empty catalog that is retried after a short delay. Nothing is persisted to disk.
/// </summary>
public sealed class MetadataProvider
{
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromHours(6);
    public static readonly TimeSpan DefaultFailureTtl = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan DefaultStaleRetryDelay = TimeSpan.FromSeconds(60);

    private readonly IMetadataSource _source;
    private readonly TimeSpan _ttl;
    private readonly TimeSpan _failureTtl;
    private readonly TimeSpan _staleRetryDelay;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MetadataProvider>? _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile CacheEntry? _current;

    public MetadataProvider(
        IMetadataSource source,
        TimeSpan? ttl = null,
        TimeProvider? timeProvider = null,
        ILogger<MetadataProvider>? logger = null,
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

    public async Task<SongCatalog> GetAsync(CancellationToken ct)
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
                _logger?.LogInformation("Metadata catalog refreshed: songs={SongCount}", catalog.SongCount);
                return catalog;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Only the exception type is logged; upstream bodies/messages never are.
                _logger?.LogWarning("Metadata refresh failed ({ErrorType})", ex.GetType().Name);
                if (entry is not null)
                {
                    _current = new CacheEntry(entry.Catalog, _timeProvider.GetUtcNow().Add(_staleRetryDelay));
                    return entry.Catalog;
                }

                _current = new CacheEntry(SongCatalog.Empty, _timeProvider.GetUtcNow().Add(_failureTtl));
                return SongCatalog.Empty;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed record CacheEntry(SongCatalog Catalog, DateTimeOffset ExpiresAt);
}
