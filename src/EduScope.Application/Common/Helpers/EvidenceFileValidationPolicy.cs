using System.Security.Cryptography;
using System.Text;

namespace EduScope.Application.Common.Helpers;

public sealed record ValidatedEvidenceFile(
    string SafeFileName,
    string Extension,
    string CanonicalContentType,
    long FileSizeBytes,
    string Sha256Hash);

public static class EvidenceFileValidationPolicy
{
    public const long DefaultMaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB
    public const int DefaultMaxFilesPerRequest = 5;

    public const string PlainLanguageAllowedTypesSummary =
        "PDF, Word (.doc, .docx), images (JPG, PNG, WEBP), or plain text (.txt) up to 10 MB";

    private sealed record FormatRule(
        string CanonicalMimeType,
        string[] AcceptedDeclaredMimeTypes,
        Func<ReadOnlySpan<byte>, bool> SignatureValidator);

    private static readonly Dictionary<string, FormatRule> AllowedFormats = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new FormatRule(
            "image/jpeg",
            ["image/jpeg", "image/jpg", "image/pjpeg"],
            static header => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF),

        [".jpeg"] = new FormatRule(
            "image/jpeg",
            ["image/jpeg", "image/jpg", "image/pjpeg"],
            static header => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF),

        [".png"] = new FormatRule(
            "image/png",
            ["image/png"],
            static header => header.Length >= 8 &&
                             header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                             header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A),

        [".webp"] = new FormatRule(
            "image/webp",
            ["image/webp"],
            static header => header.Length >= 12 &&
                             header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F' &&
                             header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P'),

        [".pdf"] = new FormatRule(
            "application/pdf",
            ["application/pdf"],
            static header => header.Length >= 5 &&
                             header[0] == (byte)'%' && header[1] == (byte)'P' && header[2] == (byte)'D' &&
                             header[3] == (byte)'F' && header[4] == (byte)'-'),

        [".doc"] = new FormatRule(
            "application/msword",
            ["application/msword"],
            static header => header.Length >= 8 &&
                             header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0 &&
                             header[4] == 0xA1 && header[5] == 0xB1 && header[6] == 0x1A && header[7] == 0xE1),

        [".docx"] = new FormatRule(
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"],
            static header => header.Length >= 4 &&
                             header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04),

        [".txt"] = new FormatRule(
            "text/plain",
            ["text/plain"],
            static header => header.Length > 0)
    };

    public static IReadOnlyCollection<string> AllowedExtensions => AllowedFormats.Keys;

    public static string SanitizeFileName(string? rawFileName)
    {
        if (string.IsNullOrWhiteSpace(rawFileName))
            throw new ArgumentException("Please choose a file with a valid file name.", nameof(rawFileName));

        var trimmed = rawFileName.Trim();
        var lastSlash = Math.Max(trimmed.LastIndexOf('/'), trimmed.LastIndexOf('\\'));
        var leaf = lastSlash >= 0 ? trimmed[(lastSlash + 1)..] : trimmed;

        if (string.IsNullOrWhiteSpace(leaf) || leaf is "." or "..")
            throw new ArgumentException("The selected file name is not valid.", nameof(rawFileName));

        var ext = Path.GetExtension(leaf).ToLowerInvariant();
        var baseName = Path.GetFileNameWithoutExtension(leaf);

        var sb = new StringBuilder(baseName.Length);
        foreach (var ch in baseName)
        {
            if (char.IsControl(ch))
                continue;
            if (ch is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*')
                continue;
            sb.Append(ch);
        }

        var cleanBase = sb.ToString().Replace("..", "_", StringComparison.Ordinal).Trim().Trim('.');
        if (string.IsNullOrWhiteSpace(cleanBase))
            cleanBase = "evidence";

        if (cleanBase.Length > 140)
            cleanBase = cleanBase[..140];

        return string.IsNullOrEmpty(ext) ? cleanBase : $"{cleanBase}{ext}";
    }

    public static async Task<ValidatedEvidenceFile> ValidateAndCopyToAsync(
        string? rawFileName,
        string? declaredContentType,
        Stream sourceStream,
        Stream destinationStream,
        long maxFileSizeBytes = DefaultMaxFileSizeBytes,
        CancellationToken ct = default)
    {
        if (sourceStream == null)
            throw new ArgumentNullException(nameof(sourceStream));
        if (destinationStream == null)
            throw new ArgumentNullException(nameof(destinationStream));

        var safeName = SanitizeFileName(rawFileName);
        var ext = Path.GetExtension(safeName).ToLowerInvariant();

        if (string.IsNullOrEmpty(ext) || !AllowedFormats.TryGetValue(ext, out var rule))
        {
            throw new InvalidOperationException(
                $"This file format is not supported. Please upload {PlainLanguageAllowedTypesSummary}.");
        }

        var normalizedDeclaredMime = NormalizeMimeType(declaredContentType);
        if (string.IsNullOrEmpty(normalizedDeclaredMime) ||
            !rule.AcceptedDeclaredMimeTypes.Contains(normalizedDeclaredMime, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"The file type does not match the '{ext}' extension. Please upload {PlainLanguageAllowedTypesSummary}.");
        }

        if (sourceStream.CanSeek)
        {
            if (sourceStream.Length <= 0)
                throw new InvalidOperationException("The selected file is empty. Please choose a non-empty file.");
            if (sourceStream.Length > maxFileSizeBytes)
                throw new InvalidOperationException(BuildTooLargeMessage(maxFileSizeBytes));
        }

        var buffer = new byte[64 * 1024];
        var headerBuffer = new byte[16];
        int headerBytesRead = 0;
        long totalBytes = 0;
        bool isText = string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase);

        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        while (true)
        {
            int read = await sourceStream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
            if (read == 0)
                break;

            totalBytes += read;
            if (totalBytes > maxFileSizeBytes)
                throw new InvalidOperationException(BuildTooLargeMessage(maxFileSizeBytes));

            if (headerBytesRead < headerBuffer.Length)
            {
                int toCopy = Math.Min(read, headerBuffer.Length - headerBytesRead);
                Array.Copy(buffer, 0, headerBuffer, headerBytesRead, toCopy);
                headerBytesRead += toCopy;
            }

            if (isText && ContainsDisallowedBinaryBytes(buffer.AsSpan(0, read)))
            {
                throw new InvalidOperationException(
                    "The selected .txt file appears to contain binary content rather than plain text.");
            }

            sha256.AppendData(buffer, 0, read);
            await destinationStream.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        if (totalBytes <= 0)
            throw new InvalidOperationException("The selected file is empty. Please choose a non-empty file.");

        if (!rule.SignatureValidator(headerBuffer.AsSpan(0, headerBytesRead)))
        {
            throw new InvalidOperationException(
                $"The file contents do not match the '{ext}' format. Please upload a genuine {ext} file.");
        }

        var hashHex = Convert.ToHexString(sha256.GetHashAndReset()).ToLowerInvariant();

        return new ValidatedEvidenceFile(
            SafeFileName: safeName,
            Extension: ext,
            CanonicalContentType: rule.CanonicalMimeType,
            FileSizeBytes: totalBytes,
            Sha256Hash: hashHex);
    }

    public static bool IsSafeInlinePreviewMimeType(string? contentType)
    {
        var normalized = NormalizeMimeType(contentType);
        return normalized is "image/jpeg" or "image/png" or "image/webp" or "application/pdf" or "text/plain";
    }

    private static string NormalizeMimeType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return string.Empty;

        var semi = contentType.IndexOf(';');
        var bare = semi >= 0 ? contentType[..semi] : contentType;
        return bare.Trim().ToLowerInvariant();
    }

    private static bool ContainsDisallowedBinaryBytes(ReadOnlySpan<byte> chunk)
    {
        for (int i = 0; i < chunk.Length; i++)
        {
            byte b = chunk[i];
            if (b == 0x00)
                return true;
            if (b < 0x20 && b is not (byte)'\t' and not (byte)'\n' and not (byte)'\r')
                return true;
        }
        return false;
    }

    private static string BuildTooLargeMessage(long maxFileSizeBytes)
    {
        var maxMb = Math.Max(1, maxFileSizeBytes / (1024 * 1024));
        return $"The selected file is too large. Maximum allowed file size is {maxMb} MB.";
    }
}
