namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>The name and the look of the messages the app sends, in one place.</summary>
public static class MailBranding
{
    /// <summary>Shown in the header of a message and named in its text.</summary>
    public const string AppName = "Strength Planner";

    /// <summary>The logo is sent inside the message, so nothing is fetched from anywhere when it is opened.</summary>
    public const string LogoContentId = "logo@strengthplanner";

    // Boje su iste kao u aplikaciji (svetla tema, zaglavlje je boje pozadine loga, pa logo nema vidljive ivice).
    public const string HeaderColor = "#03060a";
    public const string AccentColor = "#0e5c63";
    public const string PageColor = "#f4f5f7";
    public const string TextColor = "#1f2933";
    public const string MutedColor = "#5f6b76";
}

/// <summary>A piece of a message. The same blocks make the plain text and the HTML, so they cannot differ.</summary>
public abstract record MailBlock;

/// <summary>A paragraph of text.</summary>
public sealed record MailParagraph(string Text) : MailBlock;

/// <summary>
/// A link the reader is asked to follow. In plain text it is the address on a line of its own; in HTML it
/// is a button, with the host it leads to under it.
/// </summary>
public sealed record MailAction(string Label, string Url, bool Primary = true) : MailBlock;

/// <summary>What one message says: the subject, the line a mail client shows beside it, and the blocks.</summary>
public sealed record MailContent(string Subject, string Preheader, IReadOnlyList<MailBlock> Blocks);
