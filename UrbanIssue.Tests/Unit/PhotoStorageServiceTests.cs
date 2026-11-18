using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Unit;

public sealed class PhotoStorageServiceTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 1, 2, 3, 4];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1, 1, 2];
    private static readonly byte[] Webp = [(byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P', 1, 2];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "urbanissue-photo-" + Guid.NewGuid().ToString("N"));
    private readonly PhotoStorageService _service;

    public PhotoStorageServiceTests()
    {
        Directory.CreateDirectory(_root);
        _service = new PhotoStorageService(new TestEnvironment(_root), new FixedTime(new DateTimeOffset(2026, 11, 18, 10, 0, 0, TimeSpan.Zero)));
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* best effort */ }
    }

    private static FormFile File(string name, string contentType, byte[] bytes, long? length = null)
    {
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, length ?? bytes.Length, "file", name) { Headers = new HeaderDictionary(), ContentType = contentType };
    }

    [Theory]
    [InlineData("photo.png", "image/png")]
    [InlineData("photo.PNG", "image/png")]
    [InlineData("photo.jpg", "image/jpeg")]
    [InlineData("photo.jpeg", "image/jpeg")]
    [InlineData("photo.webp", "image/webp")]
    public async Task Valid_images_are_saved(string name, string contentType)
    {
        var bytes = name.EndsWith("png", StringComparison.OrdinalIgnoreCase) ? Png : name.EndsWith("webp", StringComparison.OrdinalIgnoreCase) ? Webp : Jpeg;
        var result = await _service.SaveIncidentPhotoAsync(File(name, contentType, bytes));

        Assert.True(result.Succeeded);
        Assert.True(_service.Exists(result.Path));
    }

    [Fact]
    public async Task Incident_photo_path_uses_year_month_and_a_guid_never_the_client_name()
    {
        var result = await _service.SaveIncidentPhotoAsync(File("../../evil name.png", "image/png", Png));

        Assert.Matches(@"^uploads/incidents/2026/11/[0-9a-f]{32}\.png$", result.Path);
        Assert.DoesNotContain("evil", result.Path);
    }

    [Fact]
    public async Task Logo_path_is_under_uploads_logos()
    {
        var result = await _service.SaveLogoAsync(File("logo.png", "image/png", Png));
        Assert.Matches(@"^uploads/logos/[0-9a-f]{32}\.png$", result.Path);
    }

    [Theory]
    [InlineData("photo.gif", "image/gif")]
    [InlineData("photo.svg", "image/svg+xml")]
    [InlineData("photo.exe", "application/octet-stream")]
    [InlineData("photo", "image/png")]
    public async Task Other_extensions_are_rejected(string name, string contentType)
    {
        var result = await _service.SaveIncidentPhotoAsync(File(name, contentType, Png));
        Assert.Equal(PhotoValidationResult.InvalidType, result.Result);
        Assert.Null(result.Path);
    }

    [Fact]
    public async Task Extension_and_content_type_must_match()
    {
        var result = await _service.SaveIncidentPhotoAsync(File("photo.png", "image/jpeg", Png));
        Assert.Equal(PhotoValidationResult.InvalidType, result.Result);
    }

    [Fact]
    public async Task File_content_must_match_the_extension()
    {
        var result = await _service.SaveIncidentPhotoAsync(File("photo.png", "image/png", "<script>alert(1)</script>"u8.ToArray()));
        Assert.Equal(PhotoValidationResult.InvalidType, result.Result);
    }

    [Fact]
    public async Task Files_over_5_mb_are_rejected()
    {
        var result = await _service.SaveIncidentPhotoAsync(File("photo.png", "image/png", Png, length: PhotoStorageService.MaxFileBytes + 1));
        Assert.Equal(PhotoValidationResult.TooLarge, result.Result);
    }

    [Fact]
    public async Task Empty_files_are_rejected()
    {
        var result = await _service.SaveIncidentPhotoAsync(File("photo.png", "image/png", []));
        Assert.Equal(PhotoValidationResult.Empty, result.Result);
    }

    [Fact]
    public async Task Delete_removes_the_file_and_ignores_paths_outside_uploads()
    {
        var saved = await _service.SaveLogoAsync(File("logo.png", "image/png", Png));
        _service.Delete(saved.Path);
        Assert.False(_service.Exists(saved.Path));

        var outside = Path.Combine(_root, "keep.txt");
        await System.IO.File.WriteAllTextAsync(outside, "keep");
        _service.Delete("keep.txt");
        _service.Delete("uploads/../keep.txt");
        Assert.True(System.IO.File.Exists(outside));
    }

    [Fact]
    public async Task CopyFromFile_applies_the_same_rules()
    {
        var good = Path.Combine(_root, "source.png");
        await System.IO.File.WriteAllBytesAsync(good, Png);
        var bad = Path.Combine(_root, "source.txt");
        await System.IO.File.WriteAllTextAsync(bad, "text");

        var ok = await _service.CopyFromFileAsync(good, PhotoKind.Incident);
        Assert.True(ok.Succeeded);
        Assert.True(System.IO.File.Exists(good)); // the source stays

        Assert.Equal(PhotoValidationResult.InvalidType, (await _service.CopyFromFileAsync(bad, PhotoKind.Incident)).Result);
        Assert.Equal(PhotoValidationResult.Empty, (await _service.CopyFromFileAsync(Path.Combine(_root, "missing.png"), PhotoKind.Incident)).Result);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class TestEnvironment(string root) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = root;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Test";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Development";
    }
}
