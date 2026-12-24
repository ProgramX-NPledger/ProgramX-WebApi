using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;

namespace ProgramX.Api.Osm;

public sealed class OsmDependencyTelemetryProcessor(ITelemetryProcessor next) : ITelemetryProcessor
{
    public void Process(ITelemetry item)
    {
        if (item is DependencyTelemetry dependency &&
            (IsOsmHost(dependency.Target) || IsOsmUri(dependency.Data)))
        {
            return;
        }

        next.Process(item);
    }

    private static bool IsOsmHost(string? target) =>
        string.Equals(target, "www.onlinescoutmanager.co.uk", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(target, "www.onlinescoutmanager.co.uk:443", StringComparison.OrdinalIgnoreCase);

    private static bool IsOsmUri(string? data) =>
        Uri.TryCreate(data, UriKind.Absolute, out var uri) && IsOsmHost(uri.Host);
}
