using Loop.Core.Cache.Abstractions;

namespace Loop.Core.Cache.Factory;

public interface ICacheFactory
{
    ICache<TKey, TValue> Create<TKey, TValue>(CacheOptions options)
        where TKey : notnull;
}
