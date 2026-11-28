using System.Buffers.Binary;

namespace StrengthPlanner.Application.Security;

/// <summary>
/// Takes out of a profile picture everything a camera writes about the shot: the place, the time, the
/// device, comments, thumbnails and whatever follows the end of the image. The pixels are not touched,
/// so nothing is decoded and no image library is needed.
///
/// What a picture needs to look right is kept: the colour profile, transparency and animation, and the
/// orientation, which phones store instead of turning the pixels. It is written back as the only entry
/// of a new block.
///
/// Each format is rebuilt from a list of the parts that stay, so a part nobody listed is removed, not
/// let through. A file whose structure cannot be followed is refused.
/// </summary>
public static class ImageMetadata
{
    private const ushort OrientationTag = 0x0112;

    /// <summary>The picture without that data, or null when its structure cannot be read.</summary>
    /// <param name="content">The uploaded file.</param>
    /// <param name="contentType">The type <see cref="ImageFormat.Detect"/> found in it.</param>
    public static byte[]? Strip(ReadOnlySpan<byte> content, string contentType)
    {
        return contentType switch
        {
            "image/jpeg" => StripJpeg(content),
            "image/png" => StripPng(content),
            "image/webp" => StripWebp(content),
            _ => null
        };
    }

    // --- JPEG --------------------------------------------------------------------------------------

    private static byte[]? StripJpeg(ReadOnlySpan<byte> content)
    {
        const byte StartOfScan = 0xDA, EndOfImage = 0xD9;

        if (content.Length < 4 || content[0] != 0xFF || content[1] != 0xD8)
            return null;

        var kept = new MemoryStream(content.Length);
        var orientation = 1;
        var hasScan = false;
        var position = 2;

        while (position < content.Length)
        {
            if (content[position] != 0xFF)
                return null;

            // Ispred markera sme da stoji proizvoljno mnogo bajtova 0xFF.
            while (position < content.Length && content[position] == 0xFF)
                position++;
            if (position >= content.Length)
                break;

            var marker = content[position++];
            if (marker == EndOfImage)
                break;

            // Markeri bez dužine. Izvan podataka skena ne znače ništa, pa otpadaju.
            if (marker == 0x01 || marker is >= 0xD0 and <= 0xD7)
                continue;

            if (position + 2 > content.Length)
                return null;
            var length = BinaryPrimitives.ReadUInt16BigEndian(content[position..]);
            if (length < 2 || position + length > content.Length)
                return null;

            var payload = content.Slice(position + 2, length - 2);
            position += length;

            if (marker == 0xE1 && payload.StartsWith("Exif\0\0"u8))
                orientation = ReadOrientation(payload[6..]) ?? orientation;

            if (marker == 0xE0)
            {
                // Zaglavlje JFIF ostaje, ali bez umanjene slike koju sme da nosi: ona ume da bude starija
                // od izreza koji se šalje. Proširenje JFXX, koje nosi samo takvu sliku, otpada.
                if (payload.Length >= 12 && payload.StartsWith("JFIF\0"u8))
                {
                    var header = payload[..12].ToArray();
                    WriteSegment(kept, marker, header.Concat(new byte[] { 0, 0 }).ToArray());
                }

                continue;
            }

            // Zaglavlje Adobe kaže kako se tumače boje i dugo je dvanaest bajtova.
            if (marker == 0xEE)
            {
                if (payload.Length >= 12 && payload.StartsWith("Adobe"u8))
                    WriteSegment(kept, marker, payload[..12]);

                continue;
            }

            var stays = marker switch
            {
                // Okvir i tabele za dekodiranje. 0xC8 je rezervisan.
                (>= 0xC0 and <= 0xC7) or (>= 0xC9 and <= 0xCF) => true,
                // Zaglavlje skena i tabele koje idu uz njega (0xDA do 0xDF).
                >= StartOfScan and <= 0xDF => true,
                0xE2 => payload.StartsWith("ICC_PROFILE\0"u8),
                _ => false
            };
            if (!stays)
                continue;

            WriteSegment(kept, marker, payload);

            if (marker == StartOfScan)
            {
                hasScan = true;
                var end = EndOfScan(content, position);
                kept.Write(content[position..end]);
                position = end;
            }
        }

        if (!hasScan)
            return null;

        var result = new MemoryStream((int)kept.Length + 40);
        result.Write(new byte[] { 0xFF, 0xD8 });
        if (orientation != 1)
            WriteSegment(result, 0xE1, "Exif\0\0"u8.ToArray().Concat(OrientationOnly(orientation)).ToArray());
        kept.WriteTo(result);
        // Sve posle kraja slike (druga slika, snimljen video) se odbacuje.
        result.Write(new byte[] { 0xFF, EndOfImage });
        return result.ToArray();
    }

    /// <summary>
    /// Where the compressed data after a scan header ends: at the next marker. Inside the data 0xFF is
    /// followed by zero, and restart markers belong to it.
    /// </summary>
    private static int EndOfScan(ReadOnlySpan<byte> content, int position)
    {
        for (var index = position; index + 1 < content.Length; index++)
        {
            if (content[index] == 0xFF && content[index + 1] is not (0x00 or 0xFF or (>= 0xD0 and <= 0xD7)))
                return index;
        }

        return content.Length;
    }

    private static void WriteSegment(MemoryStream stream, byte marker, ReadOnlySpan<byte> payload)
    {
        Span<byte> header = stackalloc byte[4];
        header[0] = 0xFF;
        header[1] = marker;
        BinaryPrimitives.WriteUInt16BigEndian(header[2..], (ushort)(payload.Length + 2));
        stream.Write(header);
        stream.Write(payload);
    }

    // --- PNG ---------------------------------------------------------------------------------------

    private static readonly HashSet<string> PngChunksKept = new(StringComparer.Ordinal)
    {
        "IHDR", "PLTE", "IDAT", "IEND", "tRNS", "cHRM", "gAMA", "iCCP", "sBIT", "sRGB", "cICP", "bKGD",
        "pHYs", "hIST", "acTL", "fcTL", "fdAT"
    };

    private static byte[]? StripPng(ReadOnlySpan<byte> content)
    {
        const int SignatureLength = 8;
        if (content.Length < SignatureLength)
            return null;

        var chunks = new List<(string Type, byte[] Whole)>();
        var orientation = 1;
        var position = SignatureLength;
        var ended = false;

        while (!ended)
        {
            // Dužina, vrsta, podaci, kontrolni zbir.
            if (position + 12 > content.Length)
                return null;
            var length = BinaryPrimitives.ReadUInt32BigEndian(content[position..]);
            if (length > (uint)(content.Length - position - 12))
                return null;

            var type = System.Text.Encoding.ASCII.GetString(content.Slice(position + 4, 4));
            var whole = content.Slice(position, (int)length + 12);

            if (type == "eXIf")
                orientation = ReadOrientation(whole.Slice(8, (int)length)) ?? orientation;
            if (PngChunksKept.Contains(type))
                chunks.Add((type, whole.ToArray()));

            position += whole.Length;
            ended = type == "IEND";
        }

        if (chunks.Count == 0 || chunks[0].Type != "IHDR" || chunks.All(chunk => chunk.Type != "IDAT"))
            return null;

        if (orientation != 1)
            chunks.Insert(1, ("eXIf", PngChunk("eXIf"u8, OrientationOnly(orientation))));

        var result = new MemoryStream(content.Length);
        result.Write(content[..SignatureLength]);
        foreach (var chunk in chunks)
            result.Write(chunk.Whole);
        return result.ToArray();
    }

    private static byte[] PngChunk(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var chunk = new byte[data.Length + 12];
        BinaryPrimitives.WriteUInt32BigEndian(chunk, (uint)data.Length);
        type.CopyTo(chunk.AsSpan(4));
        data.CopyTo(chunk.AsSpan(8));
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), Crc32(chunk.AsSpan(4, data.Length + 4)));
        return chunk;
    }

    /// <summary>The checksum PNG uses (CRC-32 of ISO 3309).</summary>
    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return crc ^ 0xFFFFFFFFu;
    }

    // --- WebP --------------------------------------------------------------------------------------

    private const byte WebpExifFlag = 0x08, WebpXmpFlag = 0x04;
    private const int WebpExtendedHeaderLength = 10, WebpAnimationHeaderLength = 6;

    private static byte[]? StripWebp(ReadOnlySpan<byte> content)
    {
        if (content.Length < 12)
            return null;

        // Dužina iz zaglavlja je kraj slike; ono posle nje se odbacuje.
        var declared = BinaryPrimitives.ReadUInt32LittleEndian(content[4..]);
        if (declared < 4 || declared > (uint)(content.Length - 8))
            return null;
        var end = (int)declared + 8;

        var chunks = new List<(string Type, byte[] Data)>();
        var orientation = 1;
        var position = 12;

        while (position < end)
        {
            if (!TryReadRiffChunk(content[..end], ref position, out var type, out var data))
                return null;

            switch (type)
            {
                case "EXIF":
                    // Neki programi ispred TIFF zaglavlja ostave i oznaku iz JPEG-a.
                    var tiff = data.StartsWith("Exif\0\0"u8) ? data[6..] : data;
                    orientation = ReadOrientation(tiff) ?? orientation;
                    break;

                case "VP8 " or "VP8L" or "ALPH" or "ICCP":
                    chunks.Add((type, data.ToArray()));
                    break;

                // Delovi stalne dužine: ono preko nje nije deo formata.
                case "VP8X" or "ANIM":
                    var size = type == "VP8X" ? WebpExtendedHeaderLength : WebpAnimationHeaderLength;
                    if (data.Length < size)
                        return null;
                    chunks.Add((type, data[..size].ToArray()));
                    break;

                case "ANMF":
                    var frame = WebpFrame(data);
                    if (frame is null)
                        return null;
                    chunks.Add((type, frame));
                    break;
            }
        }

        if (!chunks.Any(chunk => chunk.Type is "VP8 " or "VP8L" or "ANMF"))
            return null;

        var extended = chunks.FindIndex(chunk => chunk.Type == "VP8X");
        if (extended >= 0)
        {
            var header = chunks[extended].Data;
            header[0] &= unchecked((byte)~(WebpExifFlag | WebpXmpFlag));
            if (orientation != 1)
            {
                header[0] |= WebpExifFlag;
                chunks.Add(("EXIF", OrientationOnly(orientation)));
            }
        }

        var body = new MemoryStream(content.Length);
        body.Write("WEBP"u8);
        foreach (var (type, data) in chunks)
            WriteRiffChunk(body, type, data);

        var result = new MemoryStream((int)body.Length + 8);
        WriteRiffChunk(result, "RIFF", body.ToArray());
        return result.ToArray();
    }

    /// <summary>
    /// One frame of an animation: its header and the picture inside it. Anything else the frame carries is
    /// left out. Null when the parts of the frame cannot be followed or none of them holds pixels.
    /// </summary>
    private static byte[]? WebpFrame(ReadOnlySpan<byte> data)
    {
        const int HeaderLength = 16;
        if (data.Length < HeaderLength)
            return null;

        var kept = new MemoryStream(data.Length);
        kept.Write(data[..HeaderLength]);
        var hasPixels = false;
        var position = HeaderLength;

        while (position < data.Length)
        {
            if (!TryReadRiffChunk(data, ref position, out var type, out var part))
                return null;
            if (type is not ("VP8 " or "VP8L" or "ALPH"))
                continue;

            WriteRiffChunk(kept, type, part);
            hasPixels |= type != "ALPH";
        }

        return hasPixels ? kept.ToArray() : null;
    }

    /// <summary>
    /// Reads the part that starts at <paramref name="position"/> and moves past it. False when it does not
    /// fit in <paramref name="content"/>.
    /// </summary>
    private static bool TryReadRiffChunk(
        ReadOnlySpan<byte> content, ref int position, out string type, out ReadOnlySpan<byte> data)
    {
        type = string.Empty;
        data = default;
        if (position + 8 > content.Length)
            return false;

        var length = BinaryPrimitives.ReadUInt32LittleEndian(content[(position + 4)..]);
        if (length > (uint)(content.Length - position - 8))
            return false;

        type = System.Text.Encoding.ASCII.GetString(content.Slice(position, 4));
        data = content.Slice(position + 8, (int)length);
        // Deo neparne dužine prati jedan prazan bajt.
        position += 8 + (int)length + (int)(length & 1);
        return true;
    }

    private static void WriteRiffChunk(MemoryStream stream, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> size = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)data.Length);
        stream.Write(System.Text.Encoding.ASCII.GetBytes(type));
        stream.Write(size);
        stream.Write(data);
        if ((data.Length & 1) != 0)
            stream.WriteByte(0);
    }

    // --- orientation -------------------------------------------------------------------------------

    /// <summary>The orientation (1 to 8) from a TIFF block, or null when it states none.</summary>
    private static int? ReadOrientation(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8)
            return null;

        bool little;
        if (tiff.StartsWith("II"u8))
            little = true;
        else if (tiff.StartsWith("MM"u8))
            little = false;
        else
            return null;

        var directory = ReadUInt32(tiff[4..], little);
        if (directory > (uint)(tiff.Length - 2))
            return null;

        var offset = (int)directory;
        var entries = ReadUInt16(tiff[offset..], little);
        for (var entry = 0; entry < entries; entry++)
        {
            var at = offset + 2 + 12 * entry;
            if (at + 12 > tiff.Length)
                return null;

            if (ReadUInt16(tiff[at..], little) == OrientationTag)
            {
                var value = ReadUInt16(tiff[(at + 8)..], little);
                return value is >= 1 and <= 8 ? value : null;
            }
        }

        return null;
    }

    /// <summary>A TIFF block whose only entry is the orientation.</summary>
    private static byte[] OrientationOnly(int orientation)
    {
        var tiff = new byte[26];
        "MM"u8.CopyTo(tiff);
        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(2), 42);
        BinaryPrimitives.WriteUInt32BigEndian(tiff.AsSpan(4), 8);
        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(10), OrientationTag);
        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(12), 3);
        BinaryPrimitives.WriteUInt32BigEndian(tiff.AsSpan(14), 1);
        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(18), (ushort)orientation);
        return tiff;
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, bool little) =>
        little ? BinaryPrimitives.ReadUInt16LittleEndian(data) : BinaryPrimitives.ReadUInt16BigEndian(data);

    private static uint ReadUInt32(ReadOnlySpan<byte> data, bool little) =>
        little ? BinaryPrimitives.ReadUInt32LittleEndian(data) : BinaryPrimitives.ReadUInt32BigEndian(data);
}
