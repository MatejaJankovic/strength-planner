using System.Buffers.Binary;
using System.Text;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Tests;

/// <summary>
/// A phone writes into a photo where and when it was taken. None of that may be stored with a profile
/// picture, and the picture must still look the same: right way up, with its colours and transparency.
///
/// The files here are built part by part, with a recognisable word in every part that has to go.
/// </summary>
public class ImageMetadataTests
{
    private const string Secret = "SECRET-PLACE-44.8178N";

    // --- building files ----------------------------------------------------------------------------

    private static byte[] Join(params byte[][] parts) => parts.SelectMany(part => part).ToArray();

    private static byte[] Text(string text) => Encoding.ASCII.GetBytes(text);

    private static byte[] Big16(int value) => new[] { (byte)(value >> 8), (byte)value };

    private static byte[] Big32(uint value) =>
        new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };

    private static byte[] Little32(uint value) => Big32(value).Reverse().ToArray();

    /// <summary>A TIFF block with the orientation and, after it, the words that stand for the rest.</summary>
    private static byte[] Tiff(int orientation, bool little = false)
    {
        byte[] Short(int value) => little ? Big16(value).Reverse().ToArray() : Big16(value);
        byte[] Long(uint value) => little ? Little32(value) : Big32(value);

        return Join(
            Text(little ? "II" : "MM"), Short(42), Long(8),
            Short(2),
            // Neki drugi podatak ispred orijentacije.
            Short(0x010F), Short(2), Long(4), Text("Cam\0"),
            Short(0x0112), Short(3), Long(1), Short(orientation), Short(0),
            Long(0),
            Text(Secret));
    }

    private static byte[] Segment(byte marker, byte[] payload) =>
        Join(new byte[] { 0xFF, marker }, Big16(payload.Length + 2), payload);

    private static readonly byte[] Scan =
        Join(Segment(0xDA, new byte[] { 1, 1, 0, 0, 63, 0 }), new byte[] { 0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD0, 0x56 });

    private static byte[] Jpeg(int orientation, bool little = false) => Join(
        new byte[] { 0xFF, 0xD8 },
        // JFIF zaglavlje sa umanjenom slikom 1×1.
        Segment(0xE0, Join(Text("JFIF\0"), new byte[] { 1, 2, 0, 0, 1, 0, 1, 1, 1 }, Text("TH!"))),
        Segment(0xE0, Join(Text("JFXX\0"), Text(Secret))),
        Segment(0xE1, Join(Text("Exif\0\0"), Tiff(orientation, little))),
        Segment(0xE1, Text("http://ns.adobe.com/xap/1.0/\0" + Secret)),
        Segment(0xE2, Join(Text("ICC_PROFILE\0"), Text("colour-profile"))),
        Segment(0xE2, Text("MPF\0" + Secret)),
        Segment(0xED, Text("Photoshop 3.0\0" + Secret)),
        Segment(0xEE, Join(Text("Adobe-colour"), Text(Secret))),
        Segment(0xEE, Text("Adobe")),
        Segment(0xFE, Text(Secret)),
        // Markeri koje ništa ne navodi kao potrebne: rezervisani, prošireni i drugi početak slike.
        Segment(0x00, Text(Secret)),
        Segment(0x02, Text(Secret)),
        Segment(0xC8, Text(Secret)),
        Segment(0xD8, Text(Secret)),
        Segment(0xF0, Text(Secret)),
        Segment(0xF7, Text(Secret)),
        Segment(0xFD, Text(Secret)),
        // Markeri bez dužine izvan skena.
        new byte[] { 0xFF, 0x01, 0xFF, 0xD3 },
        Segment(0xDB, Text("quantisation")),
        Segment(0xC0, Text("frame")),
        Segment(0xCC, Text("conditioning")),
        Segment(0xCF, Text("last-frame-type")),
        Segment(0xDD, Text("restart-interval")),
        Segment(0xDF, Text("expand")),
        Scan,
        // Drugi sken, kao u progresivnom JPEG-u.
        Segment(0xC4, Text("tables")),
        Scan,
        new byte[] { 0xFF, 0xD9 },
        // Posle kraja slike telefoni umeju da dodaju drugu sliku ili video.
        Join(new byte[] { 0xFF, 0xD8 }, Segment(0xE1, Text("Exif\0\0" + Secret)), Text(Secret)));

    /// <summary>The test's own table-driven CRC-32, so a wrong one in the code cannot agree with itself.</summary>
    private static uint Crc(byte[] data)
    {
        var table = Enumerable.Range(0, 256).Select(index =>
        {
            var value = (uint)index;
            for (var bit = 0; bit < 8; bit++)
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            return value;
        }).ToArray();

        return ~data.Aggregate(0xFFFFFFFFu, (crc, value) => table[(crc ^ value) & 0xFF] ^ (crc >> 8));
    }

    private static byte[] Chunk(string type, byte[] data) => Join(
        Big32((uint)data.Length), Text(type), data, Big32(Crc(Join(Text(type), data))));

    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static byte[] Png(int orientation) => Join(
        PngSignature,
        Chunk("IHDR", new byte[13]),
        Chunk("iCCP", Text("colour-profile")),
        Chunk("tRNS", Text("transparency")),
        Chunk("eXIf", Tiff(orientation)),
        Chunk("tEXt", Text("Comment\0" + Secret)),
        Chunk("iTXt", Text("XML:com.adobe.xmp\0" + Secret)),
        Chunk("zTXt", Text(Secret)),
        Chunk("tIME", Text("time")),
        Chunk("prVt", Text(Secret)),
        Chunk("IDAT", Text("pixels")),
        Chunk("IEND", Array.Empty<byte>()),
        Text(Secret));

    private static byte[] RiffChunk(string type, byte[] data) => Join(
        Text(type), Little32((uint)data.Length), data, new byte[data.Length & 1]);

    private static byte[] Riff(params byte[][] chunks)
    {
        var body = Join(Join(Text("WEBP")), Join(chunks));
        return Join(Text("RIFF"), Little32((uint)body.Length), body);
    }

    private static byte[] Webp(int orientation, string exifPrefix = "") => Join(
        Riff(
            // Zastavice: ICC, providnost, EXIF, XMP.
            RiffChunk("VP8X", new byte[] { 0x20 | 0x10 | 0x08 | 0x04, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            RiffChunk("ICCP", Text("colour-profile")),
            RiffChunk("ALPH", Text("alpha")),
            RiffChunk("VP8 ", Text("pixels")),
            RiffChunk("EXIF", Join(Text(exifPrefix), Tiff(orientation, little: true))),
            RiffChunk("XMP ", Text(Secret)),
            RiffChunk("JUNK", Text(Secret))),
        Text(Secret));

    /// <summary>A picture with a palette that moves: every chunk such a PNG needs to be drawn.</summary>
    private static byte[] AnimatedPalettePng(bool withMetadata) => Join(
        PngSignature,
        Chunk("IHDR", new byte[13]),
        Chunk("PLTE", Text("rgb")),
        Chunk("acTL", Text("two-frames")),
        withMetadata ? Chunk("tEXt", Text("Comment\0" + Secret)) : Array.Empty<byte>(),
        Chunk("fcTL", Text("first-frame")),
        Chunk("IDAT", Text("pixels")),
        Chunk("fcTL", Text("second-frame")),
        Chunk("fdAT", Text("more-pixels")),
        Chunk("IEND", Array.Empty<byte>()));

    /// <summary>The 16 bytes before the picture of an animation frame.</summary>
    private static byte[] FrameHeader(byte number) =>
        Enumerable.Range(0, 16).Select(index => (byte)(number + index)).ToArray();

    private const byte AnimationFlag = 0x02;

    private static byte[] AnimatedWebp() => Riff(
        RiffChunk("VP8X", Join(
            new byte[] { AnimationFlag | 0x10 | 0x08 | 0x04, 0, 0, 0, 7, 0, 0, 7, 0, 0 }, Text(Secret))),
        RiffChunk("ANIM", Join(new byte[] { 1, 2, 3, 4, 0, 0 }, Text(Secret))),
        RiffChunk("ANMF", Join(
            FrameHeader(10),
            RiffChunk("ALPH", Text("alpha")),
            RiffChunk("JUNK", Text(Secret)),
            RiffChunk("VP8 ", Text("first")),
            RiffChunk("XMP ", Text(Secret)))),
        RiffChunk("ANMF", Join(
            FrameHeader(40),
            RiffChunk("VP8L", Text("second")),
            RiffChunk("EXIF", Text(Secret)))));

    private static byte[] LosslessWebp() => Riff(
        RiffChunk("VP8L", Text("lossless")),
        RiffChunk("JUNK", Text(Secret)));

    private static string AsText(byte[] content) => Encoding.ASCII.GetString(content);

    private static byte[] Stripped(byte[] content)
    {
        var contentType = ImageFormat.Detect(content);
        Assert.NotNull(contentType);
        var result = ImageMetadata.Strip(content, contentType!);
        Assert.NotNull(result);
        Assert.Equal(contentType, ImageFormat.Detect(result!));
        return result!;
    }

    // --- JPEG --------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Jpeg_LosesWhatWasWrittenAboutTheShot_AndKeepsTheOrientation(bool little)
    {
        var result = Stripped(Jpeg(orientation: 6, little));

        Assert.DoesNotContain(Secret, AsText(result));
        Assert.DoesNotContain("TH!", AsText(result));
        Assert.DoesNotContain("Cam", AsText(result));
        // Orijentacija je jedini zapis novog bloka, odmah iza početka slike.
        var expected = Join(
            new byte[] { 0xFF, 0xD8 },
            Segment(0xE1, Join(Text("Exif\0\0"), Text("MM"), Big16(42), Big32(8), Big16(1),
                Big16(0x0112), Big16(3), Big32(1), Big16(6), Big16(0), Big32(0))),
            Segment(0xE0, Join(Text("JFIF\0"), new byte[] { 1, 2, 0, 0, 1, 0, 1, 0, 0 })),
            Segment(0xE2, Join(Text("ICC_PROFILE\0"), Text("colour-profile"))),
            Segment(0xEE, Text("Adobe-colour")),
            Segment(0xDB, Text("quantisation")),
            Segment(0xC0, Text("frame")),
            Segment(0xCC, Text("conditioning")),
            Segment(0xCF, Text("last-frame-type")),
            Segment(0xDD, Text("restart-interval")),
            Segment(0xDF, Text("expand")),
            Scan,
            Segment(0xC4, Text("tables")),
            Scan,
            new byte[] { 0xFF, 0xD9 });
        Assert.Equal(expected, result);
    }

    [Fact]
    public void Jpeg_ThatIsAlreadyUpright_GetsNoOrientationBlock()
    {
        var result = Stripped(Jpeg(orientation: 1));

        Assert.DoesNotContain("Exif", AsText(result));
    }

    /// <summary>Cleaning twice changes nothing more.</summary>
    [Fact]
    public void ACleanedPicture_StaysAsItIs()
    {
        foreach (var picture in new[]
                 { Jpeg(8), Png(3), Webp(5), AnimatedPalettePng(withMetadata: true), AnimatedWebp(), LosslessWebp() })
        {
            var once = Stripped(picture);

            Assert.Equal(once, Stripped(once));
        }
    }

    [Fact]
    public void Jpeg_CutOffInsideItsPixels_IsClosed()
    {
        var whole = Join(new byte[] { 0xFF, 0xD8 }, Segment(0xDB, Text("q")), Scan);

        var result = Stripped(whole);

        Assert.Equal(Join(whole, new byte[] { 0xFF, 0xD9 }), result);
    }

    public static IEnumerable<object[]> Broken()
    {
        static object[] File(string name, byte[] content) => new object[] { name, content };
        var start = new byte[] { 0xFF, 0xD8 };

        yield return File("jpeg: no pixels", Join(start, Segment(0xDB, Text("q")), new byte[] { 0xFF, 0xD9 }));
        yield return File("jpeg: segment longer than the file",
            Join(start, new byte[] { 0xFF, 0xE1, 0x40, 0x00 }, Text(Secret)));
        yield return File("jpeg: segment shorter than its length field",
            Join(start, new byte[] { 0xFF, 0xE1, 0x00, 0x01 }, Text(Secret)));
        yield return File("jpeg: bytes between segments",
            Join(start, Segment(0xDB, Text("q")), Text("junk"), Scan));
        yield return File("png: no end", Join(PngSignature, Chunk("IHDR", new byte[13]), Chunk("IDAT", Text("p"))));
        yield return File("png: no pixels",
            Join(PngSignature, Chunk("IHDR", new byte[13]), Chunk("IEND", Array.Empty<byte>())));
        yield return File("png: does not start with the header",
            Join(PngSignature, Chunk("IDAT", Text("p")), Chunk("IEND", Array.Empty<byte>())));
        yield return File("png: chunk longer than the file",
            Join(PngSignature, Big32(uint.MaxValue), Text("IHDR"), new byte[8]));
        yield return File("webp: no pixels", Riff(RiffChunk("VP8X", new byte[10])));
        yield return File("webp: declared longer than the file",
            Join(Text("RIFF"), Little32(4000), Text("WEBP"), RiffChunk("VP8 ", Text("p"))));
        yield return File("webp: chunk longer than the file",
            Join(Text("RIFF"), Little32(12), Text("WEBPVP8 "), Little32(uint.MaxValue)));
        yield return File("webp: short extended header",
            Riff(RiffChunk("VP8X", new byte[4]), RiffChunk("VP8 ", Text("p"))));
        yield return File("webp: short animation header",
            Riff(RiffChunk("ANIM", new byte[2]), RiffChunk("VP8 ", Text("p"))));
        yield return File("webp: frame shorter than its header",
            Riff(RiffChunk("ANMF", new byte[8]), RiffChunk("VP8 ", Text("p"))));
        yield return File("webp: part of a frame longer than the frame",
            Riff(RiffChunk("ANMF", Join(new byte[16], Text("VP8 "), Little32(400), Text(Secret)))));
        yield return File("webp: bytes after the parts of a frame",
            Riff(RiffChunk("ANMF", Join(new byte[16], RiffChunk("VP8 ", Text("p")), Text("junk")))));
        yield return File("webp: frame without pixels",
            Riff(RiffChunk("ANMF", Join(new byte[16], RiffChunk("ALPH", Text("a"))))));
    }

    [Theory]
    [MemberData(nameof(Broken))]
    public void AFileThatCannotBeFollowed_IsRefused(string name, byte[] content)
    {
        var contentType = ImageFormat.Detect(content);

        Assert.True(contentType is not null && ImageMetadata.Strip(content, contentType) is null, name);
    }

    /// <summary>
    /// Whatever the bytes are, cleaning either refuses them or returns a picture; it never throws, which
    /// would be a server error on an upload.
    /// </summary>
    [Fact]
    public void DamagedFiles_NeverThrow()
    {
        var random = new Random(20261128);
        foreach (var picture in new[]
                 {
                     Jpeg(6), Jpeg(3, little: true), Png(6), Webp(6), AnimatedPalettePng(withMetadata: true),
                     AnimatedWebp()
                 })
        {
            var contentType = ImageFormat.Detect(picture)!;
            for (var round = 0; round < 4000; round++)
            {
                var damaged = picture.Take(random.Next(picture.Length + 1)).ToArray();
                if (round % 2 == 0)
                    damaged = picture.ToArray();
                for (var change = random.Next(1, 6); change > 0 && damaged.Length > 0; change--)
                {
                    var at = random.Next(damaged.Length);
                    damaged[at] = random.Next(3) == 0 ? (byte)0xFF : (byte)random.Next(256);
                }

                ImageMetadata.Strip(damaged, contentType);
            }
        }
    }

    // --- PNG ---------------------------------------------------------------------------------------

    [Fact]
    public void Png_KeepsColoursTransparencyAndOrientation_AndNothingElse()
    {
        var result = Stripped(Png(orientation: 6));

        var orientationOnly = Join(Text("MM"), Big16(42), Big32(8), Big16(1),
            Big16(0x0112), Big16(3), Big32(1), Big16(6), Big16(0), Big32(0));
        Assert.Equal(
            Join(
                PngSignature,
                Chunk("IHDR", new byte[13]),
                Chunk("eXIf", orientationOnly),
                Chunk("iCCP", Text("colour-profile")),
                Chunk("tRNS", Text("transparency")),
                Chunk("IDAT", Text("pixels")),
                Chunk("IEND", Array.Empty<byte>())),
            result);
    }

    [Fact]
    public void Png_WithAPaletteAndFrames_KeepsAllOfThem()
    {
        var result = Stripped(AnimatedPalettePng(withMetadata: true));

        Assert.Equal(AnimatedPalettePng(withMetadata: false), result);
    }

    /// <summary>The known checksum of the empty end chunk anchors the test's own CRC.</summary>
    [Fact]
    public void TheTestsChecksum_IsTheStandardOne()
    {
        Assert.Equal(0xAE426082u, Crc(Text("IEND")));
    }

    // --- WebP --------------------------------------------------------------------------------------

    [Theory]
    [InlineData("")]
    [InlineData("Exif\0\0")]
    public void Webp_KeepsColoursTransparencyAndOrientation_AndNothingElse(string exifPrefix)
    {
        var result = Stripped(Webp(orientation: 6, exifPrefix));

        var orientationOnly = Join(Text("MM"), Big16(42), Big32(8), Big16(1),
            Big16(0x0112), Big16(3), Big32(1), Big16(6), Big16(0), Big32(0));
        Assert.Equal(
            Riff(
                RiffChunk("VP8X", new byte[] { 0x20 | 0x10 | 0x08, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
                RiffChunk("ICCP", Text("colour-profile")),
                RiffChunk("ALPH", Text("alpha")),
                RiffChunk("VP8 ", Text("pixels")),
                RiffChunk("EXIF", orientationOnly)),
            result);
    }

    [Fact]
    public void Webp_ThatMoves_KeepsEveryFrame_AndNothingElseInsideIt()
    {
        var result = Stripped(AnimatedWebp());

        Assert.Equal(
            Riff(
                RiffChunk("VP8X", new byte[] { AnimationFlag | 0x10, 0, 0, 0, 7, 0, 0, 7, 0, 0 }),
                RiffChunk("ANIM", new byte[] { 1, 2, 3, 4, 0, 0 }),
                RiffChunk("ANMF", Join(
                    FrameHeader(10),
                    RiffChunk("ALPH", Text("alpha")),
                    RiffChunk("VP8 ", Text("first")))),
                RiffChunk("ANMF", Join(FrameHeader(40), RiffChunk("VP8L", Text("second"))))),
            result);
    }

    [Fact]
    public void Webp_WithoutLoss_KeepsItsPixels()
    {
        var result = Stripped(LosslessWebp());

        Assert.Equal(Riff(RiffChunk("VP8L", Text("lossless"))), result);
    }

    [Fact]
    public void Webp_ThatIsAlreadyUpright_DeclaresNoMetadata()
    {
        var result = Stripped(Webp(orientation: 1));

        // Bajt zastavica je prvi bajt podataka VP8X dela: RIFF, dužina, WEBP, VP8X, dužina.
        Assert.Equal(0x20 | 0x10, result[20]);
        Assert.DoesNotContain("EXIF", AsText(result));
        Assert.DoesNotContain(Secret, AsText(result));
        Assert.Equal((uint)(result.Length - 8), BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(4)));
    }
}
