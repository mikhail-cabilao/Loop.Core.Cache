using Loop.Core.Cache.Abstractions;
using Loop.Core.Cache.Factory;
using Microsoft.Extensions.DependencyInjection;

namespace Loop.Core.Cache.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCache<TKey, TValue>(
        this IServiceCollection services,
        Action<CacheOptions> configure)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(configure);

        var options = new CacheOptions();
        configure(options);

        var factory = new CacheFactory();

        services.AddSingleton(_ => factory.Create<TKey, TValue>(options));

        return services;
    }
}
