using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace ProgramX.Api.Visits;

public sealed class ClientIpFingerprint
{
    private readonly IPNetwork[] _trustedProxies;
    private readonly byte[] _key;
    private readonly ILogger<ClientIpFingerprint> _logger;
    private int _warned;

    public ClientIpFingerprint(IConfiguration configuration, ILogger<ClientIpFingerprint> logger)
    {
        _logger = logger;
        var signingKey = configuration["Jwt:SigningKey"]
            ?? throw new InvalidOperationException("Jwt:SigningKey is required.");
        _key = HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingKey), "ProgramX.PageVisits.IpFingerprint.v1"u8);
        _trustedProxies = (configuration["VisitTracking:TrustedProxyNetworks"] ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ParseNetwork)
            .ToArray();
    }

    public string? Get(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
            return Unavailable();

        var forwarded = context.Request.Headers["X-Forwarded-For"].ToString();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            if (!IsTrusted(address))
                return Unavailable();

            var hops = forwarded.Split(',', StringSplitOptions.TrimEntries);
            for (var i = hops.Length - 1; i >= 0; i--)
            {
                if (!TryParseAddress(hops[i], out var hop))
                    return Unavailable();
                address = hop;
                if (!IsTrusted(address))
                    return Hash(address);
            }
            return Unavailable();
        }

        if (IsTrusted(address) || IsPrivate(address))
            return Unavailable();
        return Hash(address);
    }

    private string Hash(IPAddress address) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(address.MapToIPv6().ToString())));

    private bool IsTrusted(IPAddress address) => _trustedProxies.Any(network =>
        network.Contains(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address));

    private string? Unavailable()
    {
        if (Interlocked.Exchange(ref _warned, 1) == 0)
            _logger.LogWarning("Page visit IP fingerprint unavailable: the client address or trusted proxy configuration could not be verified.");
        return null;
    }

    private static IPNetwork ParseNetwork(string value)
    {
        if (IPNetwork.TryParse(value, out var network))
            return network;
        if (IPAddress.TryParse(value, out var address))
            return new IPNetwork(address, address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128);
        throw new InvalidOperationException("VisitTracking:TrustedProxyNetworks contains an invalid IP address or CIDR range.");
    }

    private static bool TryParseAddress(string value, out IPAddress address)
    {
        if (IPAddress.TryParse(value, out var ip))
        {
            address = ip;
            return true;
        }
        if (IPEndPoint.TryParse(value, out var endpoint))
        {
            address = endpoint.Address;
            return true;
        }
        address = IPAddress.None;
        return false;
    }

    private static bool IsPrivate(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address))
            return false;
        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            return address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || (address.GetAddressBytes()[0] & 0xfe) == 0xfc;
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 || bytes[0] == 127 || (bytes[0] == 169 && bytes[1] == 254) ||
            (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) || (bytes[0] == 192 && bytes[1] == 168);
    }
}
