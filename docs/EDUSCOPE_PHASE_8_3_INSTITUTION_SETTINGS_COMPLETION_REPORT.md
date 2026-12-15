# EduScope — Phase 8.3 / TSK-803: Institution Settings & Policy Administration Completion Report

- **Task**: `TSK-803` — Institution Settings & Policy Administration
- **Branch**: `feature/phase-8-3-institution-settings` (from `main` @ `b17eedb102d39445063275a72156202358c02275`)
- **Status**: **In Review** (Pending Product Owner Acceptance; not merged into `main`)
- **Date**: 2026-12-15

---

## 1. Existing-Settings Discovery Matrix

| Area | Existing Before TSK-803 | Missing / Gaps | Reused in TSK-803 |
| :--- | :--- | :--- | :--- |
| **School Profile & Branding** | `School` had `Name`, `Code`, `LogoUrl`; `SchoolBrandingResolver` loaded local `wwwroot`/`App_Data/branding` logos. | No school-level `ContactEmail`, `ContactPhone`, `Address`, `TimeZoneId`, or `LogoFileId` upload flow via TSK-802 storage. | Extended `School` additively; reused `IFileStorageService` + `EvidenceLinkingHelper` (`ParentEntityType = "SchoolLogo"`) and `SchoolBrandingResolver`. |
| **Review & Release Policies** | `School.ApprovalMode`, `School.ObservationReleaseMode`, `ApprovalPolicySnapshot`, `ReleasePolicySnapshot`, `/settings` forms. | No `AuditLog` entries on policy updates; UI lacked plain-language explanations & confirmation prompts. | Preserved existing snapshot semantics and authorization; added `AuditLog` tracking and confirmation prompts. |
| **Deadlines & Working Days** | `TaskRecurrenceService` supported `holidays` and `workingDays`; `AssignmentPlanService` hardcoded `DueDaysOffset = 2` and passed `null` holidays/working days. | No school-level `DefaultDueDaysOffset`, `WorkingDays`, or `HolidaysJson` configuration. | Added `School` defaults and wired `SchoolSettingsPolicyHelper` into `AssignmentPlanService`. |
| **Notifications & Escalation** | `NotificationReminderService` used `EventKeyPrefix` deduplication and `SchoolDateTimeHelper` for tasks, actions, and observations. | No school-level reminder toggles, `ReminderLeadDays`, `OverdueEscalationDays`, or `EscalationRecipientRole`. | Extended `NotificationReminderService` to respect per-school toggles, lead days, and idempotent supervisor escalations. |

---

## 2. Implemented Settings & Defaults

- **Profile & Branding**: `Name`, `ContactEmail` (`null`), `ContactPhone` (`null`), `Address` (`null`), `TimeZoneId` (`"Pakistan Standard Time"`), `LogoFileId` (`null`), `LogoUrl` (`null`).
- **Assessment Approval & Release**: `ApprovalMode` (`SingleTier`), `ObservationReleaseMode` (`AutoOnApproval`).
- **Deadlines & Working Days**: `DefaultDueDaysOffset` (`2`, range `1–30`), `WorkingDays` (`"Mon,Tue,Wed,Thu,Fri"`), `HolidaysJson` (`null`, up to 100 `YYYY-MM-DD` dates).
- **Notifications & Reminders**: `EnableDueTomorrowReminders` (`true`), `EnableOverdueReminders` (`true`), `EnableAcknowledgementReminders` (`true`), `EnableCorrectiveActionReminders` (`true`), `ReminderLeadDays` (`1`, range `1–7`), `OverdueEscalationDays` (`3`, range `1–30`), `EscalationRecipientRole` (`"Principal"`, options `Principal`, `SeniorCoordinator`, `Both`).

---

## 3. Role / Permission Matrix

| Role | View `/settings` & `GET /settings` | Edit Profile, Logo, Policies | Notes |
| :--- | :--- | :--- | :--- |
| `PlatformAdmin` | Yes (with support tenant context) | Yes (with support tenant context) | Fail-closed tenant match |
| `Owner` | Yes (own tenant schools) | Yes (own tenant schools) | School selector shown when >1 school |
| `Principal` | Yes (own `SchoolId` only) | Yes (own `SchoolId` only) | Cross-school `403 Forbidden` |
| `SchoolAdmin` | Yes (own `SchoolId` only) | **No (`403 Forbidden`)** | Read-only banner; `CanEdit = false` |
| `SeniorCoordinator`, `Coordinator`, `Teacher` | **No (`403 Forbidden`)** | **No (`403 Forbidden`)** | Operational workspaces unaffected |

---

## 4. Policy Precedence & Snapshot Semantics

- **Approval & Release Policies**: `ApprovalPolicySnapshot` is captured on initial submission and remains immutable across return/resubmission cycles. `ReleasePolicySnapshot` is captured at **final approval** (not frozen at initial submission), so changing `School.ObservationReleaseMode` before final approval affects how an in-flight observation is released upon final approval, while previously approved observations remain unaffected.
- **Deadlines & Working Days**: `DefaultDueDaysOffset` applies to newly created `AssignmentPlan`s when no custom offset is specified; `WorkingDays` and `HolidaysJson` apply to newly generated occurrences. Existing `TaskOccurrence` due dates and completed assessments are never rewritten.

---

## 5. Database Migration Impact & Notification Integration

- **Additive Migration**: `20261215135926_Phase83InstitutionSettings` adds 15 nullable/defaulted columns on `Schools` with zero destructive changes. Rollback: `dotnet ef database update 20261215072906_Phase82EvidenceSecureStorage`.
- **Notifications**: `NotificationReminderService` reads school toggles, `ReminderLeadDays`, `OverdueEscalationDays`, and `EscalationRecipientRole` without altering `NotificationBackgroundService` or enabling SMTP (email remains disabled by default).

---

## 6. Audit History Behavior

- `SchoolBranchService` writes `AuditLog` entries (`SchoolSettings.ProfileUpdated`, `SchoolSettings.LogoUpdated`, `SchoolSettings.LogoRemoved`, `SchoolSettings.ApprovalPolicyUpdated`, `SchoolSettings.ReleasePolicyUpdated`, `SchoolSettings.DeadlinesUpdated`, `SchoolSettings.NotificationsUpdated`) with `TenantId`, `SchoolId`, `UserId`, `UserEmail`, `OldValuesJson`, `NewValuesJson`, and `TimestampUtc` (no secrets/tokens).

---

## 7. Build, Automated Test & Browser QA Evidence

- **Debug & Release Builds**: `0 Warnings, 0 Errors`.
- **NuGet Vulnerability Scan**: `0 vulnerable packages` across all 8 projects.
- **Unit Tests**: **202 / 202 Passed** (`+5` new tests in `Phase83InstitutionSettingsUnitTests.cs`).
- **SQL Server Integration Tests**: **324 / 324 Passed** (`+3` new suites in `Phase83InstitutionSettingsIntegrationTests.cs`).
- **Browser QA** (`EduScope_IT_TSK803_QA`, dropped after QA):
  - `Principal` `/settings` verified at `1280px`, `768px`, `375px`, and `320px` (0 horizontal overflow) + `Save Settings -> Reload -> Persistence` verified.
  - `SeniorCoordinator`, `Coordinator`, and `Teacher` denied `/settings` (`403`) while operational routes (`/reviews`, `/tasks`, `/observations`) passed at `1280px` & `320px`.
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` verified `ONLINE` and untouched.

---

## 8. Visual Studio 2026 F5 Manual Testing Guide

1. Launch `EduScope.Api` and `EduScope.Web` (F5).
2. Sign in as **Principal** (`nadia@greenfield.edu.pk` / `Password123!`) -> navigate to `/settings`.
3. Update **School Profile & Branding** (contact email, phone, address, timezone, PNG/JPG logo) and save; reload `/settings` and verify persistence.
4. Update **Deadlines & Working Days** (e.g., `Default Due Window = 4`, add a holiday `YYYY-MM-DD`) and **Notifications & Reminders**; reload and verify persistence.
5. Sign in as **SchoolAdmin** (`zoya@greenfield.edu.pk`) -> verify `/settings` is read-only; sign in as **Coordinator** (`sana@greenfield.edu.pk`) or **Teacher** (`ayesha@greenfield.edu.pk`) -> verify `/settings` returns `403`.

---

## 9. Known Limitations, Commit & Recommendation

- **Known Limitations**: External SMTP delivery remains disabled by default; `HolidaysJson` supports up to 100 explicit `YYYY-MM-DD` dates (no recurring annual holiday rules).
- **Recommendation**: **READY FOR ACCEPTANCE** (`TSK-803` marked **In Review** pending formal Product Owner acceptance).
