namespace Loop.Core.Cache.Abstractions;

public sealed class CacheOptions
{
    public int Capacity { get; set; }
    public CacheType Type { get; set; } = CacheType.Lru;

    internal void Validate()
    {
        if (Capacity < 1)
            throw new ArgumentOutOfRangeException(
                nameof(Capacity),
                Capacity,
                "Cache capacity must be at least 1.");
    }
}
