namespace ProgramX.Model;

/// <summary>Singleton row holding OSM OAuth material. Every secret column is encrypted before it is stored.</summary>
public sealed class OsmCredential
{
    public static readonly Guid SingletonId = new("0a5b5d7e-6f4c-4a1d-9a0b-5f3a7c2e8d10");

    public Guid Id { get; set; } = SingletonId;
    public string? ClientSecretProtected { get; set; }
    public string? AccessTokenProtected { get; set; }
    public string? RefreshTokenProtected { get; set; }
    public DateTimeOffset? AccessTokenExpiresAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
