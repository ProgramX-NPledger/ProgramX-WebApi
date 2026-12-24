namespace ProgramX.Model;

public sealed class OsmAuthorizationState
{
    public required string StateHash { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
