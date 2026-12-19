using System.Net;

namespace Api.Security;

/// <summary>
/// Loopback and private ranges used by the host and the Docker network (nginx, Next.js).
/// Production publishes the API on 127.0.0.1 only, so forwarded headers are accepted only from these peers.
/// </summary>
public static class InternalNetworks
{
    public static readonly IReadOnlyList<System.Net.IPNetwork> All =
    [
        System.Net.IPNetwork.Parse("127.0.0.0/8"),
        System.Net.IPNetwork.Parse("10.0.0.0/8"),
        System.Net.IPNetwork.Parse("172.16.0.0/12"),
        System.Net.IPNetwork.Parse("192.168.0.0/16"),
        System.Net.IPNetwork.Parse("::1/128"),
        System.Net.IPNetwork.Parse("fc00::/7"),
    ];
}
