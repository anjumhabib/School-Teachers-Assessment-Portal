using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Quality;
using EduScope.Contracts.Storage;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.TeacherForms;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Storage;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase82EvidenceStorageIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    private static readonly byte[] ValidPdf = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\n%%EOF\n");
    private static readonly byte[] ValidPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    public Phase82EvidenceStorageIntegrationTests(EduScopeApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> GetTokenAsync(string email, string password = "Password123!")
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    private async Task<HttpResponseMessage> UploadFileAsync(
        string token,
        string fileName,
        string contentType,
        byte[] content)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/attachments/upload");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(content);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        req.Content = form;
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> GetWithTokenAsync(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    [Fact]
    public async Task Upload_ValidAndInvalidFiles_EnforcesValidationAndConcurrentSafety()
    {
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");

        // 1. Valid PDF upload with traversal filename gets sanitized & stored under server key
        var okResp = await UploadFileAsync(coordToken, "../../unsafe/report.pdf", "application/pdf", ValidPdf);
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        var okBody = await okResp.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>();
        Assert.NotNull(okBody?.Data);
        Assert.Equal("report.pdf", okBody!.Data!.FileName);
        Assert.Equal("application/pdf", okBody.Data.ContentType);

        // 2. Empty file rejected
        var emptyResp = await UploadFileAsync(coordToken, "empty.pdf", "application/pdf", []);
        Assert.Equal(HttpStatusCode.BadRequest, emptyResp.StatusCode);

        // 3. Disallowed extension rejected
        var exeResp = await UploadFileAsync(coordToken, "malware.exe", "application/octet-stream", [0x4D, 0x5A, 0x90, 0x00]);
        Assert.Equal(HttpStatusCode.BadRequest, exeResp.StatusCode);

        // 4. MIME mismatch rejected (.png with application/pdf)
        var mimeMismatchResp = await UploadFileAsync(coordToken, "photo.png", "application/pdf", ValidPng);
        Assert.Equal(HttpStatusCode.BadRequest, mimeMismatchResp.StatusCode);

        // 5. Signature mismatch rejected (.png with MZ bytes)
        var sigMismatchResp = await UploadFileAsync(coordToken, "fake.png", "image/png", [0x4D, 0x5A, 0x90, 0x00, 0x01, 0x02, 0x03, 0x04]);
        Assert.Equal(HttpStatusCode.BadRequest, sigMismatchResp.StatusCode);

        // 6. Concurrent uploads with identical filename produce distinct FileIds without collision
        var tasks = Enumerable.Range(0, 5)
            .Select(_ => UploadFileAsync(coordToken, "duplicate.pdf", "application/pdf", ValidPdf));
        var responses = await Task.WhenAll(tasks);
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var uploadedIds = new HashSet<Guid>();
        foreach (var r in responses)
        {
            var dto = await r.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>();
            Assert.True(uploadedIds.Add(dto!.Data!.FileId));
        }
        Assert.Equal(5, uploadedIds.Count);
    }

    [Fact]
    public async Task Download_EnforcesSafeHeaders_CrossTenantDenial_AndAuditLogging()
    {
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var otherTenantToken = await GetTokenAsync("coordinator@beacon.edu.pk");
        var teacherToken = await GetTokenAsync("ayesha@greenfield.edu.pk");

        var uploadResp = await UploadFileAsync(coordToken, "evidence.png", "image/png", ValidPng);
        uploadResp.EnsureSuccessStatusCode();
        var fileId = (await uploadResp.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>())!.Data!.FileId;

        // Uploader can download with safe security headers
        var dlResp = await GetWithTokenAsync($"/api/v1/attachments/{fileId}", coordToken);
        Assert.Equal(HttpStatusCode.OK, dlResp.StatusCode);
        Assert.Equal("nosniff", dlResp.Headers.GetValues("X-Content-Type-Options").FirstOrDefault());
        Assert.Contains("no-store", dlResp.Headers.CacheControl?.ToString() ?? string.Empty);
        Assert.Equal("default-src 'none'; sandbox", dlResp.Headers.GetValues("Content-Security-Policy").FirstOrDefault());
        Assert.Equal("attachment", dlResp.Content.Headers.ContentDisposition?.DispositionType);

        // Cross-tenant user gets 404 (never reveals existence)
        var crossTenantResp = await GetWithTokenAsync($"/api/v1/attachments/{fileId}", otherTenantToken);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantResp.StatusCode);

        // Unrelated same-tenant teacher cannot download another user's unlinked upload
        var unrelatedTeacherResp = await GetWithTokenAsync($"/api/v1/attachments/{fileId}", teacherToken);
        Assert.Equal(HttpStatusCode.NotFound, unrelatedTeacherResp.StatusCode);

        // Verify AuditLog recorded Upload and Download without physical path or raw bytes
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        var logs = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.EntityId == fileId.ToString())
            .ToListAsync();

        Assert.Contains(logs, l => l.Action == "EvidenceFile.Uploaded");
        Assert.Contains(logs, l => l.Action == "EvidenceFile.Downloaded");
        Assert.All(logs, l =>
        {
            Assert.DoesNotContain("App_Data", l.NewValuesJson ?? string.Empty);
            Assert.DoesNotContain("%PDF", l.NewValuesJson ?? string.Empty);
        });
    }

    [Fact]
    public async Task UnreleasedObservationEvidence_HiddenFromObservedTeacherUntilReleased()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var ayeshaToken = await GetTokenAsync("ayesha@greenfield.edu.pk");

        // Upload evidence as coordinator
        var upResp = await UploadFileAsync(coordToken, "observation_clip.pdf", "application/pdf", ValidPdf);
        upResp.EnsureSuccessStatusCode();
        var fileId = (await upResp.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>())!.Data!.FileId;

        Guid instanceId = Guid.Empty;
        Guid occurrenceId = Guid.Empty;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var coordUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            var tenantId = coordUser.CurrentTenantId!.Value;
            var schoolId = coordUser.CurrentSchoolId!.Value;
            var branchId = coordUser.CurrentBranchId!.Value;
            var ayesha = await db.DomainUsers.IgnoreQueryFilters().FirstAsync(u => u.Email == "ayesha@greenfield.edu.pk");
            var templateVersion = await db.TemplateVersions.IgnoreQueryFilters()
                .Include(v => v.Criteria)
                .FirstAsync(v => v.TenantId == tenantId && v.Status == TemplateStatus.Published &&
                                 v.Criteria.Any(c => c.ScoringMode != CriterionScoringMode.NoneGroup));
            var crit = templateVersion.Criteria.First(c => c.ScoringMode != CriterionScoringMode.NoneGroup);

            var occ = new TaskOccurrence
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                TemplateVersionId = templateVersion.Id,
                AssigneeUserId = coordUser.Id,
                TargetType = AssessmentTargetType.Teacher,
                TargetId = ayesha.Id,
                TargetName = ayesha.FullName,
                ScheduledDate = DateTime.UtcNow.Date,
                DueDate = DateTime.UtcNow.Date.AddDays(2),
                Status = TaskOccurrenceStatus.Scheduled,
                Title = "TSK-802 Obs Evidence Test",
                IdempotencyKey = Guid.NewGuid().ToString("N")
            };
            db.TaskOccurrences.Add(occ);

            var inst = new AssessmentInstance
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                TaskOccurrenceId = occ.Id,
                TemplateVersionId = templateVersion.Id,
                EvaluatorUserId = coordUser.Id,
                TargetType = AssessmentTargetType.Teacher,
                TargetId = ayesha.Id,
                Status = AssessmentStatus.Approved,
                IsReleased = false
            };
            db.AssessmentInstances.Add(inst);
            db.AssessmentResponses.Add(new AssessmentResponse
            {
                TenantId = tenantId,
                AssessmentInstanceId = inst.Id,
                CriterionId = crit.Id,
                NumericScore = 4,
                AttachmentFileId = fileId,
                AttachmentFileName = "observation_clip.pdf"
            });
            await db.SaveChangesAsync();
            instanceId = inst.Id;
            occurrenceId = occ.Id;
        }

        try
        {
            // Before release: Principal & Coordinator can download, observed Teacher (Ayesha) is denied (404)
            Assert.Equal(HttpStatusCode.OK, (await GetWithTokenAsync($"/api/v1/attachments/{fileId}", principalToken)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await GetWithTokenAsync($"/api/v1/attachments/{fileId}", coordToken)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await GetWithTokenAsync($"/api/v1/attachments/{fileId}", ayeshaToken)).StatusCode);

            // Release observation
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(i => i.Id == instanceId);
                inst.IsReleased = true;
                inst.ReleasedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }

            // After release: Ayesha can now download her released observation evidence
            Assert.Equal(HttpStatusCode.OK, (await GetWithTokenAsync($"/api/v1/attachments/{fileId}", ayeshaToken)).StatusCode);

            // Linked to Approved assessment -> Delete must be forbidden (403)
            using var delReq = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/attachments/{fileId}");
            delReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordToken);
            var delResp = await _client.SendAsync(delReq);
            Assert.Equal(HttpStatusCode.Forbidden, delResp.StatusCode);
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var responses = await db.AssessmentResponses.IgnoreQueryFilters()
                .Where(r => r.AssessmentInstanceId == instanceId)
                .ToListAsync();
            if (responses.Count > 0) db.AssessmentResponses.RemoveRange(responses);
            var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.Id == instanceId);
            if (inst != null) db.AssessmentInstances.Remove(inst);
            var occ = await db.TaskOccurrences.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.Id == occurrenceId);
            if (occ != null) db.TaskOccurrences.Remove(occ);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task TransferredCoordinator_LosesAccessToPreviousSchoolEvidence()
    {
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var upResp = await UploadFileAsync(coordToken, "branch_evidence.pdf", "application/pdf", ValidPdf);
        upResp.EnsureSuccessStatusCode();
        var fileId = (await upResp.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>())!.Data!.FileId;

        Guid originalBranchId;
        Guid otherBranchId;
        Guid coordUserId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var appUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            coordUserId = appUser.Id;
            originalBranchId = appUser.CurrentBranchId!.Value;

            var branches = await db.Branches.IgnoreQueryFilters().Where(b => b.TenantId == appUser.CurrentTenantId).ToListAsync();
            var secondBranch = branches.FirstOrDefault(b => b.Id != originalBranchId);
            if (secondBranch == null)
            {
                secondBranch = new Domain.Entities.Tenancy.Branch
                {
                    TenantId = appUser.CurrentTenantId!.Value,
                    SchoolId = appUser.CurrentSchoolId!.Value,
                    Name = "Temp Transfer Branch",
                    Code = "TTB",
                    IsActive = true
                };
                db.Branches.Add(secondBranch);
                await db.SaveChangesAsync();
            }
            otherBranchId = secondBranch.Id;

            // Transfer Sana to another branch
            appUser.CurrentBranchId = otherBranchId;
            await db.SaveChangesAsync();
        }

        try
        {
            // Fresh token reflects transferred branch; old evidence URL must now return 404
            var transferredToken = await GetTokenAsync("sana@greenfield.edu.pk");
            var dlAfterTransfer = await GetWithTokenAsync($"/api/v1/attachments/{fileId}", transferredToken);
            Assert.Equal(HttpStatusCode.NotFound, dlAfterTransfer.StatusCode);
        }
        finally
        {
            // Restore Sana's original branch so subsequent tests are unaffected
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var appUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == coordUserId);
            appUser.CurrentBranchId = originalBranchId;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task OrphanCleanup_RemovesOnlyUnlinkedExpiredUploads()
    {
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var upResp = await UploadFileAsync(coordToken, "orphan.pdf", "application/pdf", ValidPdf);
        upResp.EnsureSuccessStatusCode();
        var orphanId = (await upResp.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>())!.Data!.FileId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var entity = await db.FileAttachments.IgnoreQueryFilters().FirstAsync(f => f.Id == orphanId);
            entity.CreatedAtUtc = DateTime.UtcNow.AddDays(-2);
            await db.SaveChangesAsync();

            var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
            var cleaned = await storage.CleanupOrphanedFilesAsync(TimeSpan.FromHours(24));
            Assert.True(cleaned >= 1);

            var reloaded = await db.FileAttachments.IgnoreQueryFilters().AsNoTracking().FirstAsync(f => f.Id == orphanId);
            Assert.True(reloaded.IsDeleted);
        }
    }

    [Fact]
    public async Task AttachmentOwnershipAndParentLinking_EnforcesInvariantsAcrossModules()
    {
        var sanaToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var farahToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var otherTenantToken = await GetTokenAsync("coordinator@beacon.edu.pk");
        var ayeshaToken = await GetTokenAsync("ayesha@greenfield.edu.pk");
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");

        // Sana (User A) uploads an unlinked file
        var upResp = await UploadFileAsync(sanaToken, "ownership_test.pdf", "application/pdf", ValidPdf);
        upResp.EnsureSuccessStatusCode();
        var fileId = (await upResp.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>())!.Data!.FileId;

        Guid occAId = Guid.Empty, instAId = Guid.Empty;
        Guid occBId = Guid.Empty, instBId = Guid.Empty;
        Guid formAId = Guid.Empty;
        Guid critId = Guid.Empty;
        Guid tenantId = Guid.Empty;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var sana = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            var farah = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "farah@greenfield.edu.pk");
            var ayesha = await db.DomainUsers.IgnoreQueryFilters().FirstAsync(u => u.Email == "ayesha@greenfield.edu.pk");
            tenantId = sana.CurrentTenantId!.Value;
            var schoolId = sana.CurrentSchoolId!.Value;
            var branchId = sana.CurrentBranchId!.Value;

            var tv = await db.TemplateVersions.IgnoreQueryFilters()
                .Include(v => v.Criteria)
                .FirstAsync(v => v.TenantId == tenantId && v.Status == TemplateStatus.Published &&
                                 v.Criteria.Any(c => c.ScoringMode != CriterionScoringMode.NoneGroup));
            critId = tv.Criteria.First(c => c.ScoringMode != CriterionScoringMode.NoneGroup).Id;

            var occA = new TaskOccurrence
            {
                TenantId = tenantId, SchoolId = schoolId, BranchId = branchId, TemplateVersionId = tv.Id,
                AssigneeUserId = sana.Id, TargetType = AssessmentTargetType.Teacher, TargetId = ayesha.Id,
                TargetName = ayesha.FullName, ScheduledDate = DateTime.UtcNow.Date, DueDate = DateTime.UtcNow.Date.AddDays(2),
                Status = TaskOccurrenceStatus.Scheduled, Title = "B1 Test Occ A", IdempotencyKey = Guid.NewGuid().ToString("N")
            };
            var occB = new TaskOccurrence
            {
                TenantId = tenantId, SchoolId = schoolId, BranchId = branchId, TemplateVersionId = tv.Id,
                AssigneeUserId = farah.Id, TargetType = AssessmentTargetType.Teacher, TargetId = ayesha.Id,
                TargetName = ayesha.FullName, ScheduledDate = DateTime.UtcNow.Date, DueDate = DateTime.UtcNow.Date.AddDays(2),
                Status = TaskOccurrenceStatus.Scheduled, Title = "B1 Test Occ B", IdempotencyKey = Guid.NewGuid().ToString("N")
            };
            db.TaskOccurrences.AddRange(occA, occB);

            var instA = new AssessmentInstance
            {
                TenantId = tenantId, SchoolId = schoolId, BranchId = branchId, TaskOccurrenceId = occA.Id,
                TemplateVersionId = tv.Id, EvaluatorUserId = sana.Id, TargetType = AssessmentTargetType.Teacher,
                TargetId = ayesha.Id, Status = AssessmentStatus.Draft
            };
            var instB = new AssessmentInstance
            {
                TenantId = tenantId, SchoolId = schoolId, BranchId = branchId, TaskOccurrenceId = occB.Id,
                TemplateVersionId = tv.Id, EvaluatorUserId = farah.Id, TargetType = AssessmentTargetType.Teacher,
                TargetId = ayesha.Id, Status = AssessmentStatus.Draft
            };
            db.AssessmentInstances.AddRange(instA, instB);

            var formA = new Domain.Entities.Quality.TeacherForm
            {
                TenantId = tenantId, SchoolId = schoolId, BranchId = branchId, TemplateVersionId = tv.Id,
                TeacherUserId = ayesha.Id, TeacherName = ayesha.FullName, Title = "B1 Teacher Form A", Status = "Draft"
            };
            db.TeacherForms.Add(formA);

            await db.SaveChangesAsync();
            occAId = occA.Id; instAId = instA.Id;
            occBId = occB.Id; instBId = instB.Id;
            formAId = formA.Id;
        }

        try
        {
            // 1. User B (Farah, same tenant) attempts to link User A's (Sana) unlinked upload -> DENIED
            using (var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{instBId}/draft"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", farahToken);
                req.Content = JsonContent.Create(new SaveAssessmentDraftRequest
                {
                    InstanceId = instBId,
                    Responses = [new SaveResponseInput { CriterionId = critId, NumericScore = 3, AttachmentFileId = fileId }]
                });
                var resp = await _client.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                Assert.True(resp.StatusCode == HttpStatusCode.BadRequest, $"Expected 400, got {(int)resp.StatusCode} ({resp.StatusCode}) for {resp.RequestMessage?.Method} {resp.RequestMessage?.RequestUri}: {body}");
            }

            // Verify SQL state unchanged: ParentEntityId is still null
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var f = await db.FileAttachments.IgnoreQueryFilters().AsNoTracking().FirstAsync(x => x.Id == fileId);
                Assert.Null(f.ParentEntityId);
                Assert.Null(f.ParentEntityType);
            }

            // 2. User A (Sana) links her own upload to Assessment A -> SUCCEEDS
            using (var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{instAId}/draft"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
                req.Content = JsonContent.Create(new SaveAssessmentDraftRequest
                {
                    InstanceId = instAId,
                    Responses = [new SaveResponseInput { CriterionId = critId, NumericScore = 4, AttachmentFileId = fileId }]
                });
                var resp = await _client.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                Assert.True(resp.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)resp.StatusCode} ({resp.StatusCode}): {body}");
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var f = await db.FileAttachments.IgnoreQueryFilters().AsNoTracking().FirstAsync(x => x.Id == fileId);
                Assert.Equal("AssessmentResponse", f.ParentEntityType);
                Assert.Equal(instAId, f.ParentEntityId);
            }

            // 3. Assessment B cannot claim attachment already linked to Assessment A
            using (var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{instBId}/draft"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", farahToken);
                req.Content = JsonContent.Create(new SaveAssessmentDraftRequest
                {
                    InstanceId = instBId,
                    Responses = [new SaveResponseInput { CriterionId = critId, NumericScore = 2, AttachmentFileId = fileId }]
                });
                var resp = await _client.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                Assert.True(resp.StatusCode == HttpStatusCode.BadRequest, $"Expected 400, got {(int)resp.StatusCode} ({resp.StatusCode}) for {resp.RequestMessage?.Method} {resp.RequestMessage?.RequestUri}: {body}");
            }

            // 4. Teacher Form: Ayesha cannot link Sana's file; Ayesha can link her own uploaded file
            using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/teacher-forms/{formAId}/draft"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
                req.Content = JsonContent.Create(new SaveTeacherFormDraftRequest
                {
                    Responses = [new TeacherFormResponseItem { CriterionId = critId, NumericScore = 3, AttachmentFileId = fileId }]
                });
                var resp = await _client.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                Assert.True(resp.StatusCode == HttpStatusCode.BadRequest, $"Expected 400, got {(int)resp.StatusCode} ({resp.StatusCode}) for {resp.RequestMessage?.Method} {resp.RequestMessage?.RequestUri}: {body}");
            }

            var ayeshaUp = await UploadFileAsync(ayeshaToken, "teacher_form_ev.pdf", "application/pdf", ValidPdf);
            ayeshaUp.EnsureSuccessStatusCode();
            var ayeshaFileId = (await ayeshaUp.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>())!.Data!.FileId;

            using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/teacher-forms/{formAId}/draft"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
                req.Content = JsonContent.Create(new SaveTeacherFormDraftRequest
                {
                    Responses = [new TeacherFormResponseItem { CriterionId = critId, NumericScore = 4, AttachmentFileId = ayeshaFileId }]
                });
                var resp = await _client.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                Assert.True(resp.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)resp.StatusCode} ({resp.StatusCode}): {body}");
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var f = await db.FileAttachments.IgnoreQueryFilters().AsNoTracking().FirstAsync(x => x.Id == ayeshaFileId);
                Assert.Equal("TeacherFormResponse", f.ParentEntityType);
                Assert.Equal(formAId, f.ParentEntityId);
            }

            // 5. Cross-tenant user cannot download either file
            Assert.Equal(HttpStatusCode.NotFound, (await GetWithTokenAsync($"/api/v1/attachments/{fileId}", otherTenantToken)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await GetWithTokenAsync($"/api/v1/attachments/{ayeshaFileId}", otherTenantToken)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await GetWithTokenAsync($"/api/v1/attachments/{ayeshaFileId}", principalToken)).StatusCode);
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var resps = await db.AssessmentResponses.IgnoreQueryFilters()
                .Where(r => r.AssessmentInstanceId == instAId || r.AssessmentInstanceId == instBId)
                .ToListAsync();
            if (resps.Count > 0) db.AssessmentResponses.RemoveRange(resps);

            var insts = await db.AssessmentInstances.IgnoreQueryFilters()
                .Where(i => i.Id == instAId || i.Id == instBId)
                .ToListAsync();
            if (insts.Count > 0) db.AssessmentInstances.RemoveRange(insts);

            var occs = await db.TaskOccurrences.IgnoreQueryFilters()
                .Where(o => o.Id == occAId || o.Id == occBId)
                .ToListAsync();
            if (occs.Count > 0) db.TaskOccurrences.RemoveRange(occs);

            var formResps = await db.TeacherFormResponses.IgnoreQueryFilters()
                .Where(r => r.TeacherFormId == formAId)
                .ToListAsync();
            if (formResps.Count > 0) db.TeacherFormResponses.RemoveRange(formResps);

            var form = await db.TeacherForms.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.Id == formAId);
            if (form != null) db.TeacherForms.Remove(form);

            await db.SaveChangesAsync();
        }
    }
}
