using EduScope.Application.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace EduScope.Infrastructure.Storage;

public class LocalFileStorageProvider : IStorageProvider
{
    private readonly string _rootDirectory;

    public string ProviderName => "Local";

    public LocalFileStorageProvider(
        IHostEnvironment environment,
        IOptions<StorageOptions> options)
    {
        var configured = options.Value.LocalRootPath;
        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = Path.Combine("App_Data", "uploads");
        }

        var combined = Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(environment.ContentRootPath, configured);

        _rootDirectory = Path.GetFullPath(combined)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public async Task SaveAsync(string storageKey, Stream content, CancellationToken ct = default)
    {
        var targetPath = ResolveSafePath(storageKey);
        var directory = Path.GetDirectoryName(targetPath)!;
        Directory.CreateDirectory(directory);

        var tempPath = Path.Combine(directory, $".tmp_{Guid.NewGuid():N}");
        try
        {
            await using (var fs = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                useAsync: true))
            {
                await content.CopyToAsync(fs, ct);
                await fs.FlushAsync(ct);
            }

            File.Move(tempPath, targetPath, overwrite: false);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct = default)
    {
        var targetPath = ResolveSafePath(storageKey);
        if (!File.Exists(targetPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            targetPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> DeleteIfExistsAsync(string storageKey, CancellationToken ct = default)
    {
        var targetPath = ResolveSafePath(storageKey);
        if (!File.Exists(targetPath))
        {
            return Task.FromResult(false);
        }

        File.Delete(targetPath);
        return Task.FromResult(true);
    }

    public Task<bool> ExistsAsync(string storageKey, CancellationToken ct = default)
    {
        var targetPath = ResolveSafePath(storageKey);
        return Task.FromResult(File.Exists(targetPath));
    }

    private string ResolveSafePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            throw new ArgumentException("Storage key cannot be empty.", nameof(storageKey));

        var normalized = storageKey.Replace('\\', '/').TrimStart('/');
        if (normalized.Contains("..", StringComparison.Ordinal) ||
            Path.IsPathRooted(normalized) ||
            normalized.Contains(':'))
        {
            throw new UnauthorizedAccessException("Invalid storage key.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootDirectory, normalized.Replace('/', Path.DirectorySeparatorChar)));
        var rootPrefix = _rootDirectory + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Storage path traversal is not permitted.");
        }

        return fullPath;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best-effort temp cleanup
        }
    }
}
