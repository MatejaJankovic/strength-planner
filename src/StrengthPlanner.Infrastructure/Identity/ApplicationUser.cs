using Microsoft.AspNetCore.Identity;
using StrengthPlanner.Domain.Entities;

namespace StrengthPlanner.Infrastructure.Identity;

/// <summary>
/// Identity nalog korisnika. Zamenjuje raniji domenski <c>User</c> entitet:
/// jedan korisnik = jedan Identity nalog, isti Guid Id nosi i domenske veze.
/// Domenski entiteti (Profile, Mesocycle, OneRepMaxRecord) drže samo Guid UserId;
/// obrnute navigacije stoje ovde da Domain ostane bez zavisnosti na Identity.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    /// <summary>
    /// Kada je nalog izričito pristao na obradu podataka, po UTC. Zakon traži da rukovalac to ume da
    /// dokaže. Null je kod naloga napravljenih pre nego što se pristanak tražio.
    /// </summary>
    public DateTime? PrivacyConsentAtUtc { get; set; }

    /// <summary>Verzija politike privatnosti na koju je pristanak dat.</summary>
    public string? PrivacyPolicyVersion { get; set; }

    /// <summary>
    /// Kada je od naloga zatražena potvrda adrese, po UTC. Null znači da se ne traži: nalog je napravljen
    /// dok pošta nije bila podešena, ili pre nego što je potvrda uvedena. Samo nalog sa ovom vrednošću i
    /// nepotvrđenom adresom ne može da se prijavi i briše se kada rok istekne.
    /// </summary>
    public DateTime? EmailConfirmationRequestedAtUtc { get; set; }

    /// <summary>
    /// The new address of a change that waits for the link sent to it, exactly as typed. The address of the
    /// account (and its user name, which is the same text) does not change until the link is used. Null when
    /// nothing waits. <c>EmailConfirmed</c> is not touched meanwhile: the cleanup of unconfirmed accounts would
    /// otherwise delete a live one.
    /// </summary>
    public string? PendingEmail { get; set; }

    /// <summary>When <see cref="PendingEmail"/> was asked for, by UTC; the link lives from then.</summary>
    public DateTime? PendingEmailRequestedAtUtc { get; set; }

    public Profile? Profile { get; set; }
    public ICollection<Mesocycle> Mesocycles { get; set; } = new List<Mesocycle>();
    public ICollection<OneRepMaxRecord> OneRepMaxRecords { get; set; } = new List<OneRepMaxRecord>();
}
