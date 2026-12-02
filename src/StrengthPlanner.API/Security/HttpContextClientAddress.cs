using System.Net;
using System.Net.Sockets;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.API.Security;

/// <summary>
/// The address of the request, taken from the connection after the forwarded-headers middleware has replaced the
/// proxy's address with the visitor's, and reduced to what identifies one visitor: an IPv4 address written as IPv6
/// (<c>::ffff:1.2.3.4</c>) is the IPv4 address, and an IPv6 address is its /64 network, because one subscriber is given
/// a whole /64 and can use any address in it. Without this a visitor could get a fresh count for every guess.
/// </summary>
public sealed class HttpContextClientAddress : IClientAddress
{
    private const int Ipv6PrefixBytes = 8;

    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextClientAddress(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? Value => Normalize(_httpContextAccessor.HttpContext?.Connection.RemoteIpAddress);

    /// <summary>The key one visitor is counted under; null when there is no address.</summary>
    public static string? Normalize(IPAddress? address)
    {
        if (address is null)
        {
            return null;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, Ipv6PrefixBytes, bytes.Length - Ipv6PrefixBytes);
        return new IPAddress(bytes).ToString() + "/64";
    }
}
