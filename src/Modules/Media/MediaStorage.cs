using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Media;

public sealed class MediaException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public sealed class MediaStorage
{
    private const long DefaultMaxBytes = 5 * 1024 * 1024;

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif"
    };

    public string Root { get; }
    public long MaxBytes { get; }

    public MediaStorage(IConfiguration configuration, IHostEnvironment environment)
    {
        var configuredPath = configuration["Media:StoragePath"];
        Root = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "media")
            : configuredPath);
        var configuredMax = configuration.GetValue<long?>("Media:MaxFileSizeBytes") ?? DefaultMaxBytes;
        MaxBytes = configuredMax > 0 ? configuredMax : DefaultMaxBytes;
        Directory.CreateDirectory(Root);
    }

    public async Task<MediaUploadResult> SaveAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new MediaException(400, "Выберите файл изображения.");
        if (file.Length > MaxBytes)
            throw new MediaException(413, $"Файл больше допустимого размера ({MaxBytes / (1024 * 1024)} МБ).");

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAsync(header.AsMemory(0, header.Length), ct);
        var type = ImageType(header.AsSpan(0, read));
        if (type is null)
            throw new MediaException(400, "Поддерживаются только JPEG, PNG, WebP и GIF.");
        if (input.CanSeek) input.Position = 0;

        var name = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() + type.Value.Extension;
        var path = Path.Combine(Root, name);
        await using var output = File.Create(path);
        if (!input.CanSeek) await output.WriteAsync(header.AsMemory(0, read), ct);
        await input.CopyToAsync(output, ct);
        return new MediaUploadResult("/images/" + name, file.Length, type.Value.ContentType);
    }

    public (string Path, string ContentType)? Find(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 ||
            name.Contains('/') || name.Contains('\\') || name.Contains(".."))
            return null;

        var extension = Path.GetExtension(name);
        if (!ContentTypes.TryGetValue(extension, out var contentType)) return null;

        var path = Path.GetFullPath(Path.Combine(Root, name));
        var rootWithSeparator = Root.EndsWith(Path.DirectorySeparatorChar)
            ? Root
            : Root + Path.DirectorySeparatorChar;
        if (!path.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            return null;

        return (path, contentType);
    }

    private static (string Extension, string ContentType)? ImageType(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return (".jpg", "image/jpeg");
        if (header.Length >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
            header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
            return (".png", "image/png");
        if (header.Length >= 6 && header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 &&
            header[3] == 0x38 && (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61)
            return (".gif", "image/gif");
        if (header.Length >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
            header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
            return (".webp", "image/webp");
        return null;
    }
}

public sealed record MediaUploadResult(string Url, long Size, string ContentType);
