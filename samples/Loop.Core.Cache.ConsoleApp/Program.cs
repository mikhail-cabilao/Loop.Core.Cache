using Loop.Core.Cache.Abstractions;
using Loop.Core.Cache.Extensions;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddCache<string, string>(o =>
{
    o.Capacity = 3;
    o.Type     = CacheType.Lru;
});

var provider = services.BuildServiceProvider();
var cache    = provider.GetRequiredService<ICache<string, string>>();

cache.ItemEvicted += (_, args) =>
{
    var colour = args.Reason == EvictionReason.CapacityExceeded
        ? ConsoleColor.Yellow
        : ConsoleColor.Red;

    Write($"  [evicted] key='{args.Key}'  value='{args.Value}'  reason={args.Reason}", colour);
};

// ── 1. Basic Set and TryGet ───────────────────────────────────────────────────
Section("1. Basic Set and TryGet");

cache.Set("product:1", "Apple MacBook");
cache.Set("product:2", "Dell XPS");
cache.Set("product:3", "Lenovo ThinkPad");

PrintHit(cache, "product:1");
PrintHit(cache, "product:2");
PrintMiss(cache, "product:99");

// ── 2. LRU eviction ──────────────────────────────────────────────────────────
Section("2. LRU eviction  (capacity = 3)");

Console.WriteLine("  Cache is full: product:1, product:2, product:3");
Console.WriteLine("  Reading product:1 and product:2 — product:3 becomes LRU");
cache.TryGet("product:1", out _);
cache.TryGet("product:2", out _);

Console.WriteLine("  Adding product:4 — expect product:3 to be evicted...");
cache.Set("product:4", "HP Spectre");

PrintHit(cache,  "product:1");
PrintHit(cache,  "product:2");
PrintMiss(cache, "product:3");   // evicted
PrintHit(cache,  "product:4");

// ── 3. Update existing key ───────────────────────────────────────────────────
Section("3. Updating an existing key");

Console.WriteLine($"  Count before update: {cache.Count}");
cache.Set("product:1", "Apple MacBook Pro");
Console.WriteLine($"  Count after update:  {cache.Count}  (should still be 3 — no eviction)");
PrintHit(cache, "product:1");

// ── 4. Explicit remove ───────────────────────────────────────────────────────
Section("4. Explicit remove");

Console.WriteLine("  Removing product:2 explicitly...");
cache.Remove("product:2");
PrintMiss(cache, "product:2");
Console.WriteLine($"  Count: {cache.Count}");

// ── 5. Stampede protection ───────────────────────────────────────────────────
Section("5. Stampede protection — GetOrSetAsync");

var callCount = 0;

async Task<string> SimulatedDbCall(string key)
{
    var n = Interlocked.Increment(ref callCount);
    Console.WriteLine($"  [factory #{n}] fetching '{key}' from DB...");
    await Task.Delay(100);   // simulate latency
    return $"db-value-for-{key}";
}

Console.WriteLine("  Firing 10 concurrent requests for 'hot-key'...");
var tasks = Enumerable
    .Range(0, 10)
    .Select(_ => cache.GetOrSetAsync("hot-key", SimulatedDbCall));

var results = await Task.WhenAll(tasks);

Console.WriteLine($"  DB calls made : {callCount}  (expected 1 — stampede prevented)");
Console.WriteLine($"  Distinct results : {results.Distinct().Count()}  (expected 1)");
Console.WriteLine($"  Value : '{results[0]}'");

// ── 6. Warm cache path ───────────────────────────────────────────────────────
Section("6. GetOrSetAsync on warm key skips factory");

callCount = 0;
var warm = await cache.GetOrSetAsync("hot-key", SimulatedDbCall);
Console.WriteLine($"  DB calls made: {callCount}  (expected 0 — served from cache)");
Console.WriteLine($"  Value: '{warm}'");

// ── Done ─────────────────────────────────────────────────────────────────────
Section("Done");
Console.WriteLine("  All scenarios completed.");

static void Section(string title)
{
    Console.WriteLine();
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine($"── {title}");
    Console.ResetColor();
}

static void PrintHit(ICache<string, string> cache, string key)
{
    if (cache.TryGet(key, out var value))
        Write($"  [hit]  '{key}' → '{value}'", ConsoleColor.Green);
    else
        Write($"  [miss] '{key}' — unexpected miss", ConsoleColor.Red);
}

static void PrintMiss(ICache<string, string> cache, string key)
{
    if (!cache.TryGet(key, out _))
        Write($"  [miss] '{key}' — correctly not in cache", ConsoleColor.DarkGray);
    else
        Write($"  [hit]  '{key}' — unexpected hit", ConsoleColor.Red);
}

static void Write(string message, ConsoleColor colour)
{
    Console.ForegroundColor = colour;
    Console.WriteLine(message);
    Console.ResetColor();
}
