using System.Buffers.Binary;

namespace UrbanIssue.Web.Helpers;

/// <summary>
/// Removes the personal data a camera writes into a picture (GPS position, device, date, author, editing history)
/// without re-encoding it: only the metadata blocks of JPEG, PNG and WebP files are cut out, the pixels stay as they are.
/// The one value kept is the orientation, so that an upright phone photo does not turn on its side.
/// </summary>
public static class ImageMetadata
{
    /// <summary>The cleaned file, or null when the file cannot be read and still carries metadata.</summary>
    public static byte[]? Strip(byte[] data, string extension)
    {
        var cleaned = extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => Jpeg(data),
            ".png" => Png(data),
            ".webp" => Webp(data),
            _ => null
        };
        if (cleaned is not null) return cleaned;
        // a damaged file is kept only when there is visibly nothing personal in it
        return data.AsSpan().IndexOf("Exif"u8) >= 0 || data.AsSpan().IndexOf("ns.adobe.com/xap"u8) >= 0 ? null : data;
    }

    private static byte[]? Jpeg(byte[] d)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8) return null;
        var kept = new MemoryStream(d.Length);
        var orientation = 1;
        var scanned = false;
        var i = 2;
        while (i + 1 < d.Length)
        {
            if (d[i] != 0xFF) return null;
            var marker = d[i + 1];
            if (marker == 0xFF) { i++; continue; } // fill byte
            if (marker == 0xD9) // end of image: whatever follows (a second picture, a video clip) is dropped
            {
                if (!scanned) return null;
                return Assemble();
            }
            if (i + 4 > d.Length) return null;
            var length = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i + 2));
            if (length < 2 || i + 2 + length > d.Length) return null;
            var body = d.AsSpan(i + 4, length - 2);

            if (marker == 0xE1 && body.StartsWith("Exif\0\0"u8)) orientation = Orientation(body[6..]);
            // JFIF, the colour profile and Adobe's colour flag change how the picture looks; the other APPn and comments do not
            var keep = marker switch
            {
                0xE0 => body.StartsWith("JFIF\0"u8),
                0xE2 => body.StartsWith("ICC_PROFILE\0"u8),
                0xEE => true,
                >= 0xE1 and <= 0xEF => false,
                0xFE => false,
                _ => true
            };
            var next = i + 2 + length;
            if (marker == 0xDA) // start of scan: the compressed data runs to the next real marker
            {
                scanned = true;
                while (next + 1 < d.Length && !(d[next] == 0xFF && d[next + 1] != 0x00 && d[next + 1] is < 0xD0 or > 0xD7 && d[next + 1] != 0xFF))
                    next++;
                if (next + 1 >= d.Length) next = d.Length;
            }
            if (keep) kept.Write(d, i, next - i);
            i = next;
        }
        return scanned ? Assemble() : null; // a truncated picture still shows in browsers

        byte[] Assemble()
        {
            var result = new MemoryStream((int)kept.Length + 48);
            result.Write([0xFF, 0xD8]);
            if (orientation is > 1 and <= 8)
            {
                var tiff = OrientationBlock(orientation);
                result.Write([0xFF, 0xE1, 0, (byte)(tiff.Length + 8)]);
                result.Write("Exif\0\0"u8);
                result.Write(tiff);
            }
            kept.WriteTo(result);
            result.Write([0xFF, 0xD9]);
            return result.ToArray();
        }
    }

    private static byte[]? Png(byte[] d)
    {
        if (d.Length < 8) return null;
        var result = new MemoryStream(d.Length);
        result.Write(d, 0, 8);
        var i = 8;
        while (i + 12 <= d.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(i));
            if (length > (uint)(d.Length - i - 12)) return null;
            var total = (int)length + 12;
            var type = d.AsSpan(i + 4, 4);
            if (!(type.SequenceEqual("eXIf"u8) || type.SequenceEqual("tEXt"u8) || type.SequenceEqual("zTXt"u8)
                  || type.SequenceEqual("iTXt"u8) || type.SequenceEqual("tIME"u8)))
                result.Write(d, i, total);
            if (type.SequenceEqual("IEND"u8)) return result.ToArray();
            i += total;
        }
        return null;
    }

    private static byte[]? Webp(byte[] d)
    {
        if (d.Length < 20) return null;
        var end = 8L + BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(4));
        if (end < 20 || end > d.Length) return null;
        var result = new MemoryStream(d.Length);
        result.Write(d, 0, 12);
        var orientation = 1;
        var extendedAt = -1;
        var i = 12;
        while (i + 8 <= end)
        {
            var length = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(i + 4));
            var total = 8L + length + (length & 1);
            if (i + 8L + length > end) return null;
            var size = (int)Math.Min(total, end - i);
            var type = d.AsSpan(i, 4);
            if (type.SequenceEqual("EXIF"u8))
            {
                var body = d.AsSpan(i + 8, (int)length);
                orientation = Orientation(body.StartsWith("Exif\0\0"u8) ? body[6..] : body);
            }
            else if (!type.SequenceEqual("XMP "u8))
            {
                if (type.SequenceEqual("VP8X"u8)) extendedAt = (int)result.Length + 8;
                result.Write(d, i, size);
            }
            i += size;
        }

        var turned = orientation is > 1 and <= 8 && extendedAt >= 0;
        if (turned)
        {
            var tiff = OrientationBlock(orientation);
            result.Write("EXIF"u8);
            result.Write([(byte)tiff.Length, 0, 0, 0]);
            result.Write(tiff);
        }
        var bytes = result.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), (uint)(bytes.Length - 8));
        // the header flags must match the chunks that are left: 0x08 EXIF, 0x04 XMP
        if (extendedAt >= 0) bytes[extendedAt] = (byte)((bytes[extendedAt] & ~0x0C) | (turned ? 0x08 : 0));
        return bytes;
    }

    /// <summary>The orientation tag (0x0112) of a TIFF block; 1 when there is none.</summary>
    private static int Orientation(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 14) return 1;
        var little = tiff[0] == 'I';
        ushort Short(ReadOnlySpan<byte> s) => little ? BinaryPrimitives.ReadUInt16LittleEndian(s) : BinaryPrimitives.ReadUInt16BigEndian(s);
        var offset = little ? BinaryPrimitives.ReadUInt32LittleEndian(tiff[4..]) : BinaryPrimitives.ReadUInt32BigEndian(tiff[4..]);
        if (offset > (uint)tiff.Length - 2) return 1;
        var position = (int)offset;
        var count = Short(tiff[position..]);
        for (var n = 0; n < count; n++)
        {
            var entry = position + 2 + n * 12;
            if (entry + 12 > tiff.Length) break;
            if (Short(tiff[entry..]) == 0x0112) return Short(tiff[(entry + 8)..]);
        }
        return 1;
    }

    private static byte[] OrientationBlock(int orientation) =>
    [
        (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8, // big-endian TIFF header, first directory at 8
        0, 1,                                    // one entry
        0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0,
        0, 0, 0, 0                               // no further directory
    ];
}
