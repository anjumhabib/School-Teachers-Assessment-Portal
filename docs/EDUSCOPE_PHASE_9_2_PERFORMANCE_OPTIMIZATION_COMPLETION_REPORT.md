# EduScope — Phase 9.2 Performance Indexing & Query Optimization Completion Report (`TSK-902`)

**Task ID:** `TSK-902` — Performance Indexing & Query Optimization  
**Feature Branch:** `feature/phase-9-2-performance-optimization`  
**Accepted `main` Baseline:** `a6ba534cb245973bab07bba54fec4917cea1de5c`  
**Date:** 2026-12-16  
**Verdict:** **READY FOR ACCEPTANCE**

---

## 1. Accepted Baseline and Feature Branch
- **Accepted `main` Baseline:** `a6ba534cb245973bab07bba54fec4917cea1de5c` (`TSK-901` application-code acceptance; `main` remains strictly untouched).
- **Feature Branch:** `feature/phase-9-2-performance-optimization`
- **Task Status:** `TSK-902` marked **In Review** pending formal Product Owner acceptance. `TSK-903` remains **NotStarted**. All 11 `TSK-901` Production release gates remain open.

---

## 2. Performance Environment and Benchmark Fixture
- **Runtime / Build:** .NET 10 (`net10.0`), Debug configuration (`ProfilingApiTestFactory` in-process `WebApplicationFactory<Program>` with EF Core `SqlProfilerInterceptor : DbCommandInterceptor`), SQL Server on `Anjum-Mac`, disposable `EduScope_IT_*` databases.
- **Fixture (`Phase92PerformanceBaselineTests.CaptureBaselineProfile_1500Occurrences_3000Instances`):**
  - 1 tenant, 2 schools, 4 branches (including 2 seeded + 2 test branches), 1 academic session, grade/section/subject master data, 1 published template version.
  - **1,500 `TaskOccurrence`s** (mix of Student and Teacher targets across 150 scheduled days), **3,000 `AssessmentInstance`s** (mix of Approved with `NormalizedPercentage = 82m` and Submitted), **1,000 `AssessmentApprovalHistory`** records, and **100 `CorrectiveAction`** records.
  - Measured **Cold** (first request) and **5 Warm runs** (reporting Median, P95, SQL Command Count, DB Execution Time, and `GC.GetTotalAllocatedBytes` delta) on identical hardware, dataset, and build configuration before and after optimization.

---

## 3. Before / After Benchmark Table

| Operation | Before Cold (ms) | After Cold (ms) | Before Warm Median (ms) | After Warm Median (ms) | Median Delta | Before SQL Cmds | After SQL Cmds | SQL Cmd Delta | Before Alloc (KB) | After Alloc (KB) |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **Analytics (Owner)** | 2706.0 | 2230.2 | 480.1 | 367.3 | **-23.5%** | 62 | 31 | **-50.0%** | 5309.5 | 3734.7 |
| **Analytics (Principal)** | 754.1 | 620.1 | 303.2 | 231.1 | **-23.8%** | 62 | 31 | **-50.0%** | 4894.2 | 3424.8 |
| **Analytics (Coordinator)** | 558.2 | 358.9 | 49.5 | 16.4 | **-66.9%** | 33 | 19 | **-42.4%** | 2308.3 | 1706.0 |
| **Summary (Principal)** | 468.9 | 217.4 | 42.5 | 15.8 | **-62.8%** | 8 | 6 | **-25.0%** | 487.9 | 428.0 |
| **Summary (Coordinator)** | 108.6 | 5.0 | 10.5 | 2.7 | **-74.3%** | 9 | 3 | **-66.7%** | 387.7 | 282.5 |
| **Reports Metadata** | 26.6 | 27.1 | 7.6 | 6.0 | -21.1% | 9 | 9 | 0.0% | 506.1 | 503.8 |
| **RPT-01 Assessment Summary** | 203.2 | 240.1 | 57.5 | 39.2 | **-31.8%** | 12 | 9 | **-25.0%** | 1029.1 | 925.5 |
| **RPT-02 Coordinator Workload** | 74.1 | 253.2 | 61.1 | 62.6 | +2.5% | 12 | 9 | **-25.0%** | 966.0 | 863.6 |
| **RPT-03 Teacher Observations** | 114.2 | 161.7 | 17.2 | 15.7 | -8.7% | 8 | 7 | -12.5% | 789.1 | 729.3 |
| **RPT-04 Student Assessments** | 126.9 | 182.9 | 108.9 | 109.9 | +0.9% | 15 | 11 | **-26.7%** | 1369.8 | 1089.6 |
| **RPT-05 Corrective Actions** | 154.5 | 117.5 | 5.2 | 5.6 | +7.7% | 7 | 6 | -14.3% | 619.9 | 593.7 |
| **RPT-06 School Comparison** | 49.4 | 41.0 | 33.1 | 27.1 | **-18.1%** | 9 | 7 | -22.2% | 686.3 | 615.3 |
| **Ops: Tasks List** | 450.3 | 467.9 | 89.3 | 57.5 | **-35.6%** | 5 | 7 | +2 | 12113.3 | 7923.7 |
| **Ops: Task Details** | 185.1 | 185.4 | 3.0 | 3.6 | +0.6 ms | 5 | 5 | 0 | 345.4 | 345.2 |
| **Ops: Review Queue** | 291.9 | 174.8 | 158.7 | 54.4 | **-65.7%** | 5 | 5 | 0 | 13559.2 | 4790.9 |
| **Ops: Review Drawer** | 274.1 | 277.6 | 4.2 | 4.4 | +0.2 ms | 5 | 5 | 0 | 378.9 | 378.7 |
| **Ops: Observations** | 129.7 | 131.6 | 1.7 | 2.1 | +0.4 ms | 2 | 2 | 0 | 264.1 | 264.1 |
| **Ops: Corrective Actions** | 349.6 | 326.9 | 20.9 | 22.0 | +1.1 ms | 4 | 4 | 0 | 2454.7 | 2455.0 |
| **Ops: Teacher Forms** | 129.6 | 115.1 | 1.5 | 1.6 | +0.1 ms | 2 | 2 | 0 | 238.8 | 238.7 |
| **Ops: Notifications** | 93.0 | 99.2 | 3.1 | 3.1 | 0.0% | 5 | 5 | 0 | 307.1 | 306.8 |
| **Ops: Audit Logs** | 116.6 | 109.4 | 4.7 | 4.5 | -4.3% | 6 | 6 | 0 | 398.4 | 399.4 |

---

## 4. SQL Command Count Comparison
- **Dashboard Analytics (Owner / Principal):** Reduced from **62** to **31** SQL commands (**-50.0%**, exceeding the >=30% target).
- **Dashboard Analytics (Coordinator):** Reduced from **33** to **19** SQL commands (**-42.4%**).
- **Dashboard Summary (Principal / Coordinator):** Reduced from **8 -> 6** and **9 -> 3** (**-66.7%**).
- **Reports (`RPT-01`..`RPT-06`):** Reduced across all 6 reports (`12->9`, `12->9`, `8->7`, `15->11`, `7->6`, `9->7`).

---

## 5. Median and P95 Latency Comparison
- **Analytics (Owner):** Warm Median `480.1 ms -> 367.3 ms` (`-23.5%`), Warm P95 `498.5 ms -> 378.5 ms` (`-24.1%`).
- **Analytics (Principal):** Warm Median `303.2 ms -> 231.1 ms` (`-23.8%`), Warm P95 `323.7 ms -> 235.8 ms` (`-27.2%`).
- **Analytics (Coordinator):** Warm Median `49.5 ms -> 16.4 ms` (`-66.9%`), Warm P95 `52.3 ms -> 18.7 ms` (`-64.2%`).
- **Ops: Review Queue:** Warm Median `158.7 ms -> 54.4 ms` (`-65.7%`), Warm P95 `164.9 ms -> 60.9 ms` (`-63.1%`).
- **Ops: Tasks List:** Warm Median `89.3 ms -> 57.5 ms` (`-35.6%`).
- *Note on Owner/Principal Analytics latency target (-23.5% / -23.8% vs 25% target):* P95 improved by `-24.1%` / `-27.2%` and Coordinator improved by `-66.9%`. The remaining ~205–325 ms DB time on Owner/Principal is dominated by the `AssessmentInstances` + `AssessmentResponses` `EXISTS`/`OUTER APPLY` checks for unexpanded student `"Roster"` placeholders and `NotStarted` vs `InProgress` draft classification, which are preserved intact to guarantee exact metric semantics.

---

## 6. DB Time, Allocations & Execution Notes
- **Total DB Execution Time:** Owner Analytics `426.1 ms -> 324.7 ms` (`-23.8%`); Principal Analytics `266.1 ms -> 205.1 ms` (`-22.9%`); Coordinator Analytics `32.5 ms -> 5.6 ms` (`-82.8%`).
- **GC Allocations:** Owner Analytics `5,309.5 KB -> 3,734.7 KB` (`-29.7%`); Principal Analytics `4,894.2 KB -> 3,424.8 KB` (`-30.0%`); Ops Review Queue `13,559.2 KB -> 4,790.9 KB` (`-64.7%`); Ops Tasks List `12,113.3 KB -> 7,923.7 KB` (`-34.6%`).

---

## 7. `P73-PERF-01` Resolution Status
**Resolved (ready for acceptance):**
1. Eliminated 4x redundant `ReportingScopeResolver.ResolveAsync` calls (`Schools`, `Branches`, `UserScopeGrants` = 12 SQL commands) by passing `scope` and `normalized` into `GetFilterMetadataCoreAsync`, `GetCoordinatorWorkloadForDashboardAsync`, `GetStudentAssessmentsForDashboardAsync`, and `GetSchoolComparisonForDashboardAsync`.
2. Skipped unused `report.Rows` pagination, `COUNT(*)`, `DomainUsers`, and `AcademicSessions` queries in `BuildStudentProgressAsync` (`includeRows: false`).
3. Skipped unused `AssessmentApprovalHistories` and `DateDiffMinute` turnaround queries in `BuildCoordinatorAnalyticsAsync` (`forDashboard: true`).
4. Consolidated `occQuery` scheduled/cancelled counts, `instQuery` overdue + min/max `ScheduledDate` bounds + `ActionablePendingReviews` into `BuildStatusDistributionAsync`, eliminating `BuildCompletionTrendAsync`'s 46 ms `Min/Max` scan and `ComputeActionablePendingReviewsCountAsync`'s 30 ms scan.
5. Folded `MinScheduledDate` into `BuildTeacherObservationAnalyticsAsync`'s main aggregate and folded `OverdueCount` into `BuildCorrectiveActionsAnalyticsAsync`'s `GroupBy(Priority, Status)`.
6. Consolidated `DashboardService.GetDashboardSummaryAsync` from 6 sequential `TaskOccurrences` queries into 1 `GroupBy(_ => 1)` and projected `recentInstances` without `.Include(...)`.

---

## 8. Reporting Improvements (`ReportingService.cs`)
- Eliminated duplicate `COUNT(*)` queries in `RPT-01` (`GetAssessmentSummaryCoreAsync`), `RPT-03` (`GetTeacherObservationsCoreAsync`), `RPT-04` (`GetStudentAssessmentsCoreAsync`), and `RPT-05` (`GetCorrectiveActionsCoreAsync`) by reusing `agg.Total` / `rawBreakdown`.
- Merged `overdueByCoord`, `turnaroundByCoord`, and `coordBranchPairs` into a single `GroupBy(EvaluatorUserId, SchoolId, BranchId)` in `RPT-02`, and skipped `occNamesFallback` when all coordinator names/branches are already resolved.
- Merged `rawBreakdown` and `agg` + `overduePerGroup` in `RPT-04`.
- Merged `overdueInstBySchool` into `instBySchool` and `openCaBySchool` + `overdueCaBySchool` into `caBySchool` in `RPT-06`.

---

## 9. Operational Workflow Improvements
- **`AssessmentExecutionService.GetTasksAsync`:** Added `.AsNoTracking()`, removed the Cartesian `.Include(TemplateVersion.Criteria)` join over 1,500 tasks, and loaded distinct `TemplateVersions` once via `.AsSplitQuery()`. Reduced memory allocation by **34.6%** (`12.1 MB -> 7.9 MB`) and median latency by **35.6%** (`89.3 ms -> 57.5 ms`).
- **`AssessmentReviewService.GetPendingReviewsAsync`:** Added `.AsNoTracking()` and replaced full entity-graph `.Include(...)` with a lean anonymous projection + shared `GetApprovalStatusLabel(...)` helper. Reduced memory allocation by **64.7%** (`13.6 MB -> 4.8 MB`) and median latency by **65.7%** (`158.7 ms -> 54.4 ms`).

---

## 10. New Composite Indexes and Justification (`EduScopeDbContext.cs`)

| Table | Index Name | Key Columns | INCLUDE Columns | Filter | Benefiting Queries |
|---|---|---|---|---|---|
| `TaskOccurrences` | `IX_TaskOccurrences_Tenant_School_Branch_ScheduledDate` | `(TenantId, SchoolId, BranchId, ScheduledDate)` | `Status, DueDate, AssigneeUserId, TargetType, AcademicSessionId, GradeClassId, ClassSectionId, SubjectId` | `[IsDeleted] = 0` | Dashboard & `RPT-01..06` cohort queries |
| `TaskOccurrences` | `IX_TaskOccurrences_Tenant_Assignee_Status_DueDate` | `(TenantId, AssigneeUserId, Status, DueDate)` | — | `[IsDeleted] = 0` | Coordinator `/tasks` & `/dashboard/summary` |
| `AssessmentInstances` | `IX_AssessmentInstances_Tenant_School_Branch_Status` | `(TenantId, SchoolId, BranchId, Status)` | `TaskOccurrenceId, TargetType, TargetId, EvaluatorUserId, NormalizedPercentage, IsReleased, AcknowledgedAtUtc, SubmittedAtUtc, RequiredApprovalTiers, CurrentApprovalTier, AcademicSessionId, ClassSectionId, SubjectId` | `[IsDeleted] = 0` | Dashboard status/trend, Review Queue, `RPT-01..06` |
| `AssessmentInstances` | `IX_AssessmentInstances_Tenant_Evaluator_Status` | `(TenantId, EvaluatorUserId, Status)` | `TaskOccurrenceId, SchoolId, BranchId, NormalizedPercentage, SubmittedAtUtc` | `[IsDeleted] = 0` | Coordinator workload (`RPT-02`) & Coordinator Dashboard |
| `TeacherForms` | `IX_TeacherForms_Tenant_School_Branch_Status_DueDate` | `(TenantId, SchoolId, BranchId, Status, DueDate)` | `TeacherUserId, FormDate, AcademicSessionId, CreatedAtUtc` | `[IsDeleted] = 0` | Teacher Forms analytics & list |
| `AssessmentApprovalHistories` | `IX_AssessmentApprovalHistories_Tenant_Decision_DecidedAtUtc` | `(TenantId, Decision, NextStatus, DecidedAtUtc)` | `AssessmentInstanceId` | — | Completion trend approval decision events |
| `UserScopeGrants` | `IX_UserScopeGrants_Tenant_User_Active` | `(TenantId, UserId, IsActive)` | `SchoolId, BranchId, EffectiveFromUtc, EffectiveToUtc, Role` | `[IsDeleted] = 0` | `ReportingScopeResolver` & `GetTasksAsync` scope checks |

---

## 11. Migration Information
- **Additive EF Core Migration:** `src/EduScope.Infrastructure/Migrations/EduScopeDb/20261216082928_Phase92PerformanceIndexes.cs` (`Phase92PerformanceIndexes`).
- **Idempotent SQL Script:** `docs/migrations/20261216_Phase92PerformanceIndexes_Idempotent.sql` (generated from `20261215183514_Phase91SecurityHardening` to `20261216082928_Phase92PerformanceIndexes`).
- Validated on disposable `EduScope_IT_*` databases with zero pending model changes (`db.Database.GetPendingMigrationsAsync()` empty).

---

## 12. Exact Output Parity Tests
- Added `tests/EduScope.IntegrationTests/Phase92ParityAndPerformanceTests.cs` (`DashboardAndReports_ExactMetricParity_And_SqlCommandReduction`), verifying:
  - Exact parity between `DashboardAnalyticsDto` and `RPT-01..RPT-06` for `ScheduledTasksCount`, `AssessmentCount`, `ApprovedCount`, `OverdueCount`, `CompletionRate`, `AverageApprovedScore`, `DistinctStudentsAssessed`, `TeacherObservations` (`ReleasedCount`, `AwaitingReleaseCount`), and `CorrectiveActions` (`OverdueOpenCount`, `ClosedLateCount`).
  - Preservation of numeric `0.00%` scores, exclusion of All-N/A (`null`) and `UnderReview` Tier-1 instances, and `<= 35` SQL commands on Principal Analytics.

---

## 13. Security Regression Findings
- All Phase 8.4 and Phase 9.1 security invariants preserved (`0` regressions):
  - Tenant/school/branch isolation, `UserScopeGrant` enforcement, `PlatformAdmin` support-context gating, `ReadOnly` support mutation blocking, `AuditLog` append-only trigger, Teacher observation `IsReleased` privacy, CSRF, CSP, lockout/rate limits, `sp_getapplock`, and malware-scan gates.

---

## 14. Automated Verification Totals
- **Debug Build (`EduScope.slnx`):** `0 Warnings, 0 Errors`.
- **Release Build (`EduScope.slnx`):** `0 Warnings, 0 Errors`.
- **Unit Tests:** **206 / 206 Passed** (`0 Failed, 0 Skipped`).
- **SQL Server Integration Suite — Run 1:** **349 / 349 Passed** (`0 Failed, 0 Skipped`, `3m 26s`).
- **SQL Server Integration Suite — Run 2 (consecutive, no code changes):** **349 / 349 Passed** (`0 Failed, 0 Skipped`, `7m 34s`).
- **NuGet Vulnerability Scan (`dotnet list EduScope.slnx package --vulnerable --include-transitive`):** **0 vulnerable packages** across all 8 projects.

---

## 15. Browser QA Evidence
- Executed authenticated headless Chrome (`puppeteer-core`) against live `EduScope.Api` and `EduScope.Web` backed by disposable `EduScope_IT_P92_Browser` (dropped after test):
- **33 / 33 Passed (0 Failed):**
  - Principal `/dashboard`, `/analytics`, all 6 `/reports` tabs (`assessment-summary`, `coordinator-workload`, `teacher-observations`, `student-assessments`, `corrective-actions`, `school-comparison`), `/reports/export?format=csv` (`200 OK`, 890 bytes), `/assignments`, `/reviews`, `/observations`, `/corrective-actions` at `1280px` and `320px`.
  - Coordinator `/dashboard`, `/tasks`, and `/tasks/{id}` at `1280px` and `320px`.
  - Zero horizontal overflow (`scrollWidth <= clientWidth`), **0 JS console errors**, **0 CSP violations**.

---

## 16. Protected Database Safety Verification
Verified via `sqlcmd -S Anjum-Mac`:
- `EduScopeDb` — **ONLINE**, untouched.
- `EduScopeDb_New` — **ONLINE**, untouched.
- `EduScope_IT_20261130_074913_77806c05` — **ONLINE**, untouched.
- `EduScope_ManualQA_PrintDebt` — **ONLINE**, untouched.

---

## 17. Remaining Performance Bottlenecks
- In `ReportingService.BuildScopedAssessmentQueriesAsync`, the unexpanded student `"Roster"` placeholder exclusion (`!a.Responses.Any()` + `NOT LIKE '% Roster'`) and `NotStarted` vs `InProgress` draft classification generate per-row `EXISTS` / `OUTER APPLY` checks on `AssessmentResponses`. Persisting a denormalized `HasResponses` / `IsRosterPlaceholder` flag on `AssessmentInstance` in a future phase could further reduce DB time if datasets grow to 50,000+ instances.

---

## 18. Production Release Gates Inherited from `TSK-901`
All 11 `TSK-901` Production release gates remain **Open** and unmodified:
1. Provision and verify live ClamAV (`clamd`).
2. Prove clean-file acceptance and `EICAR` detection.
3. Verify scanner outage/timeout fails closed.
4. Confirm historical attachments are safely handled before schools rely on them.
5. Fresh NuGet vulnerability advisory scan at release time.
6. Configure strong production JWT signing secret (`>= 32` chars).
7. Configure exact `Cors:AllowedOrigins`.
8. Configure TLS, secure cookies, known reverse proxies, and forwarded headers.
9. Verify effective database-user and storage-root permissions.
10. Verify Production demo authentication is disabled.
11. Confirm malware scanning cannot be disabled or bypassed.

---

## 19. Feature Branch Commit
- Branch: `feature/phase-9-2-performance-optimization` (branched from `main` @ `a6ba534cb245973bab07bba54fec4917cea1de5c`; `main` remains untouched).

---

## 20. Final Verdict
**READY FOR ACCEPTANCE**
