# EduScope — Phase 7.1 (TSK-701) Completion Report: Reporting Engine & Aggregations

**Task:** `TSK-701` — Reporting Engine & Aggregations  
**Branch:** `feature/phase-7-1-reporting-engine`  
**Base Main Commit:** `13f53c49036110e119f03597d2562d9a9ca0b5f8`  
**Status:** **Done — Formally Accepted by Product Owner (December 9, 2026)**  
**Date:** December 8, 2026  

---

## 1. Implemented Report Catalog

| Report ID | Report Title | API Route | Web Route | Primary Audience |
| :--- | :--- | :--- | :--- | :--- |
| **RPT-701-01** | **School Assessment Summary** | `GET /api/v1/reports/assessment-summary` | `/reports?report=assessment-summary` | Owner, Principal, AcademicHead, SeniorCoordinator, HOD, SchoolAdmin, scoped ManagementViewer, PlatformAdmin (support context) |
| **RPT-701-02** | **Coordinator Work Summary** | `GET /api/v1/reports/coordinator-workload` | `/reports?report=coordinator-workload` | Coordinator (own work only), SeniorCoordinator, HOD, Principal, AcademicHead, Owner, SchoolAdmin, scoped ManagementViewer, PlatformAdmin (support context) |
| **RPT-701-03** | **Teacher Observation Summary** | `GET /api/v1/reports/teacher-observations` | `/reports?report=teacher-observations` | Supervisors/Oversight (scoped), Teacher (own `Approved && IsReleased` observations only) |
| **RPT-701-04** | **Student Assessment Summary** | `GET /api/v1/reports/student-assessments` | `/reports?report=student-assessments` | Owner, Principal, AcademicHead, SeniorCoordinator, HOD, SchoolAdmin, scoped ManagementViewer, PlatformAdmin (support context) |
| **RPT-701-05** | **Corrective Actions Summary** | `GET /api/v1/reports/corrective-actions` | `/reports?report=corrective-actions` | Supervisors/Oversight (scoped), Coordinator/Teacher (own assigned actions only with unreleased-observation privacy) |
| **RPT-701-06** | **Organization / Multi-School Comparison** | `GET /api/v1/reports/school-comparison` | `/reports?report=school-comparison` | Owner (all org schools), Principal (own school only), scoped ManagementViewer, PlatformAdmin (support context) |
| **Metadata** | **Authorized Filter Metadata** | `GET /api/v1/reports/metadata` | Loaded by `/reports` | All authenticated users with reporting scope |

---

## 2. Exact Metric Formulas, Aggregation Grain & Date Basis

### 2.1 Aggregation Grain Rules
- **Scheduled Tasks (`ScheduledTasksCount`)**: `COUNT(DISTINCT TaskOccurrence.Id)` excluding soft-deleted and `Cancelled` occurrences (when `Status` or `Search` narrows instances, counts distinct parent `TaskOccurrenceId` of matching instances).
- **Individual Assessments (`AssessmentCount`)**: `COUNT(DISTINCT AssessmentInstance.Id)` excluding soft-deleted rows, cancelled parent occurrences, and unexpanded student `"Roster"` placeholder rows (`Status == Draft && !Responses.Any() && EvaluatorRemarks empty && Roster target`).
- **Distinct Students Assessed (`DistinctStudentsAssessed`)**: `COUNT(DISTINCT AssessmentInstance.TargetId)` for valid student targets (`Student` exists or non-Roster target). Never equated to `AssessmentCount` when a student is assessed multiple times.
- **Corrective Actions (`TotalActionsCount`)**: `COUNT(DISTINCT CorrectiveAction.Id)` — never multiplied by `CorrectiveActionUpdate` or `CorrectiveActionHistory` rows.

### 2.2 Canonical Metric Formulas (`ReportingMetricsCalculator`)
- **Completion Rate**: `FinallyApprovedCount / EligibleAssessmentCount * 100` (rounded 1 decimal `MidpointRounding.AwayFromZero`). Returns `null` (`N/A`) when denominator is `0`. Two-Tier Tier 1 (`UnderReview`) is excluded from `Approved`.
- **Weighted Average Approved Score**: `SUM(Approved.NormalizedPercentage) / COUNT(Approved where NormalizedPercentage != null)` (rounded 2 decimals `AwayFromZero`).
  - Numeric `0.00%` is preserved as valid scored data.
  - All-N/A (`NormalizedPercentage == null`), `Draft`, `Submitted`, `UnderReview`, and `Returned` instances are excluded from score averages.
  - Multi-school overall average weights by eligible scored instance count (`SUM(ScoreSum) / SUM(ScoredCount)`), never a simple average of school averages.
- **Overdue Semantics (School-Local Timezone via `SchoolDateTimeHelper`)**:
  - **Assessment Overdue**: `TaskOccurrence.Status != Cancelled && (AssessmentInstance.Status == Draft || AssessmentInstance.Status == Returned) && TaskOccurrence.DueDate.Date < branchLocalToday`.
  - **Corrective Action Overdue**: `Status` not in `{Closed, Resolved, Cancelled}` and `DueDate.Date < branchLocalToday`. `WasClosedLate` remains a separate historical metric.
- **Corrective Action Closure Rate**: `ClosedCount / (TotalActionsCount - CancelledCount) * 100` (`N/A` when eligible denominator is `0`).
- **Current-State vs Historical Events (Coordinator Workload)**:
  - `CurrentlyReturnedCount` counts instances whose current authoritative status is `Returned`.
  - `ReturnDecisionEventsCount` and `ApprovalDecisionEventsCount` count historical `AssessmentApprovalHistory` decisions separately.
  - `AverageTurnaroundHours` averages `DateDiffMinute(TaskOccurrence.CreatedAtUtc, AssessmentInstance.SubmittedAtUtc) / 60.0` where `SubmittedAtUtc >= CreatedAtUtc` (`N/A` when unavailable).
- **Teacher Observation Confidentiality**:
  - `Approved`, `AwaitingRelease`, `Released`, `Acknowledged`, and `ReleasedNotAcknowledged` are tracked as distinct KPIs.
  - Historical released rows (`IsReleased == true && ReleasedAtUtc == null`) are counted as released without fabricating release timestamps.
  - Teacher self-view filters strictly to `TargetId == currentUserId && Status == Approved && IsReleased == true`.

### 2.3 Date-Range Semantics
- **RPT-701-01, RPT-701-02, RPT-701-03, RPT-701-04**: Cohort by `TaskOccurrence.ScheduledDate` (inclusive school-local calendar dates `[DateFrom, DateTo]`).
- **RPT-701-05**: `CorrectiveAction.DueDate` (inclusive school-local calendar dates `[DateFrom, DateTo]`).
- **RPT-701-06**: Assessments/observations by `TaskOccurrence.ScheduledDate`; corrective actions by `CorrectiveAction.CreatedAtUtc` converted from school-local `[DateFrom 00:00, DateTo+1 00:00)` to UTC boundaries.
- **Validation**: `DateFrom > DateTo` or spans > 1,826 days are rejected with `400 Bad Request`.

---

## 3. Role & Scope Authorization Matrix (`ReportingScopeResolver`)

| Role | Scope Enforced | RPT-01 | RPT-02 | RPT-03 | RPT-04 | RPT-05 | RPT-06 |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **PlatformAdmin (No Support Context)** | Blocked (`403 Forbidden` on API; prompt on UI) | 403 | 403 | 403 | 403 | 403 | 403 |
| **PlatformAdmin (Support Context)** | Read-only within validated support `TenantId`/`SchoolId`/`BranchId` | Yes | Yes | Yes | Yes | Yes | Yes |
| **Owner** | Read-only across all schools/branches in own `TenantId` | Yes | Yes | Yes | Yes | Yes | Yes |
| **Principal / AcademicHead** | Own `SchoolId` (1-row comparison on RPT-06) | Yes | Yes | Yes | Yes | Yes | Own School |
| **ManagementViewer** | Explicit `UserScopeGrants`, `SchoolId`, or `Reports.ViewConsolidated` claim (`403` otherwise) | Scoped | Scoped | Scoped | Scoped | Scoped | Scoped |
| **SeniorCoordinator / HOD** | Active `UserScopeGrants` (branch + grade/section/subject union, no join duplication) | Scoped | Scoped | Scoped | Scoped | Scoped | 403 |
| **SchoolAdmin** | Read-only within assigned school/branch | Yes | Yes | Yes | Yes | Yes | 403 |
| **Coordinator** | Own assigned workload / own corrective actions only | 403 | Own | 403 | 403 | Own | 403 |
| **Teacher** | Own `Approved && IsReleased` observations / own visible actions only | 403 | 403 | Own Released | 403 | Own Visible | 403 |

All forged cross-tenant or out-of-scope `schoolId`, `branchId`, `coordinatorId`, `teacherId`, `assignedToUserId`, `gradeClassId`, `classSectionId`, `subjectId`, and `academicSessionId` parameters are rejected server-side (`403 Forbidden` or `400 Bad Request` for nonexistent session).

---

## 4. Architecture, MVC Pages & SQL Performance

- **Contracts**: `src/EduScope.Contracts/Reports/ReportContracts.cs`
- **Application**: `src/EduScope.Application/Interfaces/IReportingService.cs`, `src/EduScope.Application/Common/Helpers/ReportingMetricsCalculator.cs`
- **Infrastructure**: `src/EduScope.Infrastructure/Services/ReportingScopeResolver.cs`, `src/EduScope.Infrastructure/Services/ReportingService.cs`, registered in `DependencyInjection.cs`
- **API**: `src/EduScope.Api/Controllers/v1/ReportsController.cs`
- **Web**: `src/EduScope.Web/Services/IEduScopeApiClient.cs`, `EduScopeApiClient.cs`, `Models/ReportsViewModel.cs`, `Controllers/ReportsController.cs`, `Controllers/TasksController.cs` (`assigneeUserId` drill-down support), `Services/NavigationService.cs` (single deduplicated `/reports` item; `PlatformAdmin` requires support context), `Views/Reports/Index.cshtml` + 7 partial views, `wwwroot/css/site.css`.
- **SQL Performance & Indexes**:
  - Zero schema/migration changes were added for TSK-701 (query-based engine using `AsNoTracking()`, SQL `GroupBy`/`Count`/`Sum`, SQL `DateDiffMinute` turnaround, and server-side `Skip`/`Take` pagination capped at `PageSize <= 100`).
  - Measured on SQL Server Compatibility Level `150` against 1,500 `TaskOccurrence`s / 3,000 `AssessmentInstance`s across 3 schools and 6 campuses (`ScaleBenchmark_MultiSchoolLargeDataset_AggregatesAccuratelyWithinBudget`):
    - `GET /api/v1/reports/school-comparison`: **413 ms**
    - `GET /api/v1/reports/assessment-summary?pageSize=25`: **411 ms**
  - Recommended composite indexes for `TSK-902` (not applied in TSK-701): `(TenantId, SchoolId, BranchId, ScheduledDate)` on `TaskOccurrences` and `(TenantId, SchoolId, BranchId, Status)` on `AssessmentInstances`.

---

## 5. Verification Summary

- **Debug Build**: `dotnet build EduScope.slnx --configuration Debug` — **0 Warnings, 0 Errors**.
- **Release Build**: `dotnet build EduScope.slnx --configuration Release` — **0 Warnings, 0 Errors**.
- **Unit Tests**: **76 / 76 Passed** (`Phase71ReportingUnitTests.cs`: 6 new + 70 baseline).
- **Integration Tests**: **274 / 274 Passed** (`Phase71ReportingIntegrationTests.cs`: 4 comprehensive scenarios + `Phase71ReportingWebTests.cs`: 10 tests + 260 baseline) on disposable `EduScope_IT_*` databases.
- **Browser Verification (Headless Chrome CDP)**: **11 / 11 Checks Passed** against live `EduScope.Api` and `EduScope.Web` on disposable `EduScope_IT_P71_Browser` (subsequently dropped):
  - Principal Assessment Summary, Coordinator Work Summary, forged `schoolId` guard, future empty state, client `FromDate > ToDate` validation, source drill-down (`200 OK`), responsive viewports (`320px`, `375px`, `390px`, `768px`, `1280px` with 0 horizontal overflow), Owner 2-school comparison, Coordinator own-only & `403`, Teacher restricted observations & `403`, zero JS errors, zero HTTP 500s, zero fake export buttons, and single deduplicated Reports navigation link.
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New` (`20261206170811_Phase63CorrectiveActionsTracker`), and `EduScope_IT_20261130_074913_77806c05` verified `ONLINE` and strictly untouched.

---

## 6. Deferred Work (Out of TSK-701 Scope)

- **TSK-702**: Server-side DOCX, PDF, and CSV exports (not started).
- **TSK-703**: Advanced dashboard charts, trends, and real-time analytics (not started).
- **Open Debt Retained**: `UX-DEBT-01`, `PRINT-DEBT-01..04`, `STAFF-DEBT-01`, `HIST-CA-01`.

---

## 7. Visual Studio 2026 Manual Product Owner Acceptance Test Plan

Launch Profile: **`EduScope - API + Web`** (`https://localhost:7055` API, `https://localhost:7172` Web) against `EduScopeDb_New`.  
Standard Demo Password: `Password123!` (PlatformAdmin: `admin@eduscope.app` / `Admin@123!`).

### Multi-School Test Data Note (For MT-701-07)
In `EduScopeDb_New`, Organization `Greenfield Public School` (`greenfield`) currently has **1 school** (`Greenfield Public School`, `GPS-MAIN`). Without modifying `EduScopeDb_New` beforehand, `owner@greenfield.edu.pk` will see a valid **1-school comparison** row.  
If the Product Owner wishes to test **2-school comparison** manually in `EduScopeDb_New`:
1. Log in as `owner@greenfield.edu.pk` → **Daily Operations → Schools & Campuses** (`/platform/organizations`).
2. Click the Greenfield organization → **Add School** (e.g., `Greenfield North Campus School`, code `GPS-NORTH`) and **Add Branch** (`North Campus`, code `NORTH-1`).
3. Optionally create 1 assessment assignment on `North Campus` and approve it, then compare both schools under `/reports?report=school-comparison`.

| Test ID | Purpose | Login | Navigation Path | Steps & Filters | Expected Result | Status |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **MT-701-01** | Principal Assessment Summary | `nadia@greenfield.edu.pk` | **Daily Operations → Reports & Documents** (`/reports`) | 1. Leave default month dates or click **All Dates** → **Apply Filters**. 2. Filter Status = `Approved`, then click **Clear Filters**. | KPI cards (`Scheduled Tasks`, `Approved`, `Awaiting Review`, `Overdue / Avg Score`) match table counts; `Completion Rate = Approved / Eligible * 100`; `Avg Score` averages only approved scored records; `Clear Filters` resets. | `[ ] PASS / FAIL` |
| **MT-701-02** | Student Batch Counting | `nadia@greenfield.edu.pk` | `/reports?report=student-assessments` | 1. Click **All Dates** → **Apply Filters**. 2. Locate the Adan Saeed / Hamza Ali notebook task. | `Scheduled Tasks` counts the batch task **once**; `Individual Assessments` counts **2** (Adan + Hamza); `Students Assessed` counts distinct students; independent statuses (`Approved` vs `Returned`) preserved. | `[ ] PASS / FAIL` |
| **MT-701-03** | Coordinator Workload | `sana@greenfield.edu.pk` then `nadia@greenfield.edu.pk` | `/reports` (Sana) vs `/reports?report=coordinator-workload` (Nadia) | 1. As Sana, open Reports → verify she sees only her own workload + Improvement Actions. 2. As Nadia, open **Coordinator Work Summary** and compare Sana's row, then click **View Tasks →**. | Sana's Submitted, Approved, Currently Returned, Pending, Overdue, Completion Rate, and Return Events match Nadia's row for Sana; clicking **View Tasks →** opens `/tasks?assigneeUserId=...` filtered to Sana. | `[ ] PASS / FAIL` |
| **MT-701-04** | Teacher Observation Release Metrics | `nadia@greenfield.edu.pk` & `ayesha@greenfield.edu.pk` | `/reports?report=teacher-observations` | 1. As Nadia, compare `Approved`, `Awaiting Release`, `Released`, and `Acknowledged` KPIs. 2. If `ManualRelease` is enabled with an unreleased observation, log in as Ayesha and open `/reports?report=teacher-observations`. | Nadia sees approved vs released vs acknowledged counts accurately (historical rows show `Released (Historical)` without fake dates). Ayesha sees **only** her own `Approved` & `Released` observations; unreleased counts/scores never leak. | `[ ] PASS / FAIL` |
| **MT-701-05** | Student Assessment Breakdown | `nadia@greenfield.edu.pk` | `/reports?report=student-assessments` | 1. Filter by `Grade 7` or `Grade 8` and `Subject`. 2. Inspect **Grade & Section Summary** and detail rows. | `Distinct Students` and `Assessments` columns remain distinct; multiple assessments for the same student increment `Assessments` without inflating `Distinct Students`. | `[ ] PASS / FAIL` |
| **MT-701-06** | Corrective Actions Summary | `nadia@greenfield.edu.pk` | `/reports?report=corrective-actions` | 1. Click **All Dates** → **Apply Filters**. 2. Inspect Open, In Progress, Awaiting Verification, Returned, Overdue Open, Closed Late, and Closure Rate. | Total actions match distinct corrective actions in `/corrective-actions` (progress notes/history do not inflate totals); `HIST-CA-01` remains preserved untouched. | `[ ] PASS / FAIL` |
| **MT-701-07** | Organization School Comparison | `owner@greenfield.edu.pk` | `/reports` (defaults to **School Comparison**) | 1. View 1-school (or 2-school if North School added) comparison. 2. Click **Drill Down →** on a school row. | School counts and weighted overall averages reconcile with Assessment Summary; **Drill Down →** opens that school's Assessment Summary with the same date range. | `[ ] PASS / FAIL` |
| **MT-701-08** | Role & Scope Isolation | `farah`, `kamran`, `sana`, `ayesha`, `zoya`, `owner`, `admin@eduscope.app` | `/reports` and direct URLs (`/reports?report=school-comparison`, etc.) | 1. Check available tabs for each persona. 2. As `admin@eduscope.app` (no support context), visit `/reports`. 3. As `kamran` (HOD), verify subject-scoped data. | Only authorized tabs appear; unauthorized report URLs return `403`/Access Denied; `PlatformAdmin` without support context sees **Support Context Required** and zero school data; `Zoya` sees read-only school reports without School Comparison. | `[ ] PASS / FAIL` |
| **MT-701-09** | Filter & Date Accuracy | `nadia@greenfield.edu.pk` | `/reports?report=assessment-summary` | 1. Click **This Month**, **Last 30 Days**, **All Dates**. 2. Enter `2030-01-01`..`2030-01-31` → Apply. 3. Enter `From > To` → Apply. 4. Click **Clear Filters**. | Future range shows clean empty state (`No Assessments Found` + `0` KPIs); `From > To` triggers inline validation without crash; **Clear Filters** restores defaults. | `[ ] PASS / FAIL` |
| **MT-701-10** | Report Drill-down | `nadia@greenfield.edu.pk` | `/reports` across tabs | Click **Open →** on an Assessment, **View →** on an Observation, and **View Action →** on a Corrective Action. | Each drill-down opens the exact corresponding `/tasks/{id}`, `/observations/{id}`, or `/corrective-actions/{id}` page with matching target & status. | `[ ] PASS / FAIL` |
| **MT-701-11** | Mobile Responsiveness | `nadia@greenfield.edu.pk` | `/reports` in DevTools responsive mode | Resize viewport to `320px`, `375px`, `390px`, `768px`, and `1280px`. | Filters stack cleanly into 1 column on narrow screens; zero page horizontal overflow; tables scroll inside `.table-wrap`; bottom nav does not obscure controls. | `[ ] PASS / FAIL` |
| **MT-701-12** | Regression & Data Integrity | `nadia@greenfield.edu.pk`, `sana`, `ayesha` | `/reviews`, `/observations`, `/corrective-actions`, `/tasks` | Spot-check existing pending reviews, observations, and corrective actions (`HIST-CA-01`). | Phase 6.1 multi-tier approvals, Phase 6.2 release/acknowledgement, Phase 6.3 corrective actions, and existing `EduScopeDb_New` records remain completely unaffected. | `[ ] PASS / FAIL` |

---

## 8. Post-Audit Remediation (`P71-AUD-01` — December 9, 2026)

Following the independent reporting audit (`docs/EDUSCOPE_PHASE_7_1_INDEPENDENT_REPORTING_AUDIT.md`), **P71-AUD-01** was resolved on `feature/phase-7-1-reporting-engine` without schema/migration changes and without altering historical `EduScopeDb_New` data:
- **`AssignmentPlanService.ResolveAndValidateAcademicSessionAsync`**: Defaults `AcademicSessionId` to the campus's single active open `IsCurrent` session when omitted; rejects missing (`0`) or duplicate (`>1`) current-session configurations (`400 Bad Request`) and cross-tenant/cross-branch/closed sessions (`403 Forbidden` / `400 Bad Request`).
- **Reporting UI & Contracts**: Added `AcademicSessionName` (`2026–2027` or `Unassigned`) to `AssessmentSummaryRowDto` / `StudentAssessmentReportRowDto` and the **Session** column in `RPT-701-01` and `RPT-701-04`, plus the filter helper note `"Older assessments without an assigned academic session are included under All Sessions."`
- **Verification**: Clean Debug & Release builds (`0 warnings, 0 errors`), **76/76** Unit tests, **276/276** Integration tests (including `Phase71AcademicSessionHotfixIntegrationTests`), and **5/5** headless Chrome E2E checks on disposable `EduScope_IT_P71_AuditHotfix`.
