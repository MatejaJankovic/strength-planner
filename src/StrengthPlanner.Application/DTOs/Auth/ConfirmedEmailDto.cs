namespace StrengthPlanner.Application.DTOs.Auth;

/// <summary>The address that was just confirmed, so the client can sign in with the password it holds.</summary>
public class ConfirmedEmailDto
{
    public string Email { get; set; } = string.Empty;
}
