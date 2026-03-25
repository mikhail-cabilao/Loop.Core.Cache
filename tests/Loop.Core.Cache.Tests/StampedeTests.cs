using Loop.Core.Cache.Abstractions;
using Loop.Core.Cache.Factory;
using Xunit;

namespace Loop.Core.Cache.Tests;

public class StampedeTests
{
    private static ICache<string, string> BuildCache(int capacity = 20) =>
        new CacheFactory().Create<string, string>(
            new CacheOptions { Capacity = capacity, Type = CacheType.Lru });

    [Fact]
    public async Task GetOrSetAsync_on_cold_key_calls_factory_exactly_once()
    {
        // Arrange
        var cache = BuildCache();
        var factoryCallCount = 0;

        async Task<string> Factory(string key)
        {
            Interlocked.Increment(ref factoryCallCount);
            await Task.Yield();
            return $"value-for-{key}";
        }

        // Act 
        var tasks = Enumerable
            .Range(0, 20)
            .Select(_ => cache.GetOrSetAsync("hot-key", Factory))
            .ToList();

        var results = await Task.WhenAll(tasks);

        // Assert
        Assert.Equal(1, factoryCallCount);
        Assert.All(results, r => Assert.Equal("value-for-hot-key", r));
    }

    [Fact]
    public async Task GetOrSetAsync_different_keys_run_factories_concurrently()
    {
        // Arrange 
        var cache = BuildCache();
        var factoryCallCount  = 0;
        var concurrentCount   = 0;
        var maxConcurrency    = 0;

        async Task<string> TrackingFactory(string key)
        {
            Interlocked.Increment(ref factoryCallCount);
            var current = Interlocked.Increment(ref concurrentCount);

            // Record peak concurrency without a lock
            int snapshot;
            do { snapshot = maxConcurrency; }
            while (current > snapshot &&
                   Interlocked.CompareExchange(ref maxConcurrency, current, snapshot) != snapshot);

            await Task.Yield();
            Interlocked.Decrement(ref concurrentCount);
            return key;
        }

        // Act 
        var tasks = Enumerable
            .Range(0, 10)
            .Select(i => cache.GetOrSetAsync($"key:{i}", TrackingFactory));

        await Task.WhenAll(tasks);

        // Assert
        Assert.Equal(10, factoryCallCount);
        Assert.True(maxConcurrency > 1,
            $"Expected factories for different keys to run concurrently " +
            $"but max observed concurrency was {maxConcurrency}.");
    }

    [Fact]
    public async Task GetOrSetAsync_on_warm_key_returns_cached_value_without_calling_factory()
    {
        // Arrange
        var cache = BuildCache();
        cache.Set("warm", "already-here");
        var factoryCallCount = 0;

        // Act
        var result = await cache.GetOrSetAsync("warm", _ =>
        {
            Interlocked.Increment(ref factoryCallCount);
            return Task.FromResult("should-not-be-returned");
        });

        // Assert
        Assert.Equal("already-here", result);
        Assert.Equal(0, factoryCallCount);
    }

    [Fact]
    public async Task GetOrSetAsync_factory_exception_unblocks_all_waiters_without_deadlock()
    {
        // Arrange
        var cache = BuildCache();
        var callCount = 0;

        var gate = new SemaphoreSlim(0);

        async Task<string> FlakyFactory(string key)
        {
            var call = Interlocked.Increment(ref callCount);
            await gate.WaitAsync();

            if (call == 1)
                throw new InvalidOperationException("Simulated transient DB failure");

            return "recovered";
        }

        // Act 
        var tasks = Enumerable
            .Range(0, 3)
            .Select(_ => cache.GetOrSetAsync("flaky-key", FlakyFactory))
            .ToList();

        await Task.Delay(30); // let all callers reach WaitAsync on the gate
        gate.Release(3);

        var outcomes = await Task.WhenAll(
            tasks.Select(t => t.ContinueWith(
                x => x.IsFaulted ? "faulted" : x.Result,
                TaskContinuationOptions.None)));

        // Assert 
        Assert.DoesNotContain(outcomes, r => r is null);
    }
}
