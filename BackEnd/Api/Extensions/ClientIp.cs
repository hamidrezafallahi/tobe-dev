using System.Net;
using System.Net.Sockets;

namespace Api;

/// <summary>
/// P093 — partition key for rate limits. Trust X-Forwarded-For only from loopback/private
/// (nginx / TestServer). Public clients hitting the API directly cannot spoof the key.
/// </summary>
internal static class ClientIp
{
    public static string PartitionKey(HttpContext http)
    {
        var remote = http.Connection.RemoteIpAddress;
        if (remote is not null && remote.IsIPv4MappedToIPv6)
            remote = remote.MapToIPv4();

        var forwarded = http.Request.Headers["X-Forwarded-For"].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();

        if (IsTrustedProxy(remote) && !string.IsNullOrWhiteSpace(forwarded))
            return forwarded;

        return remote?.ToString() ?? "local";
    }

    private static bool IsTrustedProxy(IPAddress? ip)
    {
        if (ip is null)
            return true;
        if (IPAddress.IsLoopback(ip))
            return true;
        if (ip.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var b = ip.GetAddressBytes();
        if (b[0] == 10)
            return true;
        if (b[0] == 192 && b[1] == 168)
            return true;
        return b[0] == 172 && b[1] >= 16 && b[1] <= 31;
    }
}
