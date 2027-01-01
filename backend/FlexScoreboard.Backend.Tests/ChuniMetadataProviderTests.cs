using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.Tests;

public class ChuniMetadataProviderTests
{
    private static readonly ChuniSongCatalog CatalogA = ChuniTestData.Catalog((1, "A", "Artist", 3, "12+", 12.5));
    private static readonly ChuniSongCatalog CatalogB = ChuniTestData.Catalog((2, "B", "Artist", 4, "13+", 13.7));

    private static readonly DateTimeOffset Start = new(2026, 12, 19, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Concurrent_callers_share_a_single_catalog_load()
    {
        var source = new FakeChuniMetadataSource(async ct =>
        {
            await Task.Delay(80, ct);
            return CatalogA;
        });
        var provider = new ChuniMetadataProvider(source, TimeSpan.FromHours(6), new MutableTimeProvider(Start));

        var tasks = Enumerable.Range(0, 16).Select(_ => provider.GetAsync(CancellationToken.None)).ToArray();
        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, source.LoadCount);
        Assert.All(results, result => Assert.Same(CatalogA, result));
    }

    [Fact]
    public async Task Catalog_is_reused_within_ttl_and_refreshed_after_expiry()
    {
        var loads = 0;
        var source = new FakeChuniMetadataSource(_ => Task.FromResult(Interlocked.Increment(ref loads) == 1 ? CatalogA : CatalogB));
        var time = new MutableTimeProvider(Start);
        var provider = new ChuniMetadataProvider(source, TimeSpan.FromHours(6), time);

        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(1, source.LoadCount);

        time.Advance(TimeSpan.FromHours(5).Add(TimeSpan.FromMinutes(59)));
        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(1, source.LoadCount);

        time.Advance(TimeSpan.FromMinutes(2));
        Assert.Same(CatalogB, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(2, source.LoadCount);

        Assert.Same(CatalogB, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(2, source.LoadCount);
    }

    [Fact]
    public async Task Refresh_failure_returns_stale_catalog_and_retries_after_the_stale_delay()
    {
        var fail = false;
        var source = new FakeChuniMetadataSource(_ =>
        {
            if (fail)
            {
                throw new UpstreamException(UpstreamFailureKind.Timeout, null);
            }

            return Task.FromResult(CatalogA);
        });
        var time = new MutableTimeProvider(Start);
        var logger = new CapturingLogger<ChuniMetadataProvider>();
        var provider = new ChuniMetadataProvider(
            source,
            TimeSpan.FromHours(6),
            time,
            logger,
            failureTtl: TimeSpan.FromSeconds(30),
            staleRetryDelay: TimeSpan.FromSeconds(60));

        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(1, source.LoadCount);

        time.Advance(TimeSpan.FromHours(6).Add(TimeSpan.FromMinutes(1)));
        fail = true;
        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(2, source.LoadCount);
        Assert.Contains("Chunithm metadata refresh failed", logger.AllText);
        Assert.Contains("UpstreamException", logger.AllText);
        Assert.DoesNotContain("Upstream request failed", logger.AllText);

        time.Advance(TimeSpan.FromSeconds(30));
        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(2, source.LoadCount);

        time.Advance(TimeSpan.FromSeconds(31));
        fail = false;
        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(3, source.LoadCount);
    }

    [Fact]
    public async Task Cold_failure_returns_empty_catalog_and_is_retried_after_failure_ttl()
    {
        var fail = true;
        var source = new FakeChuniMetadataSource(_ =>
        {
            if (fail)
            {
                throw new InvalidOperationException("raw-secret-chuni-metadata");
            }

            return Task.FromResult(CatalogA);
        });
        var time = new MutableTimeProvider(Start);
        var logger = new CapturingLogger<ChuniMetadataProvider>();
        var provider = new ChuniMetadataProvider(
            source,
            TimeSpan.FromHours(6),
            time,
            logger,
            failureTtl: TimeSpan.FromSeconds(30),
            staleRetryDelay: TimeSpan.FromSeconds(60));

        var first = await provider.GetAsync(CancellationToken.None);
        Assert.Same(ChuniSongCatalog.Empty, first);
        Assert.Equal(0, first.SongCount);
        Assert.Equal(1, source.LoadCount);
        Assert.Contains("InvalidOperationException", logger.AllText);
        Assert.DoesNotContain("raw-secret-chuni-metadata", logger.AllText);

        time.Advance(TimeSpan.FromSeconds(29));
        Assert.Same(ChuniSongCatalog.Empty, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(1, source.LoadCount);

        time.Advance(TimeSpan.FromSeconds(2));
        fail = false;
        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(2, source.LoadCount);
    }

    [Fact]
    public async Task Caller_cancellation_is_propagated_and_not_cached_as_a_failure()
    {
        var calls = 0;
        var source = new FakeChuniMetadataSource(async ct =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                await Task.Delay(Timeout.Infinite, ct);
            }

            return CatalogA;
        });
        var provider = new ChuniMetadataProvider(source, TimeSpan.FromHours(6), new MutableTimeProvider(Start));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.GetAsync(cts.Token));

        Assert.Equal(1, source.LoadCount);
        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(2, source.LoadCount);
    }

    [Fact]
    public async Task LxnsChuniMetadataSource_builds_catalog_from_the_song_list_endpoint()
    {
        var api = new FakeChuniApi
        {
            Songs = _ => Task.FromResult(new LxnsChuniSongListResponse
            {
                Songs = new List<LxnsChuniSong>
                {
                    new()
                    {
                        Id = 1,
                        Title = "T",
                        Artist = "A",
                        Difficulties = new List<LxnsChuniDifficulty>
                        {
                            new() { Difficulty = 3, Level = "12+", LevelValue = 12.5 },
                            new() { Difficulty = 4, Level = "13+", LevelValue = 13.7 },
                        },
                    },
                },
            }),
        };
        var source = new LxnsChuniMetadataSource(api);

        var catalog = await source.LoadAsync(CancellationToken.None);

        Assert.Equal(1, catalog.SongCount);
        Assert.True(catalog.TryGetChart(1, 3, out var master));
        Assert.Equal(12.5, master.Constant);
        Assert.Equal("T", master.Title);
        Assert.Equal("A", master.Artist);
        Assert.True(catalog.TryGetChart(1, 4, out var ultima));
        Assert.Equal(13.7, ultima.Constant);
        Assert.False(catalog.TryGetChart(1, 5, out _));
        Assert.Contains("chuni_song_list", api.Calls);
    }

    [Fact]
    public async Task LxnsChuniMetadataSource_propagates_song_list_failure()
    {
        var api = new FakeChuniApi
        {
            Songs = _ => Task.FromException<LxnsChuniSongListResponse>(new UpstreamException(UpstreamFailureKind.Timeout, null)),
        };
        var source = new LxnsChuniMetadataSource(api);

        var exception = await Assert.ThrowsAsync<UpstreamException>(() => source.LoadAsync(CancellationToken.None));

        Assert.Equal(UpstreamFailureKind.Timeout, exception.Kind);
    }
}
