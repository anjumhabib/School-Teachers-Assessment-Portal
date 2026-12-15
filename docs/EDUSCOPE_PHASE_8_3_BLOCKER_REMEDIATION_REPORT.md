# EduScope — TSK-803 Blocker Remediation Report

- **Target Task**: `TSK-803` — Institution Settings & Policy Administration
- **Feature Branch**: `feature/phase-8-3-institution-settings`
- **Audited Commit**: `80495972832838ffeca53e04269c9702b0d39948`
- **Accepted Main Baseline**: `b17eedb102d39445063275a72156202358c02275`
- **Prior Audit Report (Preserved Unchanged)**: `docs/EDUSCOPE_PHASE_8_3_PRE_ACCEPTANCE_AUDIT.md`
- **Date**: 2026-12-15
- **Final Recommendation**: **READY FOR ACCEPTANCE**

---

## 1. BLOCKER B1 — Migration Defaults Disabled Reminders
- **Root Cause**: `20261215135926_Phase83InstitutionSettings.cs` had `defaultValue: false` on `EnableDueTomorrowReminders`, `EnableOverdueReminders`, `EnableAcknowledgementReminders`, and `EnableCorrectiveActionReminders` (and `0`/`""` on numeric/string defaults).
- **Persistent DB Check**: Verified `0 rows` for `%Phase83%` in `[EduScopeDb].dbo.__EFMigrationsHistory` and `[EduScopeDb_New].dbo.__EFMigrationsHistory` (migration existed only on the unmerged feature branch).
- **Fix**: Corrected `Up(...)` in `20261215135926_Phase83InstitutionSettings.cs` to `defaultValue: true` for all 4 reminder booleans, `2` for `DefaultDueDaysOffset`, `1` for `ReminderLeadDays`, `3` for `OverdueEscalationDays`, `"Pakistan Standard Time"` for `TimeZoneId`, `"Mon,Tue,Wed,Thu,Fri"` for `WorkingDays`, and `"Principal"` for `EscalationRecipientRole` (keeping C# CLR defaults so explicit `false` inserts `0` cleanly without EF sentinel issues).
- **Documentation**: Updated `EDUSCOPE_PHASE_8_3_INSTITUTION_SETTINGS_COMPLETION_REPORT.md` from 13 to **15** added columns.

---

## 2. BLOCKER B2 — Exported PDF/DOCX Missing Uploaded School Logo
- **Root Cause**: `ReportExportService.cs:65` instantiated `new SchoolBrandingResolver(_context)` without `IStorageProvider`, leaving `_storageProvider == null`.
- **Fix**: Injected `IStorageProvider` into `ReportExportService` and passed it to `new SchoolBrandingResolver(_context, _storageProvider)`.
- **Verification**: `B2_UploadedSchoolLogo_EmbeddedInExportedPdfAndDocx` uploads a real 1x1 PNG logo, exports both DOCX (`word/media/` entry byte-for-byte identical) and PDF (`/Subtype/Image` XObject present), and verifies exports still succeed after logo removal.

---

## 3. BLOCKER B3 — Recurring Occurrence Dates Ignored School Calendars
- **Root Cause**: `AssignmentPlanService` omitted `(holidays, workingDays)` in all 4 calls to `_recurrenceService.CalculateNextOccurrenceDate(...)` (lines 225, 384, 420, 653).
- **Fix**: Added `GetSchoolCalendarAsync(schoolId, ct)` in `AssignmentPlanService` and passed `(cal.Holidays, cal.WorkingDays)` to all 4 `CalculateNextOccurrenceDate` calls (plus `SchoolDateTimeHelper.GetLocalToday(cal.TimeZoneId)` in `ResumeAssignmentPlanAsync`) and `CalculateDueDate`. Existing generated occurrences and completed assessments are never rewritten.

---

## 4. Policy Clarification (ReleasePolicySnapshot)
- `ApprovalPolicySnapshot` is captured on initial submission and remains immutable across return/resubmission cycles.
- `ReleasePolicySnapshot` is captured at **final approval** (not frozen at initial submission); changing `School.ObservationReleaseMode` before final approval affects how an in-flight observation is released upon final approval, while previously approved observations remain unaffected.

---

## 5. Regression, Builds, NuGet & Browser QA Results
- **Earlier Failures Disclosed**: Initial B2/B3 test run failed on `CreateAssignmentPlanRequest` signature (record vs class) and `?reportType=AssessmentSummary` (correct param `report=assessment-summary` + `schoolId`), and PDFsharp `/Subtype/Image` spacing. All resolved in tests.
- **Debug & Release Builds**: `0 Warnings, 0 Errors`.
- **NuGet Vulnerability Scan**: `0 vulnerable packages` across all 8 projects.
- **Unit Tests**: **203 / 203 Passed** (`Phase83InstitutionSettingsUnitTests` 6/6).
- **Consecutive Full SQL Server Integration Suites** (no source changes between runs):
  - **Run 1**: **327 / 327 Passed** (`2m 52s`).
  - **Run 2** (`--no-build`): **327 / 327 Passed** (`2m 59s`).
- **Browser QA** (`EduScope_IT_TSK803_REMED_QA`, dropped after QA): Principal `/settings` (`320px`, `1280px`), logo upload + reload persistence, notification escalation update + reload persistence, `/reports` (`1280px`), and Coordinator (`/tasks`), SeniorCoordinator (`/reviews`), Teacher (`/observations`) at `320px` & `1280px` all passed; screenshots in `artifacts/phase-8-3-blocker-remediation/`.
- **Protected Databases & Historical Files**: `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` verified `ONLINE` and untouched.

---

## 6. Recommendation
- **READY FOR ACCEPTANCE** on `feature/phase-8-3-institution-settings` (`TSK-803` remains **In Review** pending formal Product Owner acceptance).
