# EduScope Phase 8.1 (`TSK-801`) — Independent Audit Blocker Remediation Report

**Branch:** `feature/phase-8-1-notifications-alerts`  
**Original Implementation Commit:** `c56f24fe52cd55c57ee30e1634c7ee16d24755a3`  
**Audit Reference:** [EDUSCOPE_PHASE_8_1_CODEX_INDEPENDENT_ACCEPTANCE_REPORT.md](EDUSCOPE_PHASE_8_1_CODEX_INDEPENDENT_ACCEPTANCE_REPORT.md) (preserved untouched)  
**Remediation Status:** Remediated & Verified — Ready for Independent Codex Retest (Not Merged to `main`; `TSK-801` remains `In Review`)

---

## 1. Root Causes & Fixes

### B1 — Cross-school notification and task access
- **Root Cause**:
  1. `NotificationService.BuildWritableQuery` filtered only by `RecipientUserId` and `TenantId`, bypassing `SchoolId` and `BranchId` boundaries.
  2. `NotificationService.ReauthorizeTargetRecordAsync` granted access when `occ.AssigneeUserId == userId` (or `CorrectiveAction.AssignedToUserId == userId`) without verifying current `SchoolId` and `BranchId`/explicit active grant.
  3. `AssessmentExecutionService.CanAccessTaskOccurrenceAsync`, `GetTasksAsync`, `SaveDraftAssessmentAsync`, `SubmitAssessmentAsync`, `GetStudentBatchRosterAsync`, `BatchSaveDraftAsync`, `BatchSubmitAsync`, `GetAssessmentsListAsync`, and `ReviewEligibilityHelper.CanReadAssessmentInstance` allowed `AssigneeUserId`/`EvaluatorUserId` access before checking current `SchoolId` and `BranchId`.
- **Fix**:
  - Updated `NotificationService.BuildWritableQuery` and `ReauthorizeTargetRecordAsync` (`HasCurrentSchoolBranchScopeAsync`, `HasExplicitBranchGrantAsync`) to enforce current `TenantId`, `SchoolId`, and `ActiveBranchId` (or active same-school `UserScopeGrant`) for all non-PlatformAdmin/non-Owner users, while preserving `Owner`/`Principal`/`AcademicHead` school scope and `PlatformAdmin` isolation.
  - Updated `ReviewEligibilityHelper.CanReadAssessmentInstance` and `AssessmentExecutionService` (`CanAccessTaskOccurrenceAsync`, `HasCurrentEvaluatorScopeAsync`, `GetTasksAsync`, `SaveDraftAssessmentAsync`, `SubmitAssessmentAsync`, `GetStudentBatchRosterAsync`, `BatchSaveDraftAsync`, `BatchSubmitAsync`, `GetAssessmentsListAsync`) so being the original assignee/evaluator never grants cross-school or revoked-branch access.

### B2 — SMTP 451 temporary failure classified as non-retryable
- **Root Cause**: `SmtpNotificationEmailSender` only treated `ServiceNotAvailable`, `MailboxBusy`, `TransactionFailed` (554), and `GeneralFailure` as retryable, omitting `451 LocalErrorInProcessing` and `452 InsufficientStorage` and misclassifying `554` as retryable.
- **Fix**: Added `SmtpNotificationEmailSender.ClassifySmtpFailure` to classify all SMTP `4xx` replies (`400–499`, including `421`, `450`, `451`, `452`) as `IsRetryable = true` (`TransientNetwork`), `530`/`535`/`AuthenticationException` as non-retryable `ConfigurationError`, `550`/`551`/`553` as non-retryable `InvalidRecipient`, other `5xx` as non-retryable `UnexpectedError`, and `SocketException`/`IOException`/`TimeoutException` as retryable `TransientNetwork`.

### B3 — Unsafe free-form SMTP response text in logs and `SafeErrorMessage`
- **Root Cause**: `SmtpNotificationEmailSender` passed `ex.Message` (which contains raw remote SMTP server reply strings) into `RedactSafeError` and `_logger.LogWarning`, which only redacted literal `token=`/`password` substrings.
- **Fix**: Removed `ex.Message` from all `SmtpNotificationEmailSender` logs and `SafeErrorMessage` return values. Both now emit only structured numeric `SmtpStatusCode`, `ExceptionType`, `NotificationFailureCategory`, `RecipientUserId`, `IdempotencyKey`, and controlled application-authored text.

---

## 2. Changed & Added Files
- `src/EduScope.Infrastructure/Services/Notifications/NotificationService.cs`
- `src/EduScope.Infrastructure/Services/ReviewEligibilityHelper.cs`
- `src/EduScope.Infrastructure/Services/AssessmentExecutionService.cs`
- `src/EduScope.Infrastructure/Services/Notifications/NotificationEmailSenders.cs`
- `tests/EduScope.UnitTests/Phase81NotificationsUnitTests.cs`
- `tests/EduScope.IntegrationTests/Phase81NotificationsAuditRemediationTests.cs`
- `docs/EDUSCOPE_PHASE_8_1_AUDIT_REMEDIATION_REPORT.md`
- `PROGRESS.md`, `CHANGELOG.md`

---

## 3. Verification Results
- **Debug Build (`EduScope.slnx`)**: `0` Warnings, `0` Errors.
- **Release Build (`EduScope.slnx`)**: `0` Warnings, `0` Errors.
- **Unit Tests (`EduScope.UnitTests`)**: **173 / 173 Passed** (including 9 new B2/B3 unit test cases).
- **SQL Server Integration Tests (`EduScope.IntegrationTests`)**:
  - **First full run after B1/B2/B3 fixes (`task-461`)**: `297` Passed, `18` Failed (`Phase61`/`Phase62` failed because the new `B1` test left temporary `Branch A2`/`Branch B1`/`School B` rows in the shared disposable database).
  - **Second full run after `B1` test `finally` cleanup (`task-470`)**: `314` Passed, `1` Failed (`InactiveUser_Exclusion_Pagination_And_MarkAllRead` picked an arbitrary branch instead of Bilal's `CurrentBranchId` once `BuildWritableQuery` enforced branch scope).
  - **Final full run (`task-480`)**: **315 / 315 Passed**, `0` Failed, `0` Skipped.
- **NuGet Vulnerabilities (`dotnet list EduScope.slnx package --vulnerable`)**: `0` vulnerable packages across all 8 projects.
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` confirmed untouched (`NO_NOTIFICATIONS`).
