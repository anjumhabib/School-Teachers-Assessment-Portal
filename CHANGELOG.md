# Changelog — EduScope Assessment Portal

All notable changes to this project will be documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/).

## [TSK-901] - 2026-12-16 (In Review — Blocker Remediation on `feature/phase-9-1-security-hardening`)
### Remediated (`docs/EDUSCOPE_PHASE_9_1_SECURITY_BLOCKER_REMEDIATION_REPORT.md`)
- **B1**: Unconditionally denied `/auth/switch-demo` in `Production` and `Staging` (even when `EnableDemoQuickLogin = true`), rejected unknown persona names, and gated demo UI in `_Layout.cshtml` and `Login.cshtml`.
- **B2**: Captured `EXEC @rc = sp_getapplock ...` return code via `SqlParameter` in `FileStorageService` and aborted quota admission on any `rc < 0` (verified with real SQL lock-timeout test).
- **B3**: Enforced `MalwareScanStatus == Clean` on `GetAuthorizedFileAsync` downloads when `RequireMalwareScan = true`, denying `Pending`, `Quarantined`, `ScanFailed`, `UnscannedDevOnly`, and unknown states.
- **Verification**: Debug & Release builds (`0 errors, 0 warnings`), `206/206` Unit tests, two consecutive `347/347` SQL Server Integration passes, and authenticated browser QA.

## [TSK-901] - 2026-12-15 (In Review — Feature Branch `feature/phase-9-1-security-hardening`)
### Security Hardening & Fixes
- **IDOR, Privilege Escalation & PlatformAdmin Isolation**:
  - Restricted `PUT /api/v1/organizations/{id}` to `PlatformAdmin,Owner` in `OrganizationsController` and `TenantService`.
  - Scoped `CoordinatorScopeService.GetCoordinatorScopeSummaryAsync` to active `TenantId` memberships (`404` on foreign tenant) and restricted `CoordinatorScopesController` endpoints.
  - Enforced fail-closed `TenantId == Guid.Empty` checks for `PlatformAdmin` without an active `SupportSession` in `DashboardService`, `CorrectiveActionService`, `AssessmentExecutionService`, and `TeacherFormService`.
- **CSRF, XSS & CSP / Security Headers**:
  - Added `[ValidateAntiForgeryToken]` to `TasksController` (`SaveDraft`, `SubmitAssessment`, `BatchSaveDraft`, `BatchSubmit`), `TemplatesController.PreviewCalculate` (removed `[IgnoreAntiforgeryToken]`), and `AuthController.Logout` (`POST`-only); updated `Details.cshtml`, `Preview.cshtml`, and `_Layout.cshtml`.
  - Escaped dynamic `innerHTML` outputs in `Tasks/Details.cshtml` and `Students/Index.cshtml`.
  - Added CSP (with dynamic `ApiSettings:BaseUrl` `connect-src`), `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, and `Permissions-Policy` middleware on `EduScope.Web` and `EduScope.Api`.
- **Authentication, Rate Limiting & Config Hardening**:
  - Enabled Identity lockout (`10` attempts / `15 min`), unified non-enumerating login and password-reset error messages, added partitioned `AddRateLimiter` (`auth-login`, `auth-reset`, `upload-heavy`), enforced Production `JwtSettings:Secret` validation, restricted CORS to `Cors:AllowedOrigins`, enforced `CookieSecurePolicy.Always` in non-Dev/Testing, and hid `HealthController` environment outside Development.
- **Evidence File Security (`EVIDENCE-DEBT-01`..`03`)**:
  - Replaced non-atomic `SumAsync` quota check with SQL Server per-tenant `sp_getapplock` inside `CreateExecutionStrategy()`.
  - Added `MalwareScanStatus`/`MalwareScannerName`/`ScannedAtUtc` on `FileAttachment` (migration `20261215183514_Phase91SecurityHardening` + idempotent SQL script), `ClamAvFileMalwareScanner`, fail-closed `RequireMalwareScan` enforcement, and `Schools.LogoFileId` orphan exclusion.
- **Verification**: Debug & Release builds (`0 errors, 0 warnings`), `206/206` Unit tests, two consecutive `343/343` SQL Server Integration passes, and authenticated browser QA (`0` CSP violations, `0` console errors, `320px–1280px`).

## [TSK-803] - 2026-12-15 (Done — Formally Accepted by Product Owner)
### Remediated & Accepted
- **Pre-Acceptance Audit & Blocker Remediation (`docs/EDUSCOPE_PHASE_8_3_PRE_ACCEPTANCE_AUDIT.md`, `docs/EDUSCOPE_PHASE_8_3_BLOCKER_REMEDIATION_REPORT.md`)**:
  - Initial pre-acceptance audit concluded **NOT READY** due to **B1** (migration `defaultValue: false` on reminder booleans), **B2** (`ReportExportService` not passing `IStorageProvider` to `SchoolBrandingResolver`), and **B3** (`AssignmentPlanService.CalculateNextOccurrenceDate` omitting school working days/holidays).
  - **B1**: Corrected `20261215135926_Phase83InstitutionSettings` `Up(...)` defaults (`true` for reminder booleans, `2`/`1`/`3`/PKT/Mon–Fri/`Principal`) and updated report to 15 columns.
  - **B2**: Injected `IStorageProvider` into `ReportExportService` and passed to `SchoolBrandingResolver`, verified with actual DOCX/PDF logo embedding.
  - **B3**: Added `GetSchoolCalendarAsync` in `AssignmentPlanService` and passed `(holidays, workingDays)` to all 4 `CalculateNextOccurrenceDate` calls.
  - Documented accepted policy semantics: `ApprovalPolicySnapshot` captured on initial submission; `ReleasePolicySnapshot` captured at final approval (changes before final approval affect in-flight observations; previously approved observations remain unaffected); new school calendars affect future occurrences without rewriting historical due dates.
  - Verified with clean Debug & Release builds (`0 errors, 0 warnings`), `203/203` Unit tests, two consecutive `327/327` SQL Server Integration passes, `0` NuGet vulnerabilities, and 4-role browser QA (`320px–1280px`).
### Added & Enhanced
- **Institution Settings & Policy Administration (`docs/EDUSCOPE_PHASE_8_3_INSTITUTION_SETTINGS_COMPLETION_REPORT.md`)**:
  - Extended `School` additively (`ContactEmail`, `ContactPhone`, `Address`, `TimeZoneId`, `LogoFileId`, `DefaultDueDaysOffset`, `WorkingDays`, `HolidaysJson`, `EnableDueTomorrowReminders`, `EnableOverdueReminders`, `EnableAcknowledgementReminders`, `EnableCorrectiveActionReminders`, `ReminderLeadDays`, `OverdueEscalationDays`, `EscalationRecipientRole`) via migration `20261215135926_Phase83InstitutionSettings`.
  - Added `SchoolSettingsPolicyHelper`, `SchoolBranchService` settings/logo/audit methods, `AssignmentPlanService` school calendar & due-offset integration, `NotificationReminderService` per-school reminder toggles & idempotent overdue escalation, and `SchoolBrandingResolver` `LogoFileId` support.
  - Added `/api/v1/schools/{id}/{settings,profile,logo,deadlines-policy,notification-policy}`, Web MVC `SettingsController` endpoints, and 5-section plain-language responsive `/settings` UI (`320px–1280px`).
  - Verified with clean Debug & Release builds (`0 errors, 0 warnings`), `202/202` Unit tests, `324/324` SQL Server Integration tests, `0` NuGet vulnerabilities, and 4-role browser QA.

## [TSK-802] - 2026-12-15 (Done — Formally Accepted by Product Owner)
### Remediated & Accepted
- **Pre-Acceptance Audit & Blocker Remediation (`docs/EDUSCOPE_PHASE_8_2_PRE_ACCEPTANCE_AUDIT.md`, `docs/EDUSCOPE_PHASE_8_2_BLOCKER_REMEDIATION_REPORT.md`)**:
  - Initial pre-acceptance audit concluded **NOT READY** due to **B1** (unlinked attachment ownership & missing `CorrectiveAction` parent link) and **B2** (shared integration-test fixture contamination).
  - **B1**: Added shared `EvidenceLinkingHelper` enforcing `UploadedByUserId == currentUserId`, `SchoolId`/`BranchId`, immutable `(ParentEntityType, ParentEntityId)`, and pre-mutation validation across `AssessmentExecutionService`, `TeacherFormService`, and `CorrectiveActionService`, plus `TeacherFormResponse` EF Core `Add` tracking fix.
  - **B2**: Hard-deleted temporary `Phase82` test fixtures in `finally` and made `Phase63CorrectiveActionsIntegrationTests.GetSeededContextAsync` deterministic via `sana@greenfield.edu.pk`'s `CurrentSchoolId` and `!IsDeleted`.
  - Verified with clean Debug & Release builds (`0 errors, 0 warnings`), `197/197` Unit tests, two consecutive `321/321` SQL Server Integration passes, `0` NuGet vulnerabilities, and browser QA (`320px–1280px`).
  - Deferred limitations recorded in `TASKS.md`: `EVIDENCE-DEBT-01..04`, `EVIDENCE-QA-01`.
### Added & Enhanced
- **Secure Storage & Provider Abstraction (`StorageOptions`, `IStorageProvider`, `LocalFileStorageProvider`, `IFileMalwareScanner`, `NoOpFileMalwareScanner`)**:
  - Configurable `Storage:LocalRootPath` outside public `wwwroot`, server-generated hierarchical storage keys (`{tenantId:N}/{yyyy}/{MM}/{fileId:N}{ext}`), atomic `.tmp` write-and-move, path-traversal protection, per-tenant quota enforcement (`Storage:TenantQuotaBytes`), and `NoOpFileMalwareScanner` hook (explicitly `WasScanned = false` when no AV engine is configured).
  - Preserved backward-compatible read fallback for historical `FileAttachment` records (`StorageKey == null`) using `RelativePath` canonicalized under `App_Data/uploads`.
- **Server-Side Upload Validation (`EvidenceFileValidationPolicy`)**:
  - Enforced extension allowlist (`.pdf`, `.doc`, `.docx`, `.jpg`, `.jpeg`, `.png`, `.webp`, `.txt`), extension-to-MIME matching, magic-byte signature validation (plus binary-byte rejection for `.txt`), empty-file rejection, size limits (10 MB default), bounded file counts, and filename sanitization.
- **Parent-Record Authorization & Safe Streaming (`EvidenceAuthorizationHelper`, `FileStorageService`, `AttachmentsController`)**:
  - Eliminated tenant-wide IDOR on `GET /api/v1/attachments/{id}` by resolving parent `AssessmentInstance`, `TeacherForm`, `CorrectiveAction`, or unlinked uploader ownership and enforcing tenant, school, branch, coordinator assignment, and `TargetType == Teacher` release-gate (`Status == Approved && IsReleased`) rules, returning `404` on unauthorized or cross-tenant access.
  - Added `GET /api/v1/attachments/{id}/metadata`, `DELETE /api/v1/attachments/{id}`, `CleanupOrphanedFilesAsync`, `AuditLog` tracking (`EvidenceFile.Uploaded`, `EvidenceFile.Downloaded`, `EvidenceFile.Deleted`, `EvidenceFile.AccessDenied`, `EvidenceFile.ValidationRejected`) without file bytes or physical paths, and safe download headers (`Cache-Control: private, no-store, no-cache, must-revalidate`, `Pragma: no-cache`, `X-Content-Type-Options: nosniff`, `Content-Security-Policy: default-src 'none'; sandbox`, `X-Frame-Options: DENY`).
  - Added service-layer `AttachmentFileId` validation and parent linking in `AssessmentExecutionService`, `TeacherFormService`, and `CorrectiveActionService`.
- **Additive Schema & MVC UI (`Phase82EvidenceSecureStorage`, `Web/Controllers/AttachmentsController.cs`)**:
  - Added nullable/defaulted metadata columns (`StorageProvider`, `StorageKey`, `Sha256Hash`, `UploadedByUserId`, `ParentEntityType`, `ParentEntityId`) and indexes to `FileAttachment` via additive migration `Phase82EvidenceSecureStorage`.
  - Added Web MVC `/attachments/*` proxy and wired upload, download, remove, and plain-language validation feedback across Tasks, Reviews, Teacher Forms, and Corrective Actions.
- **Tests**:
  - Added `Phase82EvidenceStorageUnitTests` (24 tests) and `Phase82EvidenceStorageIntegrationTests` (5 SQL Server suites); updated `Phase554PrincipalReviewIntegrationTests` to upload a real attachment. Verified `197/197` Unit + `320/320` Integration + 4-role browser QA (`320px–1280px`).

## [TSK-801] - 2026-12-15 (Done — Formally Accepted by Product Owner)
### Fixed
- **Independent Audit Blocker Remediation (`docs/EDUSCOPE_PHASE_8_1_AUDIT_REMEDIATION_REPORT.md`)**:
  - **B1**: Enforced current `SchoolId` and `BranchId` (or active same-school `UserScopeGrant`) in `NotificationService.BuildWritableQuery`, `NotificationService.ReauthorizeTargetRecordAsync`, `ReviewEligibilityHelper.CanReadAssessmentInstance`, and `AssessmentExecutionService` (`CanAccessTaskOccurrenceAsync`, `GetTasksAsync`, `SaveDraftAssessmentAsync`, `SubmitAssessmentAsync`, `GetStudentBatchRosterAsync`, `BatchSaveDraftAsync`, `BatchSubmitAsync`, `GetAssessmentsListAsync`) so transferred coordinators cannot access or mutate old-school notifications or tasks.
  - **B2**: Updated `SmtpNotificationEmailSender.ClassifySmtpFailure` to classify all SMTP `4xx` replies (including `451` and `452`) and network/timeout failures as retryable (`TransientNetwork`), `530`/`535`/auth failures as non-retryable `ConfigurationError`, and `5xx` replies as permanent non-retryable failures.
  - **B3**: Removed raw SMTP server response text and `ex.Message` from `SmtpNotificationEmailSender` logs and `SafeErrorMessage`, emitting only structured `SmtpStatusCode`, `ExceptionType`, `FailureCategory`, and safe application-authored text.
  - Verified with clean Debug & Release builds (`0 errors, 0 warnings`), `173/173` Unit tests, `315/315` SQL Server Integration tests (including loopback fake SMTP server tests), and 0 NuGet vulnerabilities.

### Added & Enhanced
- **Notifications & Alert Dispatcher (`docs/EDUSCOPE_PHASE_8_1_NOTIFICATIONS_DISPATCHER_REPORT.md`)**:
  - Added `Notification` and `NotificationOutboxMessage` entities, enums, `NotificationContracts`, `NotificationFormattingHelper`, and additive EF Core migration `20261214203414_Phase81NotificationsAndOutbox`.
  - Implemented `NotificationDispatcher`, `NotificationRecipientResolver`, `NotificationService`, `NotificationOutboxProcessor` (atomic SQL lease claim, bounded exponential backoff, restart recovery), `NotificationReminderService` (school-local due-tomorrow, overdue, and observation-acknowledgement reminders), `NoOpNotificationEmailSender` (disabled by default), `SmtpNotificationEmailSender`, and `NotificationBackgroundService`.
  - Integrated atomic notification dispatching into `AssignmentPlanService`, `AssessmentExecutionService`, `AssessmentReviewService` (Single-Tier, Two-Tier separation of duties, and `AutoOnApproval` observation release), `ObservationService` (`ManualRelease`), and `CorrectiveActionService` without leaking internal remarks or unreleased observations.
  - Added `/api/v1/notifications/*`, MVC `NotificationsController` proxy, interactive topbar notification bell dropdown (`notifications.ts`), `/notifications` full center with `All`/`Unread`/`Read` filters and pagination, and responsive CSS (`320px–1280px`).
  - Verified with clean Debug & Release builds (`0 errors, 0 warnings`), `164/164` Unit tests, `313/313` SQL Server Integration tests, and authenticated Chrome browser checks across `Principal`, `SeniorCoordinator`, `Coordinator`, and `Teacher`.

## [PRINT-DEBT-01..04] - 2026-12-14 (Accepted — Ready for Merge)
### Accepted & Closed
- **Product Owner Final Acceptance (`PRINT-DEBT-01`..`PRINT-DEBT-04`: Accepted; `TSK-521`: Done)**:
  - Accepted based on independent Codex CLI verification (`148/148` Unit tests, `308/308` SQL Server Integration tests, 5/5 release-policy checks, `MT-PRINT-01..10` automated parity, 9 fresh PDFs inspected).
  - Manual testing recorded as **Waived by Product Owner — covered by independent Codex automated acceptance**.
  - Deferred nonblocking cosmetic items recorded in `PROGRESS.md` (`PRINT-COS-01`: supervisor signatures on separate page; `PRINT-COS-02`: long N/A reason page split).
### Fixed & Enhanced
- **PRINT-DEBT-01..04 Release, Mutation & Cross-School Query Security Closure (`docs/EDUSCOPE_PRINT_DEBT_01_04_FINAL_RELEASE_SCOPE_SECURITY_CLOSURE.md`)**:
  - Hardened `ReviewEligibilityHelper.CanReleaseObservation` and `CanActOnCurrentTier` with `IsObservedTeacherSelf` precedence, `HasSupervisoryAuthority`, fail-closed `SchoolId`/`ActiveBranchId`, and same-school constraint on branch supervisors.
  - Hardened `CurrentTenantContext.ResolveActiveBranchId` so `X-Branch-Context` scope grants cannot cross schools when `SchoolId.HasValue`.
  - Aligned `AssessmentExecutionService.GetTasksAsync`, `CanAccessTaskOccurrenceAsync`, `GetAssessmentsListAsync`, `ObservationService.BuildScopedSupervisoryQuery`, and `AssessmentReviewService.GetPendingReviewsAsync` with detail-level school/branch isolation and additive role parity.
  - Verified with `148/148` Unit tests, `308/308` SQL Server Integration tests, live HTTP/SQL release-mutation checks, and full un-sliced 1,460-char Source-to-PDF fidelity (`artifacts/print-debt-01-04-final-release-scope/`).
- **PRINT-DEBT-01..04 Consolidated Security, Authorization & Print Remediation (`docs/EDUSCOPE_PRINT_DEBT_01_04_FINAL_CONSOLIDATED_SECURITY_REMEDIATION.md`)**:
  - Enforced self-target teacher confidentiality (`IsObservedTeacherSelf`) ahead of all supervisory/evaluator roles in `ReviewEligibilityHelper` (`HasSupervisoryAuthority`, `CanReadAssessmentInstance`, `CanViewInternalApprovalHistory`), `ObservationService`, and `AssessmentReviewService` (review drawer).
  - Hardened fail-closed `TenantId` (including `PlatformAdmin` support context), `SchoolId`, and `ActiveBranchId` checks across `AssessmentExecutionService`, `ObservationService`, and `AssessmentReviewService`, aligning `GetAssessmentsListAsync` SQL filtering with `GetAssessmentInstanceAsync` and redacting `TaskDto.ReturnReason` for self-target teacher occurrences.
  - Added `.print-keep-with-next` on `Views/Observations/Details.cshtml` rubric heading, compacted `.print-signature-grid` spacing in `wwwroot/css/site.css`, and updated `Views/Tasks/Details.cshtml` rubric item counts (`4 rubric prompts (unscored)` / `7 scored items, 5 qualitative prompts`).
  - Verified with `148/148` Unit tests, `308/308` SQL Server Integration tests, and 8 authenticated Chrome print-to-PDFs (`artifacts/print-debt-01-04-consolidated-final/`).
- **PRINT-DEBT-01..04 Final Security Hotfix & Pagination Verification (`docs/EDUSCOPE_PRINT_DEBT_01_04_FINAL_SECURITY_HOTFIX_REPORT.md`)**:
  - Added centralized `ReviewEligibilityHelper.CanViewInternalApprovalHistory` and applied it in `AssessmentExecutionService.MapToInstanceDtoAsync` and `ObservationService.cs` so observed teachers viewing their own released observations via `/api/v1/tasks/{id}/details`, `/api/v1/assessments/{id}`, `/api/v1/assessments`, or `/tasks/{id}` never receive internal `ApprovalHistory`, `ReturnReason`, `ReturnedByName`, `ReturnedByRole`, `ReviewedByUserId`, `ReviewedByName`, or `ReviewedAtUtc` while retaining permitted evaluator/final feedback.
  - Guarded `#fullpage-approval-history-card` and empty-history messaging in `Views/Tasks/Details.cshtml`, and added `body.print-blank .rubric-row { margin: 4px 0 !important; padding: 3px 10px !important; }` in `wwwroot/css/site.css` so Blank Rubric fits cleanly on 2 A4 pages.
  - Verified with `148/148` Unit tests, `307/307` SQL Server Integration tests, and authenticated Chrome print-to-PDFs (teacher task/observation, supervisor task, 2-page Blank Rubric, `320px` mobile capture).
- **PRINT-DEBT-01..04 Security, Printing & PDF Remediation (`F-PRINT-01`..`F-PRINT-07`)**:
  - Excluded `#live-score-badge`, operational callouts, `#fullpage-approval-history-card`, sidebar `Assignment Details` (fixing `.grid` vs `.no-print` CSS specificity), and all transient alerts (`#action-alert`, TempData alerts, `#validation-summary-box`, `#toast`) from print.
  - Added dedicated `BLANK ASSESSMENT RUBRIC` print mode hiding student identity, status, approval history, and all responses; hid interactive form/file controls and rendered clean `.print-criterion-answer` representations.
  - Added dedicated `TEACHER CLASSROOM OBSERVATION SHEET` print layout to `Views/Observations/Details.cshtml` while excluding `#acknowledgement-form-card`; fixed `.print-only.print-signature-grid` 3-column layout.
  - Enforced explicit `404 NotFound` on forged/cross-occurrence `instanceId` in `AssessmentExecutionService.GetTaskDetailsAsync` and fail-closed existing-DB collision check in `TestDatabaseManager.cs`.
  - Verified with `148/148` Unit tests, `306/306` SQL Server Integration tests, and 8 authenticated Chrome print-to-PDFs (`docs/EDUSCOPE_PRINT_DEBT_01_04_ANTIGRAVITY_REMEDIATION_REPORT.md`).

## [STAFF-DEBT-01] - 2026-12-11 (Done — Formally Accepted by Product Owner)
### Added & Enhanced
- **Staff Management Rules & Validation (`StaffManagementRules.cs`, `StaffContracts.cs`)**:
  - Added pure validation, role-escalation prevention (`PlatformAdmin`, `Owner`, `BranchManager`, self-role-change), self-deactivation/last-administrator/last-Principal-or-Owner guards, password reset eligibility checks, and `AuditLog` secret redaction.
- **Staff Lifecycle Service & API (`StaffManagementService.cs`, `Api/Controllers/v1/StaffController.cs`, `Api/Controllers/v1/AuthController.cs`)**:
  - Enhanced `PUT /api/v1/staff/{userId}` with email editing & normalized uniqueness checks, role-change synchronization (`UserTenantMemberships.PrimaryRole` + `AspNetUserRoles` without altering `UserScopeGrants`), and `SecurityStamp` revocation.
  - Added `POST /api/v1/staff/{userId}/activate`, `POST /api/v1/staff/{userId}/deactivate`, `POST /api/v1/staff/{userId}/password-reset/request` (single-use Identity reset token/link), `POST /api/v1/staff/{userId}/password-reset` (admin-assisted Identity reset), and `[AllowAnonymous] POST /api/v1/auth/reset-password`.
  - Added `AuditLog` entries (`Staff.Created`, `Staff.ProfileUpdated`, `Staff.RoleChanged`, `Staff.Deactivated`, `Staff.Reactivated`, `Staff.PasswordResetRequested`, `Staff.PasswordResetCompleted`, `Staff.PasswordResetFailed`, `Staff.ScopeGranted`, `Staff.ScopeRevoked`) with zero secret storage.
- **Immediate Session Revocation (`Api/Program.cs`, `Web/Program.cs`, `AuthController.cs`)**:
  - Emitted `security_stamp` claim on login and enforced `IsActive` + `SecurityStamp` validation in `JwtBearerEvents.OnTokenValidated` and `CookieAuthenticationEvents.OnValidatePrincipal` so role changes, deactivations, and password resets revoke active sessions on the next request.
- **MVC Directory & Password Reset UI (`Web/Controllers/StaffController.cs`, `Web/Controllers/AuthController.cs`, `Views/Staff/Index.cshtml`, `Views/Auth/ResetPassword.cshtml`)**:
  - Added accessible, responsive (`320px–1280px`) **Edit Staff**, **Deactivate / Reactivate Account** (with outstanding workload warning), and **Reset Password** modals on `/staff`, plus `/auth/reset-password` completion view.
- **Tests & Documentation**:
  - Added `StaffDebt01ManagementUnitTests.cs` (6 unit tests), `StaffDebt01ManagementIntegrationTests.cs` (5 SQL Server suites including `Blocker01_*`, `Gap02_*`, and `PlatformAdmin_SupportContext_*`), and `StaffDebt01WebIntegrationTests.cs` (1 MVC suite).
  - Updated `TASKS.md`, `PROGRESS.md`, `CHANGELOG.md`, `docs/API_CONTRACTS.md`, and authored `docs/EDUSCOPE_STAFF_DEBT_01_MANAGEMENT_COMPLETION_REPORT.md`, `docs/EDUSCOPE_STAFF_DEBT_01_FINAL_ACCEPTANCE_AUDIT.md`, and `docs/EDUSCOPE_STAFF_DEBT_01_SECURITY_REMEDIATION_REPORT.md`.
- **Security Remediation (`BLOCKER-01` & `GAP-02`)**:
  - Enforced single-tenant Identity invariant in `StaffManagementService.CreateStaffAsync` (rejecting existing foreign-tenant emails/usernames) and added `EnsureGlobalIdentityOwnership` + DB-verified `IsVerifiedPlatformAdmin` support-context resolution across all global Identity mutation methods (`UpdateStaffAsync`, `SetStaffActiveStateAsync`, `RequestPasswordResetAsync`, `AdminResetPasswordAsync`, `CreateScopeGrantAsync`) so accounts outside the active support tenant can never be mutated.
  - Applied `Cache-Control: private, no-store, no-cache, must-revalidate`, `Pragma: no-cache`, and `Referrer-Policy: no-referrer` to all password-reset API & MVC endpoints (`StaffController`, `AuthController`, `ResetPassword.cshtml`).

## [Backlog Update] - 2026-12-10
### Added
- Recorded **`TEACHER-FORMS-ENH-01` — Dedicated Teacher Self-Reporting Forms & Review Workflow** (`Medium`, `Deferred — Future Development`) in `TASKS.md` and `PROGRESS.md` per Product Owner decision to focus on core module completion/stabilization first. Existing `TSK-403` (`/teacher-forms`) remains `Done` and untouched.

## [Phase 7.3 - TSK-703] - 2026-12-10 (Done — Formally Accepted by Product Owner)
### Added
- **Role-Tailored Analytics Backend (`GET /api/v1/dashboard/analytics`)**:
  - `src/EduScope.Contracts/Dashboard/DashboardAnalyticsContracts.cs` and `src/EduScope.Application/Common/Helpers/DashboardAnalyticsCalculator.cs` defining strongly typed analytics KPIs, status distribution, monthly/weekly completion trends, coordinator comparison, teacher observation quality, student progress, corrective actions (current-state vs priority), school comparison, teacher forms progress (`HasStructuredSyllabusData = false`), and Needs Attention drill-downs.
  - `src/EduScope.Infrastructure/Services/DashboardService.Analytics.cs` extending `DashboardService` with `AsNoTracking()` SQL aggregations reusing `ReportingService`, `ReportingScopeResolver`, `ReportingMetricsCalculator`, and `SchoolDateTimeHelper`.
- **MVC Workspace, Embedded Hub Analytics & Interactive SVG Charts**:
  - `src/EduScope.Web/Models/AnalyticsDashboardViewModel.cs` and `src/EduScope.Web/Views/Shared/_AnalyticsDashboardPartial.cshtml` powering `/analytics` (`AnalyticsController` + `/analytics/data` JSON proxy), `/dashboard`, and `/platform/organization-dashboard`.
  - Accessible client TypeScript module (`src/EduScope.Web/TypeScript/charts/dashboardAnalytics.ts`, bundled into `wwwroot/dist/bundle.iife.js`) with tooltips, keyboard navigation, drill-down links, on-demand refresh with school-local `Last updated` timestamp, monotonic request sequencing (`AbortController`), and responsive CSS (`320px`–`1280px`).
- **Tests & Documentation**:
  - `tests/EduScope.UnitTests/Phase73DashboardAnalyticsUnitTests.cs` (9 unit tests), `tests/EduScope.IntegrationTests/Phase73DashboardAnalyticsIntegrationTests.cs` (4 multi-scenario SQL Server integration suites), and `tests/EduScope.IntegrationTests/Phase73DashboardWebTests.cs` (11 web/navigation integration tests).
  - Updated `docs/API_CONTRACTS.md`, `docs/REPORTING.md`, `TASKS.md`, `PROGRESS.md`, `CHANGELOG.md`, clarified TSK-702 post-IDM PDF browser verification outcomes in TSK-702 docs, and authored `docs/EDUSCOPE_PHASE_7_3_DASHBOARDS_ANALYTICS_COMPLETION_REPORT.md` plus `docs/EDUSCOPE_PHASE_7_3_FINAL_DASHBOARD_ACCEPTANCE_AUDIT.md` (`53/53` independent SQL/API/UI acceptance checks and 12 screenshot reviews; non-blocking follow-ups tracked under `P73-UX-01..05` and `P73-PERF-01`).

### Security & Semantics
- `Cache-Control: private, no-store, no-cache, must-revalidate` and `Pragma: no-cache` on analytics API and `/analytics/data` proxy endpoints (`CachePolicy = "private, no-store"`).
- Strict server-side enforcement of tenant, school, branch, grade, section, subject, coordinator, teacher, `ManagementViewer` grant, `PlatformAdmin` support-context, and teacher unreleased-observation confidentiality across KPIs, charts, metadata, and drill-downs.
- Zero database migrations added; Teacher Forms omits fabricated syllabus attainment percentages due to absence of structured curriculum-unit entities.

## [Phase 7.2 - TSK-702] - 2026-12-10 (Done — Formally Accepted by Product Owner)

### Server-Side Document Export (DOCX, PDF, CSV)
- **Contracts, Helpers & Full-Dataset Reuse (`ReportExportContracts.cs`, `ReportContracts.cs`, `IReportExportService.cs`, `ReportExportHelper.cs`, `ReportingService.cs`)**:
  - Added `ReportExportFormat` (`Docx`, `Pdf`, `Csv`), `ReportExportRequest`, `ReportExportMetadata`, `ReportExportResult`, and `CanExportDocx`/`CanExportPdf`/`CanExportCsv` on `ReportFilterMetadataDto`.
  - Extended `ReportingService` with internal bounded full-dataset export queries (`MaxExportRows = 10,000`) and deterministic `.ThenBy(Id)` tie-breakers reusing 100% of TSK-701 filters, KPIs, and scope isolation.
  - Added safe filename sanitization, MIME/extension mapping, and RFC 4180 CSV formula-injection neutralization (`SanitizeCsvTextCell`) while preserving typed numeric values (including `0` and negatives).
- **Renderers, Branding & Auditing (`ReportDocxRenderer.cs`, `ReportPdfRenderer.cs`, `ReportCsvRenderer.cs`, `SchoolBrandingResolver.cs`, `ReportExportService.cs`)**:
  - Implemented all 18 report/format combinations (6 reports × 3 formats):
    - **DOCX**: Native OpenXML (`DocumentFormat.OpenXml` 3.5.1) with A4 landscape layout, school header, `PAGE`/`NUMPAGES` footer, KPI summary grid, `TableHeader` repeating headers, and `CantSplit` rows.
    - **PDF**: `PDFsharp-MigraDoc` 6.2.0 (MIT, pure managed .NET, zero native binaries) with A4 landscape layout, school-local timestamps, KPI grid, repeating table headers, and `Page X of Y` footers.
    - **CSV**: UTF-8 with BOM, descriptive headers, invariant numeric formatting, and formula-injection protection.
  - Enforced report-view + format-export (`Reports.ExportDOCX`/`PDF`/`CSV`) authorization in `ReportingScopeResolver` (`SchoolAdmin` read-only by default; `Teacher` own released observations only; `PlatformAdmin` support-context gated) and recorded `ReportExport.Generated` / `ReportExport.Denied` in `AuditLog` with redacted search text.
- **API, MVC Proxy & UI (`Api/Controllers/v1/ReportsController.cs`, `Web/Controllers/ReportsController.cs`, `EduScopeApiClient.cs`, `Views/Reports/Index.cshtml`, `site.css`)**:
  - Implemented `GET /api/v1/reports/export/docx`, `pdf`, and `csv`, plus MVC `/reports/export` proxy with `Cache-Control: no-store, no-cache, must-revalidate, private` and `X-Content-Type-Options: nosniff`.
  - Added responsive **Export Report** dropdown on `/reports` (`320px–1280px`) bound strictly to applied filters, with loading indicator, double-click lock, and inline error display.
- **Verification**:
  - Added `Phase72DocumentExportUnitTests.cs` (45 tests), `Phase72DocumentExportIntegrationTests.cs` (5 SQL Server tests covering all 18 combinations, 65-row & 500-row scale benchmarks, OpenXML/PdfPig/CSV parsing, role/privacy/audit/concurrency), and `Phase72ReportingWebTests.cs` (2 MVC proxy & UI tests).
  - Clean Debug & Release builds (`0 warnings, 0 errors`), **121/121** Unit tests, **283/283** Integration tests, headless Chrome CDP verification (`320px–1280px`), and visual PDF page inspection.

## [Phase 7.1 - TSK-701] - 2026-12-09 (Done — Formally Accepted by Product Owner)

### P71-AUD-01 Academic Session Linkage Hotfix
- **Assignment Creation Session Resolution & Validation (`AssignmentPlanService.cs`)**:
  - Added `ResolveAndValidateAcademicSessionAsync`: when `request.AcademicSessionId` is omitted, automatically resolves the single active open `IsCurrent` session for the assignment's `TenantId`/`SchoolId`/`BranchId`, and rejects missing (`0`) or ambiguous (`>1`) current-session configurations with `InvalidOperationException` (`400 Bad Request`) guiding the Principal to Academic Setup.
  - When `AcademicSessionId` is explicitly supplied, validates tenant/school/branch ownership (`403 Forbidden` on cross-tenant/cross-branch mismatch) and open status (`!IsClosed`).
  - Confirmed propagation through `AssignmentPlan`, `TaskOccurrence`, `AssessmentInstance`, One-Time immediate generation, recurring/`generate-due` generation, student batch expansion (including lazy roster expansion in `AssessmentExecutionService`), and coordinator reassignment without overwriting existing plan history when the branch's current session changes.
- **Reporting UI & Contracts (`ReportContracts.cs`, `ReportingService.cs`, `Views/Reports/Index.cshtml`, `_AssessmentSummaryReport.cshtml`, `_StudentAssessmentsReport.cshtml`)**:
  - Added `AcademicSessionName` (`"2026–2027"` when linked, `"Unassigned"` when `AcademicSessionId` is `null`) to `AssessmentSummaryRowDto`, `StudentAssessmentReportRowDto`, and the **Session** column in `RPT-701-01` and `RPT-701-04`.
  - Added helper text under the Academic Session filter: `"Older assessments without an assigned academic session are included under All Sessions."`
- **Verification**:
  - Added `Phase71AcademicSessionHotfixIntegrationTests.cs` (2 end-to-end SQL Server tests covering all 17 regression scenarios).
  - Clean Debug & Release builds (`0 warnings, 0 errors`), **76/76** Unit tests, **276/276** Integration tests, and headless Chrome E2E verification (`5/5` checks) on disposable `EduScope_IT_P71_AuditHotfix`. Historical `NULL` records in `EduScopeDb_New` remain untouched.

### Reporting Engine & Aggregations
- **Contracts & Pure Metric Helpers (`ReportContracts.cs`, `ReportingMetricsCalculator.cs`, `IReportingService.cs`)**:
  - Added report filter, lookup metadata, context info, KPI, and paged row contracts for all 6 Phase 7.1 reports.
  - Added deterministic metric helpers: `ComputeCompletionRate` (`N/A` on zero denominator), `ComputeWeightedAverageScore` (preserving numeric `0.00%`, excluding `null`/All-N/A and unapproved records, weighted across instances), `ComputeAverageTurnaroundHours`, `ValidateDateRange`, `ResolveInclusiveUtcRange` (school-local timezone conversion), `IsAssessmentOverdue`, and `IsCorrectiveActionOverdue`.
- **SQL-Aggregated Engine & Security (`ReportingScopeResolver.cs`, `ReportingService.cs`, `Api/Controllers/v1/ReportsController.cs`, `DependencyInjection.cs`)**:
  - Implemented `GET /api/v1/reports/metadata` plus `assessment-summary`, `coordinator-workload`, `teacher-observations`, `student-assessments`, `corrective-actions`, and `school-comparison`.
  - Enforced server-side tenant, school, branch, `UserScopeGrant`, coordinator own-only, teacher `Approved && IsReleased`-only, `ManagementViewer` explicit-scope, and `PlatformAdmin` explicit support-context isolation, rejecting forged IDs (`403`) and invalid dates/sessions (`400`/`403`).
  - Zero schema/migration changes; excluded invalid unexpanded `"Roster"` placeholders and avoided join double-counting across `AssessmentResponse`, `AssessmentApprovalHistory`, `UserScopeGrant`, `CorrectiveActionUpdate`, and `CorrectiveActionHistory`.
- **MVC Reporting Pages & Navigation (`EduScopeApiClient.cs`, `Web/Controllers/ReportsController.cs`, `TasksController.cs`, `NavigationService.cs`, `Views/Reports/*`, `site.css`)**:
  - Replaced placeholder `/reports` with live **School Reports** supporting authorized report tabs, report-specific filters, quick period presets, active scope/period context bar, KPI cards, paged tables, authorized drill-downs (including `/tasks?assigneeUserId={id}`), and responsive mobile layouts (`320px–1280px`) without unimplemented export buttons.
- **Verification**:
  - Added `Phase71ReportingUnitTests.cs` (6 tests), `Phase71ReportingIntegrationTests.cs` (4 comprehensive multi-tenant/edge-case/scale-benchmark scenarios), and `Phase71ReportingWebTests.cs` (10 web & navigation tests).
  - Clean Debug & Release builds (`0 warnings, 0 errors`), **76/76** Unit tests, **274/274** Integration tests, **11/11** headless Chrome CDP browser checks (`320px–1280px`), and protected databases strictly untouched. Documented in `docs/EDUSCOPE_PHASE_7_1_REPORTING_ENGINE_COMPLETION_REPORT.md`.

## [Phase 6.2 - TSK-602] - 2026-12-06 (Done — Formally Accepted by Product Owner)

### P62-F04 & P62-F05 Remediation
- **Staff Role Consistency & Account Role vs Scope Grant Clarity (`StaffContracts.cs`, `StaffManagementService.cs`, `Views/Staff/Index.cshtml`)**:
  - Diagnosed Nosheen (`nosheen@gmail.com`) in `EduScopeDb_New`: `UserTenantMemberships.PrimaryRole = Coordinator (7)` and `AspNetUserRoles = Coordinator`, while `UserScopeGrants` had 2 active `SeniorCoordinator (6)` scope grants.
  - Updated `StaffManagementService.UpdateStaffAsync` to sync `AspNetUserRoles` and `IsActive` when Account Role is updated via API; populated `StaffDto.ActiveScopeRoles`; updated `/staff` table header to **Account Roles** with secondary `Scope: <role>` badges and clarified **Branch / Grade / Subject Access** modal wording.
  - Recorded missing `/staff` UI capabilities (edit user details, change account role, deactivate user, Identity password reset) as `STAFF-DEBT-01` in `TASKS.md`.
- **Global Form Field & Textarea Styling (`site.css`, `Views/Observations/Details.cshtml`)**:
  - Added `.field`, `.field > label`, `.form-textarea`, `.textarea`, and `textarea.input` styles in `site.css` (full width, `min-height: 110px`, `10px 12px` padding, vertical resize, focus ring) and applied `class="form-textarea"` to `#reflectionNotesInput`.

### P62-F01 / P62-F02 / P62-F03 Remediation
- **Friendly 404 (`ObservationsController.cs`, `Views/Observations/NotFound.cshtml`)**: Replaced generic browser 404 on `/observations/{id}` with the EduScope layout **Observation Not Available** view (`HTTP 404`, `"This observation could not be found, or you do not have permission to view it."`, **Back to My Observations** link, zero info disclosure).
- **Staff Scope Grants UI & Validation (`Views/Staff/Index.cshtml`, `StaffManagementService.cs`)**: Added the missing **Role** column to the Active Scope Rules table, added `HOD` to `Role in Scope`, added revoke-and-recreate guidance under **+ Grant New Scope**, and added duplicate active scope grant validation (`InvalidOperationException` / `400 BadRequest`).
- **P62-F01 Investigation & Regression Test (`Phase62ObservationReleaseIntegrationTests.cs`)**: Verified `EduScopeDb_New` student batch instances (`Hamza Ali`, `Adan Saeed`) genuinely passed Tier 1 (`Farah Iqbal`) and Tier 2 (`Nadia Siddiqui`); added `P62_F01_TwoTierStudentBatch_TwoStudents_IndependentProgression_And_FarahNadiaEligibility` and `P62_F03_StaffScopeGrant_AddsTeacherGrantWithoutModifyingExisting_And_RejectsDuplicate`.

### Manual Acceptance Hotfix (View Feedback Partial Resolution & Release Confirmation Modal)
- **Nested Rubric Partial Resolution (`Views/Tasks/_TaskCriterionItem.cshtml`)**: Updated both recursive `@await Html.PartialAsync("_TaskCriterionItem", ...)` calls (lines 49 and 258) to `"~/Views/Tasks/_TaskCriterionItem.cshtml"`, resolving `InvalidOperationException: The partial view '_TaskCriterionItem' was not found` when rendering `/observations/{id}` outside `TasksController`.
- **Manual Release Confirmation Modal (`Views/Observations/Index.cshtml`)**: Replaced immediate form submission on **Release to Teacher** with an accessible `#release-confirm-modal` (**Release Observation to Teacher?**) displaying observation title, target teacher, explanation, **Cancel**, and **Confirm Release** (with Escape/backdrop cancel, anti-forgery token, and double-click submit guard).
- **MT-62-01 Historical Observation Investigation**: Read-only SQL inspection of `EduScopeDb_New` confirmed 13 approved teacher records for `ayesha@greenfield.edu.pk` (10 historical with `IsReleased = 1`, `ReleasedAtUtc = NULL`, `ReleasedByUserId = NULL`; 3 newly approved) and 6 older `Subject Teacher` records with `NULL` `DomainUsers` mapping; `MT-62-01` is awaiting Product Owner retest with the fixed View Feedback page.

### Observation Release, Teacher Visibility, Acknowledgement & Feedback
- **Domain & Migration (`DomainEnums.cs`, `TenancyEntities.cs`, `AssessmentEntities.cs`, `EduScopeDbContext.cs`, `20261205085216_Phase62ObservationReleaseAndFeedback`)**:
  - Added `ObservationReleaseMode` (`AutoOnApproval` default, `ManualRelease` optional) on `School`.
  - Added `IsReleased`, `ReleasedAtUtc`, `ReleasedByUserId`, `ReleasePolicySnapshot`, `AcknowledgedAtUtc`, `AcknowledgedByUserId`, and `TeacherReflectionNotes` (max 2000 chars) on `AssessmentInstance`.
  - Added deterministic historical compatibility upgrade SQL preserving visibility of previously approved teacher observations without fabricating release timestamps or actors, and generated `docs/migrations/20261205085216_Phase62ObservationReleaseAndFeedback_Idempotent.sql`.
- **Services & Auto-Release (`ObservationService.cs`, `AssessmentReviewService.cs`, `AssessmentExecutionService.cs`, `ReviewEligibilityHelper.cs`, `SchoolBranchService.cs`)**:
  - Implemented `IObservationService` / `ObservationService` for teacher observation listing, detail retrieval, awaiting-release queue, manual release, and idempotent/immutable teacher acknowledgement with reflection notes and `AuditLog` tracking.
  - Integrated release policy evaluation at final approval in `AssessmentReviewService.ApproveAssessmentAsync` (Single-Tier and Two-Tier Tier 2 only).
  - Hardened `AssessmentExecutionService` so teachers cannot bypass `ManualRelease` via `/api/v1/assessments` or `/api/v1/tasks`.
- **REST API & MVC UI (`SchoolsController.cs`, `ObservationsController.cs`, `SettingsController.cs`, `Views/Settings/Index.cshtml`, `Views/Observations/Index.cshtml`, `Views/Observations/Details.cshtml`, `NavigationService.cs`)**:
  - Added `PUT /api/v1/schools/{id}/release-policy` and `/api/v1/observations` (`GET`, `GET /{id}`, `GET /awaiting-release`, `GET /supervisory`, `POST /{id}/release`, `POST /{id}/acknowledge`).
  - Replaced placeholder `/observations` with plain-language **My Observations** (Teacher) and **Observations & Release** (Supervisor/Oversight), plus `/observations/{id}` reusing `_TaskCriterionItem.cshtml` in read-only mode with **Acknowledge Observation** and **My Reflection (Optional)**.
- **Verification**:
  - Added `Phase62ObservationReleaseUnitTests.cs` (5 tests), `Phase62ObservationReleaseIntegrationTests.cs` (9 comprehensive scenarios A–K including historical upgrade & `Task.WhenAll` concurrency), and `Phase62ObservationsWebTests.cs` (13 web/navigation tests).
  - Clean Debug & Release builds (`0 warnings, 0 errors`), **67/67** Unit tests, **234/234** Integration tests across two consecutive runs, real database-backed Puppeteer browser verification (`320px–1280px`), and protected databases strictly untouched.

## [Phase 6.1 - TSK-601] - 2026-12-05 (Done — Formally Accepted by Product Owner)

### Final Phase 6.1 Acceptance Fixes & Template Builder (`P61-04`, Oversight Policy, `TPL-01`..`TPL-04`)
- **Return Attribution (`TaskContracts.cs`, `AssessmentExecutionService.cs`, `Details.cshtml`, `P61-04`)**: Populated `ReturnedByName` and `ReturnedByRole` from `AssessmentApprovalHistory`; updated `#callout-return-title` dynamically on load and student switch (using generic `"Returned for Correction"` when historical records lack approval history).
- **Revised Academic-Only Approval Policy (`ReviewEligibilityHelper.cs`, `AssessmentReviewsController.cs`, `AssessmentReviewService.cs`, `NavigationService.cs`)**: Restricted `/approve` and `/return` strictly to academic reviewers (`Principal`, `VicePrincipal`, `AcademicHead` for SingleTier/Tier 2; `SeniorCoordinator`, `HOD`, `HeadOfDepartment` for SingleTier/Tier 1); made `Owner`, `PlatformAdmin` (requiring explicit tenant/branch support context), and `SchoolAdmin` read-only **Review Oversight** (`CanApprove = false`, `CanReturn = false`, `403` on mutations).
- **Full-Page Review & Approval History (`AssessmentExecutionService.cs`, `Details.cshtml`)**: Added collapsible `#fullpage-approval-history-card` on `/tasks/{id}` populated from `AssessmentInstanceDto.ApprovalHistory` and isolated per student in batch mode.
- **Template Builder Correctness & Drag-and-Drop (`TemplateContracts.cs`, `ITemplateService.cs`, `TemplateService.cs`, `AssessmentTemplatesController.cs`, `EduScopeApiClient.cs`, `TemplatesController.cs`, `Builder.cshtml`, `TPL-01`..`TPL-04`)**:
  - `TPL-01`: Added hidden `false` companion inputs for all 6 boolean checkboxes in Add/Edit modals.
  - `TPL-02`: Guarded `UpdateCriterionAsync` `ParentId` with `UpdateParent` flag so editing a child/grandchild never detaches it from its parent.
  - `TPL-03`: Dynamic `applyScoringModeRules` JS + server `NormalizeAndValidateCriterionScoring` for `NoneGroup`/`Informational`, `Derived`, `Direct`, and `Hybrid`.
  - `TPL-04`: Added **⇄ Rearrange Rubric** tree editor with HTML5 drag-and-drop, keyboard/button fallback (`↑`, `↓`, `→`, `←`), Undo/Cancel/Save, and atomic `SaveHierarchyAsync` (`PUT /api/v1/assessment-templates/{id}/versions/{versionId}/hierarchy`) with cycle/cross-version/published-immutability validation.
- **Verification**: Added `Phase61TemplateAndReviewFinalTests.cs`; verified clean Debug & Release builds, **62/62** Unit tests, **213/213** Integration tests across two consecutive runs, and Puppeteer browser verification (`P61-04`, full-page history, batch isolation, `TPL-01`..`TPL-04`, `320px–1280px`). Documented in `docs/EDUSCOPE_TEMPLATE_BUILDER_CORRECTNESS_AND_REORDERING_REPORT.md`.

### Manual Testing Hotfix (`P61-01`, `P61-02`, `P61-03`)
- **Rubric Optional Notes (`Details.cshtml`, `P61-01`)**: Fixed `findResponseByCriterion` in `gatherPayloadForInstance`, `syncInstanceResponsesInMemory`, and `switchStudent` to match strictly by immutable `criterionId` GUID (falling back to `criterionCode` only when `criterionId` is absent), eliminating note shifting/overwriting on templates with duplicate criterion codes.
- **Authoritative Full-Page Tier Actions (`ReviewEligibilityHelper.cs`, `AssessmentExecutionService.cs`, `AssessmentReviewService.cs`, `TaskContracts.cs`, `Details.cshtml`, `P61-02`)**: Consolidated supervisory, tier, no-self-approval, and separation-of-duties rules into `ReviewEligibilityHelper`; exposed `CanApprove`, `CanReturn`, and `CannotReviewReason` on `AssessmentInstanceDto`; updated `Details.cshtml` (`updateUIForStudentState` + modal guards) so Tier 1 reviewers see zero Approve/Return buttons or dialogs once an assessment advances to Tier 2.
- **Reviewer Navigation (`NavigationService.cs`, `P61-03`)**: Added **Pending Reviews** (`/reviews`) to `PlatformAdmin`, `Owner`, and `SchoolAdmin` desktop/mobile navigation, and added explicit `ManagementViewer` mobile navigation excluding `/reviews` and `/assignments`.
- **Verification**: Added `Phase61NavigationTests.cs` and `Phase61HotfixRegressionTests.cs`; verified clean Debug & Release builds (`0 warnings, 0 errors`), **62/62** Unit tests, **211/211** Integration tests across two consecutive runs, and Puppeteer browser verification (`P61-01`–`P61-03` + `320px–1280px`). Documented in `docs/EDUSCOPE_PHASE_6_1_MANUAL_TESTING_HOTFIX_REPORT.md`.

### Review & Multi-Tier Approval Workflow
- **Domain & Schema (`DomainEnums.cs`, `TenancyEntities.cs`, `AssessmentEntities.cs`, `EduScopeDbContext.cs`, `20261203190722_Phase6MultiTierApproval`)**:
  - Added `ApprovalMode` (`SingleTier` default, `TwoTier` optional) on `School`.
  - Added `ApprovalPolicySnapshot`, `RequiredApprovalTiers`, and `CurrentApprovalTier` on `AssessmentInstance`.
  - Added append-only `AssessmentApprovalHistory` entity and `AssessmentApprovalHistories` table.
- **Services & API (`SchoolBranchService.cs`, `AssessmentExecutionService.cs`, `AssessmentReviewService.cs`, `DashboardService.cs`, `SchoolsController.cs`)**:
  - Added `PUT /api/v1/schools/{id}/approval-policy` and wired `/settings` UI.
  - Captured approval policy snapshot on initial submission; preserved snapshot across returns while restarting Two-Tier sequence at Tier 1 on resubmission.
  - Enforced Two-Tier workflow (Tier 1: `SeniorCoordinator`/`HOD` advances to `UnderReview` Tier 2; Tier 2: `Principal`/`AcademicHead` finalizes to `Approved`), tier-skipping denial (`403`), concurrency protection, and independent per-student batch progression.
- **Review Queue & Drawer (`Reviews/Index.cshtml`, `ReviewsController.cs`)**:
  - Added `Awaiting Tier 1 Review` / `Awaiting Principal Approval` status labels, `Tier X of 2` badges, dynamic `Approve Tier 1 →` action label, and chronological **Approval History** panel in the Review Drawer.
- **Verification**:
  - Resolved all 11 timezone-dependent failures in `Phase5AssignmentAndExecutionIntegrationTests` via `SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time")` and added `TimeProvider` support + 11 unit tests in `tests/EduScope.UnitTests/SchoolDateTimeAndRecurrenceTests.cs`.
  - Added `tests/EduScope.IntegrationTests/Phase61MultiTierApprovalIntegrationTests.cs` (9 tests) and `tests/EduScope.IntegrationTests/Phase61RoleSecurityAndMigrationTests.cs` (4 tests covering all 9 roles, multi-role separation of duties, `/settings` policy API, 3-student partial batch, weekly recurrence, real `Task.WhenAll` concurrency, and pre-Phase-6.1 migration upgrade + idempotency).
  - Clean Debug & Release builds (`0 warnings, 0 errors`), **62/62** Unit tests, **197/197** Integration tests across two consecutive runs, all-role Puppeteer browser verification (`320px–1280px`), idempotent SQL script generated, and `EduScopeDb` / `EduScopeDb_New` untouched.

## [Phase 5.5.5 - TSK-521] - 2026-12-03 (Conditionally Accepted — Deferred Print Refinement)

### Print Stylesheet & Clean Observation Sheets
- **Print Stylesheet (`site.css`)**: Added `@media print` A4 rules, chrome/navigation/modal/drawer hiding (including `.bottom-nav`), full-width single-column layout resets, `.print-textarea-mirror` for multi-page remarks, and `body.print-blank` blank rubric mode.
- **Observation Sheet Print UI (`Details.cshtml`, `_TaskCriterionItem.cshtml`)**: Added `.print-only` official observation sheet header, 3-column signature block, **Print Observation Sheet** & **Print Blank Rubric** buttons, and `switchStudent` print metadata synchronization.
- **Conditional Acceptance & Deferred Backlog**: Blank response hiding and mobile navigation exclusion manually confirmed. Unresolved items deferred to `PRINT-DEBT-01` (Student Print Identity and Status Accuracy), `PRINT-DEBT-02` (Pagination and Content Fragmentation), `PRINT-DEBT-03` (Professional Print/PDF Design), and `PRINT-DEBT-04` (Full Print Validation Matrix). Printed sheets are provisional until `PRINT-DEBT-01` is resolved.

## [Phase 5.5.4 - TSK-520] - 2026-12-03 (Completed & Formally Accepted by Product Owner)

### Principal Review Drawer & One-Click Approval Workflow (+ MT-554-08 Hotfix)
- **Principal Review Queue & Lazy Detail Endpoint (`AssessmentReviewService.cs`, `AssessmentReviewsController.cs`, `ReviewsController.cs`)**:
  - Added single-instance `ReviewDetailDto` (`GET /api/v1/assessment-reviews/{id}` and MVC proxy `GET /reviews/{id}/details`) loading full hierarchical rubric criteria via shared `TaskCriterionTreeMapper.BuildCriteriaTree` only when the drawer opens (zero N+1 queries, lightweight summary `/reviews` page).
  - Consolidated supervisory role, tenant, school, branch, and self-evaluation validation into `EnsureSupervisoryAuthority` and `IsSelfEvaluation` / `CanApproveOrReturn` flags.
  - Updated `ReviewsController` `Approve` and `Return` endpoints to serve JSON responses for AJAX drawer calls while preserving form-POST redirects for full-page `/tasks/{id}` reviews, and updated `AssessmentExecutionService.SubmitAssessmentAsync` to clear stale occurrence-level return reasons when resubmitting batches while keeping historical `inst.ReturnReason` visible in the review drawer.
- **Accessible Slide-Over Review Drawer (`/reviews`, `Reviews/Index.cshtml`, `site.css`)**:
  - Added accessible `580px` desktop / near-full-screen mobile slide-over `#review-drawer` (`role="dialog"`, `aria-modal="true"`, Escape-to-close, Tab trap, background `inert` outside body-mounted drawer, focus restore, loading/error/retry states, `AbortController` + request-ID stale response guard).
  - Displayed read-only 1–5 rating pills, Yes/No badges (`✓ Yes` / `✕ No` including numeric zero), numeric zero scores, criterion notes, overall remarks, N/A reasons, evidence attachments, and prior return comments without technical clutter or edit controls.
  - Added inline one-click Approve confirmation, mandatory-reason Return for Correction form (client + server validation), duplicate-submit guards, and dynamic queue row/count updates.
- **Verification**:
  - Added 5 tests in `tests/EduScope.IntegrationTests/Phase554PrincipalReviewIntegrationTests.cs`.
  - Verified clean Debug & Release builds (`0 warnings, 0 errors`), **51/51 Unit + 184/184 Integration = 235/235** combined passing tests, real-wheel scroll & 7-viewport (`320px–1280px`) Puppeteer checks, and untouched `EduScopeDb` / `EduScopeDb_New`.
  - **Product Owner Formal Acceptance (2026-12-03)**: `MT-554-01`–`MT-554-07`, `MT-554-08` (after hotfix), and `MT-554-09` **ALL PASS**; `HT-554-01`–`HT-554-05` accepted as covered by final hotfix confirmation; physical-device keyboard testing recorded as nonblocking follow-up.
  - Authored `docs/EDUSCOPE_PHASE_5_5_4_PRINCIPAL_REVIEW_UX_COMPLETION_REPORT.md`. Next authorized milestone: Phase 5.5.5 (`TSK-521`); Phase 6 remains strictly paused.

## [Phase 5.5.3 - TSK-519] - 2026-12-03 (Completed & Formally Accepted by Product Owner)

### Coordinator Task Queue & Pedagogical Rubric Simplification
- **Operational Task Queue (`/tasks`, `AssessmentExecutionService.cs`, `TasksController.cs`, `Tasks/Index.cshtml`)**:
  - Replaced fragmented status tabs with 4 primary operational buckets (**To Do**, **In Progress**, **Action Needed**, **Completed**) backed by deterministic `TaskDto` bucket classification (`HasSavedWork`, mixed batch completion counts, and `Returned` priority).
  - Strictly distinguished `Submitted — Awaiting Review` (`View Submission →`) from finalized `Approved` (`View Approved Assessment →`) within `Completed`.
  - Added per-student batch progress bars (`X of Y students completed`) and inline Principal return reason callouts while preserving legacy filter query strings (`today`, `upcoming`, `overdue`, `pending`, `inprogress`, `returned`, `submitted`, `approved`, `all`).
- **Pedagogical Rubric & Execution UX (`_TaskCriterionItem.cshtml`, `Details.cshtml`, `site.css`)**:
  - Hid evaluator-irrelevant technical metadata (`Heading / Group`, criterion codes, `Type:`, `Mode:`, `Weight:`) while preserving rubric hierarchy, guidance hints, valid numeric score ranges, N/A reason validation, and file attachments.
  - Implemented touch-friendly Rating `1 ★..5 ★` pills and `Yes/No` pill toggles, consolidated duplicate Save/Submit controls into one `#sticky-assessment-bar`, switched `html, body` to `overflow-x: clip` with `bottom: 74px` mobile clearance above `.bottom-nav`, and fixed batch `switchStudent` DOM isolation and double-submit protection.
- **Verification & Formal Product Owner Acceptance (2026-12-03)**:
  - Added `tests/EduScope.IntegrationTests/Phase553CoordinatorUxIntegrationTests.cs` (5 tests across API/SQL & MVC UI).
  - Verified clean Debug & Release builds, `51/51 Unit` + `178/178 Integration` (`229/229` combined passing), styled Puppeteer headless browser verification (`320px–1280px`), and strict preservation of `EduScopeDb` and `EduScopeDb_New`.
  - **Product Owner Manual Acceptance**: All 7 acceptance scenarios (`MT-553-01` through `MT-553-07`) **PASSED** with zero outstanding defects on Visual Studio 2026 (`EduScopeDb_New`).
  - Accepted implementation commit preserved: `3003527fbb258fc50bcf2b8e32ca997d2520da92` on `feature/phase-5-5-3-coordinator-ux`.
  - Authored `docs/EDUSCOPE_PHASE_5_5_3_COORDINATOR_UX_COMPLETION_REPORT.md`. Next authorized milestone: Phase 5.5.4 (`TSK-520`); Phase 5.5.5 and Phase 6 remain strictly paused.

## [Pre-Phase 5.5.3 - TSK-518B] - 2026-12-03

### Safe SQL Server Integration Testing Infrastructure & Recovery
- **Isolated Per-Run Disposable Database Architecture (`tests/EduScope.IntegrationTests/Infrastructure/`)**:
  - Added `DatabaseSafetyGuard`, `DatabaseSafetyException`, `RunOwnershipTracker`, `TestConfiguration`, `TestDatabaseManager`, `EduScopeApiTestFactory`, `EduScopeWebTestFactory`, and `EduScopeTestCollection` (`[assembly: CollectionBehavior(DisableTestParallelization = true)]`).
  - Every run provisions `EduScope_IT_<runId>`, applies EF Core migrations, seeds isolated fixtures, and tears down only databases registered under positive run ownership.
  - Enforced fail-closed validation on `IntegrationTests:Enabled`, `DataSource`, `AttachDBFilename`, `AllowedServers`, `EduScope_IT_` prefix requirement, and explicit rejection of protected databases (`EduScopeDb`, `EduScopeDb_New`).
- **Recovery Fixes**:
  - Resolved non-reentrant `SemaphoreSlim` self-deadlock in `TestDatabaseManager.EnsureInitializedAsync()` by extracting lock-free `DisposeDatabaseCoreAsync()` and using bounded 30-second lock timeouts.
  - Added `services.AddDataProtection()`, explicit seeding `IConfiguration`, SQL command timeouts (`60s`), and Grade 8 student test fixtures to `TestDatabaseManager.SeedInitialDataAsync()`.
  - Removed `UseEnvironment("Development")` from `MvcRoutingIntegrationTests` and `Phase2HotfixAuthTests`; enabled `EnableDemoQuickLogin` in `EduScopeWebTestFactory` under `"Testing"`; updated `Scenario18` local today start date and `SecurityGateIntegrationTests` cross-tenant task assertions.
- **Verification Evidence**:
  - Debug & Release builds: 0 warnings, 0 errors.
  - Unit tests: **51 / 51 Passed**.
  - Negative safety tests (`DatabaseSafetyGuardTests`): **31 / 31 Passed**.
  - Bounded smoke test (`TasksApiIntegrationTests` + `SqlServerTenantIsolationTests`): **4 / 4 Passed** (`2 s`).
  - Full integration suite: **173 / 173 Passed** in Pass 1 (`38 s`) and **173 / 173 Passed** in Pass 2 (`39 s`).
  - `EduScopeDb` and `EduScopeDb_New` verified untouched (`sys.partitions` counts match baseline).
  - Report authored: `docs/EDUSCOPE_SAFE_INTEGRATION_TEST_INFRASTRUCTURE_REPORT.md`.

## [Phase 5.5.2 Final Acceptance Blocker Hotfix - TSK-518] - 2026-11-30

### One-Time Assignment Single Occurrence Guarantee, Deduplication & Feedback Harmonization
- **SQL Server Ground-Truth Verification (`EduScopeDb_New`)**:
  - Queried user assignment `New Surprise one-tiime observation of hina` (`4A0F1E80-1FFA-449B-9242-E6394BEBCC83`).
  - Confirmed database was never duplicated: strictly **1 TaskOccurrence** (`CC2F1C66-30D7-4879-BDB5-C57BE6671F7A`) and **1 AssessmentInstance** (`53ACAC70-AA7D-475F-97E3-99864B9BE1FB`) exist in SQL Server.
- **In-Memory Collection Double Addition Resolution (`AssignmentPlanService.cs`)**:
  - Identified root cause: `plan.Occurrences.Add(occ)` was called immediately after `GenerateOccurrenceForPlanAsync`, which had already inserted `occ` into `plan.Occurrences` via EF Core navigation fixup.
  - Added deduplication guard `if (occ != null && !plan.Occurrences.Any(o => o.Id == occ.Id)) { plan.Occurrences.Add(occ); }`.
  - Added `.Select(o => o.Id).Distinct().Count()` in `MapToDtoAsync` for defensive total and completed occurrence counting.
- **Feedback Message Harmonization**:
  - In `AssignmentsController.cs`, formatted creation success alert to: `Assignment created successfully. 1 assessment scheduled for {assignee} on {schedDateStr}.` (or `{occCount} assessments scheduled for {assignee} starting on {schedDateStr}.` for batch).
  - In `AssignmentPlanService.GenerateDueOccurrencesAsync`, updated single-plan generation feedback to: `This One-Time assignment is already scheduled for {occDate}. No additional assessments were created.`
- **Double-Click Prevention (`Index.cshtml`)**:
  - Added form submission interceptor immediately disabling `#btn-create-assign` and displaying `<span>⏳ Creating &amp; Scheduling...</span>`.
  - Reset button state to enabled with `<span>✓ Create &amp; Assign</span>` whenever `openCreateModal()` is triggered.
- **Deferred Mobile Dropdown Limitation**:
  - Documented OS-native `<select>` menu horizontal popup overflow for long template strings on mobile viewports; agreed to address in future UI polish using a searchable modal selector (e.g., Select2), without installing third-party libraries in this hotfix.
- **Verification Evidence**:
  - Clean Debug and Release builds (0 errors, 0 warnings).
  - 51/51 Unit tests passed (100% Green).
  - 10/10 Phase 5.5.2 Integration scenarios passed (100% Green), including `Scenario10_OneTimeAssignment_CreatesExactSingleTaskOccurrence_AndSingleAssessmentInstance`.
  - Live Puppeteer browser test: verified creation banner, single occurrence count in table (`1 occurrence(s)`), and single-plan `⚡ Generate` feedback message.
  - Both databases (`EduScopeDb` and `EduScopeDb_New`) preserved strictly intact.
- **Documentation**:
  - Authored comprehensive report: `docs/EDUSCOPE_PHASE_5_5_2_FINAL_ONETIME_OCCURRENCE_VERIFICATION_REPORT.md`.
- **Product Owner Manual Acceptance & Phase 5.5.2 Closure**:
  - The Product Owner manually confirmed and accepted the One-Time assignment creation workflow and verified success messaging.
  - Formally closed Phase 5.5.2 (`TSK-516`, `TSK-517`, `TSK-518`).
  - Recorded native mobile dropdown popup overflow as deferred UX technical debt (`UX-DEBT-01`) for future searchable selector enhancement.
  - Phase 5.5.3 authorized as next milestone; Phase 6 remains strictly paused.

## [Phase 5.5.2 Hotfix - TSK-517] - 2026-11-29

### Timezone Dates, Past-Date Guard, Occurrence Feedback, Due Preview & Mobile Dropdown
- **School Time Zone Resolution (`SchoolDateTimeHelper.cs`)**:
  - Implemented `SchoolDateTimeHelper` resolving `Pakistan Standard Time` (UTC+5) with cross-platform fallback.
  - Eliminated early-morning date slip (12:00 AM–5:00 AM PKT) where raw `DateTime.UtcNow` defaulted to yesterday.
  - Form datepickers and server queries now consistently operate on the active school's local date (`2026-11-29`).
- **Past-Dated Assignments Guard**:
  - Server-side validation in `AssignmentPlanService.CreateAssignmentPlanAsync` rejects `StartDate < SchoolLocalDate` with `InvalidOperationException` (HTTP 400 Bad Request).
  - Enforced `EndDate >= StartDate` for recurring schedules.
  - Client-side validation: `min` attribute on `#plan-start-date` and dynamic `min` on `#plan-end-date`, plus JavaScript submit interceptor preventing past-dated submissions.
- **Accurate Occurrence Generation Feedback**:
  - Enhanced `AssignmentPlanService.GenerateDueOccurrencesAsync` and `AssignmentsController.GenerateDue` to distinguish one-time assignments already generated, existing up-to-date recurring tasks, and newly produced occurrences.
  - Emits descriptive messages avoiding confusing "0 new generated" feedback when tasks are already up-to-date.
- **Due Days Offset Clarification & Live Working Days Preview**:
  - Clarified that `TaskRecurrenceService.CalculateDueDate` offsets by **working days** only (skipping weekends & school holidays).
  - Updated label to `"Due After (Working Days)"` with subtitle `(Skips weekends & school holidays)`.
  - Added live badge preview `#due-date-preview`: `Scheduled: Dec 1, 2026 · Due: Dec 3, 2026 (2 working days)` updating in real-time.
- **Mobile Dropdown & Template Grouping**:
  - Grouped assessment templates in `Index.cshtml` into `<optgroup label="Assessment Rubrics & Standard Forms">` and `<optgroup label="Development & Testing Rubrics">`.
  - Added CSS select wrapper and mobile modal rules in `site.css` ensuring zero horizontal overflow on 320px viewports (modal width 304px, 100% of container).
- **Dashboard Task Count Accuracy**:
  - Corrected `DashboardService.cs` so Coordinator `dueTodayCount` and `activeTasks` only count actionable tasks (`Scheduled`, `InProgress`, `Returned`), strictly excluding `Approved`, `Cancelled`, `Submitted`, and `UnderReview`.
  - Corrected Principal `overdueTasksCount` to exclude submitted and approved tasks.
  - Updated `AssessmentExecutionService.GetTasksAsync` (`today` tab) to exclude approved and cancelled tasks.
- **Verification & Test Suite**:
  - Clean Debug and Release builds (0 errors, 0 warnings).
  - Added `Phase552HotfixUnitTests.cs`: 5 Unit tests passing (total 51 Unit tests, 100% Green).
  - Added 4 scenarios to `Phase552SimplifiedAssignmentIntegrationTests.cs`: 9 Integration tests passing (100% Green).
  - Multi-viewport browser verification across 7 viewports (320px, 360px, 375px, 390px, 430px, 768px, 1280px) with zero overflow.
  - Both databases (`EduScopeDb` and `EduScopeDb_New`) preserved intact.
- **Documentation**:
  - Authored report: `docs/EDUSCOPE_PHASE_5_5_2_MANUAL_TESTING_HOTFIX_REPORT.md`.

## [Phase 5.5.2 - TSK-516] - 2026-11-25

### Simplified Principal Assignment Creation & Automatic Occurrence Generation
- **5-Field Primary Assignment Workflow (`Views/Assignments/Index.cshtml`)**:
  - Re-architected `#modal-create` from a 15-field complex form into a streamlined 5-field primary workflow:
    1. *Assessment Form*: Dropdown of active published templates showing user-friendly names and categories.
    2. *Target Selection*: Dynamic container adapting between Teacher observation (Target Teacher dropdown with optional Grade/Section/Subject context) and Student assessment (Grade dropdown, Section dropdown defaulting to "All Sections (Grade-wide Batch)", and Subject dropdown).
    3. *Assigned Coordinator*: Scoped coordinator selection dropdown.
    4. *Date & Frequency*: Defaulted to One-Time / On-Demand with single "Scheduled Date" picker defaulting to today; recurring options dynamically display start and end dates.
    5. *Optional Instructions*: Textarea for focus areas and guidance.
  - Collapsed Advanced Options (`<details>`): Priority, Custom Title Override, Due Days Offset (default 2), Working Days Only checkbox (default true), and Execution Mode.
  - Primary Action Button: `✓ Create & Assign` (`class="btn primary"`).
- **Interactive Titling & Mode Engine**:
  - Formula: `{TemplateName} — {TargetDisplayName}` (e.g. `Classroom Observation — Ayesha Malik` or `Student Notebook Inspection — Grade 8-A English`).
  - Added user customization tracking (`data-customized` flag on `input`) to ensure manual custom titles are never overwritten by subsequent field changes.
  - Automatically sets `ExecutionMode` to `PerStudent` for student assessment templates and clears inactive input `name` attributes to prevent stale parameter binding.
- **Backend Occurrence Generation (`AssignmentPlanService.cs` & `AssignmentsController.cs`)**:
  - Automatic occurrence generation upon plan creation: creates `TaskOccurrence` and associated `AssessmentInstance`(s) immediately for `plan.StartDate`.
  - For `OneTime` plans, `plan.NextOccurrenceDate` is set to `null` to guarantee idempotency and prevent duplicate generation by scheduled batch jobs.
  - For recurring plans (`Weekly`, `Daily`, etc.), `plan.NextOccurrenceDate` is advanced to the next occurrence date.
  - Accurate ground-truth occurrence count retrieval in `MapToDtoAsync`.
  - Updated `AssignmentsController.Create` to report exact scheduled occurrences count in green feedback alert.
- **Verification & Test Suite**:
  - Clean Debug and Release builds (`0 errors, 0 warnings`).
  - Added 2 Unit Tests in `Phase5RecurrenceAndScoringUnitTests.cs`: **46 Passed, 0 Failed**.
  - Added 5 Integration Tests in `Phase552SimplifiedAssignmentIntegrationTests.cs`: **137 Passed, 0 Failed**.
  - Total automated test suite: **183 Passed (100% Green)**.
  - Verified across 5 viewports (320px, 375px, 390px, 768px, 1280px) via automated headless browser runner (`verify_modal_ui.js`): **0 horizontal overflow**.
  - Preserved both `EduScopeDb` and `EduScopeDb_New` intact with zero modifications.
- **Documentation**:
  - Authored completion report: `docs/EDUSCOPE_PHASE_5_5_2_SIMPLIFIED_ASSIGNMENT_COMPLETION_REPORT.md`.

### Global Mobile Responsiveness, Viewport Layout, Left Clipping & Topbar Compacting
- **User Manual Acceptance**:
  - Confirmed 10/10 manual test scenarios PASSED (HT-01 through HT-10) on 24 November 2026. Phase 5.5.1 officially accepted and closed.
- **Root-Cause Architectural Fix for Left Clipping**:
  - Overrode `.content` `margin: auto` with `margin: 0; width: 100%;` on `@media(max-width: 850px)` and smaller, eliminating negative horizontal offset where centered wide children were pushed off the left screen edge ($x < 0$).
  - Added global layout safeguards: `html, body { width: 100%; max-width: 100%; overflow-x: hidden; }` and `.app, .main { width: 100%; max-width: 100%; min-width: 0; }`.
- **Table Container Wrapping & Responsive Tables**:
  - Enclosed all raw tables across `Organizations.cshtml`, `Subscriptions.cshtml`, `OrganizationDetail.cshtml`, and `Platform/Index.cshtml` in `<div class="table-wrap">` with `-webkit-overflow-scrolling: touch`.
  - Harmonized `.data-table` and `.tbl` with `min-width: 630px` and unified clean borders.
- **Header Stacking & Responsive Grids**:
  - Converted unstacked inline flex headers (`module-header`) to responsive `.page-head` stacking vertically on mobile.
  - Added `.package-grid` (`minmax(min(280px, 100%), 1fr)`) and `.platform-grid` for mobile-friendly wrapping.
- **Topbar Control Compacting Across Viewports**:
  - `1024px`: Hidden `#btn-phone-toggle` on tablets/laptops; condensed API status to pulse dot; truncated `.top-school` and `.role-select`.
  - `850px`: Truncated `.top-school` to 120px and `.role-select` to 120px; hidden `.top-small`.
  - `600px`: Compacted topbar padding to 8px; `.top-school` to 85px; `.role-select` to 85px; toolbar buttons to 5px 7px.
  - `360px` (320px devices): Compacted `.top-school` to 60px; `.role-select` to 70px; hidden notification count badge.
- **Reviews & Task Search Bar Responsiveness**:
  - Replaced hardcoded `style="width: 300px;"` with `style="width: 100%; max-width: 300px;"` and added `flex-wrap: wrap;` on search bar wrappers.
- **Automated Verification**:
  - Built real browser automation test script (`scratch/verify_mobile_viewports.cjs`) evaluating 8 viewports (320px, 360px, 375px, 390px, 430px, 768px, 1024px, 1280px) across 8 primary pages.
  - Verified 208/208 assertions passed (100% Green, 0 failed), confirming `scrollWidth <= innerWidth` and `h1Left >= 0` everywhere.
  - Captured 40 high-resolution screenshots saved to `wwwroot/screenshots/` and artifact directory.
  - Preserved 176 passing automated tests (44 Unit + 132 Integration, 100% Green).
  - Clean Debug and Release builds (0 warnings, 0 errors).
  - Zero database schema changes; `EduScopeDb` and `EduScopeDb_New` preserved intact.
- **Documentation**:
  - Authored comprehensive completion report: `docs/EDUSCOPE_PHASE_5_5_1_HT09_GLOBAL_MOBILE_HOTFIX_REPORT.md`.

## [Phase 5.5.1 Hotfix - TSK-514] - 2026-11-24

### Role Authorization, Dashboard Routing, Interactive Quick Actions & Mobile Responsiveness
- **Defense-in-Depth Role Authorization**:
  - Enforced `[Authorize(Roles = "...")]` on `AssignmentsController` and `ReviewsController` in `EduScope.Web`, blocking Teacher Ayesha with `403 Forbidden`.
  - Enforced role restrictions on `AssessmentAssignmentsController` and `AssessmentReviewsController` in `EduScope.Api`.
  - Implemented `EnsureCanManageAssignments()` in `AssignmentPlanService.cs` throwing `UnauthorizedAccessException` on unauthorized mutations.
  - Redirected pure teachers navigating to `/assessments` directly to `/observations`.
  - Filtered `AssessmentExecutionService.GetAssessmentsListAsync` to restrict teacher visibility to approved evaluations where they are the designated target (`TargetId == teacherId && Status == Approved`).
  - Added role restrictions to `LandingPageService.IsAuthorizedForUrl` for `/assignments`, `/reviews`, `/tasks`, `/calendar`, and `/assessments`.
- **Coordinator Navigation & Work Allocation**:
  - Added "Dashboard" (`/dashboard`) as top item in Coordinator's sidebar under `My Evaluations` and in bottom mobile navigation.
  - Wrapped "Work Allocation" button on `/tasks` in a role check, hiding it from non-supervisory coordinators.
- **Role Dashboard Routing & Landing Pages**:
  - Injected `ILandingPageService` into `HomeController.Index` to dynamically route authenticated users to their role landing page (`PlatformAdmin` -> `/platform`, `Owner` -> `/organization/dashboard`, `Principal` -> `/dashboard`, `Teacher` -> `/teacher-forms`, `Coordinator` -> `/tasks`).
  - Added redirection guards to `DashboardController.Index` ensuring Platform Admin, Owner, and Teacher land in their respective operational areas rather than seeing an uncontextualized school dashboard.
- **Interactive KPI Cards & Relabeled Metric**:
  - Relabeled third dashboard KPI card to "Submitted for Review" (subtitle: "Awaiting supervisory sign-off") matching `SubmittedTasksCount` query semantics.
  - Wrapped all 4 KPI cards in clickable links to their filtered queues (`/reviews`, `/tasks?tab=overdue`, `/tasks?tab=submitted`, `/assessments?status=Approved`).
  - Implemented dedicated `.quick-action-card` components with icons, titles, subtitles, hover elevation, and keyboard `:focus-visible` outlines.
- **Mobile Responsive Layout**:
  - Added CSS media queries for 1024px, 850px, and 600px.
  - `.cols4` collapses to 2 columns on tablet and 1 column on mobile, resolving severe card crushing and text distortion.
  - `.layout2` collapses to single column.
  - `.page-head` stacks vertically on mobile with responsive font sizing (20px).
  - `#btn-phone-toggle` hidden on physical mobile viewports.
  - Status indicator text and persona selector condensed on small screens.
  - 44px minimum touch targets preserved across all interactive controls.
- **Automated Verification**:
  - Added Scenarios 05, 06, and 07 to `Phase551DashboardIntegrationTests.cs`.
  - 176 automated tests passing (44 Unit + 132 Integration, 100% Green).
  - Clean Debug and Release builds (0 errors, 0 warnings).
  - Zero database schema changes; `EduScopeDb` and `EduScopeDb_New` preserved intact.
- **Documentation**:
  - Authored comprehensive hotfix report: `docs/EDUSCOPE_PHASE_5_5_1_MANUAL_TESTING_HOTFIX_REPORT.md`.

## [Phase 5.5.1 - TSK-513] - 2026-11-24

### Simplified Role-Based Navigation & Live Operational Dashboard
- **Navigation Simplification**:
  - Reorganized role-based menus in `NavigationService.cs` into high-priority **Daily Operations** (Dashboard, Assign Assessments, Pending Reviews, Reports, My Tasks, Planner) and an accessible collapsible **Administration & Setup** drawer.
  - Implemented HTML5 `<details>` / `<summary>` collapsible navigation rendering in `_Layout.cshtml` with CSS animated chevron indicators.
  - Automatically maintains the administration drawer in open state when visiting admin pages (`/academic`, `/students`, `/staff`, `/templates`, etc.).
  - Retained 100% of existing authorized routes without breaking bookmarked URLs or integration test assertions.
- **Live Database-Driven Dashboard**:
  - Created REST endpoint `GET /api/v1/dashboard/summary` in `EduScope.Api.Controllers.v1.DashboardController`.
  - Implemented `DashboardService` in `EduScope.Infrastructure.Services` querying tenant/school/branch scoped aggregates and recent activity.
  - Implemented `IEduScopeApiClient.GetDashboardSummaryAsync()` and wired `DashboardController` in `EduScope.Web` to pass the live model to `Views/Dashboard/Index.cshtml`.
  - Replaced all hardcoded sample numbers (`8`, `5`, `3`, `1`, "Nadia") and placeholder progress bars with real SQL-backed metrics.
  - Provided role-tailored metrics: Principal (Pending Reviews, Overdue Assessments, Assigned Assessments, Approved Assessments) and Coordinator (Requires Action, Due Today, Returned for Revision, Completed / Submitted).
  - Enforced anti-double-counting: student batch occurrences count the single parent `TaskOccurrence`.
  - Added clean empty states when database tables have zero records.
- **Automated Verification**:
  - Added `Phase551DashboardIntegrationTests.cs` (4 passing integration tests).
  - All 173 automated tests passing (44 Unit + 129 Integration, 100% Green across consecutive runs).
  - Zero database schema changes; both `EduScopeDb` and `EduScopeDb_New` preserved.
- **Documentation**:
  - Authored comprehensive completion report: `docs/EDUSCOPE_PHASE_5_5_1_NAVIGATION_DASHBOARD_COMPLETION_REPORT.md`.

## [Fresh Manual Test Database Preparation - Option A] - 2026-11-24

### Prepared EduScopeDb_New for Clean Manual Testing
- **Configurable Demo Seeding & Distributed Application Lock**:
  - Implemented `Seeding:SeedDemoTransactions` setting in `DatabaseSeeder.cs` (default `false`).
  - Wrapped `DatabaseSeeder.SeedAsync` in SQL Server distributed application lock (`sp_getapplock` / `sp_releaseapplock`), eliminating startup race conditions between simultaneous Web and API hosts.
  - Guarded sample task occurrences, corrective actions, teacher forms, assignment plans, and sample review submissions from automatic recreation on clean test environments.
- **Full Database Backup**:
  - Generated and verified full database backup of `EduScopeDb_New` at `C:\Program Files\Microsoft SQL Server\MSSQL15.MSSQLSERVER\MSSQL\Backup\EduScopeDb_New_PreCleanup_20261124_090800.bak` with checksum verification.
- **Transactional Cleanup (Option A — Clean Slate)**:
  - Safely cleared transactional records in FK-safe order: `AssessmentResponses`, `AssessmentInstances`, `TaskOccurrences`, `AssignmentPlans`, `TeacherFormResponses`, `TeacherForms`.
  - All 6 transactional tables verified at exactly 0 records.
  - Master data verified 100% intact: 281 Tenants, 280 Schools, 2 Branches, 66 Users, 11 Roles, 107 Students, 205 Enrollments, 395 Templates, 439 Versions, 720 Criteria.
- **Connection Configuration**:
  - Updated `src/EduScope.Api/appsettings.json`, `appsettings.Development.json`, `src/EduScope.Web/appsettings.json`, and `appsettings.Development.json` to target `EduScopeDb_New` on `Anjum-Mac`.
  - Verified concurrent startup and repeated restart: 0 demo records recreated across multiple restarts.
  - `EduScopeDb` preserved untouched (175 plans, 498 occurrences, 1,772 instances, 374 responses).
- **Documentation**:
  - Authored comprehensive report `docs/EDUSCOPE_FRESH_MANUAL_TEST_DATABASE_PREPARATION_REPORT.md`.

## [Phase 5 Completion & Master Handoff] - 2026-11-24

### Phase 5 Officially Accepted & Closed
- User confirmed manual acceptance of task `T-100247` following repeated Return → Correction → Resubmission verification.
- Authored master handoff document: `docs/EDUSCOPE_MASTER_PROJECT_HANDOFF_PHASE_1_TO_5.md`.
- Consolidated architecture documentation, database environments status, and historical hotfix log.
- Automated testing baseline established: 169 passing tests (44 Unit + 125 Integration, 100% Green).
- Phase 6 marked as paused pending explicit user authorization.

## [Phase 5 Hotfix 7 - TSK-511] - 2026-11-24

### Repeated Return/Resubmission Workflow, Preserved Ratings Display & Coordinator Re-editing
- **Preserved Ratings Display in Read-Only Supervisory Inspection**:
  - Resolved issue where Principal inspecting a resubmitted or returned assessment saw blank rating controls without selected stars highlighted.
  - Updated `AssessmentExecutionService.GetTaskDetailsAsync` to accept and prioritize optional `instanceId`, ensuring `primaryInstance` matches the requested student rather than defaulting to the first sibling.
  - Included `TemplateVersion.Criteria` when loading `AssessmentInstances`, ensuring `CriterionCode` and `CriterionTitle` are populated in all response DTOs.
  - Added `isInitialLoad` guard in `Details.cshtml` to prevent premature DOM reads from overwriting in-memory responses on initial render.
  - Styled read-only selected ratings with `background: var(--blue) !important; color: white !important; opacity: 1 !important;`, providing distinct visual indicators for evaluated scores.
- **Coordinator Assessment Correction & Resubmission on Repeated Return**:
  - Resolved issue where Coordinator opening an assessment returned a second time was unable to edit ratings or resubmit because controls remained disabled.
  - Cleaned up obsolete zero-response dummy placeholder instances (`Grade 8- Roster`) that were mistakenly selected as the primary instance.
  - Decoupled form editability strictly to the active student's status: `var isStudentEditable = isEvaluator && (isDraft || isReturned);`.
  - When `isStudentEditable` is true, calls `setFormEditable(true)`, exposes `#btn-save-draft` and `#btn-submit-assessment`, and renders `#callout-returned` with the supervisor's return reason.
  - Synchronized in-memory draft responses in `saveActiveDraft()` so edits persist across student tab switches.
- **Automated Verification**:
  - Added `Scenario19_StudentBatch_RepeatedReturnAndResubmission_PreservesRatingsAndEditability` in `Phase5AssignmentAndExecutionIntegrationTests.cs`.
  - Full automated test suite: **169 tests passing (44 Unit + 125 Integration, 100% Green across consecutive runs)**.
  - Clean builds in Debug and Release configurations (0 errors, 0 warnings).

## [Phase 5 Hotfix 6 - TSK-510] - 2026-11-20

### Student Batch Review and Approval Workflow, Supervisory Actions & Review Queue
- **Supervisor Action Bar & Callouts on `/tasks/{id}`**:
  - Resolved missing supervisor actions on the assessment execution/detail page (`Views/Tasks/Details.cshtml`).
  - Added dynamic `#supervisor-actions-bar` in the page header with `✓ Approve Assessment` and `⚑ Return for Revision` buttons visible to authorized supervisors when viewing an assessment in `Submitted` status.
  - Added `#callout-supervisor-review` banner at the top of the rubric displaying: *"⏳ Ready for Supervisory Review & Approval: Evaluation for {StudentName} has been submitted by {CoordinatorName} and is ready for your quality review."* with direct Approve and Return action buttons.
  - Implemented `#modal-supervisor-approve` and `#modal-supervisor-return` dialogs posting to `/tasks/{task.Id}/assessments/{instanceId}/approve` and `/return`, with return reason validation and endorsement remarks.
- **Review Queue Discoverability & Context**:
  - Added instant client-side search toolbar (`#review-search-input`) in `Views/Reviews/Index.cshtml`, filtering rows instantly across student name, roll number, plan/task title, template name, evaluator, and grade/section.
  - Added category filter pills: `All`, `Students`, and `Teachers`.
  - Prominently rendered `TaskTitle` (`Class8 Student Notebook Inspection`) in bold in Column 1 alongside the template code subtitle.
  - Populated `SectionName` and displayed grade and section tags in Column 3.
  - Updated the "Inspect" button to link to `/tasks/{taskOccurrenceId}?instanceId={assessmentInstanceId}`, automatically focusing the inspected student.
- **Independent Student Lifecycle & Decoupled State**:
  - Decoupled student review and approval eligibility from parent occurrence status, allowing supervisors to approve Student 1 while keeping Student 2 in Submitted or Returned status.
  - Updated `switchStudent` in JavaScript to dynamically toggle the supervisor action bar, banners, and form editability based on the selected student's individual status (`Submitted`, `Approved`, `Returned`, `Draft`).
  - Implemented `setFormEditable`: when viewing an Approved student, inputs and save/submit buttons are disabled; when viewing a Returned student, inputs are enabled and Save/Submit buttons appear.
  - Updated `AssessmentReviewService.cs` parent task occurrence status aggregation: sets `Approved` only if all sibling students are approved; `Returned` if any sibling is returned; `Submitted` if all remaining are submitted/approved; and `InProgress` if any sibling is draft.
- **Tasks Controller MVC Endpoints & Redirection**:
  - Added `ApproveAssessment` and `ReturnAssessment` POST actions to `TasksController.cs`, routing to `_apiClient.ApproveAssessmentAsync` and `_apiClient.ReturnAssessmentAsync` with CSRF protection, TempData success/error alerts, and redirection back to `/tasks/{id}?instanceId={instanceId}`.
- **Automated Verification**:
  - Added new integration regression test `Scenario22_StudentBatch_BothSubmitted_IndependentReviewLifecycle` in `Phase5AssignmentAndExecutionIntegrationTests.cs`, testing the complete 12-step lifecycle.
  - Complete automated test suite: **168 passed, 0 failed, 0 skipped (44 Unit + 124 Integration, 100% Green)**.
  - Executed end-to-end browser test automation via Microsoft Edge (`docs/phase5_test11_review_browser_verification.cjs`), validating the entire 7-phase review lifecycle.

## [Phase 5 Hotfix 5 - TSK-509] - 2026-11-20

### Student Batch Assessment Execution, Coordinator Reassignment & Roster Expansion
- **Grade-Level Student Roster Auto-Expansion**:
  - Resolved student roster omission where selecting a grade (e.g. `Grade 8`) without specifying a section resulted in `ClassSectionId == null`, causing the system to create a single dummy placeholder instance (`TargetDisplayName = "Grade 8- Roster"`).
  - Updated `AssignmentPlanService.GenerateOccurrenceForPlanAsync`, `AssessmentExecutionService.GetTaskDetailsAsync`, and `AssessmentExecutionService.GetStudentBatchRosterAsync` to automatically expand all active enrolled students across all sections of the grade when `ClassSectionId` is null.
  - Automatically cleaned up orphaned zero-response placeholder instances on task load and persisted individual `AssessmentInstance` records for each enrolled student (e.g., `Adan Saeed` and `Hamza Ali`).
- **Student Batch UI Roster & Isolated Execution**:
  - Updated `Details.cshtml` to recognize batch mode when `TargetType == "Student"`, `ExecutionMode == "PerStudent"` / `"Batch"`, or `Model.AssessmentInstances.Count > 1`.
  - Rendered interactive Student Roster card with individual student tabs, display name, roll number, and status tags (`Draft`, `Submitted`, `Approved`, `Returned`).
  - Added dynamic rubric header indicating the active selected student name (`Evaluation Criteria & Rubric: [Student Name]`).
  - Implemented in-memory client state isolation: switching between students automatically caches active draft values and swaps the rubric form state, preventing cross-student draft response leakage.
  - Guarded backend `TasksController.SaveDraft` and `TasksController.SubmitAssessment` against missing `instanceId` in batch student tasks, returning `400 Bad Request` instead of silent fallback.
- **Coordinator Reassignment Contract & Modal Harmonization**:
  - Fixed `Guid.Empty` binding error (`New coordinator '00000000-0000-0000-0000-000000000000' was not found`) by adding `NewCoordinatorUserId` and `ReassignmentReason` alias properties to `ReassignCoordinatorRequest` in `EduScope.Contracts`.
  - Updated reassignment modal form in `Assignments/Index.cshtml` to use `name="NewAssigneeUserId"` and `name="Reason"`, ensuring seamless binding in both API and MVC controllers.
- **Occurrence Generation Semantics & Clarity**:
  - Clarified recurrence feedback when manual generation is triggered on a one-time plan whose occurrence was already generated at plan creation time.
  - Replaced misleading "0 new occurrences (0 existing skipped)" message with a descriptive banner indicating all occurrences are up to date.
- **Automated Verification**:
  - Added automated integration test `Scenario21_StudentBatchRoster_GradeScope_Reassignment_AndIndividualLifecycle` in `Phase5AssignmentAndExecutionIntegrationTests.cs`.
  - Executed end-to-end browser automation script `docs/phase5_test11_browser_verification.cjs` via Puppeteer, verifying login, occurrence generation, coordinator reassignment modal, student roster rendering, student draft isolation, and persistence.
  - Automated test baseline now stands at **167 passed: 44 unit tests and 123 integration tests (0 failed, 0 skipped)**.

## [Phase 5 Hotfix 4 - TSK-508] - 2026-11-20

### Security & Authorization
- **Principal vs. Evaluator Separation of Concerns**: Enforced multi-layered defense-in-depth across Application (`AssessmentExecutionService`), Web API (`AssessmentsController`), MVC Client (`TasksController`), and UI View (`Details.cshtml`).
  - When a School Principal or supervisor views an assessment assigned to another evaluator (e.g. Coordinator Sana Fatima), the interface enters **Supervisory Monitoring Mode** (`isReadOnly = true`, `canExecute = false`).
  - Action buttons (`#btn-save-draft`, `#btn-submit-assessment`, `#btn-batch-save-draft`, `#btn-batch-submit`) are completely hidden from the DOM for non-evaluators.
  - Form inputs are disabled client-side; any unauthorized POST attempt to Save Draft or Submit is intercepted server-side with `403 Forbidden` (`UnauthorizedAccessException`).
- **Zero-Access Teacher Isolation**: Enforced strict access boundary where teachers can only view tasks explicitly assigned to them (`occ.AssigneeUserId == _tenantContext.UserId`). Unauthorized access attempts by teachers to coordinator evaluation tasks return `404 Not Found`.
- **Cross-Tenant Boundary Enforcement**: Verified complete multi-tenant isolation; cross-tenant modification attempts are rejected with `403 Forbidden` / `SecurityException`.
- **Supervisor Role Guard in Reviews**: `ApproveAssessmentAsync` and `ReturnAssessmentAsync` enforce that only authorized supervisory roles (`PlatformAdmin`, `Owner`, `Principal` within school, `SeniorCoordinator`/`HOD` within branch) can approve or return submitted assessments. Evaluator self-approval is rejected with `403 Forbidden`.

### Fixed & Enhanced
- **Independent Weekly Occurrence Lifecycle**: Confirmed that weekly recurrence tasks generate distinct `TaskOccurrence` and `AssessmentInstance` records. Approving Week 1 in the review queue leaves subsequent occurrences (Week 2, Week 3) in `Scheduled` status, without series-level locking.
- **Student Batch Roster Auto-Expansion**: Updated `AssignmentPlanService` occurrence generation to expand student instances when `ExecutionMode` is `Batch` or `PerStudent`.
- **Review Queue Actions**: Harmonized `/reviews` return and approve forms with CSRF anti-forgery tokens, explicit textarea selectors, and immediate supervisor return/approval processing.
- **Automated Test Baseline**: Added 4 comprehensive end-to-end integration test scenarios (`Scenario17` through `Scenario20`) covering principal read-only enforcement, weekly approval independence, role matrix edge cases, and student batch lifecycles. All 166 automated tests pass (44 Unit + 122 Integration).
- **Live Browser Verification**: Automated full multi-user testing (`docs/phase5_multiuser_browser_verification.cjs`) confirming live browser behavior across Principal Nadia, Coordinator Sana, and Teacher Ayesha.

## [Phase 5 Hotfix 3 - TSK-507] - 2026-11-20

### Fixed
- **Question/Criteria Hierarchy**: Implemented multi-level arbitrary hierarchy rendering with indented child criteria via recursive partial view `_TaskCriterionItem.cshtml`.
- **Heading Criteria Exclusion**: Excluded structural headings (`ScoringMode == NoneGroup` or `ResponseType == Informational`) from editable inputs, weights, max scores, database response persistence, and submission required validation.
- **Criterion Response Controls**: Replaced generic text inputs with response-type specific controls: interactive 5-star ratings, Yes/No radio selectors, numeric marks inputs, percentage inputs, choices, and qualitative textareas.
- **Numeric Range Bounds**: Enforced configured `[MinScore, MaxScore]` bounds on numeric marks both client-side and server-side, strictly preserving exact numeric `0.0` vs `null`.
- **Remarks Field Classification**: Established clear four-tier separation between `RemarksOnly` qualitative criteria, per-criterion evaluator notes, N/A exclusion reasons, and overall coordinator evaluation remarks.
- **Save Draft vs Submit Validation**: Decoupled Save Draft (permits incomplete responses and partial progress) from Submit (enforces mandatory non-heading responses). Added top validation summary box with smooth scroll and red border highlighting for invalid rows.
- **Duplicate Criterion Code Crash**: Resolved `ArgumentException: An item with the same key has already been added` in `AssessmentExecutionService.cs` by keying lookups by `CriterionId` GUID instead of duplicate code strings.
- **EF Core Concurrency**: Fixed `DbUpdateConcurrencyException` when saving draft responses with pre-generated GUIDs by explicitly invoking `_context.AssessmentResponses.Add(...)`.
- **Query Optimization**: Added `.AsSplitQuery()` to `TeacherFormService.GetTeacherFormsAsync` to eliminate Cartesian product and query timeouts on SQL Server.
- **Test Robustness**: Resolved section capacity saturation in `Phase3AcademicTests.cs` and added 4 new integration scenarios (`Scenario13`–`Scenario16`).

## [Phase 5 Hotfix 2 - TSK-506] - 2026-11-19

### Fixed
- **Occurrence Generation Discoverability**: Added toolbar and row-level `⚡ Generate` buttons to `/assignments` and `/calendar`.
- **CriterionId Persistence**: Resolved draft save FK constraint violation by passing `CriterionId` GUID in web and client models.
- **Draft Persistence State**: Restored numeric zero, Yes/No, and N/A checkbox state rendering on page reload.
- **Submission Serialization**: Harmonized assessment submission parameters and batch payload keys.

## [Phase 5 Hotfix 1 - TSK-504 & TSK-505] - 2026-11-19

### Fixed
- **Duplicate API Client Members**: Eliminated 117 CS0111 duplicate-member compiler errors in `EduScopeApiClient.cs`.
- **Scenario05 Test Collision**: Isolated assessment draft test fixtures to preserve exact numeric zero semantics.
- **Nullable Annotations**: Resolved compiler warnings in `AssessmentTemplatesController.cs`.

## [Phase 5 Initial Release - TSK-501 to TSK-503] - 2026-11-19

### Added
- **Coordinator Assignments & Recurrence Engine**: `AssignmentPlan`, `TaskOccurrence`, working days scheduling, recurrence rules.
- **Work Planner & My Tasks**: 7-day academic horizon planner (`/calendar`) and coordinator task workspace (`/tasks`).
- **Rubric Execution & Review**: Dynamic assessment execution (`/tasks/{id}`), student batch grading, supervisory review queue (`/reviews`).
