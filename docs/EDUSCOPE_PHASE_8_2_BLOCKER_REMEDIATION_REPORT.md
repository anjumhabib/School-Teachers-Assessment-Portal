# EduScope — TSK-802 Pre-Acceptance Blocker Remediation Report

- **Target Task**: `TSK-802` — Evidence Files & Secure Storage
- **Feature Branch**: `feature/phase-8-2-evidence-secure-storage`
- **Audited Baseline Commit**: `a64123669a783a2a5e3d3b933fc9a1391b1b6168`
- **Accepted Main Baseline**: `29bdcdf82a0a45a8ea6831872c25db4c79277c23`
- **Prior Audit Report (Preserved Unchanged)**: `docs/EDUSCOPE_PHASE_8_2_PRE_ACCEPTANCE_AUDIT.md`
- **Date**: 2026-12-15
- **Final Recommendation**: **READY FOR ACCEPTANCE**

---

## 1. BLOCKER B1 — Attachment Ownership & Parent Linkage

### Root Cause
1. `AssessmentExecutionService.ResolveAndLinkAttachmentsAsync` and `TeacherFormService.SyncResponsesAsync` checked `TenantId` and `!IsDeleted`, but did **not** verify `file.UploadedByUserId == currentUserId` or `SchoolId`/`BranchId` when linking an unlinked upload (`ParentEntityId == null`).
2. `CorrectiveActionService` checked `ParentEntityType` in `ValidateEvidenceFileAsync`, but `AddUpdateAsync` and `SubmitForVerificationAsync` never set `ParentEntityType = "CorrectiveAction"` and `ParentEntityId = action.Id`.
3. `TeacherFormService.SyncResponsesAsync` added new `TeacherFormResponse` entities via `form.Responses.Add(newResp)` without `_context.TeacherFormResponses.Add(newResp)`, causing an EF Core concurrency exception on newly created responses.

### Changes Implemented
- **`src/EduScope.Infrastructure/Services/EvidenceLinkingHelper.cs`** (new shared helper):
  - Validates all requested `FileAttachment`s before mutating any state (failed attempts leave SQL state untouched).
  - Enforces `TenantId == tenantId && !IsDeleted`.
  - Enforces immutable parent linkage: already-linked files (`ParentEntityId != null` or `ParentEntityType != null`) must match the exact `(parentEntityType, parentEntityId)`.
  - For unlinked new attachments: enforces `SchoolId`, `BranchId`, non-empty `UploadedByUserId == currentUserId`, and verifies the file is not already referenced by another parent in `AssessmentResponses`, `TeacherFormResponses`, `CorrectiveActionUpdates`, or `CorrectiveActionHistories`.
  - Preserves historical attachments (`existingParentFileIds`) in their original parent context without rewriting historical metadata.
- **`AssessmentExecutionService.cs`**, **`TeacherFormService.cs`**, **`CorrectiveActionService.cs`**:
  - Routed all attachment validation/linking through `EvidenceLinkingHelper.ValidateAndLinkAsync`.
  - Fixed `_context.TeacherFormResponses.Add(newResp)` in `TeacherFormService.SyncResponsesAsync`.

---

## 2. BLOCKER B2 — Shared Integration Fixture Isolation

### Root Cause
1. `Phase82EvidenceStorageIntegrationTests.UnreleasedObservationEvidence_HiddenFromObservedTeacherUntilReleased` soft-deleted its temporary `AssessmentInstance` (`IsDeleted = true`) in `finally`.
2. `Phase63CorrectiveActionsIntegrationTests.GetSeededContextAsync()` queried `db.Schools.IgnoreQueryFilters().FirstAsync(...)` and `db.AssessmentInstances.IgnoreQueryFilters()` without `!a.IsDeleted` or `a.SchoolId == school.Id`, causing it to pick either a soft-deleted `Phase82` instance or a foreign school created by earlier tests.

### Changes Implemented
- **`tests/EduScope.IntegrationTests/Phase82EvidenceStorageIntegrationTests.cs`**:
  - Hard-deletes temporary `AssessmentResponse`, `AssessmentInstance`, `TaskOccurrence`, `TeacherFormResponse`, and `TeacherForm` test fixtures in `finally` (FK-safe order) with unique `IdempotencyKey`s.
- **`tests/EduScope.IntegrationTests/Phase63CorrectiveActionsIntegrationTests.cs`**:
  - Resolved `school` deterministically via `sana@greenfield.edu.pk`'s `CurrentSchoolId`, and added `!a.IsDeleted && a.SchoolId == school.Id` to `AssessmentInstances` fixture queries.

---

## 3. Regression & Consecutive Integration Results

- **Earlier Failures Disclosed**:
  - Initial `AttachmentOwnershipAndParentLinking_EnforcesInvariantsAcrossModules` failed on `POST /api/v1/teacher-forms/{id}/draft` (`405`, fixed to `PUT`), then hit `TeacherFormResponse` EF Core tracking concurrency (`400`, fixed via `_context.TeacherFormResponses.Add(newResp)`).
  - Earlier full run hit `Phase63` `Sequence contains no elements` because `db.Schools.FirstAsync` picked another test's school (fixed via `sanaAppUser.CurrentSchoolId`).
- **Debug & Release Builds**: `0 Warnings, 0 Errors`.
- **NuGet Vulnerability Scan**: `0 vulnerable packages` across all 8 projects.
- **Unit Tests**: **197 / 197 Passed** (`Phase82EvidenceStorageUnitTests` 24/24).
- **Integration Run 1** (with `dotnet test EduScope.slnx --configuration Debug`): **321 / 321 Passed** (`2m 54s`).
- **Integration Run 2** (consecutive, `--no-build`, zero source changes between runs): **321 / 321 Passed** (`2m 43s`).

---

## 4. Functional Browser Evidence (`EduScope_IT_TSK802_REMED_QA`, dropped after QA)

- **Coordinator** (`/tasks`, `/tasks/T-1001`, `1280px` & `320px`):
  - Valid PDF upload via `POST /attachments/upload` with antiforgery token: `200 OK` (`fileId: e4120eb7-dfc1-49e4-914e-6ddc47ccdb5a`).
  - Invalid `.exe` upload: `400 Bad Request` (`"This file format is not supported. Please upload PDF, Word (.doc, .docx), images (JPG, PNG, WEBP), or plain text (.txt) up to 10 MB."`).
  - Authorized download via `GET /attachments/{fileId}`: `200 OK` with `X-Content-Type-Options: nosniff`.
- **Principal** (`/reviews`, `1280px` & `320px`): `0` horizontal overflow.
- **Teacher** (`/teacher-forms`, `/observations`, `1280px` & `320px`): `0` horizontal overflow; unauthorized `GET /attachments/{fileId}` returned `404 NotFound`.
- **Screenshots**: Saved in `artifacts/phase-8-2-blocker-remediation/`.

---

## 5. Remaining Nonblocking Limitations & Safety

- Non-atomic `SumAsync` tenant quota check under concurrent uploads (500 MB default).
- `NoOpFileMalwareScanner` hook (`WasScanned = false`, no external AV engine configured).
- `CleanupOrphanedFilesAsync` not yet scheduled on a recurring background timer.
- Local-only `IStorageProvider` implementation (`LocalFileStorageProvider`).
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` verified `ONLINE` and untouched; historical `App_Data/uploads` untouched.

---

## 6. Recommendation

- **READY FOR ACCEPTANCE** on `feature/phase-8-2-evidence-secure-storage` (pending formal Product Owner acceptance before merging into `main`).
