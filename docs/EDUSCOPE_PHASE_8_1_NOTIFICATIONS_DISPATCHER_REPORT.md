# EduScope Phase 8.1 (`TSK-801`) — Notifications & Alert Dispatcher Completion Report

**Branch:** `feature/phase-8-1-notifications-alerts`  
**Base Commit:** `6ebff229fc289ad75b311f836adb9de0005db9cd`  
**Status:** Implemented & Verified — Awaiting Formal Product Owner Acceptance (Not Merged to `main`)

---

## 1. Mandatory Discovery Summary

- **Existing Design Patterns Reused**:
  - Clean Architecture (`Domain` → `Contracts` → `Application` → `Infrastructure` → `Api` → `Web`), `AuditableEntity` / `IBranchScopedEntity` / `ITenantScopedEntity`, `EduScopeDbContext` global query filters (`!IsDeleted` + `TenantId`), and `ReviewEligibilityHelper` for Two-Tier / Single-Tier / self-target confidentiality.
  - `SchoolDateTimeHelper` for school-local timezone calculations (`Pakistan Standard Time` default, branch/tenant timezone override).
  - `IEduScopeApiClient` + `EduScopeApiClient` + `AuthHeaderHandler` + `[ValidateAntiForgeryToken]` MVC proxy pattern.
  - `EduScope_IT_*` isolated SQL Server integration testing harness (`TestDatabaseManager`, `EduScopeApiTestFactory`).
- **Existing Placeholders Replaced**:
  - `_Layout.cshtml` had a hardcoded unread badge (`2`) on a static `<a href="/notifications">` link.
  - `NotificationsController.cs` and `Views/Notifications/Index.cshtml` rendered static placeholder HTML.
- **Missing Capabilities Added**:
  - Persistent `Notification` and `NotificationOutboxMessage` entities, `INotificationService`, `INotificationDispatcher`, `INotificationEmailSender` (`NoOpNotificationEmailSender` + `SmtpNotificationEmailSender`), `INotificationOutboxProcessor`, `INotificationReminderService`, and `NotificationBackgroundService` (no `BackgroundService` existed previously).

---

## 2. Changed & Added Files

### Domain & Contracts
- `src/EduScope.Domain/Enums/DomainEnums.cs` — Added `NotificationType`, `NotificationChannel`, `NotificationDeliveryState`, `NotificationFailureCategory`.
- `src/EduScope.Domain/Entities/Notifications/NotificationEntities.cs` — Added `Notification` and `NotificationOutboxMessage`.
- `src/EduScope.Contracts/Notifications/NotificationContracts.cs` — Added `NotificationDto`, `NotificationSummaryDto`, `NotificationListResponse`, `MarkNotificationReadResponse`, `MarkAllNotificationsReadResponse`, `NotificationOpenResolutionDto`.

### Application
- `src/EduScope.Application/Interfaces/INotificationService.cs` — Added `INotificationService`, `INotificationDispatcher`, `NotificationDispatchRequest`, `INotificationEmailSender`, `NotificationEmailOptions`, `NotificationBackgroundOptions`, `NotificationEmailMessage`, `EmailSendResult`, `INotificationOutboxProcessor`, `INotificationReminderService`.
- `src/EduScope.Application/Common/Helpers/NotificationFormattingHelper.cs` — Added bounded destination sanitization, exponential backoff calculation, secret redaction, school-local timestamp formatting, and reminder key generation.

### Infrastructure & Migration
- `src/EduScope.Infrastructure/Persistence/EduScopeDbContext.cs` — Added `Notifications` and `NotificationOutboxMessages` DbSets, unique filtered indexes, query indexes, and `RowVersion`.
- `src/EduScope.Infrastructure/Migrations/20261214203414_Phase81NotificationsAndOutbox.cs` (+ `.Designer.cs` + `EduScopeDbContextModelSnapshot.cs`) — Additive-only migration.
- `src/EduScope.Infrastructure/Services/Notifications/NotificationEmailSenders.cs` — `NoOpNotificationEmailSender` (default) and `SmtpNotificationEmailSender`.
- `src/EduScope.Infrastructure/Services/Notifications/NotificationDispatcher.cs` — Atomic outbox/in-app enqueue with active-account filtering and idempotent `EventKey` deduplication.
- `src/EduScope.Infrastructure/Services/Notifications/NotificationRecipientResolver.cs` — Role/scope/tier/separation-of-duties recipient resolution.
- `src/EduScope.Infrastructure/Services/Notifications/NotificationService.cs` — Scoped queries, pagination, mark-read, mark-all-read, and destination reauthorization.
- `src/EduScope.Infrastructure/Services/Notifications/NotificationOutboxProcessor.cs` — Atomic SQL lease claim (`ExecuteUpdateAsync`), retryable vs permanent failure handling, bounded backoff, and restart recovery.
- `src/EduScope.Infrastructure/Services/Notifications/NotificationReminderService.cs` — School-local due-tomorrow, overdue, and observation-acknowledgement reminder scanner.
- `src/EduScope.Infrastructure/Services/Notifications/NotificationBackgroundService.cs` — Graceful `BackgroundService` for outbox dispatch and periodic reminder scans.
- `src/EduScope.Infrastructure/DependencyInjection.cs` — Registered notification services, options, and hosted service.
- Integrated `INotificationDispatcher` into:
  - `src/EduScope.Infrastructure/Services/AssignmentPlanService.cs`
  - `src/EduScope.Infrastructure/Services/AssessmentExecutionService.cs`
  - `src/EduScope.Infrastructure/Services/AssessmentReviewService.cs`
  - `src/EduScope.Infrastructure/Services/ObservationService.cs`
  - `src/EduScope.Infrastructure/Services/CorrectiveActionService.cs`

### API & Web (MVC + TypeScript + CSS)
- `src/EduScope.Api/Controllers/v1/NotificationsController.cs` — Versioned `/api/v1/notifications` endpoints.
- `src/EduScope.Web/Services/IEduScopeApiClient.cs` & `src/EduScope.Web/Services/EduScopeApiClient.cs` — Typed notification client methods.
- `src/EduScope.Web/Controllers/NotificationsController.cs` — MVC `/notifications`, `/notifications/summary`, `/notifications/{id}/read`, `/notifications/read-all`, `/notifications/{id}/open`.
- `src/EduScope.Web/Views/Shared/_Layout.cshtml` — CSRF meta token and interactive accessible topbar notification bell dropdown.
- `src/EduScope.Web/Views/Notifications/Index.cshtml` — Full notification center with `All`/`Unread`/`Read` filters, pagination, and empty states.
- `src/EduScope.Web/TypeScript/notifications.ts` & `src/EduScope.Web/TypeScript/main.ts` — Bell dropdown controller compiled to `wwwroot/dist/bundle.iife.js`.
- `src/EduScope.Web/wwwroot/css/site.css` — Responsive styles (`320px`–`1280px+`).

### Tests
- `tests/EduScope.UnitTests/Phase81NotificationsUnitTests.cs` — 16 unit tests.
- `tests/EduScope.IntegrationTests/Phase81NotificationsIntegrationTests.cs` — 5 end-to-end SQL Server integration tests.
- `tests/EduScope.IntegrationTests/Infrastructure/EduScopeApiTestFactory.cs` — Disabled background worker timers during isolated `Testing` runs.

---

## 3. EF Core Migration & Database Impact Report

- **Migration**: `20261214203414_Phase81NotificationsAndOutbox`
- **Operations**: Purely additive (`CREATE TABLE Notifications`, `CREATE TABLE NotificationOutboxMessages`, filtered unique indexes on `(RecipientUserId, EventKey)` and `(Channel, RecipientUserId, EventKey)` where `[IsDeleted] = 0`, query indexes, and `RowVersion`). Zero changes to existing tables or historical data.
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` were **never modified**.
- **Rollback**: `dotnet ef database update 20261206170811_Phase63CorrectiveActionsTracker` cleanly drops only `Notifications` and `NotificationOutboxMessages` if rollback is ever needed.

---

## 4. Notification Event & Recipient Matrix

| Event | Trigger | Eligible Recipients | Exclusions & Confidentiality |
| :--- | :--- | :--- | :--- |
| `AssignmentCreated` | `AssignmentPlanService.GenerateOccurrenceForPlanAsync` | Assigned active Coordinator | Inactive accounts excluded |
| `AssignmentReassigned` | `AssignmentPlanService.ReassignCoordinatorAsync` | New active Coordinator | Only when assignee changes |
| `ReviewAwaitingAction` (Single/Tier 1) | `AssessmentExecutionService.SubmitAssessmentAsync` | Single-Tier: Principal/AcademicHead/SrCoord/HOD; Two-Tier T1: SrCoord/HOD in branch | Excludes evaluator, observed teacher, Owner/SchoolAdmin/Plain Coordinator |
| `ReviewAwaitingAction` (Tier 2) | `AssessmentReviewService.ApproveAssessmentAsync` (T1 step) | Principal/AcademicHead in school | Excludes evaluator, observed teacher, and Tier 1 approver |
| `AssessmentReturned` | `AssessmentReviewService.ReturnAssessmentAsync` | Assigned evaluator | Internal return reason omitted from title/message/email |
| `AssessmentApproved` | `AssessmentReviewService.ApproveAssessmentAsync` (final) | Assigned evaluator | Internal review remarks omitted |
| `ObservationReleased` | `ApproveAssessmentAsync` (`AutoOnApproval`) or `ObservationService.ReleaseObservationAsync` (`ManualRelease`) | Observed teacher (`TargetId`) | Never emitted while `IsReleased == false` |
| `CorrectiveActionAssigned` / `Reassigned` | `CorrectiveActionService.CreateAsync` / `AssignAsync` | Assigned active staff member | Inactive accounts excluded |
| `CorrectiveActionSubmitted` | `CorrectiveActionService.SubmitForVerificationAsync` | School/branch supervisors + creator (excluding assignee/actor) | Self-verification excluded |
| `CorrectiveActionReturned` / `Verified` | `ReturnForWorkAsync` / `VerifyAndCloseAsync` | Assigned staff member | Internal return reason omitted |
| `AssignmentDueSoon` / `Overdue` | `NotificationReminderService` (school-local date) | Assigned Coordinator | Excludes `Approved`, `Cancelled`, `Submitted`, `UnderReview`; 1 per window |
| `CorrectiveActionDueSoon` / `Overdue` | `NotificationReminderService` (school-local date) | Assigned staff member | Excludes `Closed`, `Resolved`, `Cancelled`, `UnderReview`; 1 per window |
| `ObservationAcknowledgementReminder` | `NotificationReminderService` (released > 1 school day) | Observed teacher | Only when `IsReleased && !AcknowledgedAtUtc.HasValue`; 1 per window |

---

## 5. Security, Outbox & Background Dispatcher Summary

- **Delivery Semantics**: **At-least-once** outbox processing with database-level idempotency (`EventKey` unique filtered index prevents duplicate in-app/outbox creation) and atomic SQL `ExecuteUpdateAsync` lease claims (`LockedUntilUtc`, `LockedByInstance`, `RowVersion` reload) so multiple API/Web instances never double-process a row. External email is **disabled by default** (`Notifications:Email:Enabled = false`, `NoOpNotificationEmailSender`).
- **Security**: Ownership (`RecipientUserId == currentUserId`), tenant isolation (including `PlatformAdmin`), `404` on forged/cross-user IDs, server-side `SanitizeDestinationPath`, and `/notifications/{id}/open` reauthorization of current role/scope/release state.

---

## 6. Automated Test & Browser Verification Results

- **Debug Build (`EduScope.slnx`)**: 0 Warnings, 0 Errors.
- **Release Build (`EduScope.slnx`)**: 0 Warnings, 0 Errors.
- **Unit Tests (`EduScope.UnitTests`)**: **164 / 164 Passed** (148 baseline + 16 new Phase 8.1 unit tests).
- **SQL Server Integration Tests (`EduScope.IntegrationTests`)**: **313 / 313 Passed** (308 baseline + 5 new Phase 8.1 integration tests on disposable `EduScope_IT_*` DB).
- **Authenticated Browser & Mobile UI Verification** (Headless Chrome via `puppeteer-core` on disposable `EduScope_IT_P81_Browser_Verify` DB):
  - Verified `Principal` (`nadia@greenfield.edu.pk`) at `320px`, `375px`, `768px`, `1280px`: bell visible, dropdown opens/closes with `Escape`, fits `320px`, zero horizontal overflow.
  - Verified `SeniorCoordinator` (`farah@greenfield.edu.pk`), `Coordinator` (`sana@greenfield.edu.pk`), and `Teacher` (`ayesha@greenfield.edu.pk`) at `320px` and `1280px`: zero horizontal overflow, bell visible.

---

## 7. Product Owner Manual Testing Guide (Visual Studio 2026 F5)

> Note: Before running against a local database, apply the new `Phase81NotificationsAndOutbox` migration to your chosen test database (after taking a backup).

- **Seeded Test Accounts** (password: `Password123!`):
  - Principal: `nadia@greenfield.edu.pk`
  - Senior Coordinator: `farah@greenfield.edu.pk`
  - Coordinator: `sana@greenfield.edu.pk`
  - Teacher: `ayesha@greenfield.edu.pk`
- **Steps**:
  1. Sign in as **Principal** (`nadia@greenfield.edu.pk`), go to **Assignments**, and create a Teacher Classroom Observation assigned to **Sana Fatima** (`sana@greenfield.edu.pk`) for **Ayesha Malik** (`ayesha@greenfield.edu.pk`).
  2. Sign in as **Coordinator** (`sana@greenfield.edu.pk`). Observe the topbar bell badge (`1`), click the bell to view `"New assessment assigned"`, click **Open →** (or the item) to jump to `/tasks/{id}`, complete and submit the observation.
  3. Sign in as **Principal** (`nadia@greenfield.edu.pk`). Click the topbar bell to see `"Assessment waiting for your review"`, open it to `/reviews`, and approve the observation.
  4. Sign in as **Teacher** (`ayesha@greenfield.edu.pk`). Click the topbar bell to see `"Your observation feedback is ready"`, open it to `/observations/{id}`, and test **Mark as Read**, **Mark All as Read**, and `/notifications` (`All` / `Unread` / `Read` tabs).

---

## 8. Known Limitations / Deferred Items

- Institution-specific escalation frequency/channel preferences are deferred to **TSK-803 (Institution Settings & Policy Administration)**; TSK-801 uses conservative once-per-window defaults.
- Password-reset email delivery (`StaffManagementService`) remains manual single-use link sharing until an external SMTP/email provider is explicitly configured; `INotificationEmailSender` is ready for future wiring.
