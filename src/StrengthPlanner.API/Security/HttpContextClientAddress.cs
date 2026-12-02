using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.API.Security;

/// <summary>
/// The address of the request, taken from the connection after the forwarded-headers middleware has replaced the
/// proxy's address with the visitor's. The request limits in front of the sign-in partition by the same value.
/// </summary>
public sealed class HttpContextClientAddress : IClientAddress
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextClientAddress(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? Value => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
