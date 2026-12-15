using EduScope.Application.Interfaces;
using EduScope.Contracts.Reports;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services.ReportingExport;

internal sealed record SchoolBrandingInfo(
    string OrganizationName,
    string SchoolName,
    string? BranchName,
    byte[]? LogoBytes,
    string? LogoExtension);

internal sealed class SchoolBrandingResolver
{
    private const long MaxLogoBytes = 2 * 1024 * 1024;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg"
    };

    private readonly EduScopeDbContext _context;
    private readonly IStorageProvider? _storageProvider;

    public SchoolBrandingResolver(EduScopeDbContext context, IStorageProvider? storageProvider = null)
    {
        _context = context;
        _storageProvider = storageProvider;
    }

    public async Task<SchoolBrandingInfo> ResolveAsync(
        ReportingScopeContext scope,
        ReportFilterRequest filter,
        CancellationToken ct)
    {
        var orgName = await _context.Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.Id == scope.TenantId && !t.IsDeleted)
            .Select(t => t.Name)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(orgName))
            orgName = "EduScope Institution";

        School? targetSchool = null;
        if (filter.SchoolId.HasValue)
        {
            targetSchool = scope.AuthorizedSchools.FirstOrDefault(s => s.Id == filter.SchoolId.Value);
        }
        else if (scope.AuthorizedSchools.Count == 1)
        {
            targetSchool = scope.AuthorizedSchools[0];
        }

        string schoolName = targetSchool != null
            ? targetSchool.Name
            : (scope.AuthorizedSchools.Count > 1 ? "All Authorized Schools" : orgName);

        string? branchName = null;
        if (filter.BranchId.HasValue)
        {
            var b = scope.AuthorizedBranches.FirstOrDefault(x => x.Id == filter.BranchId.Value);
            if (b != null)
            {
                branchName = b.Name;
                if (targetSchool == null)
                {
                    targetSchool = scope.AuthorizedSchools.FirstOrDefault(s => s.Id == b.SchoolId);
                    if (targetSchool != null) schoolName = targetSchool.Name;
                }
            }
        }
        else if (scope.AuthorizedBranches.Count == 1)
        {
            branchName = scope.AuthorizedBranches[0].Name;
        }

        byte[]? logoBytes = null;
        string? logoExt = null;
        if (targetSchool?.LogoFileId is Guid logoFileId && _storageProvider != null)
        {
            var fileMeta = await _context.FileAttachments.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(f => f.Id == logoFileId && f.TenantId == scope.TenantId && !f.IsDeleted)
                .Select(f => new { f.StorageKey, f.OriginalFileName })
                .FirstOrDefaultAsync(ct);

            if (fileMeta != null && !string.IsNullOrWhiteSpace(fileMeta.StorageKey))
            {
                var ext = Path.GetExtension(fileMeta.OriginalFileName);
                if (AllowedExtensions.Contains(ext))
                {
                    await using var stream = await _storageProvider.OpenReadAsync(fileMeta.StorageKey, ct);
                    if (stream != null)
                    {
                        using var ms = new MemoryStream();
                        await stream.CopyToAsync(ms, ct);
                        if (ms.Length > 0 && ms.Length <= MaxLogoBytes)
                        {
                            logoBytes = ms.ToArray();
                            logoExt = ext;
                        }
                    }
                }
            }
        }

        if (logoBytes == null)
        {
            (logoBytes, logoExt) = TryLoadTrustedLocalLogo(targetSchool?.LogoUrl);
        }

        return new SchoolBrandingInfo(orgName, schoolName, branchName, logoBytes, logoExt);
    }

    internal static (byte[]? Bytes, string? Extension) TryLoadTrustedLocalLogo(string? logoUrl)
    {
        if (string.IsNullOrWhiteSpace(logoUrl))
            return (null, null);

        var trimmed = logoUrl.Trim();
        // Never allow outbound HTTP/HTTPS requests or path traversal
        if (trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            Path.IsPathRooted(trimmed) && !trimmed.StartsWith("/", StringComparison.Ordinal))
        {
            return (null, null);
        }

        var relative = trimmed.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(relative))
            return (null, null);

        var ext = Path.GetExtension(relative);
        if (!AllowedExtensions.Contains(ext))
            return (null, null);

        var baseDir = AppContext.BaseDirectory;
        var candidateRoots = new[]
        {
            Path.Combine(baseDir, "wwwroot"),
            Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"),
            Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "branding")
        };

        foreach (var root in candidateRoots)
        {
            if (!Directory.Exists(root))
                continue;

            var fullRoot = Path.GetFullPath(root);
            var fullPath = Path.GetFullPath(Path.Combine(fullRoot, relative));
            if (!fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!File.Exists(fullPath))
                continue;

            var info = new FileInfo(fullPath);
            if (info.Length <= 0 || info.Length > MaxLogoBytes)
                continue;

            try
            {
                var bytes = File.ReadAllBytes(fullPath);
                if (IsValidImageSignature(bytes, ext))
                    return (bytes, ext.ToLowerInvariant());
            }
            catch
            {
                return (null, null);
            }
        }

        return (null, null);
    }

    private static bool IsValidImageSignature(byte[] bytes, string ext)
    {
        if (bytes.Length < 8)
            return false;

        if (string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase))
        {
            return bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
        }

        // JPEG
        return bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
    }
}
