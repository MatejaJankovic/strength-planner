namespace StrengthPlanner.Application.Security;

/// <summary>
/// Rokovi i granice za poruke koje nalog šalje. Isti brojevi pišu u porukama i u politici privatnosti,
/// pa se menjaju samo ovde i tamo zajedno.
/// </summary>
public static class AccountMailPolicy
{
    /// <summary>Link za novu lozinku daje pristup nalogu, pa kratko važi.</summary>
    public static readonly TimeSpan PasswordResetLifetime = TimeSpan.FromHours(1);

    /// <summary>Potvrda adrese ne daje pristup bez lozinke, pa sme da sačeka sutrašnje otvaranje pošte.</summary>
    public static readonly TimeSpan ConfirmationLifetime = TimeSpan.FromHours(24);

    /// <summary>
    /// Link za potvrdu nove adrese. Kao potvrda adrese ne daje pristup bez lozinke naloga, pa sme da sačeka
    /// sutrašnje otvaranje pošte. Ista vrednost stoji u klijentu (<c>EMAIL_CHANGE_HOURS</c>).
    /// </summary>
    public static readonly TimeSpan EmailChangeLifetime = TimeSpan.FromHours(24);

    /// <summary>
    /// Posle ovoliko dana briše se nalog čija adresa nikada nije potvrđena: u njega niko nije mogao da
    /// uđe, a drži tuđu ili pogrešno otkucanu adresu i podatke o telu.
    /// </summary>
    public static readonly TimeSpan UnconfirmedAccountLifetime = TimeSpan.FromDays(7);

    /// <summary>Najmanji razmak između dve poruke iste vrste istom nalogu.</summary>
    public static readonly TimeSpan CooldownPerAccount = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Koliko poruka iste vrste jedan nalog dobija za sat vremena. Prozor nije duži od roka linka za
    /// lozinku, pa tuđi zahtevi ne mogu da ostave vlasnika bez ijednog važećeg linka.
    /// </summary>
    public const int MessagesPerAccountPerHour = 3;

    /// <summary>
    /// Najviše poruka u 24 sata, ukupno, ako server ne zada drugačije (<c>Mail:DailyLimit</c>). Čuva dnevnu
    /// kvotu i ugled pošiljaoca od zatrpavanja, pa mora da bude ispod kvote servisa: najmanja među
    /// razmatranim besplatnim planovima je 100 dnevno.
    /// </summary>
    public const int DefaultMessagesPerDay = 90;

    /// <summary>
    /// Deo dnevnog zbira koji ostaje samo za naloge koji tog dana još nisu dobili nijednu poruku. Bez toga
    /// bi nekoliko tuđih naloga, tražeći poruke iznova, potrošilo sve i za sve ostale.
    /// </summary>
    public static int DailyReserveForNewRecipients(int messagesPerDay) => messagesPerDay / 4;
}
