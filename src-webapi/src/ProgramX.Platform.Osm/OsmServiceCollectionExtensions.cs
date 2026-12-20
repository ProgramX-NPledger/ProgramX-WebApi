using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ProgramX.Domain.Scouts;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Platform.Osm;

public static class OsmServiceCollectionExtensions
{
    public static IServiceCollection AddOsmIntegration(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OsmOptions>(configuration.GetSection(OsmOptions.SectionName));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<OsmConcurrencyGate>();
        services.AddSingleton<IOsmSecretProtector, OsmSecretProtector>();
        services.AddSingleton<IOsmTokenService, OsmTokenService>();
        services.AddTransient<OsmConcurrencyHandler>();
        services.AddTransient<OsmRetryHandler>();
        services.AddTransient<OsmBearerHandler>();
        services.AddTransient<OsmLoggingHandler>();

        // Default HttpClient logging records full URLs, so it is removed from both OSM clients.
        services.AddHttpClient(OsmTokenService.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .RemoveAllLoggers()
            .AddHttpMessageHandler<OsmLoggingHandler>();

        services.AddHttpClient<IOsmApiClient, OsmApiClient>(OsmApiClient.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .RemoveAllLoggers()
            .AddHttpMessageHandler<OsmConcurrencyHandler>()
            .AddHttpMessageHandler<OsmRetryHandler>()
            .AddHttpMessageHandler<OsmBearerHandler>()
            .AddHttpMessageHandler<OsmLoggingHandler>();

        services.AddSingleton(sp => ResolveTimeZone(sp.GetRequiredService<IOptions<OsmOptions>>().Value.SectionTimeZone));
        services.AddTransient<IScoutsContentSource, OsmScoutsContentSource>();
        services.AddTransient(sp => new ScoutsActivityService(
            sp.GetRequiredService<IScoutsContentSource>(), sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<TimeZoneInfo>()));
        return services;
    }

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            throw new InvalidOperationException("Osm:SectionTimeZone is not a known time zone.");
        }
    }
}
