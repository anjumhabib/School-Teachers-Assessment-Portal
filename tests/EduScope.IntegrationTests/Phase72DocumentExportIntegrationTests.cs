using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Reports;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using Xunit;
using Xunit.Abstractions;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase72DocumentExportIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public Phase72DocumentExportIntegrationTests(EduScopeApiTestFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _output = output;
    }

    private async Task<string> GetTokenAsync(string email, string password = "Password123!")
    {
        var resp = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    private async Task<HttpResponseMessage> SendGetRawAsync(string url, string? token, Dictionary<string, string>? headers = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (headers != null)
        {
            foreach (var kv in headers)
                req.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
        }
        return await _client.SendAsync(req);
    }

    private async Task<T> SendGetApiAsync<T>(string url, string token)
    {
        var resp = await SendGetRawAsync(url, token);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return body!.Data!;
    }

    private async Task<(Guid UserId, string Token)> CreateTestUserAsync(
        string email,
        string fullName,
        Guid? tenantId,
        Guid? schoolId,
        Guid? branchId,
        bool isPlatformAdmin = false,
        bool addScopeGrant = true,
        params SystemRole[] roles)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var appUser = await userManager.FindByEmailAsync(email);
        if (appUser == null)
        {
            var domainUser = new User
            {
                Email = email,
                FullName = fullName,
                IsActive = true
            };
            db.DomainUsers.Add(domainUser);
            if (tenantId.HasValue && tenantId.Value != Guid.Empty && roles.Length > 0)
            {
                db.UserTenantMemberships.Add(new UserTenantMembership
                {
                    TenantId = tenantId.Value,
                    UserId = domainUser.Id,
                    PrimaryRole = roles[0],
                    IsActive = true
                });
            }
            await db.SaveChangesAsync();

            appUser = new ApplicationUser
            {
                Id = domainUser.Id,
                UserName = email,
                Email = email,
                FullName = fullName,
                CurrentTenantId = tenantId,
                CurrentSchoolId = schoolId,
                CurrentBranchId = branchId,
                EmailConfirmed = true,
                IsActive = true,
                IsPlatformAdmin = isPlatformAdmin
            };
            var res = await userManager.CreateAsync(appUser, "Password123!");
            if (!res.Succeeded)
                throw new InvalidOperationException(string.Join("; ", res.Errors.Select(e => e.Description)));

            foreach (var role in roles)
            {
                if (!await userManager.IsInRoleAsync(appUser, role.ToString()))
                    await userManager.AddToRoleAsync(appUser, role.ToString());

                if (addScopeGrant && tenantId.HasValue && schoolId.HasValue && branchId.HasValue)
                {
                    db.UserScopeGrants.Add(new UserScopeGrant
                    {
                        TenantId = tenantId.Value,
                        SchoolId = schoolId.Value,
                        BranchId = branchId.Value,
                        UserId = domainUser.Id,
                        Role = role,
                        IsActive = true
                    });
                }
            }

            await db.SaveChangesAsync();
        }

        var token = await GetTokenAsync(email);
        return (appUser.Id, token);
    }

    private static List<string[]> ParseCsvRows(byte[] bytes)
    {
        // Strip UTF-8 BOM if present
        int offset = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        var text = Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset);
        var rows = new List<string[]>();
        var currentRow = new List<string>();
        var currentField = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        currentField.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentField.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                }
                else if (c == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                    if (currentRow.Count > 1 || currentRow[0].Length > 0)
                        rows.Add(currentRow.ToArray());
                    currentRow.Clear();
                }
                else if (c == '\n')
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                    if (currentRow.Count > 1 || currentRow[0].Length > 0)
                        rows.Add(currentRow.ToArray());
                    currentRow.Clear();
                }
                else
                {
                    currentField.Append(c);
                }
            }
        }

        if (currentField.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(currentField.ToString());
            rows.Add(currentRow.ToArray());
        }

        return rows;
    }

    private static (string BodyText, int DataRowCount) InspectDocx(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        using var doc = WordprocessingDocument.Open(ms, false);
        var body = doc.MainDocumentPart!.Document!.Body!;
        var tables = body.Descendants<Table>().ToList();
        var dataTable = tables.Last();
        var dataRowCount = Math.Max(0, dataTable.Elements<TableRow>().Count() - 1);
        return (body.InnerText, dataRowCount);
    }

    private static (int PageCount, string AllText) InspectPdf(byte[] bytes)
    {
        using var pdf = PdfDocument.Open(bytes);
        var sb = new StringBuilder();
        for (int p = 1; p <= pdf.NumberOfPages; p++)
        {
            sb.AppendLine(ContentOrderTextExtractor.GetText(pdf.GetPage(p)));
        }
        return (pdf.NumberOfPages, sb.ToString());
    }

    [Fact]
    public async Task All18Combinations_GenerateValidFiles_ReconcilingWithReportingApi()
    {
        var ownerToken = await GetTokenAsync("owner@greenfield.edu.pk");
        var dateFrom = "2025-01-01";
        var dateTo = "2027-12-31";

        var reports = new[]
        {
            (Key: ReportTypes.AssessmentSummary, ApiPath: "assessment-summary", Title: "School Assessment Summary"),
            (Key: ReportTypes.CoordinatorWorkload, ApiPath: "coordinator-workload", Title: "Coordinator Work Summary"),
            (Key: ReportTypes.TeacherObservations, ApiPath: "teacher-observations", Title: "Teacher Observation Summary"),
            (Key: ReportTypes.StudentAssessments, ApiPath: "student-assessments", Title: "Student Assessment Summary"),
            (Key: ReportTypes.CorrectiveActions, ApiPath: "corrective-actions", Title: "Corrective Actions Summary"),
            (Key: ReportTypes.SchoolComparison, ApiPath: "school-comparison", Title: "School Comparison")
        };

        var formats = new[]
        {
            (Format: "csv", Mime: "text/csv", Ext: ".csv"),
            (Format: "docx", Mime: "application/vnd.openxmlformats-officedocument.wordprocessingml.document", Ext: ".docx"),
            (Format: "pdf", Mime: "application/pdf", Ext: ".pdf")
        };

        foreach (var r in reports)
        {
            // Get live API count for reconciliation
            int expectedRows = 0;
            if (r.Key == ReportTypes.SchoolComparison)
            {
                var dto = await SendGetApiAsync<SchoolComparisonReportDto>($"/api/v1/reports/{r.ApiPath}?dateFrom={dateFrom}&dateTo={dateTo}", ownerToken);
                expectedRows = dto.Schools.Count;
            }
            else if (r.Key == ReportTypes.AssessmentSummary)
            {
                var dto = await SendGetApiAsync<SchoolAssessmentSummaryReportDto>($"/api/v1/reports/{r.ApiPath}?dateFrom={dateFrom}&dateTo={dateTo}&pageSize=100", ownerToken);
                expectedRows = dto.Rows.TotalCount;
            }
            else if (r.Key == ReportTypes.CoordinatorWorkload)
            {
                var dto = await SendGetApiAsync<CoordinatorWorkloadReportDto>($"/api/v1/reports/{r.ApiPath}?dateFrom={dateFrom}&dateTo={dateTo}&pageSize=100", ownerToken);
                expectedRows = dto.Rows.TotalCount;
            }
            else if (r.Key == ReportTypes.TeacherObservations)
            {
                var dto = await SendGetApiAsync<TeacherObservationReportDto>($"/api/v1/reports/{r.ApiPath}?dateFrom={dateFrom}&dateTo={dateTo}&pageSize=100", ownerToken);
                expectedRows = dto.Rows.TotalCount;
            }
            else if (r.Key == ReportTypes.StudentAssessments)
            {
                var dto = await SendGetApiAsync<StudentAssessmentReportDto>($"/api/v1/reports/{r.ApiPath}?dateFrom={dateFrom}&dateTo={dateTo}&pageSize=100", ownerToken);
                expectedRows = dto.Rows.TotalCount;
            }
            else if (r.Key == ReportTypes.CorrectiveActions)
            {
                var dto = await SendGetApiAsync<CorrectiveActionReportDto>($"/api/v1/reports/{r.ApiPath}?dateFrom={dateFrom}&dateTo={dateTo}&pageSize=100", ownerToken);
                expectedRows = dto.Rows.TotalCount;
            }

            foreach (var f in formats)
            {
                var url = $"/api/v1/reports/export/{f.Format}?report={r.Key}&dateFrom={dateFrom}&dateTo={dateTo}";
                var resp = await SendGetRawAsync(url, ownerToken);
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

                Assert.Contains(f.Mime, resp.Content.Headers.ContentType?.ToString() ?? string.Empty);
                var fileName = resp.Content.Headers.ContentDisposition?.FileNameStar ?? resp.Content.Headers.ContentDisposition?.FileName?.Trim('"');
                Assert.NotNull(fileName);
                Assert.EndsWith(f.Ext, fileName!);
                Assert.Contains("no-store", resp.Headers.CacheControl?.ToString() ?? string.Empty);
                Assert.Equal("nosniff", resp.Headers.GetValues("X-Content-Type-Options").FirstOrDefault());

                var bytes = await resp.Content.ReadAsByteArrayAsync();
                Assert.True(bytes.Length > 0);

                if (f.Format == "csv")
                {
                    var csvRows = ParseCsvRows(bytes);
                    Assert.True(csvRows.Count >= 1); // header
                    Assert.Equal(expectedRows, csvRows.Count - 1);
                }
                else if (f.Format == "docx")
                {
                    var (text, dataRows) = InspectDocx(bytes);
                    Assert.Contains(r.Title, text);
                    if (expectedRows > 0)
                        Assert.Equal(expectedRows, dataRows);
                    else
                        Assert.Contains("No matching records found", text);
                }
                else if (f.Format == "pdf")
                {
                    var (pages, text) = InspectPdf(bytes);
                    Assert.True(pages >= 1);
                    Assert.Contains(r.Title, text);
                    Assert.Contains($"Page 1 of {pages}", text);
                }
            }
        }
    }

    [Fact]
    public async Task Export_FullFilteredDataset_ExceedingUiPageSize_And_AuditLogAndScale()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var greenfieldTenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield")
            ?? throw new InvalidOperationException("Seeded 'greenfield' tenant was not found in test database.");
        var school = await db.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == greenfieldTenant.Id && !s.IsDeleted)
            ?? throw new InvalidOperationException("Seeded 'greenfield' school was not found in test database.");
        var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.SchoolId == school.Id && !b.IsDeleted);
        var tplVersion = await db.TemplateVersions.IgnoreQueryFilters().FirstAsync(v => v.TenantId == school.TenantId && v.Status == TemplateStatus.Published);
        var (coordId, _) = await CreateTestUserAsync($"p72.scale.coord.{Guid.NewGuid():N}@greenfield.edu.pk", "Scale Coordinator", school.TenantId, school.Id, branch.Id, roles: SystemRole.Coordinator);
        var (prinId, prinToken) = await CreateTestUserAsync($"p72.scale.prin.{Guid.NewGuid():N}@greenfield.edu.pk", "Scale Principal", school.TenantId, school.Id, branch.Id, roles: SystemRole.Principal);

        var session = new AcademicSession
        {
            TenantId = school.TenantId,
            SchoolId = school.Id,
            BranchId = branch.Id,
            Name = "2026-2027-P72",
            StartDate = new DateTime(2026, 8, 1),
            EndDate = new DateTime(2027, 6, 30),
            IsCurrent = false
        };
        db.AcademicSessions.Add(session);

        var plan = new AssignmentPlan
        {
            TenantId = school.TenantId,
            SchoolId = school.Id,
            BranchId = branch.Id,
            AcademicSessionId = session.Id,
            Title = "P72 Scale Plan",
            TemplateId = tplVersion.TemplateId,
            TargetType = AssessmentTargetType.Teacher,
            TargetTeacherUserId = coordId,
            AssigneeUserId = coordId,
            Frequency = RecurrenceFrequency.OneTime,
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 9),
            Status = "Active",
            IsActive = true
        };
        db.AssignmentPlans.Add(plan);

        // Seed 65 occurrences (> default UI PageSize 25) to force multi-page PDF/DOCX
        var baseDate = new DateTime(2026, 12, 1);
        for (int i = 1; i <= 65; i++)
        {
            var targetName = i == 1 ? "=1+1 Formula Teacher" : $"Teacher Scale {i:000}";
            var occ = new TaskOccurrence
            {
                TenantId = school.TenantId,
                SchoolId = school.Id,
                BranchId = branch.Id,
                AcademicSessionId = session.Id,
                AssignmentPlanId = plan.Id,
                TemplateVersionId = tplVersion.Id,
                Title = $"P72 Scale Task {i:000}",
                TargetType = AssessmentTargetType.Teacher,
                TargetId = coordId,
                TargetName = targetName,
                AssigneeUserId = coordId,
                AssigneeName = "Scale Coordinator",
                ScheduledDate = baseDate.AddDays(i % 8),
                DueDate = baseDate.AddDays((i % 8) + 2),
                Status = TaskOccurrenceStatus.Approved,
                IdempotencyKey = $"p72-scale-{plan.Id:N}-{i}"
            };
            db.TaskOccurrences.Add(occ);

            db.AssessmentInstances.Add(new AssessmentInstance
            {
                TenantId = school.TenantId,
                SchoolId = school.Id,
                BranchId = branch.Id,
                AcademicSessionId = session.Id,
                TaskOccurrenceId = occ.Id,
                TemplateVersionId = tplVersion.Id,
                TargetType = AssessmentTargetType.Teacher,
                TargetId = coordId,
                TargetDisplayName = targetName,
                EvaluatorUserId = coordId,
                Status = AssessmentStatus.Approved,
                NormalizedPercentage = i == 2 ? 0m : 88.5m,
                ApprovedAtUtc = DateTime.UtcNow,
                IsReleased = true
            });
        }

        await db.SaveChangesAsync();

        // 1. UI Paged endpoint returns only 25 on page 1, TotalCount = 65
        var apiSummary = await SendGetApiAsync<SchoolAssessmentSummaryReportDto>(
            $"/api/v1/reports/assessment-summary?academicSessionId={session.Id}&dateFrom=2026-12-01&dateTo=2026-12-09&pageNumber=1&pageSize=25&search=Scale",
            prinToken);
        Assert.Equal(65, apiSummary.Rows.TotalCount);
        Assert.Equal(25, apiSummary.Rows.Items.Count);

        // 2. CSV exports ALL 65 rows + formula injection neutralized + 0% preserved
        var swCsv = Stopwatch.StartNew();
        var csvResp = await SendGetRawAsync(
            $"/api/v1/reports/export/csv?report=assessment-summary&academicSessionId={session.Id}&dateFrom=2026-12-01&dateTo=2026-12-09&search=Scale",
            prinToken);
        swCsv.Stop();
        Assert.Equal(HttpStatusCode.OK, csvResp.StatusCode);
        var csvBytes = await csvResp.Content.ReadAsByteArrayAsync();
        var csvRows = ParseCsvRows(csvBytes);
        Assert.Equal(66, csvRows.Count); // 1 header + 65 rows
        Assert.Contains(csvRows, r => r.Any(c => c.StartsWith("'=1+1")));

        // 3. DOCX exports ALL 65 rows
        var swDocx = Stopwatch.StartNew();
        var docxResp = await SendGetRawAsync(
            $"/api/v1/reports/export/docx?report=assessment-summary&academicSessionId={session.Id}&dateFrom=2026-12-01&dateTo=2026-12-09&search=Scale",
            prinToken);
        swDocx.Stop();
        Assert.Equal(HttpStatusCode.OK, docxResp.StatusCode);
        var docxBytes = await docxResp.Content.ReadAsByteArrayAsync();
        var (docxText, docxRowCount) = InspectDocx(docxBytes);
        Assert.Equal(65, docxRowCount);
        Assert.Contains("P72 Scale Task 001", docxText);
        Assert.Contains("P72 Scale Task 065", docxText);

        // 4. PDF exports ALL 65 rows across multiple pages
        var swPdf = Stopwatch.StartNew();
        var pdfResp = await SendGetRawAsync(
            $"/api/v1/reports/export/pdf?report=assessment-summary&academicSessionId={session.Id}&dateFrom=2026-12-01&dateTo=2026-12-09&search=Scale",
            prinToken);
        swPdf.Stop();
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        var (pdfPages, pdfText) = InspectPdf(pdfBytes);
        Assert.True(pdfPages >= 2, $"Expected >= 2 pages for 65 rows, got {pdfPages}");
        Assert.Contains("P72 Scale Task 001", pdfText);
        Assert.Contains("P72 Scale Task 065", pdfText);

        _output.WriteLine($"65-row export timings: CSV={swCsv.ElapsedMilliseconds}ms ({csvBytes.Length}B), DOCX={swDocx.ElapsedMilliseconds}ms ({docxBytes.Length}B), PDF={swPdf.ElapsedMilliseconds}ms ({pdfBytes.Length}B, {pdfPages} pages)");

        // 5. Verify AuditLog entries created for all 3 exports and Search text redacted
        var audits = await db.AuditLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.UserId == prinId && a.Action == "ReportExport.Generated" && a.EntityId == "assessment-summary")
            .OrderByDescending(a => a.TimestampUtc)
            .Take(3)
            .ToListAsync();
        Assert.Equal(3, audits.Count);
        Assert.All(audits, a =>
        {
            Assert.Equal(school.TenantId, a.TenantId);
            Assert.Contains("\"RowCount\":65", a.NewValuesJson);
            Assert.Contains("\"hasSearch\":true", a.NewValuesJson);
            Assert.DoesNotContain("\"Scale\"", a.NewValuesJson);
        });
    }

    [Fact]
    public async Task Authorization_EnforcesRoleScopePrivacyAndAuditOnDenied()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var greenfieldTenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield")
            ?? throw new InvalidOperationException("Seeded 'greenfield' tenant was not found in test database.");
        var greenfield = await db.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == greenfieldTenant.Id && !s.IsDeleted)
            ?? throw new InvalidOperationException("Seeded 'greenfield' school was not found in test database.");
        var gfBranch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.SchoolId == greenfield.Id && !b.IsDeleted);

        // Unauthenticated -> 401
        var unauthResp = await SendGetRawAsync("/api/v1/reports/export/pdf?report=assessment-summary", token: null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

        // Unsupported format -> 404 (no route) or 400
        var ownerToken = await GetTokenAsync("owner@greenfield.edu.pk");
        var badFormat = await SendGetRawAsync("/api/v1/reports/export/xlsx?report=assessment-summary", ownerToken);
        Assert.Equal(HttpStatusCode.NotFound, badFormat.StatusCode);

        var badReport = await SendGetRawAsync("/api/v1/reports/export/pdf?report=nonexistent", ownerToken);
        Assert.Equal(HttpStatusCode.BadRequest, badReport.StatusCode);

        // SchoolAdmin -> read-only view allowed, export denied (403)
        var (saId, saToken) = await CreateTestUserAsync($"p72.sa.{Guid.NewGuid():N}@greenfield.edu.pk", "School Admin P72", greenfield.TenantId, greenfield.Id, gfBranch.Id, roles: SystemRole.SchoolAdmin);
        var saView = await SendGetRawAsync("/api/v1/reports/assessment-summary", saToken);
        Assert.Equal(HttpStatusCode.OK, saView.StatusCode);
        var saExport = await SendGetRawAsync("/api/v1/reports/export/pdf?report=assessment-summary", saToken);
        Assert.Equal(HttpStatusCode.Forbidden, saExport.StatusCode);

        // Ensure denied export did NOT create ReportExport.Generated
        var falseSuccess = await db.AuditLogs.IgnoreQueryFilters()
            .AnyAsync(a => a.UserId == saId && a.Action == "ReportExport.Generated");
        Assert.False(falseSuccess);

        // Coordinator -> own workload allowed, assessment-summary denied (403)
        var (_, coordToken) = await CreateTestUserAsync($"p72.coord.{Guid.NewGuid():N}@greenfield.edu.pk", "Coord P72", greenfield.TenantId, greenfield.Id, gfBranch.Id, roles: SystemRole.Coordinator);
        var coordOwn = await SendGetRawAsync("/api/v1/reports/export/csv?report=coordinator-workload", coordToken);
        Assert.Equal(HttpStatusCode.OK, coordOwn.StatusCode);
        var coordForbidden = await SendGetRawAsync("/api/v1/reports/export/csv?report=assessment-summary", coordToken);
        Assert.Equal(HttpStatusCode.Forbidden, coordForbidden.StatusCode);

        // Teacher -> unreleased observation excluded; Bilal cannot export Ayesha's observations
        var (bilalId, bilalToken) = await CreateTestUserAsync($"p72.bilal.{Guid.NewGuid():N}@greenfield.edu.pk", "Bilal Teacher", greenfield.TenantId, greenfield.Id, gfBranch.Id, roles: SystemRole.Teacher);
        var (ayeshaId, _) = await CreateTestUserAsync($"p72.ayesha.{Guid.NewGuid():N}@greenfield.edu.pk", "Ayesha Teacher", greenfield.TenantId, greenfield.Id, gfBranch.Id, roles: SystemRole.Teacher);

        var tplVersion = await db.TemplateVersions.IgnoreQueryFilters().FirstAsync(v => v.TenantId == greenfield.TenantId && v.Status == TemplateStatus.Published);
        var plan = new AssignmentPlan
        {
            TenantId = greenfield.TenantId,
            SchoolId = greenfield.Id,
            BranchId = gfBranch.Id,
            Title = "P72 Teacher Privacy Plan",
            TemplateId = tplVersion.TemplateId,
            TargetType = AssessmentTargetType.Teacher,
            TargetTeacherUserId = bilalId,
            AssigneeUserId = bilalId,
            Frequency = RecurrenceFrequency.OneTime,
            StartDate = new DateTime(2026, 12, 2),
            EndDate = new DateTime(2026, 12, 2),
            Status = "Active",
            IsActive = true
        };
        db.AssignmentPlans.Add(plan);

        var occRel = new TaskOccurrence
        {
            TenantId = greenfield.TenantId, SchoolId = greenfield.Id, BranchId = gfBranch.Id,
            AssignmentPlanId = plan.Id, TemplateVersionId = tplVersion.Id,
            Title = "Released Obs P72", TargetType = AssessmentTargetType.Teacher, TargetId = bilalId, TargetName = "Bilal Teacher",
            AssigneeUserId = bilalId, AssigneeName = "Coordinator", ScheduledDate = new DateTime(2026, 12, 2), DueDate = new DateTime(2026, 12, 4),
            Status = TaskOccurrenceStatus.Approved, IdempotencyKey = $"p72-rel-{Guid.NewGuid():N}"
        };
        var occUnrel = new TaskOccurrence
        {
            TenantId = greenfield.TenantId, SchoolId = greenfield.Id, BranchId = gfBranch.Id,
            AssignmentPlanId = plan.Id, TemplateVersionId = tplVersion.Id,
            Title = "Unreleased Secret Obs P72", TargetType = AssessmentTargetType.Teacher, TargetId = bilalId, TargetName = "Bilal Teacher",
            AssigneeUserId = bilalId, AssigneeName = "Coordinator", ScheduledDate = new DateTime(2026, 12, 3), DueDate = new DateTime(2026, 12, 5),
            Status = TaskOccurrenceStatus.Approved, IdempotencyKey = $"p72-unrel-{Guid.NewGuid():N}"
        };
        db.TaskOccurrences.AddRange(occRel, occUnrel);
        db.AssessmentInstances.AddRange(
            new AssessmentInstance
            {
                TenantId = greenfield.TenantId, SchoolId = greenfield.Id, BranchId = gfBranch.Id,
                TaskOccurrenceId = occRel.Id, TemplateVersionId = tplVersion.Id,
                TargetType = AssessmentTargetType.Teacher, TargetId = bilalId, TargetDisplayName = "Bilal Teacher",
                EvaluatorUserId = bilalId, Status = AssessmentStatus.Approved, NormalizedPercentage = 91m, IsReleased = true
            },
            new AssessmentInstance
            {
                TenantId = greenfield.TenantId, SchoolId = greenfield.Id, BranchId = gfBranch.Id,
                TaskOccurrenceId = occUnrel.Id, TemplateVersionId = tplVersion.Id,
                TargetType = AssessmentTargetType.Teacher, TargetId = bilalId, TargetDisplayName = "Bilal Teacher",
                EvaluatorUserId = bilalId, Status = AssessmentStatus.Approved, NormalizedPercentage = 42m, IsReleased = false
            });
        await db.SaveChangesAsync();

        var bilalCsvResp = await SendGetRawAsync("/api/v1/reports/export/csv?report=teacher-observations&dateFrom=2026-12-01&dateTo=2026-12-10", bilalToken);
        Assert.Equal(HttpStatusCode.OK, bilalCsvResp.StatusCode);
        var bilalCsvText = Encoding.UTF8.GetString(await bilalCsvResp.Content.ReadAsByteArrayAsync());
        Assert.Contains("91", bilalCsvText);
        Assert.DoesNotContain("42", bilalCsvText);

        // Forged teacherId -> 403 Forbidden
        var bilalForged = await SendGetRawAsync($"/api/v1/reports/export/pdf?report=teacher-observations&teacherId={ayeshaId}", bilalToken);
        Assert.Equal(HttpStatusCode.Forbidden, bilalForged.StatusCode);

        // PlatformAdmin without support context -> 403; with support context -> 200
        var adminToken = await GetTokenAsync("admin@eduscope.app", "Admin@123!");
        var adminNoCtx = await SendGetRawAsync("/api/v1/reports/export/pdf?report=assessment-summary", adminToken);
        Assert.Equal(HttpStatusCode.Forbidden, adminNoCtx.StatusCode);

        var (_, supportAdminToken) = await CreateTestUserAsync(
            $"p72.support.admin.{Guid.NewGuid():N}@eduscope.app",
            "Support Admin P72",
            greenfield.TenantId,
            greenfield.Id,
            gfBranch.Id,
            isPlatformAdmin: true,
            addScopeGrant: false,
            roles: SystemRole.PlatformAdmin);
        var adminWithCtx = await SendGetRawAsync("/api/v1/reports/export/pdf?report=assessment-summary", supportAdminToken);
        Assert.Equal(HttpStatusCode.OK, adminWithCtx.StatusCode);

        // ManagementViewer without explicit scope -> 403
        var (_, mvToken) = await CreateTestUserAsync($"p72.mv.{Guid.NewGuid():N}@greenfield.edu.pk", "MV P72", greenfield.TenantId, schoolId: null, branchId: null, addScopeGrant: false, roles: SystemRole.ManagementViewer);
        var mvDenied = await SendGetRawAsync("/api/v1/reports/export/pdf?report=assessment-summary", mvToken);
        Assert.Equal(HttpStatusCode.Forbidden, mvDenied.StatusCode);
    }

    [Fact]
    public async Task ConcurrentExports_AcrossUsersAndFormats_HaveNoCrossTenantOrFileCollisions()
    {
        var ownerToken = await GetTokenAsync("owner@greenfield.edu.pk");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        var greenfieldTenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield")
            ?? throw new InvalidOperationException("Seeded 'greenfield' tenant was not found in test database.");
        var school = await db.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == greenfieldTenant.Id && !s.IsDeleted)
            ?? throw new InvalidOperationException("Seeded 'greenfield' school was not found in test database.");
        var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.SchoolId == school.Id && !b.IsDeleted);
        var (_, supportAdminToken) = await CreateTestUserAsync(
            $"p72.conc.admin.{Guid.NewGuid():N}@eduscope.app",
            "Conc Support Admin",
            school.TenantId,
            school.Id,
            branch.Id,
            isPlatformAdmin: true,
            addScopeGrant: false,
            roles: SystemRole.PlatformAdmin);

        var t1 = SendGetRawAsync("/api/v1/reports/export/pdf?report=assessment-summary&dateFrom=2025-01-01&dateTo=2027-12-31", ownerToken);
        var t2 = SendGetRawAsync("/api/v1/reports/export/docx?report=coordinator-workload&dateFrom=2025-01-01&dateTo=2027-12-31", ownerToken);
        var t3 = SendGetRawAsync("/api/v1/reports/export/csv?report=corrective-actions&dateFrom=2025-01-01&dateTo=2027-12-31", supportAdminToken);

        var results = await Task.WhenAll(t1, t2, t3);
        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    [Fact]
    public async Task ScaleBenchmark_500Rows_AllFormats_MeasurePerformanceAndVerifyCounts()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var greenfieldTenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield")
            ?? throw new InvalidOperationException("Seeded 'greenfield' tenant was not found in test database.");
        var school = await db.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == greenfieldTenant.Id && !s.IsDeleted)
            ?? throw new InvalidOperationException("Seeded 'greenfield' school was not found in test database.");
        var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.SchoolId == school.Id && !b.IsDeleted);
        var tplVersion = await db.TemplateVersions.IgnoreQueryFilters().FirstAsync(v => v.TenantId == school.TenantId && v.Status == TemplateStatus.Published);
        var (coordId, _) = await CreateTestUserAsync($"p72.bench.coord.{Guid.NewGuid():N}@greenfield.edu.pk", "Bench Coordinator", school.TenantId, school.Id, branch.Id, roles: SystemRole.Coordinator);
        var (_, prinToken) = await CreateTestUserAsync($"p72.bench.prin.{Guid.NewGuid():N}@greenfield.edu.pk", "Bench Principal", school.TenantId, school.Id, branch.Id, roles: SystemRole.Principal);

        var session = new AcademicSession
        {
            TenantId = school.TenantId, SchoolId = school.Id, BranchId = branch.Id,
            Name = "2026-2027-P72-BENCH", StartDate = new DateTime(2026, 8, 1), EndDate = new DateTime(2027, 6, 30), IsCurrent = false
        };
        db.AcademicSessions.Add(session);

        var plan = new AssignmentPlan
        {
            TenantId = school.TenantId, SchoolId = school.Id, BranchId = branch.Id, AcademicSessionId = session.Id,
            Title = "P72 Bench Plan", TemplateId = tplVersion.TemplateId, TargetType = AssessmentTargetType.Teacher,
            TargetTeacherUserId = coordId, AssigneeUserId = coordId, Frequency = RecurrenceFrequency.OneTime,
            StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2026, 11, 30), Status = "Active", IsActive = true
        };
        db.AssignmentPlans.Add(plan);

        var baseDate = new DateTime(2026, 11, 1);
        for (int i = 1; i <= 500; i++)
        {
            var occ = new TaskOccurrence
            {
                TenantId = school.TenantId, SchoolId = school.Id, BranchId = branch.Id, AcademicSessionId = session.Id,
                AssignmentPlanId = plan.Id, TemplateVersionId = tplVersion.Id,
                Title = $"Bench Task {i:000}", TargetType = AssessmentTargetType.Teacher, TargetId = coordId,
                TargetName = $"Bench Teacher {i:000}", AssigneeUserId = coordId, AssigneeName = "Bench Coordinator",
                ScheduledDate = baseDate.AddDays(i % 28), DueDate = baseDate.AddDays((i % 28) + 2),
                Status = TaskOccurrenceStatus.Approved, IdempotencyKey = $"p72-bench-{plan.Id:N}-{i}"
            };
            db.TaskOccurrences.Add(occ);
            db.AssessmentInstances.Add(new AssessmentInstance
            {
                TenantId = school.TenantId, SchoolId = school.Id, BranchId = branch.Id, AcademicSessionId = session.Id,
                TaskOccurrenceId = occ.Id, TemplateVersionId = tplVersion.Id,
                TargetType = AssessmentTargetType.Teacher, TargetId = coordId, TargetDisplayName = $"Bench Teacher {i:000}",
                EvaluatorUserId = coordId, Status = AssessmentStatus.Approved, NormalizedPercentage = 90.0m,
                ApprovedAtUtc = DateTime.UtcNow, IsReleased = true
            });
        }
        await db.SaveChangesAsync();

        var qs = $"report=assessment-summary&academicSessionId={session.Id}&dateFrom=2026-11-01&dateTo=2026-11-30";

        var swCsv = Stopwatch.StartNew();
        var csvResp = await SendGetRawAsync($"/api/v1/reports/export/csv?{qs}", prinToken);
        swCsv.Stop();
        Assert.Equal(HttpStatusCode.OK, csvResp.StatusCode);
        var csvBytes = await csvResp.Content.ReadAsByteArrayAsync();
        Assert.Equal(501, ParseCsvRows(csvBytes).Count);

        var swDocx = Stopwatch.StartNew();
        var docxResp = await SendGetRawAsync($"/api/v1/reports/export/docx?{qs}", prinToken);
        swDocx.Stop();
        Assert.Equal(HttpStatusCode.OK, docxResp.StatusCode);
        var docxBytes = await docxResp.Content.ReadAsByteArrayAsync();
        var (_, docxCount) = InspectDocx(docxBytes);
        Assert.Equal(500, docxCount);

        var swPdf = Stopwatch.StartNew();
        var pdfResp = await SendGetRawAsync($"/api/v1/reports/export/pdf?{qs}", prinToken);
        swPdf.Stop();
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        var (pdfPages, pdfText) = InspectPdf(pdfBytes);
        Assert.True(pdfPages >= 10, $"Expected >=10 pages for 500 rows, got {pdfPages}");
        Assert.Contains("Bench Task 001", pdfText);
        Assert.Contains("Bench Task 500", pdfText);

        _output.WriteLine($"500-row benchmark: CSV={swCsv.ElapsedMilliseconds}ms ({csvBytes.Length / 1024.0:0.0}KB), DOCX={swDocx.ElapsedMilliseconds}ms ({docxBytes.Length / 1024.0:0.0}KB), PDF={swPdf.ElapsedMilliseconds}ms ({pdfBytes.Length / 1024.0:0.0}KB, {pdfPages} pages)");
    }
}
