namespace Loop.Core.Cache.Implementation;

internal sealed class CacheStampedeBarrier<TKey, TValue> : IDisposable
    where TKey : notnull
{
    private readonly Dictionary<TKey, SemaphoreSlim> _inFlight = new();
    private readonly Lock _sync = new();

    public async Task<TValue> GetOrSetAsync(
        TKey key,
        Func<TKey, bool> checkCache,
        Func<TKey, Task<TValue>> valueFactory,
        Action<TKey, TValue> populateCache,
        CancellationToken cancellationToken)
    {
        SemaphoreSlim semaphore;
        bool isLeader;

        lock (_sync)
        {
            if (_inFlight.TryGetValue(key, out semaphore!))
            {
                isLeader = false;
            }
            else
            {
                semaphore = new SemaphoreSlim(0);
                _inFlight[key] = semaphore;
                isLeader = true;
            }
        }

        if (!isLeader)
        {
            // wait for the leader to finish, then read from cache.
            await semaphore.WaitAsync(cancellationToken);

            semaphore.Release();

            if (checkCache(key))
            {
                return default!;
            }

            return await valueFactory(key);
        }

        // leader path — run the factory and populate the cache.
        try
        {
            var value = await valueFactory(key);
            populateCache(key, value);
            return value;
        }
        finally
        {
            // always release waiters, even if factory threw.
            lock (_sync) _inFlight.Remove(key);
            semaphore.Release(int.MaxValue);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            foreach (var semaphore in _inFlight.Values)
                semaphore.Dispose();

            _inFlight.Clear();
        }
    }
}
