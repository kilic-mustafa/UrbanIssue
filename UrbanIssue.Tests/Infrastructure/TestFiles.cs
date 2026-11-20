using Microsoft.AspNetCore.Http;

namespace UrbanIssue.Tests.Infrastructure;

/// <summary>Small in-memory uploads for the tests. The bytes carry the real file signatures the app checks.</summary>
public static class TestFiles
{
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1, 1, 2];

    public static IFormFile Jpeg(string name = "photo.jpg")
        => Create(name, "image/jpeg", JpegBytes, JpegBytes.Length);

    /// <summary>A file that is not an image although it claims to be one.</summary>
    public static IFormFile NotAnImage(string name = "photo.jpg")
        => Create(name, "image/jpeg", "this is plain text"u8.ToArray(), 18);

    /// <summary>Claims to be larger than the limit; only the length matters to the validation.</summary>
    public static IFormFile TooLarge(string name = "photo.jpg")
        => Create(name, "image/jpeg", JpegBytes, 5 * 1024 * 1024 + 1);

    private static FormFile Create(string name, string contentType, byte[] bytes, long length)
        => new(new MemoryStream(bytes), 0, length, "photos", name) { Headers = new HeaderDictionary(), ContentType = contentType };
}
