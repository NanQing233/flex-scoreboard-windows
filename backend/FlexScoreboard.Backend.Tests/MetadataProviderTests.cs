using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class MetadataProviderTests
{
    private static readonly SongCatalog CatalogA = TestData.Catalog(new ChartDef(1, "A", "Artist", ChartType.Dx, 3, "14", 14.5));
    private static readonly SongCatalog CatalogB = TestData.Catalog(new ChartDef(2, "B", "Artist", ChartType.Dx, 3, "14", 14.5));

    private static readonly DateTimeOffset Start = new(2026, 12, 19, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Concurrent_callers_share_a_single_catalog_load()
    {
        var source = new FakeMetadataSource(async ct =>
        {
            await Task.Delay(80, ct);
            return CatalogA;
        });
        var provider = new MetadataProvider(source, TimeSpan.FromHours(6), new MutableTimeProvider(Start));

        var tasks = Enumerable.Range(0, 16).Select(_ => provider.GetAsync(CancellationToken.None)).ToArray();
        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, source.LoadCount);
        Assert.All(results, result => Assert.Same(CatalogA, result));
    }

    [Fact]
    public async Task Catalog_is_reused_within_ttl_and_refreshed_after_expiry()
    {
        var loads = 0;
        var source = new FakeMetadataSource(_ => Task.FromResult(Interlocked.Increment(ref loads) == 1 ? CatalogA : CatalogB));
        var time = new MutableTimeProvider(Start);
        var provider = new MetadataProvider(source, TimeSpan.FromHours(6), time);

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
        var source = new FakeMetadataSource(_ =>
        {
            if (fail)
            {
                throw new UpstreamException(UpstreamFailureKind.Timeout, null);
            }

            return Task.FromResult(CatalogA);
        });
        var time = new MutableTimeProvider(Start);
        var logger = new CapturingLogger<MetadataProvider>();
        var provider = new MetadataProvider(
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
        Assert.Contains("Metadata refresh failed", logger.AllText);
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
        var source = new FakeMetadataSource(_ =>
        {
            if (fail)
            {
                throw new InvalidOperationException("raw-secret-metadata-message");
            }

            return Task.FromResult(CatalogA);
        });
        var time = new MutableTimeProvider(Start);
        var logger = new CapturingLogger<MetadataProvider>();
        var provider = new MetadataProvider(
            source,
            TimeSpan.FromHours(6),
            time,
            logger,
            failureTtl: TimeSpan.FromSeconds(30),
            staleRetryDelay: TimeSpan.FromSeconds(60));

        var first = await provider.GetAsync(CancellationToken.None);
        Assert.Same(SongCatalog.Empty, first);
        Assert.Equal(0, first.SongCount);
        Assert.Equal(1, source.LoadCount);
        Assert.Contains("InvalidOperationException", logger.AllText);
        Assert.DoesNotContain("raw-secret-metadata-message", logger.AllText);

        time.Advance(TimeSpan.FromSeconds(29));
        Assert.Same(SongCatalog.Empty, await provider.GetAsync(CancellationToken.None));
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
        var source = new FakeMetadataSource(async ct =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                // Only the first (cancelled) caller hangs; the retry must succeed.
                await Task.Delay(Timeout.Infinite, ct);
            }

            return CatalogA;
        });
        var provider = new MetadataProvider(source, TimeSpan.FromHours(6), new MutableTimeProvider(Start));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.GetAsync(cts.Token));

        Assert.Equal(1, source.LoadCount);
        Assert.Same(CatalogA, await provider.GetAsync(CancellationToken.None));
        Assert.Equal(2, source.LoadCount);
    }

    [Fact]
    public async Task LxnsMetadataSource_builds_catalog_from_song_and_course_lists()
    {
        var api = new FakeLxnsApi
        {
            Songs = _ => Task.FromResult(new LxnsSongListResponse
            {
                Songs = new List<LxnsSong>
                {
                    new()
                    {
                        Id = 1,
                        Title = "T",
                        Artist = "A",
                        Difficulties = new LxnsSongDifficulties
                        {
                            Dx = new List<LxnsDifficulty> { new() { Difficulty = 3, Level = "14", LevelValue = 14.5 } },
                        },
                    },
                },
            }),
            Courses = _ => Task.FromResult(new LxnsCourseListResponse
            {
                Courses = new List<LxnsCourse> { new() { CourseRank = 23, Name = "里皆传" } },
            }),
        };
        var source = new LxnsMetadataSource(api, new CapturingLogger<LxnsMetadataSource>());

        var catalog = await source.LoadAsync(CancellationToken.None);

        Assert.Equal(1, catalog.SongCount);
        Assert.True(catalog.TryGetChart(1, ChartType.Dx, ChartDifficulty.Master, out var metadata));
        Assert.Equal(14.5, metadata.Constant);
        Assert.Equal("T", metadata.Title);
        Assert.Equal("里皆传", catalog.GetCourseRankName(23));
        Assert.Contains("song_list", api.Calls);
        Assert.Contains("course_list", api.Calls);
    }

    [Fact]
    public async Task LxnsMetadataSource_keeps_songs_when_course_list_fails()
    {
        var api = new FakeLxnsApi
        {
            Songs = _ => Task.FromResult(new LxnsSongListResponse
            {
                Songs = new List<LxnsSong> { new() { Id = 1, Title = "T", Artist = "A" } },
            }),
            Courses = _ => Task.FromException<LxnsCourseListResponse>(new UpstreamException(UpstreamFailureKind.NotFound, 404)),
        };
        var logger = new CapturingLogger<LxnsMetadataSource>();
        var source = new LxnsMetadataSource(api, logger);

        var catalog = await source.LoadAsync(CancellationToken.None);

        Assert.Equal(1, catalog.SongCount);
        Assert.Equal("段位 23", catalog.GetCourseRankName(23));
        Assert.Contains("Course catalog unavailable", logger.AllText);
        Assert.Contains("UpstreamException", logger.AllText);
        Assert.DoesNotContain("Upstream request failed", logger.AllText);
    }

    [Fact]
    public async Task LxnsMetadataSource_propagates_song_list_failure()
    {
        var api = new FakeLxnsApi
        {
            Songs = _ => Task.FromException<LxnsSongListResponse>(new UpstreamException(UpstreamFailureKind.Timeout, null)),
        };
        var source = new LxnsMetadataSource(api, new CapturingLogger<LxnsMetadataSource>());

        var exception = await Assert.ThrowsAsync<UpstreamException>(() => source.LoadAsync(CancellationToken.None));

        Assert.Equal(UpstreamFailureKind.Timeout, exception.Kind);
    }
}
