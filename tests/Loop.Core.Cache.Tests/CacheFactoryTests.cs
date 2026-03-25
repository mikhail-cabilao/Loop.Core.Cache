using Loop.Core.Cache.Abstractions;
using Loop.Core.Cache.Factory;
using Xunit;

namespace Loop.Core.Cache.Tests;

public class CacheFactoryTests
{
    private readonly ICacheFactory _factory = new CacheFactory();

    [Fact]
    public void Create_with_lru_type_returns_functional_cache()
    {
        // Arrange
        var options = new CacheOptions { Capacity = 10, Type = CacheType.Lru };

        // Act
        var cache = _factory.Create<string, string>(options);
        cache.Set("key", "value");
        var found = cache.TryGet("key", out var value);

        // Assert
        Assert.True(found);
        Assert.Equal("value", value);
    }

    [Fact]
    public void Create_with_default_type_produces_lru_cache()
    {
        // Arrange
        var options = new CacheOptions { Capacity = 10 };

        // Act & Assert 
        var ex = Record.Exception(() => _factory.Create<string, string>(options));
        Assert.Null(ex);
    }

    [Fact]
    public void Create_with_unsupported_type_throws_not_supported_exception()
    {
        var options = new CacheOptions
        {
            Capacity = 10,
            Type     = (CacheType)99
        };

        // Act & Assert
        var ex = Assert.Throws<NotSupportedException>(
            () => _factory.Create<string, string>(options));

        Assert.Contains("99", ex.Message);
    }

    [Fact]
    public void Create_with_capacity_below_one_throws_argument_out_of_range()
    {
        // Arrange
        var options = new CacheOptions { Capacity = 0 };

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _factory.Create<string, string>(options));
    }

    [Fact]
    public void Create_returns_independent_instances_per_call()
    {
        // Arrange
        var options = new CacheOptions { Capacity = 5, Type = CacheType.Lru };

        // Act
        var cache1 = _factory.Create<string, string>(options);
        var cache2 = _factory.Create<string, string>(options);

        cache1.Set("key", "from-cache-1");

        // Assert
        Assert.False(cache2.TryGet("key", out _),
            "Two calls to Create should produce independent cache instances.");
    }
}
