namespace StrengthPlanner.Application.Security;

/// <summary>
/// Shows an address well enough to be recognised and not well enough to be read out loud to someone else: the
/// first character of the part before the @, three stars, and the domain.
/// </summary>
public static class EmailMasking
{
    public static string Mask(string email)
    {
        var at = email.LastIndexOf('@');
        if (at < 1)
        {
            return "***";
        }

        return $"{email[0]}***{email[at..]}";
    }
}
