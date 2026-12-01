using System.Net;
using System.Reflection;
using System.Text;

namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>
/// Turns <see cref="MailContent"/> into the two versions of a message. The HTML is written for Gmail, which
/// is what most readers use: tables and inline styles only, because it drops the style block of a message
/// and half of the modern CSS, and every colour is set outright so that its dark mode has nothing to
/// guess. Nothing in it is fetched from outside: the logo travels in the message and there is no tracking.
/// </summary>
public static class MailRenderer
{
    private const string Font = "-apple-system,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";

    /// <summary>Plain text: a greeting, then the blocks, with every link as an address on its own line.</summary>
    public static string Plain(MailContent content)
    {
        var lines = content.Blocks.Select(block => block switch
        {
            MailParagraph paragraph => paragraph.Text,
            MailAction action => action.Url,
            _ => throw new InvalidOperationException($"Unknown block {block.GetType().Name}.")
        });

        return "Zdravo,\n\n" + string.Join("\n\n", lines) + "\n";
    }

    public static string Html(MailContent content)
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html>\n<html lang=\"sr\">\n<head>\n")
            .Append("<meta charset=\"utf-8\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<meta name=\"x-apple-disable-message-reformatting\">\n")
            .Append("<title>").Append(Encode(content.Subject)).Append("</title>\n</head>\n")
            .Append($"<body style=\"margin:0;padding:0;background-color:{MailBranding.PageColor};\">\n");

        // Gmail prikazuje ovaj red pored naslova poruke. Razmaci iza njega sprečavaju da se tu nastavi tekst poruke.
        html.Append("<div style=\"display:none;max-height:0;overflow:hidden;opacity:0;font-size:1px;line-height:1px;\">")
            .Append(Encode(content.Preheader))
            .Append(string.Concat(Enumerable.Repeat("&#8204;&nbsp;", 60)))
            .Append("</div>\n");

        html.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" bgcolor=\"{MailBranding.PageColor}\" style=\"background-color:{MailBranding.PageColor};\">\n")
            .Append("<tr><td align=\"center\" style=\"padding:24px 12px;\">\n")
            .Append("<table role=\"presentation\" width=\"600\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"width:100%;max-width:600px;\">\n");

        AppendHeader(html);
        html.Append($"<tr><td bgcolor=\"#ffffff\" style=\"background-color:#ffffff;padding:32px 28px 28px;border-radius:0 0 12px 12px;font-family:{Font};color:{MailBranding.TextColor};\">\n");
        html.Append($"<h1 style=\"margin:0 0 20px;font-family:{Font};font-size:22px;line-height:28px;font-weight:700;color:{MailBranding.TextColor};\">")
            .Append(Encode(content.Subject)).Append("</h1>\n");
        AppendParagraph(html, "Zdravo,");

        foreach (var block in content.Blocks)
        {
            switch (block)
            {
                case MailParagraph paragraph:
                    AppendParagraph(html, paragraph.Text);
                    break;
                case MailAction action:
                    AppendButton(html, action);
                    break;
            }
        }

        html.Append("</td></tr>\n");
        html.Append($"<tr><td align=\"center\" style=\"padding:16px 8px 0;font-family:{Font};font-size:12px;line-height:18px;color:{MailBranding.MutedColor};\">")
            .Append("Ovu poruku šalje aplikacija ").Append(Encode(MailBranding.AppName))
            .Append(" automatski, pa na nju ne odgovaraj.</td></tr>\n");
        html.Append("</table>\n</td></tr>\n</table>\n</body>\n</html>\n");

        return html.ToString();
    }

    private static void AppendHeader(StringBuilder html)
    {
        html.Append($"<tr><td bgcolor=\"{MailBranding.HeaderColor}\" style=\"background-color:{MailBranding.HeaderColor};padding:18px 28px;border-radius:12px 12px 0 0;\">\n")
            .Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\"><tr>\n")
            .Append($"<td style=\"padding-right:14px;\"><img src=\"cid:{MailBranding.LogoContentId}\" width=\"48\" height=\"48\" alt=\"\" style=\"display:block;border:0;border-radius:10px;\"></td>\n")
            .Append($"<td style=\"font-family:{Font};font-size:20px;line-height:24px;font-weight:700;color:#ffffff;\">")
            .Append(Encode(MailBranding.AppName)).Append("</td>\n")
            .Append("</tr></table>\n</td></tr>\n");
    }

    private static void AppendParagraph(StringBuilder html, string text)
    {
        html.Append($"<p style=\"margin:0 0 16px;font-family:{Font};font-size:16px;line-height:24px;color:{MailBranding.TextColor};\">")
            .Append(Encode(text)).Append("</p>\n");
    }

    // Dugme je veza u ćeliji tabele sa pozadinom: tako ga Gmail prikazuje i kada ne primeni stil veze.
    private static void AppendButton(StringBuilder html, MailAction action)
    {
        var background = action.Primary ? MailBranding.AccentColor : "#ffffff";
        var color = action.Primary ? "#ffffff" : MailBranding.AccentColor;

        html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"margin:4px 0 8px;\"><tr>")
            .Append($"<td bgcolor=\"{background}\" style=\"background-color:{background};border:2px solid {MailBranding.AccentColor};border-radius:8px;\">")
            .Append($"<a href=\"{Encode(action.Url)}\" target=\"_blank\" style=\"display:inline-block;padding:13px 26px;font-family:{Font};font-size:16px;line-height:20px;font-weight:700;color:{color};text-decoration:none;border-radius:8px;\">")
            .Append(Encode(action.Label)).Append("</a></td></tr></table>\n");

        // Adresa na koju dugme vodi: ko sumnja u poruku vidi da to nije tuđ sajt.
        if (Uri.TryCreate(action.Url, UriKind.Absolute, out var uri))
        {
            html.Append($"<p style=\"margin:0 0 20px;font-family:{Font};font-size:13px;line-height:18px;color:{MailBranding.MutedColor};\">")
                .Append("Vodi na ").Append(Encode(uri.Host)).Append("</p>\n");
        }
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}

/// <summary>The logo that goes inside every HTML message.</summary>
internal static class EmailLogo
{
    private static readonly Lazy<byte[]> Image = new(Load);

    public static byte[] Bytes => Image.Value;

    private static byte[] Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("email-logo.png")
            ?? throw new InvalidOperationException("The logo for messages is not part of the assembly.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);

        return copy.ToArray();
    }
}
