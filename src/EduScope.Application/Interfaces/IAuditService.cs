using EduScope.Contracts.Audit;

namespace EduScope.Application.Interfaces;

public sealed record AuditEntryRequest
{
    public Guid? TenantId { get; init; }
    public Guid? SchoolId { get; init; }
    public Guid? BranchId { get; init; }
    public Guid? UserId { get; init; }
    public string? UserEmail { get; init; }
    public string? ActorRole { get; init; }
    public required string Action { get; init; }
    public required string Category { get; init; }
    public required string EntityType { get; init; }
    public string? EntityId { get; init; }
    public string Outcome { get; init; } = "Succeeded";
    public string? Summary { get; init; }
    public object? OldValues { get; init; }
    public object? NewValues { get; init; }
    public Guid? SupportSessionId { get; init; }
}

public interface IAuditService
{
    /// <summary>
    /// Stages an append-only AuditLog record on the active DbContext so it commits atomically
    /// with the enclosing business transaction.
    /// </summary>
    void Stage(AuditEntryRequest entry);

    /// <summary>
    /// Records an independent AuditLog entry immediately (used for authentication events
    /// and denied access decisions where no business entity mutation is saved).
    /// </summary>
    Task RecordStandaloneAsync(AuditEntryRequest entry, CancellationToken ct = default);

    /// <summary>
    /// Server-side filtered, paginated, tenant-scoped audit history query.
    /// </summary>
    Task<AuditLogPageResponse> QueryLogsAsync(AuditFilterRequest filter, CancellationToken ct = default);

    /// <summary>
    /// Returns authorized filter dropdown options for the current user's scope.
    /// </summary>
    Task<AuditFilterOptionsDto> GetFilterOptionsAsync(CancellationToken ct = default);
}
