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

    /// <summary>
    /// Malware scanner provider: "None" (dev/testing) or "ClamAv".
    /// </summary>
    public string MalwareScannerProvider { get; set; } = "None";

    /// <summary>
    /// When true (or null in non-Development/non-Testing environments), uploads fail closed if malware scanning did not run.
    /// </summary>
    public bool? RequireMalwareScan { get; set; }

    public string ClamAvHost { get; set; } = "127.0.0.1";
    public int ClamAvPort { get; set; } = 3310;
    public int ClamAvTimeoutSeconds { get; set; } = 15;
    public int QuotaLockTimeoutMs { get; set; } = 10000;

    /// <summary>
    /// Explicit opt-in for scheduled orphan cleanup. Disabled by default to preserve unverified storage objects.
    /// </summary>
    public bool EnableOrphanCleanupBackgroundJob { get; set; } = false;
    public int OrphanRetentionHours { get; set; } = 24;
}
