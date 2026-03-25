using Loop.Core.Cache.Abstractions;
namespace Loop.Core.Cache.Implementation;

internal sealed class LruCache<TKey, TValue> : ICache<TKey, TValue>, IDisposable
    where TKey : notnull
{
    private readonly int _capacity;
    private readonly Dictionary<TKey, LinkedListNode<CacheItem>> _index;
    private readonly LinkedList<CacheItem> _recencyList;

    private readonly Lock _sync = new();
    private readonly CacheStampedeBarrier<TKey, TValue> _barrier = new();

    public event EventHandler<ItemEvictedEventArgs<TKey, TValue>>? ItemEvicted;

    public int Count
    {
        get { lock (_sync) return _index.Count; }
    }

    public LruCache(CacheOptions options)
    {
        options.Validate();

        _capacity    = options.Capacity;
        _index       = new Dictionary<TKey, LinkedListNode<CacheItem>>(_capacity);
        _recencyList = new LinkedList<CacheItem>();
    }

    public void Set(TKey key, TValue value)
    {
        ItemEvictedEventArgs<TKey, TValue>? evictedArgs = null;

        lock (_sync)
        {
            if (_index.TryGetValue(key, out var existingNode))
            {
                existingNode.Value = existingNode.Value with { Value = value };
                MoveToFront(existingNode);
                return;
            }

            if (_index.Count >= _capacity)
                evictedArgs = EvictLast();

            var node = _recencyList.AddFirst(new CacheItem(key, value));
            _index[key] = node;
        }

        if (evictedArgs is not null)
            RaiseEvicted(evictedArgs);
    }

    public bool TryGet(TKey key, out TValue? value)
    {
        lock (_sync)
        {
            if (!_index.TryGetValue(key, out var node))
            {
                value = default;
                return false;
            }

            MoveToFront(node);
            value = node.Value.Value;
            return true;
        }
    }

    public void Remove(TKey key)
    {
        ItemEvictedEventArgs<TKey, TValue>? evictedArgs = null;

        lock (_sync)
        {
            if (!_index.TryGetValue(key, out var node)) return;

            _recencyList.Remove(node);
            _index.Remove(key);

            evictedArgs = new ItemEvictedEventArgs<TKey, TValue>(
                key, node.Value.Value, EvictionReason.Explicit);
        }

        RaiseEvicted(evictedArgs);
    }

    public async Task<TValue> GetOrSetAsync(
        TKey key,
        Func<TKey, Task<TValue>> valueFactory,
        CancellationToken cancellationToken = default)
    {
        if (TryGet(key, out var cached))
            return cached!;

        var result = await _barrier.GetOrSetAsync(
            key,
            checkCache: k => TryGet(k, out _),
            valueFactory: valueFactory,
            populateCache: Set,
            cancellationToken);

        if (result is null && TryGet(key, out var fromCache))
            return fromCache!;

        return result;
    }

    public void Dispose() => _barrier.Dispose();

    private void MoveToFront(LinkedListNode<CacheItem> node)
    {
        _recencyList.Remove(node);
        _recencyList.AddFirst(node);
    }

    private ItemEvictedEventArgs<TKey, TValue> EvictLast()
    {
        var lru = _recencyList.Last!;
        _recencyList.RemoveLast();
        _index.Remove(lru.Value.Key);

        return new ItemEvictedEventArgs<TKey, TValue>(
            lru.Value.Key, lru.Value.Value, EvictionReason.CapacityExceeded);
    }

    private void RaiseEvicted(ItemEvictedEventArgs<TKey, TValue> args) =>
        ItemEvicted?.Invoke(this, args);

    private record struct CacheItem(TKey Key, TValue Value);
}
