using System.Text;
using EduScope.Application.Common.Helpers;
using EduScope.Infrastructure.Storage;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduScope.UnitTests;

public class Phase82EvidenceStorageUnitTests
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];
    private static readonly byte[] JpgBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    private static readonly byte[] WebpBytes = [(byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x10, 0x00, 0x00, 0x00, (byte)'W', (byte)'E', (byte)'B', (byte)'P'];
    private static readonly byte[] PdfBytes = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<<>>\nendobj\n");
    private static readonly byte[] DocxBytes = [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x06, 0x00];
    private static readonly byte[] DocBytes = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0x00];

    [Theory]
    [InlineData("evidence.png", "image/png", "image/png")]
    [InlineData("photo.jpg", "image/jpeg", "image/jpeg")]
    [InlineData("photo.jpeg", "image/jpg", "image/jpeg")]
    [InlineData("scan.webp", "image/webp", "image/webp")]
    [InlineData("report.pdf", "application/pdf", "application/pdf")]
    [InlineData("rubric.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("legacy.doc", "application/msword", "application/msword")]
    [InlineData("notes.txt", "text/plain", "text/plain")]
    public async Task ValidateAndCopy_ValidFormats_SucceedsAndComputesSha256(
        string fileName, string declaredMime, string expectedCanonicalMime)
    {
        byte[] payload = Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".png" => PngBytes,
            ".jpg" or ".jpeg" => JpgBytes,
            ".webp" => WebpBytes,
            ".pdf" => PdfBytes,
            ".docx" => DocxBytes,
            ".doc" => DocBytes,
            ".txt" => Encoding.UTF8.GetBytes("Classroom observation evidence notes."),
            _ => throw new InvalidOperationException()
        };

        await using var src = new MemoryStream(payload);
        await using var dst = new MemoryStream();

        var result = await EvidenceFileValidationPolicy.ValidateAndCopyToAsync(fileName, declaredMime, src, dst);

        Assert.Equal(expectedCanonicalMime, result.CanonicalContentType);
        Assert.Equal(payload.Length, result.FileSizeBytes);
        Assert.Equal(64, result.Sha256Hash.Length);
        Assert.Equal(payload.Length, dst.Length);
    }

    [Theory]
    [InlineData("payload.exe", "application/octet-stream")]
    [InlineData("script.js", "application/javascript")]
    [InlineData("page.html", "text/html")]
    [InlineData("vector.svg", "image/svg+xml")]
    [InlineData("shell.ps1", "text/plain")]
    [InlineData("run.bat", "application/x-bat")]
    public async Task ValidateAndCopy_DisallowedExtensions_Rejected(string fileName, string mime)
    {
        await using var src = new MemoryStream(Encoding.UTF8.GetBytes("test"));
        await using var dst = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            EvidenceFileValidationPolicy.ValidateAndCopyToAsync(fileName, mime, src, dst));
    }

    [Fact]
    public async Task ValidateAndCopy_MimeMismatch_Rejected()
    {
        await using var src = new MemoryStream(PngBytes);
        await using var dst = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            EvidenceFileValidationPolicy.ValidateAndCopyToAsync("image.png", "application/pdf", src, dst));
    }

    [Fact]
    public async Task ValidateAndCopy_SignatureMismatch_Rejected()
    {
        // Executable MZ header disguised as .png with image/png MIME
        byte[] fakePng = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];
        await using var src = new MemoryStream(fakePng);
        await using var dst = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            EvidenceFileValidationPolicy.ValidateAndCopyToAsync("malware.png", "image/png", src, dst));
    }

    [Fact]
    public async Task ValidateAndCopy_BinaryDisguisedAsTxt_Rejected()
    {
        byte[] binary = [0x4D, 0x5A, 0x00, 0x01, 0x02];
        await using var src = new MemoryStream(binary);
        await using var dst = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            EvidenceFileValidationPolicy.ValidateAndCopyToAsync("notes.txt", "text/plain", src, dst));
    }

    [Fact]
    public async Task ValidateAndCopy_EmptyFile_Rejected()
    {
        await using var src = new MemoryStream([]);
        await using var dst = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            EvidenceFileValidationPolicy.ValidateAndCopyToAsync("empty.pdf", "application/pdf", src, dst));
    }

    [Fact]
    public async Task ValidateAndCopy_OversizedFile_Rejected()
    {
        var oversized = new byte[1024];
        Array.Copy(PdfBytes, oversized, PdfBytes.Length);
        await using var src = new MemoryStream(oversized);
        await using var dst = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            EvidenceFileValidationPolicy.ValidateAndCopyToAsync("big.pdf", "application/pdf", src, dst, maxFileSizeBytes: 512));
    }

    [Theory]
    [InlineData("../../etc/passwd.pdf", "passwd.pdf")]
    [InlineData("..\\..\\Windows\\System32\\evil..doc.png", "evil_doc.png")]
    [InlineData("my<file>:name?.pdf", "myfilename.pdf")]
    public void SanitizeFileName_StripsTraversalAndUnsafeCharacters(string raw, string expected)
    {
        var sanitized = EvidenceFileValidationPolicy.SanitizeFileName(raw);
        Assert.Equal(expected, sanitized);
        Assert.DoesNotContain("..", sanitized);
        Assert.DoesNotContain("/", sanitized);
        Assert.DoesNotContain("\\", sanitized);
    }

    [Fact]
    public async Task LocalFileStorageProvider_BlocksPathTraversalAndCleansUpFailedStream()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"eduscope_unit_{Guid.NewGuid():N}");
        try
        {
            var provider = new LocalFileStorageProvider(
                new FakeHostEnvironment(tempRoot),
                Options.Create(new StorageOptions { LocalRootPath = tempRoot }));

            // Path traversal blocked
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                provider.SaveAsync("../escape.pdf", new MemoryStream(PdfBytes)));

            // Interrupted stream leaves no partial file or temp file
            await Assert.ThrowsAsync<IOException>(() =>
                provider.SaveAsync("tenant1/2026/12/broken.pdf", new FailingStream()));

            Assert.False(await provider.ExistsAsync("tenant1/2026/12/broken.pdf"));
            var leftoverTemps = Directory.Exists(tempRoot)
                ? Directory.GetFiles(tempRoot, ".tmp_*", SearchOption.AllDirectories)
                : [];
            Assert.Empty(leftoverTemps);

            // Valid save/read/delete works
            const string key = "tenant1/2026/12/valid.pdf";
            await provider.SaveAsync(key, new MemoryStream(PdfBytes));
            Assert.True(await provider.ExistsAsync(key));

            await using (var read = await provider.OpenReadAsync(key))
            {
                Assert.NotNull(read);
                Assert.Equal(PdfBytes.Length, read!.Length);
            }

            Assert.True(await provider.DeleteIfExistsAsync(key));
            Assert.False(await provider.ExistsAsync(key));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task NoOpMalwareScanner_DoesNotClaimScanningOccurred()
    {
        var scanner = new NoOpFileMalwareScanner();
        var result = await scanner.ScanAsync(new MemoryStream(PdfBytes), "test.pdf");
        Assert.True(result.IsClean);
        Assert.False(result.WasScanned);
        Assert.Equal("None", result.ScannerName);
    }

    private sealed class FakeHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "EduScope.UnitTests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FailingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("Simulated stream failure.");
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
