using MimeKit;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Infrastructure.Mail;

public enum MailDelivery
{
    /// <summary>No mail: no password reset, and new accounts are not asked to confirm their address.</summary>
    Disabled,

    Smtp,

    /// <summary>Messages are written to a folder instead of being sent. Development only.</summary>
    PickupDirectory
}

/// <summary>Where the mail service processes and stores what it receives. The privacy notice says it.</summary>
public static class MailDataLocations
{
    public const string EuropeanUnion = "EU";

    public const string UnitedStates = "US";
}

/// <summary>
/// The <c>Mail</c> section of the configuration. Compose passes every unset variable as an empty string,
/// so empty means "not set" throughout.
/// </summary>
public class MailSettings
{
    public const string SectionName = "Mail";

    public string? Host { get; set; }

    /// <summary>Submission port with STARTTLS. Hetzner blocks outgoing 25 and 465.</summary>
    public int Port { get; set; } = 587;

    public string? User { get; set; }

    public string? Password { get; set; }

    /// <summary>Sender, as <c>Name &lt;address@domain&gt;</c> or a bare address.</summary>
    public string? From { get; set; }

    /// <summary>Name of the mail service, shown in the privacy notice as a recipient.</summary>
    public string? ProviderName { get; set; }

    /// <summary>
    /// <c>EU</c> or <c>US</c>. It has no default for a server that sends mail: a guessed value would let the
    /// privacy notice state something false about where addresses and messages are kept.
    /// </summary>
    public string? DataLocation { get; set; }

    /// <summary>Most messages in 24 hours, to stay under the allowance of the mail service.</summary>
    public int DailyLimit { get; set; } = AccountMailPolicy.DefaultMessagesPerDay;

    /// <summary>
    /// Public address of the app, which links in messages start with. It comes only from configuration:
    /// built from the request, a forged Host header would mail a real token pointing at another site.
    /// </summary>
    public string? LinkBaseUrl { get; set; }

    public string? PickupDirectory { get; set; }

    public bool Enabled => IsSet(Host) || IsSet(PickupDirectory);

    /// <summary><see cref="DataLocation"/> in the form of <see cref="MailDataLocations"/>, or null.</summary>
    public string? KnownDataLocation => DataLocation?.Trim().ToUpperInvariant() switch
    {
        MailDataLocations.EuropeanUnion => MailDataLocations.EuropeanUnion,
        MailDataLocations.UnitedStates => MailDataLocations.UnitedStates,
        _ => null
    };

    /// <summary>One line for the log of a starting server. It never carries the user name or the password.</summary>
    public string Describe()
    {
        if (!Enabled)
            return "Pošta je isključena (Mail:Host nije postavljen).";

        var way = IsSet(PickupDirectory)
            ? $"upisuje se u folder {PickupDirectory}"
            : $"šalje se preko {Host}:{Port}";

        return $"Pošta {way}, sa adrese {From}; linkovi počinju sa {LinkBaseUrl}; "
               + $"najviše {DailyLimit} poruka dnevno.";
    }

    /// <summary>
    /// How mail is delivered. A configuration that is only half filled in throws, so a server does not
    /// start while quietly sending nothing.
    /// </summary>
    public MailDelivery Validate(bool isDevelopment)
    {
        if (!Enabled)
        {
            // LinkBaseUrl postavlja i compose uz TLS, pa sam po sebi ne znači da se pošta htela.
            if (IsSet(User) || IsSet(Password) || IsSet(From) || IsSet(ProviderName) || IsSet(DataLocation))
                throw Invalid("Mail:Host nije postavljen, a ostala podešavanja pošte jesu.");

            return MailDelivery.Disabled;
        }

        if (IsSet(PickupDirectory))
        {
            if (!isDevelopment)
                throw Invalid("Mail:PickupDirectory je dozvoljen samo u razvoju: poruke se ne bi slale.");
            if (IsSet(Host))
                throw Invalid("Postavi ili Mail:Host ili Mail:PickupDirectory, ne oba.");
        }
        else
        {
            Require(User, "Mail:User");
            Require(Password, "Mail:Password");
            Require(ProviderName, "Mail:ProviderName");

            if (Port is < 1 or > 65535)
                throw Invalid("Mail:Port nije ispravan.");

            // Na ovim portovima servis očekuje TLS od prvog bajta, a aplikacija šalje preko STARTTLS-a.
            if (Port is 465 or 2465)
                throw Invalid($"Mail:Port {Port} traži TLS od početka veze. Upiši port za STARTTLS, obično 587.");

            Require(DataLocation, "Mail:DataLocation");
        }

        if (IsSet(DataLocation) && KnownDataLocation is null)
            throw Invalid("Mail:DataLocation mora da bude EU ili US.");

        if (DailyLimit < 1)
            throw Invalid("Mail:DailyLimit mora da bude bar 1.");

        Require(From, "Mail:From");
        if (!MailboxAddress.TryParse(From, out var sender) || !sender.Address.Contains('@'))
            throw Invalid("Mail:From nije ispravna adresa pošiljaoca.");

        Require(LinkBaseUrl, "Mail:LinkBaseUrl");
        if (!Uri.TryCreate(LinkBaseUrl, UriKind.Absolute, out var address)
            || (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp)
            || address.Query.Length > 0 || address.Fragment.Length > 0 || address.UserInfo.Length > 0)
        {
            throw Invalid("Mail:LinkBaseUrl mora da bude adresa oblika https://domen, bez upita.");
        }

        // Link nosi token koji daje pristup nalogu; preko HTTP-a sme samo na istoj mašini.
        if (address.Scheme == Uri.UriSchemeHttp && !address.IsLoopback)
            throw Invalid("Mail:LinkBaseUrl mora da koristi https.");

        return IsSet(PickupDirectory) ? MailDelivery.PickupDirectory : MailDelivery.Smtp;
    }

    private static bool IsSet(string? value) => !string.IsNullOrWhiteSpace(value);

    private static void Require(string? value, string name)
    {
        if (!IsSet(value))
            throw Invalid($"{name} mora da bude postavljen kada je pošta uključena.");
    }

    private static InvalidOperationException Invalid(string message) => new(message);
}
