using Loop.Core.Cache.Abstractions;
using Loop.Core.Cache.Implementation;

namespace Loop.Core.Cache.Factory;

public sealed class CacheFactory : ICacheFactory
{
    public ICache<TKey, TValue> Create<TKey, TValue>(CacheOptions options)
        where TKey : notnull
    {
        options.Validate();

        return options.Type switch
        {
            CacheType.Lru => new LruCache<TKey, TValue>(options),
            _ => throw new NotSupportedException(
                     $"Cache type '{options.Type}' does not have a registered implementation. " +
                     $"Supported types: {string.Join(", ", Enum.GetNames<CacheType>())}")
        };
    }
}
