using System.Text;
using UrbanIssue.Web.Helpers;

namespace UrbanIssue.Tests.Unit;

public class ImageMetadataTests
{
    private static byte[] Segment(byte marker, byte[] body)
        => [0xFF, marker, (byte)((body.Length + 2) >> 8), (byte)(body.Length + 2), .. body];

    private static byte[] Text(string value) => Encoding.ASCII.GetBytes(value);

    /// <summary>A little-endian TIFF block with an orientation tag, followed by a stand-in for the GPS data.</summary>
    private static byte[] Exif(byte orientation) =>
    [
        .. Text("Exif\0\0"), (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0, 1, 0,
        0x12, 0x01, 3, 0, 1, 0, 0, 0, orientation, 0, 0, 0, 0, 0, 0, 0, .. Text("GPS-38.61-27.42")
    ];

    private static bool Contains(byte[] data, string value) => data.AsSpan().IndexOf(Text(value)) >= 0;

    [Fact]
    public void A_jpeg_loses_position_comments_and_appended_data_but_keeps_its_picture_and_orientation()
    {
        byte[] picture = [.. Segment(0xDB, [1, 2, 3]), .. Segment(0xDA, [1, 1, 0]), 9, 0xFF, 0x00, 7, 0xFF, 0xD0, 5];
        byte[] photo =
        [
            0xFF, 0xD8, .. Segment(0xE1, Exif(6)), .. Segment(0xE1, Text("http://ns.adobe.com/xap/1.0/\0author")),
            .. Segment(0xED, Text("Photoshop 3.0")), .. Segment(0xFE, Text("taken at home")), .. picture, 0xFF, 0xD9, .. Text("MotionPhotoVideo")
        ];

        var cleaned = ImageMetadata.Strip(photo, ".JPG")!;

        foreach (var gone in new[] { "GPS-38.61", "author", "Photoshop", "taken at home", "MotionPhoto" }) Assert.False(Contains(cleaned, gone), gone);
        Assert.True(cleaned.AsSpan().IndexOf(picture) > 0);
        Assert.Equal(new byte[] { 0xFF, 0xD9 }, cleaned[^2..]);
        Assert.True(Contains(cleaned, "Exif")); // only the orientation is left in it
        Assert.Equal(6, cleaned[cleaned.AsSpan().IndexOf(new byte[] { 0x01, 0x12, 0, 3 }) + 9]);
    }

    [Fact]
    public void An_upright_jpeg_keeps_no_exif_at_all()
    {
        byte[] photo = [0xFF, 0xD8, .. Segment(0xE1, Exif(1)), .. Segment(0xDA, [1, 1, 0]), 4, 0xFF, 0xD9];

        Assert.False(Contains(ImageMetadata.Strip(photo, ".jpg")!, "Exif"));
    }

    [Fact]
    public void Png_text_and_exif_chunks_are_removed()
    {
        static byte[] Chunk(string type, byte[] body) => [0, 0, 0, (byte)body.Length, .. Text(type), .. body, 0, 0, 0, 0];
        byte[] header = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        byte[] photo = [.. header, .. Chunk("IHDR", [1]), .. Chunk("eXIf", Text("GPS")), .. Chunk("tEXt", Text("Author")), .. Chunk("IDAT", [5, 6]), .. Chunk("IEND", [])];

        byte[] expected = [.. header, .. Chunk("IHDR", [1]), .. Chunk("IDAT", [5, 6]), .. Chunk("IEND", [])];
        Assert.Equal(expected, ImageMetadata.Strip(photo, ".png"));
    }

    [Fact]
    public void Webp_exif_and_xmp_chunks_are_removed_and_the_header_is_corrected()
    {
        static byte[] Chunk(string type, byte[] body) => [.. Text(type), (byte)body.Length, 0, 0, 0, .. body, .. new byte[body.Length & 1]];
        byte[] chunks = [.. Chunk("VP8X", [0x0C, 0, 0, 0, 0, 0, 0, 0, 0, 0]), .. Chunk("VP8 ", [1, 2]), .. Chunk("EXIF", Text("GPS-home")), .. Chunk("XMP ", Text("author"))];
        byte[] photo = [.. Text("RIFF"), (byte)(chunks.Length + 4), 0, 0, 0, .. Text("WEBP"), .. chunks];

        var cleaned = ImageMetadata.Strip(photo, ".webp")!;

        Assert.False(Contains(cleaned, "GPS-home"));
        Assert.False(Contains(cleaned, "author"));
        Assert.Equal(cleaned.Length - 8, cleaned[4]);
        Assert.Equal(0, cleaned[20] & 0x0C);
    }

    [Fact]
    public void A_damaged_file_is_refused_only_when_it_still_carries_metadata()
    {
        byte[] plain = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 1];
        byte[] leaking = [0xFF, 0xD8, 0xFF, 0xE1, 0xFF, 0xFF, .. Text("Exif")];

        Assert.Equal(plain, ImageMetadata.Strip(plain, ".jpg"));
        Assert.Null(ImageMetadata.Strip(leaking, ".jpg"));
    }
}
