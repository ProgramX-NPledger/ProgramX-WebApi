namespace ProgramX.Model;

public sealed class OsmCredential
{
    public int Id { get; set; }
    public required string ProtectedTokens { get; set; }
}
