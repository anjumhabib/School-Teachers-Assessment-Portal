using System.Diagnostics;
using System.Globalization;
using System.Security;
using System.Text.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Reports;
using EduScope.Domain.Entities.Audit;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services.ReportingExport;

public sealed class ReportExportService : IReportExportService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ReportingService _reportingService;
    private readonly IStorageProvider _storageProvider;

    public ReportExportService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor,
        IReportingService reportingService,
        IStorageProvider storageProvider)
    {
        _context = context;
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
        _reportingService = reportingService as ReportingService
            ?? throw new InvalidOperationException("ReportExportService requires ReportingService.");
        _storageProvider = storageProvider;
    }

    public async Task<ReportExportResult> ExportReportAsync(
        string reportKey,
        ReportExportFormat format,
        ReportFilterRequest filter,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var normalizedKey = ReportExportHelper.ValidateReportKey(reportKey);
        var normalizedFilter = filter ?? new ReportFilterRequest();

        ReportingScopeContext? scope = null;
        try
        {
            var resolver = new ReportingScopeResolver(_context, _tenantContext, _httpContextAccessor);
            scope = await resolver.ResolveAsync(ct);

            if (scope.IsPlatformAdmin && scope.RequiresSupportContext)
            {
                throw new UnauthorizedAccessException("Platform Administrator reporting requires an explicit tenant or school support context.");
            }

            EnsureReportViewAuthorized(scope, normalizedKey);

            if (!scope.CanExportFormat(format))
            {
                throw new UnauthorizedAccessException(
                    $"You do not have permission to export reports in {format.ToString().ToUpperInvariant()} format.");
            }

            var branding = await new SchoolBrandingResolver(_context, _storageProvider).ResolveAsync(scope, normalizedFilter, ct);
            var generatedBy = await ResolveGeneratedByDisplayAsync(scope.CurrentUserId, ct);
            var appliedFilters = await ResolveAppliedFilterLabelsAsync(scope, normalizedFilter, ct);

            ReportExportDocumentModel docModel = normalizedKey switch
            {
                ReportTypes.AssessmentSummary => BuildAssessmentSummaryModel(
                    await _reportingService.GetAssessmentSummaryForExportAsync(normalizedFilter, ReportExportHelper.MaxExportRows, ct),
                    branding, generatedBy, appliedFilters),
                ReportTypes.CoordinatorWorkload => BuildCoordinatorWorkloadModel(
                    await _reportingService.GetCoordinatorWorkloadForExportAsync(normalizedFilter, ReportExportHelper.MaxExportRows, ct),
                    branding, generatedBy, appliedFilters),
                ReportTypes.TeacherObservations => BuildTeacherObservationsModel(
                    await _reportingService.GetTeacherObservationsForExportAsync(normalizedFilter, ReportExportHelper.MaxExportRows, ct),
                    branding, generatedBy, appliedFilters),
                ReportTypes.StudentAssessments => BuildStudentAssessmentsModel(
                    await _reportingService.GetStudentAssessmentsForExportAsync(normalizedFilter, ReportExportHelper.MaxExportRows, ct),
                    branding, generatedBy, appliedFilters),
                ReportTypes.CorrectiveActions => BuildCorrectiveActionsModel(
                    await _reportingService.GetCorrectiveActionsForExportAsync(normalizedFilter, ReportExportHelper.MaxExportRows, ct),
                    branding, generatedBy, appliedFilters),
                ReportTypes.SchoolComparison => BuildSchoolComparisonModel(
                    await _reportingService.GetSchoolComparisonForExportAsync(normalizedFilter, ReportExportHelper.MaxExportRows, ct),
                    branding, generatedBy, appliedFilters),
                _ => throw new ArgumentException($"Unsupported report identifier '{reportKey}'.", nameof(reportKey))
            };

            byte[] content = format switch
            {
                ReportExportFormat.Csv => new ReportCsvRenderer().Render(docModel),
                ReportExportFormat.Docx => new ReportDocxRenderer().Render(docModel),
                ReportExportFormat.Pdf => new ReportPdfRenderer().Render(docModel),
                _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported export format.")
            };

            sw.Stop();

            var localToday = SchoolDateTimeHelper.GetLocalToday(docModel.SchoolTimeZoneId);
            var fileName = ReportExportHelper.BuildSafeFileName(
                normalizedKey,
                format,
                normalizedFilter.DateFrom,
                normalizedFilter.DateTo,
                localToday);

            await RecordAuditAsync(
                scope,
                normalizedFilter,
                normalizedKey,
                format,
                action: "ReportExport.Generated",
                outcome: "Generated",
                rowCount: docModel.Rows.Count,
                durationMs: sw.ElapsedMilliseconds,
                errorReason: null,
                ct);

            return new ReportExportResult
            {
                Content = content,
                ContentType = ReportExportHelper.GetContentType(format),
                FileName = fileName,
                Metadata = new ReportExportMetadata
                {
                    ReportKey = normalizedKey,
                    ReportTitle = docModel.ReportTitle,
                    Format = format,
                    RowCount = docModel.Rows.Count,
                    GeneratedAtUtc = DateTime.UtcNow,
                    GeneratedAtLocal = docModel.GeneratedAtLocal,
                    SchoolTimeZoneId = docModel.SchoolTimeZoneId,
                    DurationMs = sw.ElapsedMilliseconds
                }
            };
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or InvalidOperationException or ArgumentException)
        {
            sw.Stop();
            await TryRecordFailureAuditAsync(
                scope,
                normalizedFilter,
                normalizedKey,
                format,
                ex is UnauthorizedAccessException or SecurityException ? "ReportExport.Denied" : "ReportExport.Failed",
                ex.Message,
                sw.ElapsedMilliseconds,
                ct);
            throw;
        }
    }

    private static void EnsureReportViewAuthorized(ReportingScopeContext scope, string reportKey)
    {
        bool allowed = reportKey switch
        {
            ReportTypes.AssessmentSummary => scope.CanViewAssessmentSummary,
            ReportTypes.CoordinatorWorkload => scope.CanViewCoordinatorWorkload,
            ReportTypes.TeacherObservations => scope.CanViewTeacherObservations,
            ReportTypes.StudentAssessments => scope.CanViewStudentAssessments,
            ReportTypes.CorrectiveActions => scope.CanViewCorrectiveActions,
            ReportTypes.SchoolComparison => scope.CanViewSchoolComparison,
            _ => false
        };

        if (!allowed)
            throw new UnauthorizedAccessException($"You are not authorized to export the '{ReportExportHelper.GetReportDisplayTitle(reportKey)}' report.");
    }

    private async Task RecordAuditAsync(
        ReportingScopeContext? scope,
        ReportFilterRequest filter,
        string reportKey,
        ReportExportFormat format,
        string action,
        string outcome,
        int rowCount,
        long durationMs,
        string? errorReason,
        CancellationToken ct)
    {
        var http = _httpContextAccessor.HttpContext;
        var correlationId = http?.TraceIdentifier ?? Activity.Current?.Id ?? Guid.NewGuid().ToString("N");
        var ipAddress = http?.Connection.RemoteIpAddress?.ToString();
        var userAgent = http?.Request.Headers.UserAgent.ToString();
        if (!string.IsNullOrEmpty(userAgent) && userAgent.Length > 256)
            userAgent = userAgent[..256];

        Guid? tenantId = scope?.TenantId != Guid.Empty ? scope?.TenantId : (_tenantContext.TenantId != Guid.Empty ? _tenantContext.TenantId : null);
        Guid? schoolId = filter.SchoolId ?? (scope?.AllowedSchoolIds.Count == 1 ? scope.AllowedSchoolIds.First() : _tenantContext.SchoolId);
        Guid? branchId = filter.BranchId ?? (scope?.AllowedBranchIds.Count == 1 ? scope.AllowedBranchIds.First() : _tenantContext.ActiveBranchId);
        Guid? userId = scope?.CurrentUserId != Guid.Empty ? scope?.CurrentUserId : _tenantContext.UserId;

        var payload = new
        {
            ReportKey = reportKey,
            Format = format.ToString().ToUpperInvariant(),
            Outcome = outcome,
            RowCount = rowCount,
            DurationMs = durationMs,
            CorrelationId = correlationId,
            Filters = ReportExportHelper.BuildAuditFilterSummary(filter),
            Error = string.IsNullOrWhiteSpace(errorReason) ? null : (errorReason.Length > 240 ? errorReason[..240] : errorReason)
        };

        _context.AuditLogs.Add(new AuditLog
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            UserId = userId,
            UserEmail = _tenantContext.UserEmail,
            Action = action,
            EntityType = "ReportExport",
            EntityId = reportKey,
            NewValuesJson = JsonSerializer.Serialize(payload),
            IpAddress = ipAddress,
            UserAgent = userAgent,
            TimestampUtc = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(ct);
    }

    private async Task TryRecordFailureAuditAsync(
        ReportingScopeContext? scope,
        ReportFilterRequest filter,
        string reportKey,
        ReportExportFormat format,
        string action,
        string errorReason,
        long durationMs,
        CancellationToken ct)
    {
        try
        {
            if (!_tenantContext.IsAuthenticated)
                return;

            await RecordAuditAsync(
                scope,
                filter,
                reportKey,
                format,
                action,
                outcome: action == "ReportExport.Denied" ? "Denied" : "Failed",
                rowCount: 0,
                durationMs: durationMs,
                errorReason: errorReason,
                ct: CancellationToken.None);
        }
        catch
        {
            // Never mask the original 403/400 error if failure-audit persistence fails.
        }
    }

    private async Task<string> ResolveGeneratedByDisplayAsync(Guid userId, CancellationToken ct)
    {
        if (userId == Guid.Empty)
            return _tenantContext.UserEmail ?? "Authorized User";

        var user = await _context.Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.FullName, u.Email })
            .FirstOrDefaultAsync(ct);

        if (user == null)
            return _tenantContext.UserEmail ?? "Authorized User";

        return !string.IsNullOrWhiteSpace(user.FullName)
            ? user.FullName
            : (user.Email ?? "Authorized User");
    }

    private async Task<List<(string Label, string Value)>> ResolveAppliedFilterLabelsAsync(
        ReportingScopeContext scope,
        ReportFilterRequest f,
        CancellationToken ct)
    {
        var list = new List<(string, string)>();

        if (f.AcademicSessionId.HasValue)
        {
            var sesName = await _context.AcademicSessions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.Id == f.AcademicSessionId.Value)
                .Select(s => s.Name)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(sesName))
                list.Add(("Academic Session", sesName));
        }

        if (f.SchoolId.HasValue)
        {
            var sName = scope.AuthorizedSchools.FirstOrDefault(s => s.Id == f.SchoolId.Value)?.Name;
            if (!string.IsNullOrWhiteSpace(sName))
                list.Add(("School", sName));
        }

        if (f.BranchId.HasValue)
        {
            var bName = scope.AuthorizedBranches.FirstOrDefault(b => b.Id == f.BranchId.Value)?.Name;
            if (!string.IsNullOrWhiteSpace(bName))
                list.Add(("Campus", bName));
        }

        if (f.GradeClassId.HasValue)
        {
            var gName = await _context.GradeClasses.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(g => g.Id == f.GradeClassId.Value)
                .Select(g => g.Name)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(gName))
                list.Add(("Grade", gName));
        }

        if (f.ClassSectionId.HasValue)
        {
            var secName = await _context.ClassSections.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.Id == f.ClassSectionId.Value)
                .Select(s => s.SectionName)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(secName))
                list.Add(("Section", secName));
        }

        if (f.SubjectId.HasValue)
        {
            var subName = await _context.SubjectMasters.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.Id == f.SubjectId.Value)
                .Select(s => s.Name)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(subName))
                list.Add(("Subject", subName));
        }

        if (!string.IsNullOrWhiteSpace(f.TargetType) && !string.Equals(f.TargetType, "All", StringComparison.OrdinalIgnoreCase))
            list.Add(("Assessment Type", f.TargetType));

        if (!string.IsNullOrWhiteSpace(f.Priority))
            list.Add(("Priority", f.Priority));

        if (!string.IsNullOrWhiteSpace(f.Status))
            list.Add(("Status", f.Status));

        if (f.CoordinatorId.HasValue)
            list.Add(("Coordinator", await ResolveGeneratedByDisplayAsync(f.CoordinatorId.Value, ct)));

        if (f.TeacherId.HasValue)
            list.Add(("Teacher", await ResolveGeneratedByDisplayAsync(f.TeacherId.Value, ct)));

        if (f.AssignedToUserId.HasValue)
            list.Add(("Assigned To", await ResolveGeneratedByDisplayAsync(f.AssignedToUserId.Value, ct)));

        if (!string.IsNullOrWhiteSpace(f.Search))
            list.Add(("Search", f.Search));

        return list;
    }

    private static ReportExportDocumentModel BuildBaseModel(
        ReportContextInfoDto ctx,
        SchoolBrandingInfo branding,
        string generatedBy,
        List<(string Label, string Value)> appliedFilters,
        bool isLandscape,
        List<ReportExportKpi> kpis,
        List<ReportExportColumn> columns,
        List<List<ReportExportCell>> rows)
    {
        return new ReportExportDocumentModel
        {
            OrganizationName = branding.OrganizationName,
            SchoolName = branding.SchoolName,
            BranchName = branding.BranchName,
            LogoBytes = branding.LogoBytes,
            LogoExtension = branding.LogoExtension,
            ReportKey = ctx.ReportKey,
            ReportTitle = ctx.ReportTitle,
            DateBasisLabel = ctx.DateBasisLabel,
            PeriodSummary = ctx.PeriodSummary,
            ScopeSummary = ctx.ScopeSummary,
            AppliedFilters = appliedFilters,
            GeneratedAtLocal = ctx.GeneratedAtLocal,
            SchoolTimeZoneId = ctx.SchoolTimeZoneId,
            GeneratedByDisplay = generatedBy,
            IsLandscape = isLandscape,
            Kpis = kpis,
            Columns = columns,
            Rows = rows,
            FooterSummaryText = $"Total Records Exported: {rows.Count:N0} · EduScope School Report"
        };
    }

    // RPT-701-01: School Assessment Summary
    private static ReportExportDocumentModel BuildAssessmentSummaryModel(
        SchoolAssessmentSummaryReportDto rpt,
        SchoolBrandingInfo branding,
        string generatedBy,
        List<(string, string)> appliedFilters)
    {
        var s = rpt.Summary;
        var kpis = new List<ReportExportKpi>
        {
            new() { Label = "Scheduled Tasks", Value = s.ScheduledTasksCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"{s.AssessmentCount:N0} individual assessments" },
            new() { Label = "Approved", Value = s.ApprovedCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Completion: {ReportExportHelper.FormatNullablePercent(s.CompletionRate, "0.#")}" },
            new() { Label = "Awaiting Review", Value = s.AwaitingReviewCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Not started: {s.NotStartedCount} · In progress: {s.InProgressCount} · Returned: {s.ReturnedCount}" },
            new() { Label = "Overdue / Avg Score", Value = s.OverdueCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Avg approved score: {ReportExportHelper.FormatNullablePercent(s.AverageApprovedScore)}" }
        };

        var columns = new List<ReportExportColumn>
        {
            new() { Header = "Assessment", WidthWeight = 2.0 },
            new() { Header = "Template", WidthWeight = 1.6 },
            new() { Header = "Target", WidthWeight = 1.6 },
            new() { Header = "Type", WidthWeight = 0.8 },
            new() { Header = "School / Campus", WidthWeight = 1.6 },
            new() { Header = "Session", WidthWeight = 1.1 },
            new() { Header = "Class / Subject", WidthWeight = 1.4 },
            new() { Header = "Coordinator", WidthWeight = 1.3 },
            new() { Header = "Scheduled", WidthWeight = 1.0 },
            new() { Header = "Due Date", WidthWeight = 1.0 },
            new() { Header = "Status", WidthWeight = 1.1 },
            new() { Header = "Overdue", WidthWeight = 0.7, Alignment = ReportExportAlignment.Center },
            new() { Header = "Score (%)", WidthWeight = 0.9, Alignment = ReportExportAlignment.Right, IsNumeric = true }
        };

        var rows = rpt.Rows.Items.Select(r => new List<ReportExportCell>
        {
            ReportExportCell.Text(r.TaskTitle),
            ReportExportCell.Text(r.TemplateName),
            ReportExportCell.Text(r.TargetDisplayName),
            ReportExportCell.Text(r.TargetType),
            ReportExportCell.Text($"{r.SchoolName} / {r.BranchName}"),
            ReportExportCell.Text(r.AcademicSessionName, "Unassigned"),
            ReportExportCell.Text($"{(string.IsNullOrWhiteSpace(r.GradeName) ? "-" : r.GradeName)} {(r.SectionName != "-" ? r.SectionName : "")} / {(string.IsNullOrWhiteSpace(r.SubjectName) ? "-" : r.SubjectName)}".Trim()),
            ReportExportCell.Text(r.EvaluatorName),
            ReportExportCell.Text(ReportExportHelper.FormatDisplayDate(r.ScheduledDate)),
            ReportExportCell.Text(ReportExportHelper.FormatDisplayDate(r.DueDate)),
            ReportExportCell.Text(r.StatusLabel),
            ReportExportCell.Text(r.IsOverdue ? "Yes" : "No"),
            ReportExportCell.Percent(r.NormalizedPercentage)
        }).ToList();

        return BuildBaseModel(rpt.Context, branding, generatedBy, appliedFilters, isLandscape: true, kpis, columns, rows);
    }

    // RPT-701-02: Coordinator Work Summary
    private static ReportExportDocumentModel BuildCoordinatorWorkloadModel(
        CoordinatorWorkloadReportDto rpt,
        SchoolBrandingInfo branding,
        string generatedBy,
        List<(string, string)> appliedFilters)
    {
        var s = rpt.Summary;
        var kpis = new List<ReportExportKpi>
        {
            new() { Label = "Assigned Workload", Value = s.AssignedAssessmentCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"{s.ScheduledTasksCount:N0} tasks across {s.CoordinatorsCount:N0} coordinator(s)" },
            new() { Label = "Approved", Value = s.ApprovedCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Awaiting review: {s.SubmittedAwaitingReviewCount} · Rate: {ReportExportHelper.FormatNullablePercent(s.CompletionRate, "0.#")}" },
            new() { Label = "Pending / Returned", Value = s.PendingCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Currently returned: {s.CurrentlyReturnedCount} · Historical return decisions: {s.ReturnDecisionEventsCount}" },
            new() { Label = "Overdue / Turnaround", Value = s.OverdueCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Avg turnaround: {ReportExportHelper.FormatNullableHours(s.AverageTurnaroundHours)}" }
        };

        var columns = new List<ReportExportColumn>
        {
            new() { Header = "Coordinator", WidthWeight = 1.8 },
            new() { Header = "School / Campus", WidthWeight = 1.8 },
            new() { Header = "Tasks", WidthWeight = 0.8, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Assigned", WidthWeight = 0.9, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Submitted", WidthWeight = 0.9, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Approved", WidthWeight = 0.9, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Pending", WidthWeight = 0.8, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Currently Returned", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Overdue", WidthWeight = 0.8, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Completion (%)", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Avg Turnaround (hrs)", WidthWeight = 1.1, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Historical Return Events", WidthWeight = 1.1, Alignment = ReportExportAlignment.Right, IsNumeric = true }
        };

        var rows = rpt.Rows.Items.Select(r => new List<ReportExportCell>
        {
            ReportExportCell.Text(r.IsActiveStaff ? r.CoordinatorName : $"{r.CoordinatorName} (Inactive)"),
            ReportExportCell.Text($"{r.SchoolName} / {r.BranchName}"),
            ReportExportCell.Count(r.ScheduledTasksCount),
            ReportExportCell.Count(r.AssignedAssessmentCount),
            ReportExportCell.Count(r.SubmittedAwaitingReviewCount),
            ReportExportCell.Count(r.ApprovedCount),
            ReportExportCell.Count(r.PendingCount),
            ReportExportCell.Count(r.CurrentlyReturnedCount),
            ReportExportCell.Count(r.OverdueCount),
            ReportExportCell.Percent(r.CompletionRate, "0.#"),
            ReportExportCell.Hours(r.AverageTurnaroundHours),
            ReportExportCell.Count(r.ReturnDecisionEventsCount)
        }).ToList();

        return BuildBaseModel(rpt.Context, branding, generatedBy, appliedFilters, isLandscape: true, kpis, columns, rows);
    }

    // RPT-701-03: Teacher Observation Summary
    private static ReportExportDocumentModel BuildTeacherObservationsModel(
        TeacherObservationReportDto rpt,
        SchoolBrandingInfo branding,
        string generatedBy,
        List<(string, string)> appliedFilters)
    {
        var s = rpt.Summary;
        var kpis = new List<ReportExportKpi>
        {
            new() { Label = s.IsTeacherSelfView ? "My Released Observations" : "Total Observations", Value = s.TotalObservationsCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = s.IsTeacherSelfView ? "Released feedback only" : $"Approved: {s.ApprovedCount} · Awaiting review: {s.AwaitingReviewCount}" },
            new() { Label = "Released", Value = s.ReleasedCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = s.IsTeacherSelfView ? "Visible to teacher" : $"Awaiting release: {s.AwaitingReleaseCount}" },
            new() { Label = "Acknowledged", Value = s.AcknowledgedCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Pending acknowledgement: {s.ReleasedNotAcknowledgedCount}" },
            new() { Label = "Average Approved Score", Value = ReportExportHelper.FormatNullablePercent(s.AverageApprovedScore), Subtext = $"{s.ScoredObservationsCount:N0} scored observation(s)" }
        };

        var columns = new List<ReportExportColumn>
        {
            new() { Header = "Teacher", WidthWeight = 1.6 },
            new() { Header = "Observer / Evaluator", WidthWeight = 1.5 },
            new() { Header = "School / Campus", WidthWeight = 1.7 },
            new() { Header = "Grade / Subject", WidthWeight = 1.4 },
            new() { Header = "Template", WidthWeight = 1.7 },
            new() { Header = "Scheduled Date", WidthWeight = 1.0 },
            new() { Header = "Status", WidthWeight = 1.1 },
            new() { Header = "Released", WidthWeight = 0.9, Alignment = ReportExportAlignment.Center },
            new() { Header = "Acknowledged", WidthWeight = 1.0, Alignment = ReportExportAlignment.Center },
            new() { Header = "Score (%)", WidthWeight = 0.9, Alignment = ReportExportAlignment.Right, IsNumeric = true }
        };

        var rows = rpt.Rows.Items.Select(r => new List<ReportExportCell>
        {
            ReportExportCell.Text(r.TeacherName),
            ReportExportCell.Text(r.EvaluatorName),
            ReportExportCell.Text($"{r.SchoolName} / {r.BranchName}"),
            ReportExportCell.Text($"{(string.IsNullOrWhiteSpace(r.GradeName) ? "-" : r.GradeName)} / {(string.IsNullOrWhiteSpace(r.SubjectName) ? "-" : r.SubjectName)}"),
            ReportExportCell.Text(r.TemplateName),
            ReportExportCell.Text(ReportExportHelper.FormatDisplayDate(r.ScheduledDate)),
            ReportExportCell.Text(r.StatusLabel),
            ReportExportCell.Text(r.IsReleased ? "Released" : "Not Released"),
            ReportExportCell.Text(r.IsAcknowledged ? "Acknowledged" : "Pending"),
            ReportExportCell.Percent(r.NormalizedPercentage)
        }).ToList();

        return BuildBaseModel(rpt.Context, branding, generatedBy, appliedFilters, isLandscape: true, kpis, columns, rows);
    }

    // RPT-701-04: Student Assessment Summary
    private static ReportExportDocumentModel BuildStudentAssessmentsModel(
        StudentAssessmentReportDto rpt,
        SchoolBrandingInfo branding,
        string generatedBy,
        List<(string, string)> appliedFilters)
    {
        var s = rpt.Summary;
        var kpis = new List<ReportExportKpi>
        {
            new() { Label = "Distinct Students Assessed", Value = s.DistinctStudentsAssessed.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"{s.AssessmentCount:N0} total assessment record(s) · {s.ScheduledTasksCount:N0} task(s)" },
            new() { Label = "Approved", Value = s.ApprovedCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Completion: {ReportExportHelper.FormatNullablePercent(s.CompletionRate, "0.#")}" },
            new() { Label = "Awaiting Review / Overdue", Value = $"{s.AwaitingReviewCount:N0} / {s.OverdueCount:N0}", Subtext = $"In progress/draft: {s.DraftOrInProgressCount} · Returned: {s.ReturnedCount}" },
            new() { Label = "Average Approved Score", Value = ReportExportHelper.FormatNullablePercent(s.AverageApprovedScore), Subtext = $"{s.ScoredAssessmentsCount:N0} scored record(s)" }
        };

        var columns = new List<ReportExportColumn>
        {
            new() { Header = "Student", WidthWeight = 1.7 },
            new() { Header = "Grade", WidthWeight = 0.9 },
            new() { Header = "Section", WidthWeight = 0.9 },
            new() { Header = "Subject", WidthWeight = 1.2 },
            new() { Header = "Assessment", WidthWeight = 1.7 },
            new() { Header = "Session", WidthWeight = 1.0 },
            new() { Header = "School / Campus", WidthWeight = 1.5 },
            new() { Header = "Scheduled", WidthWeight = 1.0 },
            new() { Header = "Due Date", WidthWeight = 1.0 },
            new() { Header = "Status", WidthWeight = 1.0 },
            new() { Header = "Score (%)", WidthWeight = 0.9, Alignment = ReportExportAlignment.Right, IsNumeric = true }
        };

        var rows = rpt.Rows.Items.Select(r => new List<ReportExportCell>
        {
            ReportExportCell.Text(r.StudentDisplayName),
            ReportExportCell.Text(r.GradeName),
            ReportExportCell.Text(r.SectionName),
            ReportExportCell.Text(r.SubjectName),
            ReportExportCell.Text(r.TemplateName),
            ReportExportCell.Text(r.AcademicSessionName, "Unassigned"),
            ReportExportCell.Text($"{r.SchoolName} / {r.BranchName}"),
            ReportExportCell.Text(ReportExportHelper.FormatDisplayDate(r.ScheduledDate)),
            ReportExportCell.Text(ReportExportHelper.FormatDisplayDate(r.DueDate)),
            ReportExportCell.Text(r.IsOverdue ? $"{r.StatusLabel} (Overdue)" : r.StatusLabel),
            ReportExportCell.Percent(r.NormalizedPercentage)
        }).ToList();

        return BuildBaseModel(rpt.Context, branding, generatedBy, appliedFilters, isLandscape: true, kpis, columns, rows);
    }

    // RPT-701-05: Corrective Actions Summary
    private static ReportExportDocumentModel BuildCorrectiveActionsModel(
        CorrectiveActionReportDto rpt,
        SchoolBrandingInfo branding,
        string generatedBy,
        List<(string, string)> appliedFilters)
    {
        var s = rpt.Summary;
        var kpis = new List<ReportExportKpi>
        {
            new() { Label = "Total Actions", Value = s.TotalActionsCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Eligible for closure: {s.EligibleForClosureCount} · Cancelled: {s.CancelledCount}" },
            new() { Label = "Active / Awaiting Verification", Value = (s.OpenCount + s.InProgressCount + s.AwaitingVerificationCount + s.ReturnedForWorkCount).ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Open: {s.OpenCount} · In progress: {s.InProgressCount} · Returned: {s.ReturnedForWorkCount}" },
            new() { Label = "Closed", Value = s.ClosedCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Closure rate: {ReportExportHelper.FormatNullablePercent(s.ClosureRate, "0.#")} · Closed late: {s.ClosedLateCount}" },
            new() { Label = "Overdue Open", Value = s.OverdueOpenCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = "Past due date and not closed/cancelled" }
        };

        var columns = new List<ReportExportColumn>
        {
            new() { Header = "Action Title", WidthWeight = 2.1 },
            new() { Header = "School / Campus", WidthWeight = 1.6 },
            new() { Header = "Responsible Staff", WidthWeight = 1.4 },
            new() { Header = "Priority", WidthWeight = 0.8 },
            new() { Header = "Due Date", WidthWeight = 1.0 },
            new() { Header = "Current Status", WidthWeight = 1.2 },
            new() { Header = "Overdue", WidthWeight = 0.7, Alignment = ReportExportAlignment.Center },
            new() { Header = "Closure Date", WidthWeight = 1.0 },
            new() { Header = "Closed Late", WidthWeight = 0.8, Alignment = ReportExportAlignment.Center },
            new() { Header = "Source Assessment", WidthWeight = 1.5 }
        };

        var rows = rpt.Rows.Items.Select(r => new List<ReportExportCell>
        {
            ReportExportCell.Text(r.Title),
            ReportExportCell.Text($"{r.SchoolName} / {r.BranchName}"),
            ReportExportCell.Text(r.AssignedToName),
            ReportExportCell.Text(r.Priority),
            ReportExportCell.Text(ReportExportHelper.FormatDisplayDate(r.DueDate)),
            ReportExportCell.Text(r.StatusLabel),
            ReportExportCell.Text(r.IsOverdue ? "Yes" : "No"),
            ReportExportCell.Text(ReportExportHelper.FormatDisplayDateTimeLocal(r.ClosedAtUtc, rpt.Context.SchoolTimeZoneId)),
            ReportExportCell.Text(r.WasClosedLate ? "Yes" : "No"),
            ReportExportCell.Text(r.SourceAssessmentTitle)
        }).ToList();

        return BuildBaseModel(rpt.Context, branding, generatedBy, appliedFilters, isLandscape: true, kpis, columns, rows);
    }

    // RPT-701-06: Organization / Multi-School Comparison
    private static ReportExportDocumentModel BuildSchoolComparisonModel(
        SchoolComparisonReportDto rpt,
        SchoolBrandingInfo branding,
        string generatedBy,
        List<(string, string)> appliedFilters)
    {
        var s = rpt.Summary;
        var kpis = new List<ReportExportKpi>
        {
            new() { Label = "Schools / Campuses", Value = $"{s.TotalSchoolsCount:N0} / {s.TotalBranchesCount:N0}", Subtext = $"{s.TotalScheduledTasksCount:N0} scheduled task(s)" },
            new() { Label = "Total Assessments", Value = s.TotalAssessmentsCount.ToString("N0", CultureInfo.InvariantCulture), Subtext = $"Approved: {s.TotalApprovedCount:N0} · Overdue: {s.TotalOverdueAssessmentsCount:N0}" },
            new() { Label = "Overall Completion / Avg Score", Value = ReportExportHelper.FormatNullablePercent(s.OverallCompletionRate, "0.#"), Subtext = $"Weighted avg score: {ReportExportHelper.FormatNullablePercent(s.OverallAverageApprovedScore)}" },
            new() { Label = "Open / Overdue Actions", Value = $"{s.TotalOpenCorrectiveActionsCount:N0} / {s.TotalOverdueCorrectiveActionsCount:N0}", Subtext = $"Observations approved: {s.TotalApprovedTeacherObservationsCount:N0} · Released: {s.TotalReleasedTeacherObservationsCount:N0}" }
        };

        var columns = new List<ReportExportColumn>
        {
            new() { Header = "School", WidthWeight = 1.9 },
            new() { Header = "Code", WidthWeight = 0.8 },
            new() { Header = "Branches", WidthWeight = 0.8, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Assessments", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Approved", WidthWeight = 0.9, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Completion (%)", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Avg Score (%)", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Overdue Assess.", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Approved Obs.", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Released Obs.", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Open Actions", WidthWeight = 0.9, Alignment = ReportExportAlignment.Right, IsNumeric = true },
            new() { Header = "Overdue Actions", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true }
        };

        var rows = rpt.Schools.Select(r => new List<ReportExportCell>
        {
            ReportExportCell.Text(r.SchoolName),
            ReportExportCell.Text(r.SchoolCode),
            ReportExportCell.Count(r.BranchCount),
            ReportExportCell.Count(r.AssessmentCount),
            ReportExportCell.Count(r.ApprovedCount),
            ReportExportCell.Percent(r.CompletionRate, "0.#"),
            ReportExportCell.Percent(r.AverageApprovedScore),
            ReportExportCell.Count(r.OverdueAssessmentsCount),
            ReportExportCell.Count(r.ApprovedTeacherObservationsCount),
            ReportExportCell.Count(r.ReleasedTeacherObservationsCount),
            ReportExportCell.Count(r.OpenCorrectiveActionsCount),
            ReportExportCell.Count(r.OverdueCorrectiveActionsCount)
        }).ToList();

        return BuildBaseModel(rpt.Context, branding, generatedBy, appliedFilters, isLandscape: true, kpis, columns, rows);
    }
}
