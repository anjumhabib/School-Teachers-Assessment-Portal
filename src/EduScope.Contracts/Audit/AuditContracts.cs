namespace EduScope.Contracts.Audit;

public sealed record AuditFilterRequest
{
    public DateTime? DateFrom { get; init; }
    public DateTime? DateTo { get; init; }
    public Guid? SchoolId { get; init; }
    public Guid? BranchId { get; init; }
    public Guid? UserId { get; init; }
    public string? Category { get; init; }
    public string? EntityType { get; init; }
    public string? EntityId { get; init; }
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}

public sealed record AuditFieldDiffDto(
    string FieldLabel,
    string? PreviousValue,
    string? NewValue);

public sealed record AuditLogDto(
    Guid Id,
    DateTime TimestampUtc,
    Guid? TenantId,
    Guid? SchoolId,
    string? SchoolName,
    Guid? BranchId,
    string? BranchName,
    Guid? UserId,
    string? UserEmail,
    string? ActorDisplayName,
    string? ActorRole,
    string Action,
    string Category,
    string EntityType,
    string? EntityId,
    string Outcome,
    string Summary,
    IReadOnlyList<AuditFieldDiffDto> Changes,
    string? CorrelationId,
    Guid? SupportSessionId,
    string? IpAddress,
    string? RedactedOldValuesJson,
    string? RedactedNewValuesJson);

public sealed record AuditLogPageResponse(
    IReadOnlyList<AuditLogDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    bool CanViewTechnicalDetails);

public sealed record AuditFilterOptionDto(string Value, string Label);

public sealed record AuditFilterOptionsDto(
    IReadOnlyList<AuditFilterOptionDto> Schools,
    IReadOnlyList<AuditFilterOptionDto> Branches,
    IReadOnlyList<AuditFilterOptionDto> Users,
    IReadOnlyList<AuditFilterOptionDto> Categories,
    IReadOnlyList<AuditFilterOptionDto> EntityTypes);

public sealed record StartSupportSessionRequest(
    Guid TargetTenantId,
    Guid? TargetSchoolId,
    Guid? TargetBranchId,
    string Reason,
    int DurationMinutes = 60);

public sealed record EndSupportSessionRequest(string? Note = null);

public sealed record SupportSessionDto(
    Guid Id,
    Guid PlatformAdminUserId,
    string PlatformAdminEmail,
    Guid TargetTenantId,
    string? TargetTenantName,
    Guid? TargetSchoolId,
    string? TargetSchoolName,
    Guid? TargetBranchId,
    string? TargetBranchName,
    string Reason,
    string AccessMode,
    string Status,
    DateTime StartedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? EndedAtUtc,
    bool IsActiveNow);
