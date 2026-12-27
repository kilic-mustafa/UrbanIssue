using UrbanIssue.Web.Helpers;

namespace UrbanIssue.Web.Services;

public enum PhotoKind
{
    /// <summary>Incident photo: wwwroot/uploads/incidents/{yyyy}/{MM}/{guid}{ext}</summary>
    Incident,
    /// <summary>Institution logo: wwwroot/uploads/logos/{guid}{ext}</summary>
    Logo,
    /// <summary>Profile picture: wwwroot/uploads/avatars/{guid}{ext}</summary>
    Avatar
}

public enum PhotoValidationResult
{
    Ok,
    Empty,
    TooLarge,
    InvalidType
}

public record PhotoSaveResult(PhotoValidationResult Result, string? Path)
{
    public bool Succeeded => Result == PhotoValidationResult.Ok;
}

/// <summary>
/// Validates, saves and deletes uploaded images (incident photos and institution logos, PROJECT_PLAN 6.8).
/// Paths returned and accepted by this service are relative to wwwroot, e.g. "uploads/logos/{guid}.png".
/// The name sent by the client is never used. Moving to cloud storage later only changes this class.
/// </summary>
public class PhotoStorageService(IWebHostEnvironment env, TimeProvider time)
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxIncidentPhotos = 4;
    public const string UploadsFolder = "uploads";

    private static readonly Dictionary<string, string[]> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = ["image/jpeg"],
        [".jpeg"] = ["image/jpeg"],
        [".png"] = ["image/png"],
        [".webp"] = ["image/webp"]
    };

    private string WebRoot => env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");

    public Task<PhotoSaveResult> SaveIncidentPhotoAsync(IFormFile file, CancellationToken ct = default)
        => SaveAsync(file, PhotoKind.Incident, ct);

    public Task<PhotoSaveResult> SaveLogoAsync(IFormFile file, CancellationToken ct = default)
        => SaveAsync(file, PhotoKind.Logo, ct);

    public Task<PhotoSaveResult> SaveAvatarAsync(IFormFile file, CancellationToken ct = default)
        => SaveAsync(file, PhotoKind.Avatar, ct);

    /// <summary>Checks extension and content type together, the size and the file signature.</summary>
    public async Task<PhotoValidationResult> ValidateAsync(IFormFile file, CancellationToken ct = default)
    {
        if (file.Length == 0) return PhotoValidationResult.Empty;
        if (file.Length > MaxFileBytes) return PhotoValidationResult.TooLarge;

        var extension = Path.GetExtension(file.FileName);
        if (!AllowedTypes.TryGetValue(extension, out var contentTypes)
            || !contentTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            return PhotoValidationResult.InvalidType;
        }

        await using var stream = file.OpenReadStream();
        return await HasValidSignatureAsync(stream, extension, ct) ? PhotoValidationResult.Ok : PhotoValidationResult.InvalidType;
    }

    private async Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoKind kind, CancellationToken ct)
    {
        var validation = await ValidateAsync(file, ct);
        if (validation != PhotoValidationResult.Ok) return new PhotoSaveResult(validation, null);

        await using var stream = file.OpenReadStream();
        return await WriteAsync(stream, Path.GetExtension(file.FileName).ToLowerInvariant(), kind, ct);
    }

    /// <summary>Copies an existing file (used by the seeder for the demo photos and logos). Same rules as uploads.</summary>
    public async Task<PhotoSaveResult> CopyFromFileAsync(string sourcePath, PhotoKind kind, CancellationToken ct = default)
    {
        var info = new FileInfo(sourcePath);
        if (!info.Exists || info.Length == 0) return new PhotoSaveResult(PhotoValidationResult.Empty, null);
        if (info.Length > MaxFileBytes) return new PhotoSaveResult(PhotoValidationResult.TooLarge, null);

        var extension = info.Extension.ToLowerInvariant();
        if (!AllowedTypes.ContainsKey(extension)) return new PhotoSaveResult(PhotoValidationResult.InvalidType, null);

        await using var stream = info.OpenRead();
        if (!await HasValidSignatureAsync(stream, extension, ct)) return new PhotoSaveResult(PhotoValidationResult.InvalidType, null);

        stream.Position = 0;
        return await WriteAsync(stream, extension, kind, ct);
    }

    /// <summary>Deletes a stored file. Paths outside the uploads folder are ignored.</summary>
    public void Delete(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return;
        var full = ResolveInsideUploads(relativePath);
        if (full is not null && File.Exists(full)) File.Delete(full);
    }

    public bool Exists(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return false;
        var full = ResolveInsideUploads(relativePath);
        return full is not null && File.Exists(full);
    }

    /// <summary>Stores the picture without the personal data inside it (position, device, date): see <see cref="ImageMetadata"/>.</summary>
    private async Task<PhotoSaveResult> WriteAsync(Stream source, string extension, PhotoKind kind, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, ct);
        var content = ImageMetadata.Strip(buffer.ToArray(), extension);
        if (content is null) return new PhotoSaveResult(PhotoValidationResult.InvalidType, null);

        var now = time.GetUtcNow();
        var folder = kind == PhotoKind.Incident
            ? $"{UploadsFolder}/incidents/{now:yyyy}/{now:MM}"
            : $"{UploadsFolder}/{(kind == PhotoKind.Logo ? "logos" : "avatars")}";
        var relative = $"{folder}/{Guid.NewGuid():N}{extension}";

        var full = Path.Combine(WebRoot, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        await using var target = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await target.WriteAsync(content, ct);
        return new PhotoSaveResult(PhotoValidationResult.Ok, relative);
    }

    private string? ResolveInsideUploads(string relativePath)
    {
        var uploadsRoot = Path.GetFullPath(Path.Combine(WebRoot, UploadsFolder)) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(WebRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return full.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    private static async Task<bool> HasValidSignatureAsync(Stream stream, string extension, CancellationToken ct)
    {
        var header = new byte[12];
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length), ct);
        if (read < 12) return false;

        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                      && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
            ".webp" => header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
                       && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P',
            _ => false
        };
    }
}
