using Loop.Core.Cache.Abstractions;
using Loop.Core.Cache.Factory;
using Xunit;

namespace Loop.Core.Cache.Tests;

public class LruCacheTests
{
    private static ICache<string, string> BuildCache(int capacity = 3) =>
        new CacheFactory().Create<string, string>(
            new CacheOptions { Capacity = capacity, Type = CacheType.Lru });

    [Fact]
    public void Set_and_TryGet_returns_correct_value()
    {
        // Arrange
        var cache = BuildCache();

        // Act
        cache.Set("user:1", "Alice");
        var found = cache.TryGet("user:1", out var value);

        // Assert
        Assert.True(found);
        Assert.Equal("Alice", value);
    }

    [Fact]
    public void TryGet_on_missing_key_returns_false_with_default_value()
    {
        // Arrange
        var cache = BuildCache();

        // Act
        var found = cache.TryGet("ghost", out var value);

        // Assert
        Assert.False(found);
        Assert.Null(value);
    }

    [Fact]
    public void Count_reflects_number_of_items_in_cache()
    {
        // Arrange
        var cache = BuildCache();

        // Act
        cache.Set("a", "1");
        cache.Set("b", "2");

        // Assert
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void When_full_adding_new_item_evicts_least_recently_used()
    {
        // Arrange
        var cache = BuildCache(capacity: 3);
        cache.Set("a", "1");
        cache.Set("b", "2");
        cache.Set("c", "3");

        cache.TryGet("a", out _);
        cache.TryGet("b", out _);

        // Act
        cache.Set("d", "4");

        // Assert
        Assert.False(cache.TryGet("c", out _), "c was LRU and should have been evicted");
        Assert.True(cache.TryGet("d", out _),  "d was just added and should be present");
    }

    [Fact]
    public void Capacity_of_one_always_holds_only_the_most_recently_added_item()
    {
        // Arrange
        var cache = BuildCache(capacity: 1);

        // Act
        cache.Set("first",  "1");
        cache.Set("second", "2");

        // Assert
        Assert.False(cache.TryGet("first",  out _));
        Assert.True(cache.TryGet("second", out _));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Updating_existing_key_refreshes_recency_so_it_survives_next_eviction()
    {
        // Arrange 
        var cache = BuildCache(capacity: 2);
        cache.Set("a", "1");
        cache.Set("b", "2");

        // Act 
        cache.Set("a", "refreshed");
        cache.Set("c", "3");

        // Assert
        Assert.True(cache.TryGet("a",  out var value), "a was refreshed and should survive");
        Assert.Equal("refreshed", value);
        Assert.False(cache.TryGet("b", out _), "b became LRU after a was refreshed");
    }

    [Fact]
    public void Updating_existing_key_does_not_increase_count()
    {
        // Arrange
        var cache = BuildCache();
        cache.Set("key", "original");

        // Act
        cache.Set("key", "updated");

        // Assert
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Reading_an_item_promotes_it_so_it_is_not_evicted_next()
    {
        // Arrange
        var cache = BuildCache(capacity: 2);
        cache.Set("a", "1");
        cache.Set("b", "2");
        cache.TryGet("a", out _); // promotes a

        // Act
        cache.Set("c", "3"); // b should be evicted

        // Assert
        Assert.True(cache.TryGet("a",  out _), "a was recently read and should survive");
        Assert.False(cache.TryGet("b", out _), "b was LRU and should have been evicted");
    }

    [Fact]
    public void Remove_deletes_item_and_decrements_count()
    {
        // Arrange
        var cache = BuildCache();
        cache.Set("key", "value");

        // Act
        cache.Remove("key");

        // Assert
        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryGet("key", out _));
    }

    [Fact]
    public void Remove_on_missing_key_does_not_throw()
    {
        // Arrange
        var cache = BuildCache();

        // Act & Assert
        var ex = Record.Exception(() => cache.Remove("nonexistent"));
        Assert.Null(ex);
    }

    [Fact]
    public void ItemEvicted_fires_with_correct_key_value_and_reason_on_capacity_exceeded()
    {
        // Arrange
        var cache = BuildCache(capacity: 2);
        ItemEvictedEventArgs<string, string>? captured = null;
        cache.ItemEvicted += (_, args) => captured = args;

        cache.Set("a", "1");
        cache.Set("b", "2");

        // Act
        cache.Set("c", "3");

        // Assert
        Assert.NotNull(captured);
        Assert.Equal("a",                         captured.Key);
        Assert.Equal("1",                         captured.Value);
        Assert.Equal(EvictionReason.CapacityExceeded, captured.Reason);
    }

    [Fact]
    public void ItemEvicted_fires_with_explicit_reason_on_remove()
    {
        // Arrange
        var cache = BuildCache();
        ItemEvictedEventArgs<string, string>? captured = null;
        cache.ItemEvicted += (_, args) => captured = args;
        cache.Set("key", "val");

        // Act
        cache.Remove("key");

        // Assert
        Assert.NotNull(captured);
        Assert.Equal("key",                  captured.Key);
        Assert.Equal("val",                  captured.Value);
        Assert.Equal(EvictionReason.Explicit, captured.Reason);
    }

    [Fact]
    public void ItemEvicted_is_not_fired_when_updating_an_existing_key()
    {
        // Arrange — update should never trigger an eviction event
        var cache = BuildCache();
        var evictionCount = 0;
        cache.ItemEvicted += (_, _) => evictionCount++;
        cache.Set("key", "original");

        // Act
        cache.Set("key", "updated");

        // Assert
        Assert.Equal(0, evictionCount);
    }

    [Fact]
    public void Concurrent_sets_never_exceed_capacity_or_corrupt_internal_state()
    {
        // Arrange
        var cache = BuildCache(capacity: 50);

        // Act
        Parallel.For(0, 500, i => cache.Set($"key:{i}", $"val:{i}"));

        // Assert
        Assert.True(cache.Count <= 50,
            $"Expected Count <= 50 after concurrent sets but got {cache.Count}. " +
            "Likely a double-counting bug under lock contention.");
    }

    [Fact]
    public void Concurrent_mixed_reads_and_writes_do_not_throw()
    {
        // Arrange 
        var cache = BuildCache(capacity: 20);
        for (var i = 0; i < 20; i++)
            cache.Set($"seed:{i}", $"v{i}");

        // Act & Assert 
        var ex = Record.Exception(() =>
            Parallel.For(0, 200, i =>
            {
                if (i % 2 == 0) cache.Set($"key:{i}",       $"val:{i}");
                else             cache.TryGet($"seed:{i % 20}", out _);
            }));

        Assert.Null(ex);
    }
}
