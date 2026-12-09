# EduScope — Phase 7.1 (TSK-701) Independent Reporting Audit

**Audit Date:** December 9, 2026  
**Branch:** `feature/phase-7-1-reporting-engine`  
**Commit SHA:** `a255b9e4699c384b4bfc50411c37d53e4237ba86` (`main` untouched at `13f53c49036110e119f03597d2562d9a9ca0b5f8`)  
**Environment:** SQL Server `ANJUM-MAC` (Compatibility Level `150`), Protected Manual DB `EduScopeDb_New` (Migration `20261206170811_Phase63CorrectiveActionsTracker`)  
**Audit Mode:** **Investigation-Only** (Zero source code edits, zero migrations, zero writes to protected databases)

---

## A. Executive Summary

- **Reports Audited:** All 6 implemented reports (`RPT-701-01` through `RPT-701-06`) + `/api/v1/reports/metadata` + `/reports` MVC UI.
- **Verification Method:** Independent read-only SQL Server ground-truth queries against `EduScopeDb_New` compared directly against live authenticated API JSON (`/api/v1/reports/*`) and live headless Chrome MVC UI (`/reports`).
- **Overall Result:**
  - **Calculations & Grain:** **6/6 reports** match SQL Server ground truth **100%** (zero double-counting, accurate Two-Tier exclusion, accurate numeric `0.00%` and All-N/A `null` handling, accurate `IsReleased` privacy).
  - **Confirmed Defects:** **1 High** (`P71-AUD-01`: Academic Session `2026–2027` filter returns 0 records because `AssignmentPlanService` does not auto-link the current session and all existing records have `AcademicSessionId = NULL`).
  - **Valid Differences Explained (`EXPECTED — NOT A DEFECT`):**
    1. Sana (`243` / `59`) vs Nadia (`1` / `1`) = `244` / `60` in Coordinator Work Summary.
    2. Coordinator Work Summary (`243` instances / `59` tasks) vs `My Tasks` (`56` To Do / `8` In Progress / `2` Action Needed / `41` Completed).
    3. Nadia's Dec 1–9 Teacher Observations (`22` total, `14` released) vs Ayesha's All-Date `My Observations` (`20` released, `17` awaiting acknowledgement, `3` acknowledged).
  - **Acceptance Blockers:** `P71-AUD-01` (Academic Session linkage/UX) should be resolved before formal `TSK-701` acceptance.

---

## B. Database Ground Truth (`EduScopeDb_New` — Read-Only)

- **Tenant:** `Greenfield Public School` (`greenfield`, `CF4EC1F4-282B-4AC8-9E44-4A61468258DF`)
- **School:** `Greenfield Public School` (`GPS-MAIN`, `4ABE4EAA-7DD8-49C1-9F61-F8797D41370D`)
- **Branch:** `Main Campus` (`CAMPUS-1`, `8A70EF77-B291-49FD-AF90-5E3496440C2A`, `Pakistan Standard Time`)
- **Current Academic Session:** `2026–2027` (`9A35BDFF-7757-4C88-96A6-5C3BC78546B0`, `2026-08-01` to `2027-06-30`, `IsCurrent = 1`)
- **Total Records:** `69` AssignmentPlans, `107` TaskOccurrences, `375` AssessmentInstances, `12` CorrectiveActions.

---

## C. Six Report Reconciliation Tables (Dec 1–9, 2026 unless noted)

### 1. RPT-701-01 — School Assessment Summary (`nadia@greenfield.edu.pk`)
| Metric | SQL Expected | API Actual | MVC Displayed | Result |
|---|---:|---:|---:|---|
| Scheduled Tasks | 60 | 60 | 60 | **PASS** |
| Eligible Assessments | 244 | 244 | 244 | **PASS** |
| Not Started | 213 | 213 | 213 | **PASS** |
| In Progress | 3 | 3 | 3 | **PASS** |
| Awaiting Review | 7 | 7 | 7 | **PASS** |
| Approved | 21 | 21 | 21 | **PASS** |
| Returned | 0 | 0 | 0 | **PASS** |
| Overdue | 119 | 119 | 119 | **PASS** |
| Completion Rate | 8.6% | 8.6% | 8.6% | **PASS** |
| Avg Approved Score | 58.70% | 58.7% | 58.7% | **PASS** |

### 2. RPT-701-02 — Coordinator Work Summary (`nadia@greenfield.edu.pk` vs `sana@greenfield.edu.pk`)
| Metric | SQL Expected (Nadia / Sana) | API Actual (Nadia / Sana) | Result |
|---|---:|---:|---|
| Coordinators Count | 2 / 1 | 2 / 1 | **PASS** |
| Scheduled Tasks | 60 / 59 | 60 / 59 | **PASS** |
| Assigned Assessments | 244 / 243 | 244 / 243 | **PASS** |
| Submitted Awaiting Review | 7 / 6 | 7 / 6 | **PASS** |
| Approved | 21 / 21 | 21 / 21 | **PASS** |
| Pending (NotStarted+InProg+Ret) | 216 / 216 | 216 / 216 | **PASS** |
| Overdue | 119 / 119 | 119 / 119 | **PASS** |
| Completion Rate | 8.6% / 8.6% | 8.6% / 8.6% | **PASS** |

### 3. RPT-701-03 — Teacher Observation Summary (Ayesha Malik)
| Scope | Metric | SQL Expected | API Actual | Result |
|---|---|---:|---:|---|
| Nadia (Dec 1–9) | Total / Awaiting Review / Approved | 22 / 3 / 14 | 22 / 3 / 14 | **PASS** |
| Nadia (Dec 1–9) | Released / Acknowledged / Not Ack | 14 / 3 / 11 | 14 / 3 / 11 | **PASS** |
| Nadia (Dec 1–9) | Avg Approved Score | 54.11% | 54.11% | **PASS** |
| Ayesha (All Dates) | Released / Acknowledged / Not Ack | 20 / 3 / 17 | 20 / 3 / 17 | **PASS** |
| Ayesha (All Dates) | Avg Approved Score | 59.13% | 59.13% | **PASS** |

### 4. RPT-701-04 — Student Assessment Summary (`nadia@greenfield.edu.pk`, Dec 1–9)
| Metric | SQL Expected | API Actual | Result |
|---|---:|---:|---|
| Scheduled Tasks | 9 | 9 | **PASS** |
| Distinct Students Assessed | 67 | 67 | **PASS** |
| Individual Assessments | 193 | 193 | **PASS** |
| Draft / In Progress | 185 | 185 | **PASS** |
| Awaiting Review / Approved / Returned | 2 / 6 / 0 | 2 / 6 / 0 | **PASS** |
| Overdue | 105 | 105 | **PASS** |
| Avg Approved Score | 66.67% | 66.67% | **PASS** |

*(Note: Verified Grade 6 40-student batches `6C10FC6E...` and `A9426152...` each count as `1` TaskOccurrence and `40` AssessmentInstances: `38` Draft, `1` Returned, `1` Approved.)*

### 5. RPT-701-05 — Corrective Actions Summary (`nadia@greenfield.edu.pk`, All Dates)
| Metric | SQL Expected | API Actual | Result |
|---|---:|---:|---|
| Total Actions | 12 | 12 | **PASS** |
| Open / InProgress / AwaitingVerif | 3 / 2 / 3 | 3 / 2 / 3 | **PASS** |
| Closed / Cancelled / Overdue Open | 3 / 1 / 0 | 3 / 1 / 0 | **PASS** |
| Closure Rate | 27.3% | 27.3% | **PASS** |

### 6. RPT-701-06 — School Comparison (`owner@greenfield.edu.pk`, Dec 1–9)
- **Manual DB (1 School):** `1` school, `1` branch, `60` tasks, `244` assessments, `21` approved, `8.6%` completion, `58.7%` weighted avg score, `15` approved/released teacher obs, `8` open actions (`0` overdue) — **PASS** (100% reconciled with `RPT-701-01`).
- **Multi-School (Disposable DB `EduScope_IT_*`):** Verified 2-school and 3-school comparisons (`Phase71ReportingIntegrationTests` + Puppeteer `08. Owner Multi-School Comparison`) — **PASS**.

---

## D. Academic Session Root-Cause Analysis (`P71-AUD-01`)

| Session | Assignment Plans | TaskOccurrences | AssessmentInstances |
|---|---:|---:|---:|
| `2026–2027` (`9A35BDFF-...`) | 0 | 0 | 0 |
| Other sessions | 0 | 0 | 0 |
| `NULL` / Unassigned | **69** | **107** | **375** |

- **Root Cause (Code + Data):**
  1. `AssignmentPlanService.CreateAssignmentPlanAsync` (`src/EduScope.Infrastructure/Services/AssignmentPlanService.cs:170`) sets `AcademicSessionId = request.AcademicSessionId` without falling back to the branch's active `IsCurrent == true` session when `request.AcademicSessionId` is `null`.
  2. The `/assignments` Create modal does not send `AcademicSessionId`.
  3. `ReportingService.cs:1566-1571` filters `TaskOccurrence.AcademicSessionId == filter.AcademicSessionId` (which is exact), so filtering by `2026–2027` returns `0` records.
- **Non-Destructive Recommendation:**
  - Fix `AssignmentPlanService.CreateAssignmentPlanAsync` to default `AcademicSessionId` to the branch's `IsCurrent == true` session when `request.AcademicSessionId == null` (for **new** plans going forward).
  - Add an `Academic Session` column/badge (showing `"Unassigned"` when `null`) to `RPT-701-01` / `RPT-701-04` without altering historical `EduScopeDb_New` records.

---

## E. Coordinator Counts Reconciliation (`EXPECTED — NOT A DEFECT`)

- **Why Nadia appears (`1` task / `1` assessment):** `TaskOccurrence` `40EAFC9F-A16E-4CE9-BD98-63F2254B2763` (`"Self-Observation Classroom Observation 2026 — Bilal Ahmed"`, `ScheduledDate = 2026-12-03`, `Status = Submitted`) has `AssigneeUserId = Nadia` and `AssessmentInstance` `7195CA30-F597-4FB1-9046-9C34AD4B3101` has `EvaluatorUserId = Nadia`. Nadia genuinely evaluated this task during Phase 5.5/6.1 No-Self-Approval testing.
- **Why `My Tasks` differs from `Coordinator Work Summary`:**
  - `Coordinator Work Summary` (Dec 1–9) counts **individual `AssessmentInstance`s** (`243` for Sana, including `40`-student batch instances) within the selected date range.
  - `My Tasks` (`/tasks`) counts **parent `TaskOccurrence` cards** across **all dates** (`To Do: 56`, `In Progress: 8`, `Action Needed: 2`, `Completed: 41`).

---

## F. Observation Counts Reconciliation (`EXPECTED — NOT A DEFECT`)

- Ayesha Malik (`BFE3B015-63A8-4D1C-C30A-08DF44A6BED3`) has **28** total `AssessmentInstances` in `EduScopeDb_New`:
  - **22** scheduled in `Dec 1–9, 2026`: `14` Approved & Released (`3` Acknowledged, `11` Not Acknowledged), `3` Awaiting Review, `5` Draft. Avg of `14` approved = **54.11%**.
  - **6** scheduled in `Nov 23–28, 2026`: all `6` are Approved & Released (unacknowledged).
- Therefore, Nadia's Dec 1–9 report shows `22` total / `14` released, while Ayesha's All-Date `My Observations` shows `14 + 6 = 20` released (`3` acknowledged, `17` awaiting acknowledgement). **Zero privacy leaks.**

---

## G. Security, UX & Performance Summary

- **Security:** `PlatformAdmin` without support context returns `403 Forbidden`; Teacher/Coordinator/Principal/Owner/HOD/SeniorCoordinator isolation verified.
- **Performance:** `AsNoTracking()`, SQL `GroupBy`/`Count`/`Sum`, and server-side `Skip`/`Take` pagination verified (`413ms` comparison / `411ms` summary on 3,000 instances).

---

## H. Defect Register

| ID | Severity | Affected Area | Root Cause | Migration Needed? |
|---|---|---|---|---|
| **P71-AUD-01** | **High** | Academic Session Filter (`RPT-701-01`, `RPT-701-04`) | `AssignmentPlanService.cs:170` does not default `AcademicSessionId` to the branch's `IsCurrent` session; all 69 plans / 107 occurrences / 375 instances have `AcademicSessionId = NULL`. | **No** |

---

## I. Recommended Repair Plan (1 Focused Pass)

1. In `AssignmentPlanService.CreateAssignmentPlanAsync`, when `request.AcademicSessionId == null`, auto-resolve the branch's active `AcademicSessions.FirstOrDefaultAsync(s => s.BranchId == branchId && s.IsCurrent && !s.IsDeleted)?.Id`.
2. Display `AcademicSessionName` (or `"Unassigned"`) in `RPT-701-01` / `RPT-701-04` detail rows.

---

## J. Reduced Product Owner Manual Acceptance Checklist

Because SQL, API, and headless browser checks already verified all 6 report calculations, privacy, and responsiveness, only **2** manual checks remain for the Product Owner after the `P71-AUD-01` fix:
1. **MT-701-A:** Create 1 new assignment in `/assignments`, confirm it links to `2026–2027`, and verify it appears when filtering `/reports` by `2026–2027`.
2. **MT-701-B:** Spot-check `/reports` as Principal Nadia and Owner in Visual Studio 2026 (`EduScope - API + Web`) to confirm visual layout sign-off.

---

## K. Post-Audit Remediation Addendum (`P71-AUD-01` — December 9, 2026)

- **Status:** **Implemented & Verified on `feature/phase-7-1-reporting-engine`** (Awaiting Product Owner Manual Retest; `TSK-701` remains `InReview`).
- **Root Cause Fixed (`AssignmentPlanService.cs`)**: Added `ResolveAndValidateAcademicSessionAsync` to resolve the branch's single open `IsCurrent` session when `request.AcademicSessionId` is omitted, fail clearly on `0` or `>1` current sessions (`400 Bad Request`), reject closed or forged cross-tenant/cross-branch session IDs (`400` / `403`), and preserve the plan's original `AcademicSessionId` across `generate-due`, student batch expansion, and coordinator reassignment.
- **UI Improvements**: Added **Session** column (`AcademicSessionName`: linked session name or `Unassigned`) to `RPT-701-01` (`_AssessmentSummaryReport.cshtml`) and `RPT-701-04` (`_StudentAssessmentsReport.cshtml`), plus inline helper text under `#rpt-session` in `Views/Reports/Index.cshtml`.
- **Historical Data**: Zero updates performed on `EduScopeDb_New`; the 69 `AssignmentPlans`, 107 `TaskOccurrences`, and 375 `AssessmentInstances` with `AcademicSessionId = NULL` remain untouched and display as `Unassigned` under `All Sessions`.
- **Verification**: Debug & Release builds (`0 warnings, 0 errors`), `76/76` Unit tests, `276/276` Integration tests (`Phase71AcademicSessionHotfixIntegrationTests` passing), and headless Chrome E2E verification (`5/5` checks on disposable `EduScope_IT_P71_AuditHotfix`).
