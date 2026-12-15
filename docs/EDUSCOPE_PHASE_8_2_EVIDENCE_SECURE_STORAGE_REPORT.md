# EduScope — Phase 8.2 / TSK-802: Evidence Files & Secure Storage Report

- **Task**: `TSK-802` — Evidence Files & Secure Storage
- **Branch**: `feature/phase-8-2-evidence-secure-storage` (from `main` @ `29bdcdf82a0a45a8ea6831872c25db4c79277c23`)
- **Status**: Implemented — **Pending Product Owner Acceptance** (Not merged into `main`)
- **Date**: 2026-12-15

---

## 1. Discovery & Existing-Storage Audit Matrix

| Module | Upload Endpoint (Before) | Download Endpoint (Before) | Physical Storage | DB Metadata | Max Size & Formats (Before) | Existing AuthZ (Before) | Identified Security / Reliability Gaps | Migration Strategy |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Assessment Rubric Responses** (`/tasks/{id}`) | None wired in UI (`<input type="file">` never uploaded) | None in `Tasks`/`Reviews` UI (text label only) | `App_Data/uploads/{TenantId}/{Guid}_{Name}{Ext}` (via API) | `AssessmentResponse.AttachmentFileId`, `AttachmentFileName`, `FileAttachments` | 10 MB; client `Content-Type` allowlist only | `AssessmentExecutionService` did not validate `AttachmentFileId`; `/api/v1/attachments/{id}` checked `TenantId` only | Unwired UI upload/download; tenant-wide IDOR on `/api/v1/attachments/{id}`; no signature/extension check; no `AttachmentFileId` ownership check | Wire `/attachments/upload` & `/attachments/{id}` MVC proxy; validate & link `FileAttachment` in `AssessmentExecutionService`; enforce `ReviewEligibilityHelper.CanReadAssessmentInstance` |
| **Teacher Form Submissions** (`/teacher-forms/{id}`) | `_TeacherFormFillItem.cshtml` posted directly to `/api/v1/attachments/upload` (404 on Web origin) | `TeacherForms/View.cshtml` linked to `/api/v1/attachments/{id}` (404 on Web origin) | `App_Data/uploads/{TenantId}/...` | `TeacherFormResponse.AttachmentFileId`, `AttachmentFileName`, `FileAttachments` | 10 MB; client `Content-Type` only | `TeacherFormService` did not validate `AttachmentFileId`; `/api/v1/attachments/{id}` checked `TenantId` only | Broken Web-origin URLs; no antiforgery; no parent-record authZ; no signature/extension validation | Route upload/download through MVC `AttachmentsController` proxy; validate & link in `TeacherFormService`; enforce teacher/supervisor form authZ |
| **Teacher Observation Evidence** (`/observations/{id}`) | N/A (read-only view of released `AssessmentInstance`) | None (`_TaskCriterionItem.cshtml` rendered plain text only) | `App_Data/uploads/{TenantId}/...` | `AssessmentResponse.AttachmentFileId`, `FileAttachments` | Same | Observation page checked `IsReleased && Approved`; `/api/v1/attachments/{id}` bypassed release gate! | Unreleased observation evidence could be downloaded via `/api/v1/attachments/{id}` by the observed teacher | Enforce `ReviewEligibilityHelper.CanReadAssessmentInstance` (including `IsReleased && Approved`) in `EvidenceAuthorizationHelper` and add download link |
| **Corrective-Action Evidence** (`/corrective-actions/{id}`) | `POST /corrective-actions/{id}/updates` & `/submit` -> `EduScopeApiClient.UploadAttachmentAsync` -> `/api/v1/attachments/upload` | `GET /corrective-actions/{id}/evidence/{fileId}` -> `/api/v1/corrective-actions/{id}/evidence/{fileId}` | `App_Data/uploads/{TenantId}/...` | `CorrectiveActionUpdate.EvidenceFileId`, `CorrectiveActionHistory.EvidenceFileId`, `FileAttachments` | 10 MB; client `Content-Type` only | `GetEvidenceFileAsync` checked `CanViewAction` & action linkage | Upload relied on client `Content-Type`; `/api/v1/attachments/{id}` bypassed `CanViewAction`; missing `nosniff`/`no-store`/CSP headers and download audit | Delegate download to `GetAuthorizedFileAsync` with `AuditLog` & safe headers; enforce extension + MIME + signature validation on upload |

---

## 2. Implementation & Changed Files

### Domain, Contracts & Application
- `src/EduScope.Domain/Entities/Storage/FileAttachment.cs`: Added additive nullable/defaulted columns (`StorageProvider`, `StorageKey`, `Sha256Hash`, `UploadedByUserId`, `ParentEntityType`, `ParentEntityId`).
- `src/EduScope.Contracts/Storage/StorageContracts.cs`: Extended `FileAttachmentDto` with `UploadedByUserId`, `ParentEntityType`, `ParentEntityId`, `Sha256Hash`.
- `src/EduScope.Application/Interfaces/IStorageProvider.cs`: Provider abstraction for local/future cloud storage.
- `src/EduScope.Application/Interfaces/IFileMalwareScanner.cs`: Antivirus scanning hook (`MalwareScanResult`).
- `src/EduScope.Application/Interfaces/IFileStorageService.cs`: Added `GetAuthorizedFileAsync`, `GetAuthorizedMetadataAsync`, `LinkFileToParentAsync`, `DeleteFileAsync`, `CleanupOrphanedFilesAsync`.
- `src/EduScope.Application/Common/Helpers/EvidenceFileValidationPolicy.cs`: Extension allowlist, extension-to-MIME matching, magic-byte signature validation, `.txt` binary-byte check, empty/size limits, filename traversal sanitization, and SHA-256 hashing.

### Infrastructure & Migrations
- `src/EduScope.Infrastructure/Storage/StorageOptions.cs`: Configurable `Storage` section (`Provider`, `LocalRootPath`, `MaxFileSizeBytes`, `MaxFilesPerRequest`, `TenantQuotaBytes`).
- `src/EduScope.Infrastructure/Storage/LocalFileStorageProvider.cs`: Path-traversal-safe local provider with atomic `.tmp` write-and-move and failed-stream cleanup.
- `src/EduScope.Infrastructure/Storage/NoOpFileMalwareScanner.cs`: Honest default hook (`WasScanned = false`, `ScannerName = "None"`).
- `src/EduScope.Infrastructure/Services/EvidenceAuthorizationHelper.cs`: Centralized parent-record read/delete authorization across `AssessmentInstance`, `TeacherForm`, `CorrectiveAction`, and unlinked draft uploads.
- `src/EduScope.Infrastructure/Services/FileStorageService.cs`: Orchestrates validation, quota, malware hook, atomic save, DB rollback cleanup, `AuditLog`, historical `RelativePath` fallback, authorized streaming, delete, and orphan cleanup.
- `src/EduScope.Infrastructure/Services/AssessmentExecutionService.cs`, `TeacherFormService.cs`, `CorrectiveActionService.cs`: Service-layer `AttachmentFileId` validation, authoritative filename resolution, and parent linking.
- `src/EduScope.Infrastructure/Persistence/EduScopeDbContext.cs` & `Migrations/*Phase82EvidenceSecureStorage*`: Additive `FileAttachment` configuration and migration.
- `src/EduScope.Infrastructure/DependencyInjection.cs` & `src/EduScope.Api/appsettings.json`: DI and `Storage` configuration.

### API, Web MVC Proxy & UI
- `src/EduScope.Api/Controllers/v1/AttachmentsController.cs` & `CorrectiveActionsController.cs`: Upload bounds, `GetAuthorizedFileAsync`, metadata/delete endpoints, and safe download headers (`Cache-Control: private, no-store, no-cache, must-revalidate`, `Pragma: no-cache`, `X-Content-Type-Options: nosniff`, `Content-Security-Policy: default-src 'none'; sandbox`, `X-Frame-Options: DENY`).
- `src/EduScope.Web/Controllers/AttachmentsController.cs`, `CorrectiveActionsController.cs`, `IEduScopeApiClient.cs`, `EduScopeApiClient.cs`: MVC proxy for `/attachments/upload`, `/attachments/{id}`, `/tasks/{id}/attachments/{id}`, `/assessments/{id}/attachments/{id}`, `/observations/{id}/attachments/{id}`, `/teacher-forms/{id}/attachments/{id}`, and `DELETE /attachments/{id}`.
- `src/EduScope.Web/Views/Tasks/_TaskCriterionItem.cshtml`, `Tasks/Details.cshtml`, `Reviews/Index.cshtml`, `TeacherForms/_TeacherFormFillItem.cshtml`, `TeacherForms/View.cshtml`, `CorrectiveActions/Details.cshtml`: Upload/download/remove actions, file size & plain-language validation feedback, and 320px–1280px responsiveness.

---

## 3. Accepted Format & Download Policy Matrix

- **Accepted Extensions & Canonical MIME Types**: `.pdf` (`application/pdf`), `.doc` (`application/msword`), `.docx` (`application/vnd.openxmlformats-officedocument.wordprocessingml.document`), `.jpg`/`.jpeg` (`image/jpeg`), `.png` (`image/png`), `.webp` (`image/webp`), `.txt` (`text/plain`).
- **Limits**: `MaxFileSizeBytes = 10 MB` (10,485,760 bytes), `MaxFilesPerRequest = 1` on upload endpoint, `TenantQuotaBytes = 500 MB` default (configurable).
- **Malware Scanning**: Hook `IFileMalwareScanner` is in place; default `NoOpFileMalwareScanner` reports `WasScanned = false` (no AV engine configured).
- **Download Headers**: `Cache-Control: private, no-store, no-cache, must-revalidate`, `Pragma: no-cache`, `X-Content-Type-Options: nosniff`, `Content-Security-Policy: default-src 'none'; sandbox`, `X-Frame-Options: DENY`, `Content-Disposition: attachment` (or `inline` only for safe image/PDF/txt when `?inline=true`).

---

## 4. Historical-File Compatibility, Backup & IIS/Plesk Deployment Guidance

- **Historical Compatibility**: Existing `FileAttachment` rows with `StorageKey = NULL` remain untouched and are served via the canonicalized `App_Data/uploads` `RelativePath` fallback, subject to the new `EvidenceAuthorizationHelper` parent-record checks. No historical files were moved or deleted.
- **Database Migration**: `Phase82EvidenceSecureStorage` is strictly additive (6 nullable/defaulted columns + 2 indexes). Before applying to `EduScopeDb_New` or production, take a full SQL Server backup (`BACKUP DATABASE ... TO DISK = ...`). Rollback if needed: `dotnet ef database update 20261214203414_Phase81NotificationsAndOutbox`.
- **Local & IIS/Plesk Storage Root**: Set `Storage:LocalRootPath` to a dedicated directory **outside** `wwwroot` (e.g., `D:\home\site\eduscope-storage\evidence` on IIS/Plesk or `App_Data/uploads` under `ContentRootPath` in development). Grant `Modify` (Read/Write) NTFS permissions only to the IIS Application Pool identity (`IIS AppPool\<PoolName>`) and `Administrators`, and deny anonymous/static HTTP access.

---

## 5. Build, Automated Test & Browser QA Evidence

- **Clean Debug & Release Builds**: `0 Warnings, 0 Errors`.
- **Unit Tests**: `197 / 197` passed (`+24` new tests in `Phase82EvidenceStorageUnitTests.cs`).
- **SQL Server Integration Tests**: `320 / 320` passed (`+5` new suites in `Phase82EvidenceStorageIntegrationTests.cs`, plus updated `Phase554PrincipalReviewIntegrationTests.cs` to upload a real attachment).
- **Original Failures & Corrections**:
  1. `Phase554PrincipalReviewIntegrationTests` used a synthetic `Guid.NewGuid()` for `AttachmentFileId`, which our new service-layer validation rightly rejected (`400 BadRequest`); updated the test to upload a real JPEG via `/api/v1/attachments/upload`.
  2. `Phase82EvidenceStorageIntegrationTests` initially queried `db.Schools.FirstAsync` instead of `coordUser.CurrentSchoolId`, causing a cross-test `AssessmentInstance` school mismatch in `Phase63CorrectiveActionsIntegrationTests`; fixed to use `coordUser.CurrentSchoolId`/`CurrentBranchId` and clean up test entities.
- **4-Role Browser QA (`320px` & `1280px`)**: `12 / 12` checks passed across `Coordinator`, `Principal`, `SeniorCoordinator`, and `Teacher` with zero horizontal overflow against a disposable `EduScope_IT_TSK802_QA` database (dropped after QA).
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` verified `ONLINE` and untouched.

---

## 6. Visual Studio 2026 F5 Manual Testing Instructions

1. Ensure `EduScope.slnLaunch` starts both `EduScope.Api` and `EduScope.Web` (F5).
2. Sign in as **Coordinator** (`sana@greenfield.edu.pk` / `Password123!`), open `/tasks`, and open an assessment containing an **Evidence Upload** criterion (or `/corrective-actions/{id}`):
   - Try uploading an empty file or `.exe` / `.html` file -> verify plain-language rejection message.
   - Upload a valid `.pdf` or `.png` -> verify filename, size, and **Download** / **Remove** buttons appear; save draft and submit.
3. Sign in as **Principal** (`nadia@greenfield.edu.pk`), open `/reviews` drawer for that assessment -> verify **Download Evidence** link downloads the file with `X-Content-Type-Options: nosniff`.
4. Sign in as **Teacher** (`ayesha@greenfield.edu.pk`):
   - Before observation release, verify `/api/v1/attachments/{fileId}` or `/attachments/{fileId}` returns `404`.
   - After release, verify `/observations/{id}` shows the downloadable evidence.
   - On `/teacher-forms/{id}`, upload an evidence file and verify download works on `/teacher-forms/{id}/view`.

---

## 7. Known Limitations & Deferred Items

- **Antivirus Engine**: `IFileMalwareScanner` uses `NoOpFileMalwareScanner` by default; no ClamAV/Defender/ICAP engine is configured yet.
- **Cloud Storage Provider**: `IStorageProvider` abstracts storage, but only `LocalFileStorageProvider` is implemented (Azure Blob / S3 deferred).
- **Scheduled Orphan Cleanup**: `CleanupOrphanedFilesAsync` is implemented and tested, but not yet wired to a recurring background schedule.
