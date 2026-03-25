namespace Loop.Core.Cache.Abstractions;

public interface ICache<TKey, TValue> where TKey : notnull
{
    int Count { get; }

    void Set(TKey key, TValue value);

    bool TryGet(TKey key, out TValue? value);

    void Remove(TKey key);

    Task<TValue> GetOrSetAsync(
        TKey key,
        Func<TKey, Task<TValue>> valueFactory,
        CancellationToken cancellationToken = default);

    event EventHandler<ItemEvictedEventArgs<TKey, TValue>>? ItemEvicted;
}
