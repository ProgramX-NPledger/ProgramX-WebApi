using Microsoft.AspNetCore.DataProtection;

namespace ProgramX.Platform.Osm;

public interface IOsmSecretProtector
{
    string Protect(string plaintext);
    string? Unprotect(string? protectedValue);
}

/// <summary>Encrypts OSM secrets with ASP.NET Core Data Protection; the key ring is stored outside the database.</summary>
public sealed class OsmSecretProtector : IOsmSecretProtector
{
    public const string Purpose = "ProgramX.Platform.Osm.Credentials.v1";
    private readonly IDataProtector _protector;

    public OsmSecretProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector(Purpose);
    }

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string? Unprotect(string? protectedValue)
    {
        if (string.IsNullOrEmpty(protectedValue))
        {
            return null;
        }
        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}
