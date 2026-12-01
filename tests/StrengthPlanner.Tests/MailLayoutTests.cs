using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using MimeKit;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure.Mail;
using StrengthPlanner.Tests.ServiceHarness;
using StrengthPlanner.Tests.Testing;

namespace StrengthPlanner.Tests;

/// <summary>
/// The look of a message: the HTML is written for Gmail, says exactly what the plain text says, and
/// fetches nothing from outside.
/// </summary>
public class MailLayoutTests
{
    private const string Link = "https://app.example.test/confirm-email#uid=0123456789abcdef0123456789abcdef&token=AbC-_9";

    private static readonly MailContent Sample = new(
        "Potvrdi email adresu",
        "Potvrdi adresu da bi nalog mogao da se koristi.",
        new MailBlock[]
        {
            new MailParagraph("Za ovu adresu je napravljen nalog."),
            new MailAction("Potvrdi adresu", Link),
            new MailParagraph("Ako nalog nije tvoj, zanemari poruku."),
            new MailAction("Postavi novu lozinku", "https://app.example.test/forgot-password", Primary: false)
        });

    // Pasusi poruke, bez napisa ispod dugmadi, onako kako ih čitalac vidi.
    private static List<string> ParagraphsOf(string html) =>
        Regex.Matches(html, "<p [^>]*>(.*?)</p>", RegexOptions.Singleline)
            .Select(match => WebUtility.HtmlDecode(match.Groups[1].Value).Trim())
            .Where(paragraph => !paragraph.StartsWith("Vodi na "))
            .ToList();

    private static IEnumerable<string> Hrefs(string html) =>
        Regex.Matches(html, "href=\"([^\"]*)\"").Select(match => WebUtility.HtmlDecode(match.Groups[1].Value));

    [Fact]
    public void ThePlainText_IsAGreetingThenTheBlocks_WithEveryLinkOnALineOfItsOwn()
    {
        var plain = MailRenderer.Plain(Sample);

        Assert.Equal(
            "Zdravo,\n\nZa ovu adresu je napravljen nalog.\n\n" + Link
            + "\n\nAko nalog nije tvoj, zanemari poruku.\n\nhttps://app.example.test/forgot-password\n",
            plain);
    }

    [Fact]
    public void TheHtml_HasTheSameLinksAsTheText_WithTheAmpersandEncoded()
    {
        var html = MailRenderer.Html(Sample);

        Assert.Contains("uid=0123456789abcdef0123456789abcdef&amp;token=AbC-_9", html);
        Assert.Equal(
            new[] { Link, "https://app.example.test/forgot-password" },
            Hrefs(html));
    }

    [Fact]
    public void TheHtml_EncodesWhatIsWrittenInIt()
    {
        var content = new MailContent(
            "<b>Naslov</b>",
            "\"citat\" & <pregled>",
            new MailBlock[] { new MailParagraph("<script>alert(1)</script> & \"x\"") });

        var html = MailRenderer.Html(content);

        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<b>Naslov", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;x&quot;", html);
    }

    [Fact]
    public void TheHtml_EncodesQuotesInALinkAndALabel()
    {
        var content = new MailContent(
            "Naslov", "Pregled.",
            new MailBlock[] { new MailAction("Dugme \"a\" 'b'", "https://app.example.test/x?a=\"1\"&b='2'") });

        var html = MailRenderer.Html(content);

        Assert.Equal(new[] { "https://app.example.test/x?a=\"1\"&b='2'" }, Hrefs(html));
        Assert.Single(Regex.Matches(html, "href=\"[^\"]*\""));
        Assert.Contains("Dugme &quot;a&quot; &#39;b&#39;</a>", html);
    }

    /// <summary>
    /// Nothing is fetched when the message is opened: the only picture is the logo inside the message, and
    /// there is no script, no external style and no tracking pixel.
    /// </summary>
    [Fact]
    public void TheHtml_FetchesNothingFromOutside()
    {
        var html = MailRenderer.Html(Sample);

        var sources = Regex.Matches(html, "src=\"([^\"]*)\"").Select(match => match.Groups[1].Value).ToList();
        Assert.Equal(new[] { $"cid:{MailBranding.LogoContentId}" }, sources);
        Assert.Single(Regex.Matches(html, "<img "));
        foreach (var forbidden in new[] { "<script", "<link", "<iframe", "url(", "@import", "http://" })
            Assert.DoesNotContain(forbidden, html);
    }

    /// <summary>Gmail drops the style block of a message and what it holds, so all styling is inline.</summary>
    [Fact]
    public void TheHtml_IsStyledInline_AndLaidOutWithTables()
    {
        var html = MailRenderer.Html(Sample);

        Assert.DoesNotContain("<style", html);
        Assert.DoesNotContain("class=", html);
        Assert.Contains("<table role=\"presentation\"", html);
        Assert.Contains($"bgcolor=\"{MailBranding.AccentColor}\"", html);
        Assert.Contains("<meta name=\"viewport\"", html);
    }

    [Fact]
    public void AButton_SaysWhereItLeads()
    {
        var html = MailRenderer.Html(Sample);

        Assert.Equal(2, Regex.Matches(html, "Vodi na app\\.example\\.test").Count);
    }

    [Fact]
    public void TheMessage_GoesAsTextAndHtml_WithTheLogoInside()
    {
        var mail = new OutgoingMail(
            "to@example.test", Sample.Subject, MailRenderer.Plain(Sample), MailRenderer.Html(Sample));

        using var message = MailMessages.Build(mail, "Strength Planner <no-reply@mail.example.test>");

        Assert.Equal(MailRenderer.Plain(Sample), message.TextBody!.ReplaceLineEndings("\n"));
        Assert.Contains("Potvrdi adresu", message.HtmlBody!);
        var logo = Assert.Single(message.BodyParts.OfType<MimePart>(), part => part.ContentType.IsMimeType("image", "png"));
        Assert.Equal(MailBranding.LogoContentId, logo.ContentId);
        var png = new MemoryStream();
        logo.Content!.DecodeTo(png);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.ToArray().Take(4));
    }

    [Fact]
    public void AMessageWithoutHtml_StaysPlainText()
    {
        using var message = MailMessages.Build(
            new OutgoingMail("to@example.test", "Naslov", "Samo tekst"), "no-reply@mail.example.test");

        Assert.IsType<TextPart>(message.Body);
        Assert.Null(message.HtmlBody);
    }

    [Fact]
    public void TheLogo_IsASmallPng()
    {
        var bytes = typeof(MailRenderer).Assembly.GetManifestResourceStream("email-logo.png")!;
        var copy = new MemoryStream();
        bytes.CopyTo(copy);

        Assert.StartsWith("\u0089PNG", System.Text.Encoding.Latin1.GetString(copy.ToArray(), 0, 4));
        Assert.InRange(copy.Length, 1_000, 40_000);
    }

    /// <summary>Every kind of message an account gets is made of the same blocks for both versions.</summary>
    [Fact]
    public async Task EveryKindOfMessage_HasAnHtmlVersion_ThatSaysWhatTheTextSays()
    {
        using var app = new AccountHarness();
        await app.Register();
        app.Ask(AccountMailKind.PasswordReset);
        app.Ask(AccountMailKind.PasswordChanged);
        // Nalog još čeka potvrdu, pa je ovo poruka koja nosi i link za potvrdu.
        app.Ask(AccountMailKind.AlreadyRegistered);
        var sent = (await app.Deliver()).ToList();

        // Potvrda iz registracije i tri koje su tražene.
        Assert.Equal(4, sent.Count);
        Assert.Equal(
            new[] { "Lozinka je promenjena", "Nalog čeka potvrdu", "Nova lozinka", "Potvrdi email adresu" },
            sent.Select(mail => mail.Subject).Order());
        foreach (var mail in sent)
        {
            Assert.NotNull(mail.HtmlBody);
            var links = mail.Body.Split('\n').Where(line => line.StartsWith(AccountHarness.BaseUrl)).ToList();
            Assert.NotEmpty(links);
            Assert.Equal(links, Hrefs(mail.HtmlBody!));
            // Isti pasusi istim redosledom, i pozdrav: ono što se čita u HTML-u je ono što piše u tekstu.
            var plainParagraphs = mail.Body.Split(new[] { Environment.NewLine + Environment.NewLine, "\n\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(paragraph => paragraph.Trim())
                .Where(paragraph => !paragraph.StartsWith(AccountHarness.BaseUrl))
                .ToList();
            Assert.Equal(plainParagraphs, ParagraphsOf(mail.HtmlBody!));
            Assert.Contains($"<h1", mail.HtmlBody);
            Assert.Contains(WebUtility.HtmlEncode(mail.Subject), mail.HtmlBody);
            // Ni adresa ni ime koje je neko izabrao ne stoje u poruci: stiže na adresu koju možda ne drži onaj ko je upisao.
            Assert.DoesNotContain(AccountHarness.Email, mail.HtmlBody);
            Assert.DoesNotContain("Lifter Display Name", mail.HtmlBody);
        }
    }

    [Fact]
    public async Task TheMessageOfRegistration_HasTheButtonThatLeadsToTheConfirmationPage()
    {
        using var app = new AccountHarness();
        await app.Register();

        var mail = Assert.Single(await app.Deliver());

        var (userId, token) = AccountHarness.LinkIn(mail, "confirm-email");
        var button = Assert.Single(Hrefs(mail.HtmlBody!));
        Assert.Equal($"{AccountHarness.BaseUrl}/confirm-email#uid={userId}&token={token}", button);
        Assert.Contains("Potvrdi adresu</a>", mail.HtmlBody);
    }

    /// <summary>
    /// The first time the message goes over the wire as two parts with a picture: long lines, the ampersand
    /// of the link and the letters of the language have to survive it.
    /// </summary>
    /// <summary>
    /// Tri pokušaja sa novim serverom, svaki sa kraćim rokom. Na CI-ju je ovaj test dvaput pao bez ikakve veze sa
    /// porukom: server je primio vezu i poslao pozdrav, a klijent ga nije pročitao u 30 s (transkript servera:
    /// `accepted | greeted | client closed`), dok lokalno nikad ne pada. Test proverava da poruka preživi prenos,
    /// ne ponašanje veze, pa se ponavlja samo istek pri povezivanju; svaka druga greška, kao i istek u sva tri
    /// pokušaja, obara test sa transkriptom.
    /// </summary>
    [Fact]
    public async Task OverSmtp_TheHtmlArrivesWithItsLinkAndLogo()
    {
        const int attempts = 3;
        var longLink = Link + new string('x', 600);
        var content = new MailContent(
            "Nova lozinka", "Preview.",
            new MailBlock[] { new MailParagraph("Čćžšđ."), new MailAction("Postavi novu lozinku", longLink) });

        FakeSmtpServer? server = null;
        Task? serving = null;
        var failures = new List<string>();
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                server?.Dispose();
                server = new FakeSmtpServer();
                serving = server.ServeAsync();
                var sender = new SmtpMailSender(Options.Create(new MailSettings
                {
                    Host = "127.0.0.1",
                    Port = server.Port,
                    User = "user",
                    Password = "secret",
                    From = "Strength Planner <no-reply@mail.example.test>"
                }))
                {
                    Timeout = TimeSpan.FromSeconds(10),
                    PrepareClient = client => client.ServerCertificateValidationCallback = (_, _, _, _) => true
                };

                try
                {
                    await sender.SendAsync(new OutgoingMail(
                        "to@example.test", content.Subject, MailRenderer.Plain(content), MailRenderer.Html(content)));
                    break;
                }
                catch (TimeoutException) when (attempt < attempts)
                {
                    failures.Add($"attempt {attempt}: {server.Describe(serving)}");
                }
                catch (Exception exception)
                {
                    failures.Add($"attempt {attempt}: {server.Describe(serving)}");
                    throw new InvalidOperationException($"Sending failed. {string.Join(" // ", failures)}", exception);
                }
            }

            await serving.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.All(server.Data!.Split("\r\n"), line => Assert.True(line.Length <= 998, "A line is too long."));
            using var message = MimeMessage.Load(new MemoryStream(System.Text.Encoding.ASCII.GetBytes(server.Data!)));
            Assert.Contains("Čćžšđ.", message.HtmlBody);
            Assert.Equal(longLink, Assert.Single(Hrefs(message.HtmlBody!)));
            Assert.Contains(longLink, message.TextBody!.ReplaceLineEndings("\n").Split('\n'));
            Assert.Single(message.BodyParts.OfType<MimePart>(), part => part.ContentType.IsMimeType("image", "png"));
        }
        finally
        {
            server?.Dispose();
        }
    }

    [Fact]
    public async Task ThePickupFolder_HoldsTheHtmlToo()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"mail-{Guid.NewGuid():N}");
        try
        {
            var sender = new PickupDirectoryMailSender(Options.Create(new MailSettings
            {
                PickupDirectory = folder,
                From = "no-reply@example.test"
            }));

            await sender.SendAsync(new OutgoingMail(
                "to@example.test", Sample.Subject, MailRenderer.Plain(Sample), MailRenderer.Html(Sample)));

            var message = await MimeMessage.LoadAsync(Assert.Single(Directory.GetFiles(folder, "*.eml")));
            Assert.Contains("Potvrdi adresu", message.HtmlBody);
            Assert.Contains("Za ovu adresu je napravljen nalog.", message.TextBody);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
