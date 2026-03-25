namespace Loop.Core.Cache.Abstractions;

public sealed class ItemEvictedEventArgs<TKey, TValue> : EventArgs
{
    public TKey Key { get; }
    public TValue Value { get; }
    public EvictionReason Reason { get; }

    public ItemEvictedEventArgs(TKey key, TValue value, EvictionReason reason)
    {
        Key    = key;
        Value  = value;
        Reason = reason;
    }
}

public enum EvictionReason
{
    CapacityExceeded,
    Explicit
}
