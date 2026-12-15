namespace EduScope.Infrastructure.Storage;

public class StorageOptions
{
    public const string SectionName = "Storage";

    public string Provider { get; set; } = "Local";

    /// <summary>
    /// Root directory for local evidence storage. Relative paths resolve under Host ContentRootPath (outside wwwroot).
    /// </summary>
    public string LocalRootPath { get; set; } = Path.Combine("App_Data", "uploads");

    public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024; // 10 MB

    public int MaxFilesPerRequest { get; set; } = 5;

    /// <summary>
    /// Per-tenant storage quota in bytes (default 500 MB). Values &lt;= 0 disable quota enforcement.
    /// </summary>
    public long TenantQuotaBytes { get; set; } = 500L * 1024 * 1024;
}
