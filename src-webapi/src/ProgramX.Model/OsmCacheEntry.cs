namespace ProgramX.Model;

public sealed class OsmCacheEntry
{
    public required string Key { get; set; }
    public Guid Generation { get; set; }
    public DateTimeOffset StoredAt { get; set; }
    public required string Json { get; set; }
}
