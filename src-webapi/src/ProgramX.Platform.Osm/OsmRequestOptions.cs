namespace ProgramX.Platform.Osm;

internal static class OsmRequestOptions
{
    public static readonly HttpRequestOptionsKey<string> Operation = new("programx.osm.operation");
    public static readonly HttpRequestOptionsKey<Guid> CorrelationId = new("programx.osm.correlation");
    public static readonly HttpRequestOptionsKey<int> Attempt = new("programx.osm.attempt");

    public static HttpRequestMessage Clone(HttpRequestMessage source)
    {
        var clone = new HttpRequestMessage(source.Method, source.RequestUri) { Version = source.Version };
        foreach (var header in source.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        foreach (var option in source.Options)
        {
            clone.Options.Set(new HttpRequestOptionsKey<object?>(option.Key), option.Value);
        }
        return clone;
    }
}
