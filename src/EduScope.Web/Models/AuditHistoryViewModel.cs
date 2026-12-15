using EduScope.Contracts.Audit;

namespace EduScope.Web.Models;

public sealed class AuditHistoryViewModel
{
    public AuditFilterRequest Filter { get; init; } = new();
    public AuditLogPageResponse? PageData { get; init; }
    public AuditFilterOptionsDto? Options { get; init; }
    public string? ErrorMessage { get; init; }
}
