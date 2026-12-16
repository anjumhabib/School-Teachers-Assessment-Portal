# EduScope — Changelog

All notable changes to the EduScope project will be documented in this file.

---

## [1.9.2] - Phase 9.2 Performance Indexing & Query Optimization — Formally Accepted for Code Merge (2026-12-16)

### Summary
- **Status**: **TSK-902 — Done — Formally Accepted for Code Merge (December 16, 2026)** on `feature/phase-9-2-performance-optimization` (branched from `main` @ `a6ba534cb245973bab07bba54fec4917cea1de5c`). `P73-PERF-01` **Resolved — TSK-902**. Production release gates from `TSK-901` remain open.
- **P73-PERF-01 & Dashboard Consolidation (`DashboardService.cs`, `DashboardService.Analytics.cs`)**: Eliminated redundant `ReportingScopeResolver` calls, skipped unused row pagination and turnaround/history queries for dashboard views, and consolidated sequential aggregates, reducing Dashboard Analytics from **62 → 31 SQL commands (-50.0%)** for Owner/Principal and **33 → 19 (-42.4%)** for Coordinator, while cutting Coordinator median latency by **66.9%** and Owner/Principal P95 latency by **24.1%–27.2%**.
- **Reporting & Operational Workflows (`ReportingService.cs`, `AssessmentExecutionService.cs`, `AssessmentReviewService.cs`)**: Eliminated duplicate `COUNT(*)` scans across reports, removed entity-tracking `.Include(...)` graphs in `GetTasksAsync` and `GetPendingReviewsAsync`, reducing memory allocations by **34.6%** (`12.1 MB → 7.9 MB`) and **64.7%** (`13.6 MB → 4.8 MB`) respectively.
- **Database Indexes (`EduScopeDbContext.cs`, `20261216082928_Phase92PerformanceIndexes`)**: Added 7 composite covering/filtered SQL Server indexes across `TaskOccurrences`, `AssessmentInstances`, `TeacherForms`, `AssessmentApprovalHistories`, and `UserScopeGrants`, plus idempotent script `docs/migrations/20261216_Phase92PerformanceIndexes_Idempotent.sql`.
- **Verified**: Debug & Release builds (`0 Errors, 0 Warnings`), **206/206 Unit Tests**, **two consecutive 349/349 SQL Server Integration Tests**, **33/33 Browser QA checks (`1280px` & `320px`)**, `0` vulnerable NuGet packages, and all 4 protected databases strictly untouched.

---

## [1.8.4] - Phase 8.4 Comprehensive Audit Trail & Support Access — Formally Accepted (2026-12-15)

### Formal Acceptance & Security Closure
- **Status**: **TSK-804 — Done, Formally Accepted by Product Owner (December 15, 2026)**.
- **Pre-Acceptance Audit & Remediation**: Initial pre-acceptance audit (`NOT READY`) identified A1 (unrestricted cross-tenant audit visibility for `PlatformAdmin` without support context) and A2 (`SupportAccessMode.ReadOnly` not enforced server-side). Both were remediated (`AuditService` fail-closed `PlatformOnly` scope, `ReadOnlySupportModeMiddleware`, and `EduScopeDbContext.EnforceReadOnlySupportSession`), and the final security gate closed header-omission / `X-Branch-Context` bypass in `CurrentTenantContext.ResolveActiveSupportSession()`.
- **Final Verification**: Debug & Release builds (`0 Errors, 0 Warnings`), **206/206 Unit Tests**, **two consecutive 335/335 SQL Server Integration Tests**, and **13/13 Browser QA checks** passed.

### Added
- **Unified Append-Only Audit Architecture**:
  - Extended `AuditLog` additively with `ActorRole`, `Category`, `Outcome`, `Summary`, `CorrelationId`, and `SupportSessionId` (preserving 100% historical row compatibility).
  - Implemented `IAuditService` / `AuditService` with transactional `Stage(...)` and non-transactional `RecordStandaloneAsync(...)`, plus centralized `AuditRedactionPolicy` redacting passwords, tokens, API keys, connection strings, cookies, security stamps, and confidential observation/reviewer remarks.
  - Enforced append-only integrity at both EF Core (`EduScopeDbContext.SaveChanges` / `SaveChangesAsync` throwing `InvalidOperationException` on `AuditLog` update/delete) and SQL Server (`TR_AuditLogs_AppendOnly` `INSTEAD OF UPDATE, DELETE` trigger in `20261215152903_Phase84AuditTrailAndSupportAccess`).
- **Expanded Business Activity Coverage**:
  - Added audit events across `AuthController` (`Auth.LoginSucceeded`, `Auth.LoginFailed`), `AcademicStructureService` (`AcademicSession.*`, `TeacherScope.*`), `StudentEnrollmentService` (`Student.Enrolled`, `Student.Transferred`, `Student.Withdrawn`), `TemplateService` (`Template.Created`, `Template.Published`, `Template.Archived`), `AssignmentPlanService` (`AssignmentPlan.*`, `TaskOccurrence.Generated`), `AssessmentExecutionService` (`Assessment.DraftStarted`, `Assessment.Submitted`, `Assessment.Resubmitted`), and `AssessmentReviewService` (`Assessment.Tier1Approved`, `Assessment.Approved`, `Assessment.Returned`), while enriching `SchoolBranchService` and `StaffManagementService` with educator-friendly summaries.
- **Least-Privilege Support Access Controls**:
  - Added `SupportSession` entity and `ISupportAccessService` / `SupportAccessService` + `SupportAccessController` (`/api/v1/support-access/*`) requiring explicit tenant/school selection, mandatory 10–500 char reason, time-limited `ReadOnly` sessions (15–240 min), DB re-verification of `PlatformAdmin` status, `SupportAccess.Activated` / `SupportAccess.Ended` audit events, and a visible `Support Mode Active` banner in `_Layout.cshtml` with one-click session termination.
- **Read-Only Audit History API & UI**:
  - Added `GET /api/v1/audit` and `GET /api/v1/audit/filters` (no mutation endpoints) with server-side pagination, filtering, tenant/school/role isolation, and educator-friendly before/after diffs.
  - Replaced placeholder `/audit` MVC view with live `AuditController` + `Views/Audit/Index.cshtml` responsive across `320px–1280px`.

### Verified
- Debug & Release builds: **0 Errors, 0 Warnings**.
- Unit Tests: **206/206 Passed** (including 3 new `AuditRedactionPolicyTests`).
- SQL Server Integration Tests: **332/332 Passed** (including 5 new `Phase84AuditTrailAndSupportAccessIntegrationTests`).
- NuGet Vulnerability Scan: **0 vulnerable packages** across all 8 projects.
- Browser QA: **12/12** authenticated headless Chrome checks (`320px–1280px`) passed against disposable `EduScope_IT_Phase84_Browser`.
- Protected Databases (`EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, `EduScope_ManualQA_PrintDebt`): Strictly untouched.

---

## [1.6.3] - Phase 6.3 Corrective Actions Tracker — Formally Accepted (2026-12-08)

### Formal Acceptance & Closure
- **Status:** **TSK-603 — Done, Formally Accepted by Product Owner (December 8, 2026)**.
- **Manual Acceptance:** `HT-63-01` through `HT-63-08` ALL PASS, plus prior end-to-end Phase 6.3 workflow, privacy, scope, validation, deadline, and responsive UI acceptance.
- **Database Migration Status:** `20261206170811_Phase63CorrectiveActionsTracker` already applied to `ANJUM-MAC / EduScopeDb_New` following verified backup `EduScopeDb_New_PrePhase63_20261206_224951.bak`.
- **Historical Data-Review Item (`HIST-CA-01`):** `P63-ACTION-06 — Student Notebook Follow-up` (`1A3D9FF6-3850-4C35-8C19-A14DECC25AEF`) remains linked to `Adan Saeed` (intended student not independently confirmed); preserved untouched.

---

## [Phase 6.3 Hotfix] - Corrective Actions Acceptance Fixes P63-01..P63-05 (2026-12-08)

### Fixed
- **P63-01 (Submitted-Work & Evidence Locking)**: Locked assignee progress updates, evidence uploads/links, and duplicate submissions while `Status == UnderReview` (`409 Conflict` + UI lock banner); unlocked only on `ReturnedForWork` or `Reopened`, with derived `SubmissionAttemptNumber`.
- **P63-02 (Supervisor Comments Separation)**: Added `CorrectiveActionUpdateType.SupervisorComment = 10` (no migration needed). Non-assignee in-scope supervisors post `Supervisor Comment` / `Review Comment` entries without altering status or attaching/replacing assignee evidence.
- **P63-03 (Self-Management & Self-Verification Separation)**: Blocked self-assigned supervisors from `Update`, `Assign`, `Cancel`, `Reopen`, `Verify`, and `Return` on their own action; enforced closed-action immutability; tracked `LastSubmittedByUserId` to block self-verification even after reassignment.
- **P63-04 (Student Batch Instance Linkage)**: Updated `switchStudent` in `Views/Tasks/Details.cshtml` to dynamically bind `#btn-task-create-action` and `#btn-task-view-actions` to the selected student's `AssessmentInstanceId`; added approved-status guard in `CorrectiveActionsController.Index`.
- **P63-05 (Navigation Deduplication)**: Standardized a single deduplicated `Daily Operations → Corrective Actions` (or `My Improvement Actions` for Teacher/Coordinator) navigation entry across all roles, scoping `PlatformAdmin` to explicit school support context.

### Verified
- Debug & Release builds: **0 Errors, 0 Warnings**.
- Unit Tests: **70/70 Passed**.
- Integration Tests: **260/260 Passed** (including 13 new regression tests for `P63-01`–`P63-05`).
- Browser Verification: **7/7** headless Chrome CDP checks passed against disposable `EduScope_IT_P63_Hotfix_Browser`.

---

## [Phase 6.3] - Corrective Actions Tracker (TSK-603) (2026-12-06)

### Added
- **Domain & Migration**:
  - Extended `CorrectiveAction` with `AssessmentInstanceId`, `CriterionId`, `ExpectedOutcome`, `SubmittedForVerificationAtUtc`, `VerifiedAtUtc`, `VerifiedByUserId`, `VerifiedByName`, `ClosureRemarks`, `LastReturnReason`, `WasClosedLate`, and `RowVersion`.
  - Extended `ActionStatus` (`ReturnedForWork = 6`, `Cancelled = 7`) and added `CorrectiveActionUpdateType`, `CorrectiveActionUpdate`, and `CorrectiveActionHistory`.
  - Generated EF Core migration `20261206170811_Phase63CorrectiveActionsTracker` and idempotent SQL script `docs/migrations/20261206170811_Phase63CorrectiveActionsTracker_Idempotent.sql` (not applied to `EduScopeDb_New`).
- **Application Service & REST API**:
  - Implemented `ICorrectiveActionService` / `CorrectiveActionService` with deterministic lifecycle state machine, school-local timezone due date & overdue derivation, concurrency protection, `AuditLog` entries, teacher observation release privacy isolation, and student assessment linkage.
  - Added `/api/v1/corrective-actions/*` endpoints in `CorrectiveActionsController`, including action-scoped evidence download (`/api/v1/corrective-actions/{id}/evidence/{fileId}`).
- **MVC UI & Integration**:
  - Replaced placeholder `/corrective-actions` with live board, authoritative KPI cards, role-aware filters, Create modal, and `/corrective-actions/{id}` detail/timeline/evidence workspace.
  - Added **Create Improvement Action** links on approved `/observations/{id}` and `/tasks/{id}` supervisor views, and updated `NavigationService` for Teacher (`My Improvement Actions`) and oversight roles (`Owner`, `SchoolAdmin`).

### Verified
- Debug & Release builds: **0 Errors, 0 Warnings**.
- Unit Tests: **70/70 Passed**.
- Integration Tests: **247/247 Passed** across 2 consecutive runs against isolated disposable `EduScope_IT_*` databases.
- Browser Verification: **14/14** headless Chrome CDP checks passed across `320px–1280px` against disposable `EduScope_IT_P63_Browser` (dropped after test).
- Protected Databases (`EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`): Strictly untouched.

---

## [Unreleased] - Phase 5 Manual Testing Failures Investigation & Hotfix (2026-11-19)

### Fixed & Resolved
- **Issue 1: Occurrence Generation UI Discoverability**:
  - Re-labeled `/assignments` toolbar action button from ambiguous `⚡ Generate Due Tasks` to prominent **`⚡ Generate Occurrences`** with descriptive tooltip.
  - Added dedicated **`⚡ Generate`** action button to every active assignment plan row in the `/assignments` table.
  - Added **`⚡ Generate Occurrences`** action button in the Academic Work Planner toolbar (`/calendar`).
  - Updated `AssignmentsController.GenerateDue` and added `CalendarController.GenerateDue` accepting optional `planId` for targeted single-plan occurrence generation.
- **Issue 2: Coordinator Save Draft Foreign Key Crash ("Failed to save draft.")**:
  - Diagnosed critical SQL Server foreign key constraint violation on `FK_AssessmentResponses_TemplateCriteria_CriterionId`. In `Details.cshtml`, `criteriaMeta` only stored `code: '@c.Code'` and omitted `id: '@c.CriterionId'`, causing ASP.NET Core model binding to instantiate `CriterionId = Guid.Empty`. EF Core inserted `00000000-0000-0000-0000-000000000000` into `AssessmentResponses`, throwing a foreign key violation in SQL Server and returning HTTP 500.
  - Bound `id: '@(c.CriterionId ?? Guid.Empty)'` into `criteriaMeta` and `instances` in `Details.cshtml`.
  - Added two-layer resilience in `AssessmentExecutionService.SaveDraftAssessmentAsync` and `SubmitAssessmentAsync`: dynamically resolves target `CriterionId` from `CriterionCode` using template criteria if `CriterionId` is null or `Guid.Empty`.
  - Bound `evaluatorRemarks` and `remarks` aliases in request DTOs and client payload.
  - Forwarded detailed error messages from API through Web controller, eliminating generic "Failed to save draft." errors.
- **Issue 3: Coordinator Refresh Persistence & Second Save Error**:
  - Resolved root cause of save failure (Issue 2).
  - Updated `Details.cshtml` to restore criteria input values on reload from `crit.ExistingNumericScore` (specifically handling `0.00` correctly without wiping to blank), checked states for `Yes`/`No` radio buttons, and restored N/A checkbox state and reason input visibility.
  - Verified draft saves smoothly a second time without duplicate key or foreign key errors.
- **Issue 4: Coordinator Assessment Submission Failure**:
  - Updated `gatherPayload()` in `Details.cshtml` with valid criterion IDs and codes.
  - Aligned query parameter and body `instanceId` resolution in `TasksController.SubmitAssessment`.
  - Harmonized batch DTO aliases (`studentDrafts`/`items`, `instanceIds`/`assessmentInstanceIds`) across `TaskContracts.cs`, `TasksController.cs`, and `Details.cshtml`.

### Verified & Tested
- `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
- `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
- Added 3 SQL Server regression integration tests to `Phase5AssignmentAndExecutionIntegrationTests.cs`:
  - `Scenario10_AssessmentExecution_SaveDraft_WithCriterionCode_ResolvesAndPersistsSuccessfully`: PASS.
  - `Scenario11_GenerateOccurrences_WithSpecificPlanId_GeneratesOccurrencesForPlan`: PASS.
  - `Scenario12_AssessmentExecution_Submit_WithCriterionCode_ResolvesAndSubmitsSuccessfully`: PASS.
- Full automated test suite: **158 Passed, 0 Failed, 0 Skipped (44 Unit + 114 Integration, 100% Green)**.
- End-to-end headless browser verification via Puppeteer/Edge (`docs/phase5_browser_verification.cjs`):
  - Principal login -> `/assignments` -> toolbar `⚡ Generate Occurrences` verified -> row-level `⚡ Generate` verified -> recurrence banner confirmed.
  - `/calendar` -> planner toolbar `⚡ Generate Occurrences` verified.
  - Coordinator login -> active editable task `/tasks/T-1004` -> entered numeric score 0 -> clicked `Save Draft` -> alert confirmed `Success: Draft saved successfully at 10:09:35 PM`.
  - Page refresh -> confirmed values preserved (`NoChecked=true`, remarks preserved).
  - Score edited -> clicked `Save Draft` again -> alert confirmed `Success: Draft saved successfully at 10:09:37 PM`.
  - Clicked `Submit Assessment` -> confirmed dialog accepted -> verified status transitioned to `Submitted` and inputs locked.
  - Principal login -> `/reviews` -> pending review queue confirmed 4 items.
- Updated `docs/PHASE_5_MANUAL_TESTING_GUIDE.md`.

---

## [Unreleased] - Phase 5 Integration Test Hotfix: Scenario05 Save Draft Preserves Numeric Zero & State Isolation (2026-11-19)

### Fixed & Resolved
- **Resolved HTTP 400 Bad Request on `Scenario05_AssessmentExecution_SaveDraft_PreservesNumericZero`**:
  - **Root Cause**: On persistent SQL Server (`EduScopeDb`), `Scenario06` submitted the primary assessment instance on task `95c8822e...`. When `Scenario05` ran, both scenarios used `tasks.First(...)` and `det.AssessmentInstances.First()`. Since `GetTasksAsync` ordered deterministically by IdempotencyKey, `Scenario05` picked the already-submitted instance (`220846ee...`). `SaveDraftAssessmentAsync` correctly threw `InvalidOperationException: Assessment is in 'Submitted' status and cannot be edited as draft`, returning HTTP 400.
  - **Correction**: Implemented `GetEditableAssessmentAsync` in `Phase5AssignmentAndExecutionIntegrationTests.cs` to dynamically inspect tasks and select an instance specifically in `Draft` or `Returned` status. If all tasks have been submitted, it uses Principal Nadia to dynamically provision a dedicated assignment plan with `GenerateImmediateOccurrence = true` for Sana Fatima, guaranteeing an editable instance for the test.
- **Active Draft Preference in Service & Web MVC Controller**:
  - In `AssessmentExecutionService.GetTaskDetailsAsync` and `TasksController.cs`, replaced unconditional `instances.FirstOrDefault()` with `instances.FirstOrDefault(i => i.Status == AssessmentStatus.Draft || i.Status == AssessmentStatus.Returned) ?? instances.FirstOrDefault()`, ensuring criteria trees bind to active draft instances rather than submitted ones when multiple instances exist.
- **Preservation of Numeric Zero Semantics**:
  - Verified that saving `NumericScore = 0.0m` (e.g. Yes/No No = 0 pts, or 0 marks) strictly persists in SQL Server `AssessmentResponses` as `0.00` and is distinguished from `null` or unanswered.
  - Formally asserted in `Scenario05`: `Assert.NotNull(savedResp)`, `Assert.NotNull(savedResp.NumericScore)`, `Assert.Equal(0.0m, savedResp.NumericScore.Value)`.

### Verified & Tested
- `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
- `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
- `Scenario05` in isolation: **Passed**.
- `Scenario06` in isolation: **Passed**.
- `Scenario05` re-run immediately after `Scenario06`: **Passed**.
- All 9 Phase 5 Integration tests: **Passed (9/9, 100%)**.
- Full solution test suite Run 1: **155 Passed, 0 Failed, 0 Skipped (44 Unit + 111 Integration, 100% Green)**.
- Full solution test suite Run 2: **155 Passed, 0 Failed, 0 Skipped (44 Unit + 111 Integration, 100% Green)**.
- Direct SQL Server inspection confirmed `NumericScore = .00` on `AssessmentResponses`.
- Published comprehensive analysis to `docs/PHASE_5_NUMERIC_ZERO_TEST_FAILURE_ANALYSIS.md`.

---

## [Unreleased] - Phase 5 Compilation Hotfix: Duplicate API Client Methods & Nullable Identity Resolution (2026-11-19)

### Fixed & Resolved
- **Eliminated 117 Duplicate Member Definitions in `EduScopeApiClient.cs`**:
  - **Root Cause**: An automated multi-match `edit_file` targeting `#endregion` erroneously inserted duplicate `#region Phase 5 Assignments, Assessments & Reviews ... #endregion` blocks at 7 distinct locations across `EduScopeApiClient.cs`, and duplicated early tasks methods (`GetTasksFilteredAsync`, `GetTaskDetailsAsync`, `GetTaskTargetsAsync`) across lines 130–184.
  - **Correction**: Cleanly restructured `EduScopeApiClient.cs` to contain exactly one implementation per method signature matching `IEduScopeApiClient` (exactly 97 methods), removing 6 redundant Phase 5 blocks (1,907 lines of duplicate code) and eliminating all 117 CS0111 compiler errors.
- **Fixed Nullable Warning `CS8604` in `AssessmentTemplatesController.cs`**:
  - Replaced unvalidated nullable `userEmail` pass to `ITemplateService.CreateNewDraftVersionAsync` with explicit validation: if `_tenantContext.UserEmail` is null or empty, returns `401 Unauthorized` (`"Authenticated user identity is required to create a template version."`).
- **Eliminated Unused Variable Warning `CS0219` in `Details.cshtml`**:
  - Removed unused local assignment `var isNa = false;` in task rubric rendering.
- **API & Service Route Harmonization**:
  - Added `[HttpPost("{id:guid}/draft")]` attribute to `AssessmentsController.SaveDraft` alongside `[HttpPut]`.
  - Added `[HttpGet]` attribute to `AssessmentReviewsController.GetPendingReviews` alongside `[HttpGet("pending")]`.
  - Aligned `AssessmentAssignmentsController.CreateAssignment` to return HTTP 200 `Ok(ApiResponse<AssignmentPlanDto>.Ok(created))` consistent with institutional REST envelopes.
  - Updated `AssignmentPlanService.GenerateDueOccurrencesAsync` loop with `while (plan.NextOccurrenceDate.HasValue && plan.NextOccurrenceDate.Value.Date <= cutoff)` with proper loop advancement, preventing duplicate occurrence generation across recurring intervals.
  - Updated `AssessmentExecutionService.cs` response collection mappings to use `.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.Last())` and explicit `_context.AssessmentResponses.Add(...)`, eliminating EF Core change tracking concurrency exceptions.
  - Maintained deterministic task ordering prioritizing `IdempotencyKey.StartsWith("INIT_TASK_") ? 0 : 1` in `AssessmentExecutionService.cs`.

### Verified & Tested
- `dotnet clean EduScope.slnx --configuration Debug`: Succeeded with 0 errors.
- `dotnet restore EduScope.slnx`: Succeeded.
- `dotnet build EduScope.slnx --configuration Debug --no-restore`: **0 Errors, 0 Warnings**.
- `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
- `dotnet test EduScope.slnx --configuration Debug --no-build`: **155 Passed, 0 Failed, 0 Skipped (100% Green)**.
- Live Web and API startup verified on `https://localhost:7055` and `https://localhost:7172` with authenticated login, `/assignments`, `/calendar`, `/tasks`, `/tasks/T-1001`, `/assessments`, and `/reviews`.
- Verified EF Core migrations on `EduScopeDb`: `20261119040607_Phase5CoordinatorAssignmentsAndExecution` and `20261119045647_Phase5AssignmentPlansFix` applied with zero pending migrations.

---

## [Unreleased] - Phase 5: Coordinator Task Assignments, Scheduling & Academic Assessment Execution (2026-11-19)

### Added & Implemented
- **Assignment Plans & Management (`IAssignmentPlanService`, `/api/v1/assessment-assignments`)**:
  - Implemented end-to-end plan lifecycle: Create, Edit, Pause, Resume, Reassign, Close, and Archive.
  - Plan scoping validation against coordinator scope grants (`ICoordinatorScopeService`) preventing out-of-scope assignments.
  - Multi-tenant SaaS quota check enforcing `MaxAssessmentsPerMonth` via `IFeatureEntitlementService`.
  - Expansion modes for Teacher observations, Student batch assessments (with enrolled student roster expansion), and Class/Subject targets.
- **Task Recurrence & Scheduling Engine (`TaskRecurrenceService`, `/api/v1/assessment-schedules`)**:
  - Supported recurrence frequencies: OneTime, Daily (working days only), Weekly, Monthly, and Quarterly.
  - Academic calendar awareness skipping weekends (Saturday/Sunday) and declared holidays with configurable due date offsets.
  - Deterministic idempotency key format: `{planId}_{targetType}_{targetId}_{date:yyyyMMdd}` with unique database constraint preventing duplicate occurrences.
  - Auto-generation engine and manual `generate-due` occurrence trigger.
- **Academic Work Planner & My Tasks UI (`/calendar`, `/tasks`)**:
  - 7-day visual academic work planner (`Views/Calendar/Index.cshtml`) grouping scheduled occurrences by date.
  - My Tasks workspace (`Views/Tasks/Index.cshtml`) with comprehensive filter tabs (Today, Upcoming, Pending, InProgress, Submitted, Returned, Approved, Overdue, All), search, and progress badges.
- **Dynamic Assessment Execution & Rubric Scoring (`IAssessmentExecutionService`, `/assessments`, `/tasks/{id}`)**:
  - Task execution view loading immutable published template versions with full criteria tree hierarchy.
  - Interactive evaluation inputs: Rating 1–5 stars, Yes/No, Numeric Marks, Percentage, Choice, Remarks, Evidence attachment, and N/A with mandatory reason.
  - Real-time client-side score preview calculation matching authoritative backend formulas.
  - Autosave Draft preserving numeric 0 (No = 0 pts) without data loss or duplicate key errors.
  - Authoritative server-side score calculation via `AssessmentScoreCalculator` updating raw score, maximum possible, and normalized percentage.
  - Quota consumption upon successful submission.
  - Read-only locking upon submission and resubmission workflow for returned tasks.
- **Student Batch Assessment Workflow**:
  - Batch target expansion resolving enrolled students in class section.
  - Tabbed student roster navigation with individual rubric grading, per-student draft autosave, and individual or batch submission.
- **Supervisory Review Queue (`IAssessmentReviewService`, `/reviews`, `/api/v1/assessment-reviews`)**:
  - Dedicated review queue for supervisors (`Principal`, `SeniorCoordinator`, `HOD`, `SchoolAdmin`).
  - Supervisory role scoping and strict No Self-Approval validation.
  - Approve action with optional supervisor notes and Return action requiring mandatory return reason.
- **Database Persistence & Migrations**:
  - Created and applied EF Core migrations `20261119040607_Phase5CoordinatorAssignmentsAndExecution` and `20261119045647_Phase5AssignmentPlansFix`.
  - Configured cascade delete between `AssessmentInstance` and `AssessmentResponse`.
  - Database seeder extended with realistic recurring plans (Weekly Observation, Monthly Inspection, Daily Lesson Verification) and sample submitted review in Greenfield campus.

### Verified & Tested
- Unit test suite expanded to **44 passing tests**.
- Integration test suite expanded to **111 passing tests**.
- Total automated tests: **155 passed, 0 failed (100% green)** across entire solution.
- Live headless browser verification script (`docs/phase5_browser_verification.cjs`) verified Scenarios A–F via Chromium/Edge CDP.
- Created step-by-step manual testing guide `docs/PHASE_5_MANUAL_TESTING_GUIDE.md` for Visual Studio 2026.

---

## [Unreleased] - Phase 4 Final Hotfix: Preview Scoring State, Duplicate Requests & Template Archiving (2026-11-18)

### Fixed & Resolved
- **BUG-410 (Preview Scoring State & Duplicate Requests)**:
  - Rewrote `collectResponses()` in `Views/Templates/Preview.cshtml` to select `input[type="radio"]:checked` for radio button groups, resolving the issue where `querySelector('.preview-score-input')` unconditionally returned the "Yes" radio button.
  - Corrected numeric value parsing to preserve `0` for "No" selections (previously dropped due to truthiness checks).
  - Explicitly defined radio button values in `Views/Templates/_PreviewCriterionItem.cshtml`: Yes = 1, No = 0.
  - Updated `AssessmentScoreCalculator.cs` to correctly award MaxScore for binary criteria when `NumericScore > 0` and MinScore when `0`.
  - Replaced dual `change` and `input` listeners on each element with event delegation on `#preview-form`: `change` fires immediately on radios/checkboxes/selects; `input` fires debounced by 250ms on text/numeric inputs. Guarantees exactly 1 request per user interaction.
  - Added monotonic request sequence ID (`currentCalculationId`) and `AbortController` cancellation to eliminate race conditions from out-of-order asynchronous responses.
- **BUG-411 (Template Active Checkbox Does Not Persist & Archive Action Missing)**:
  - Removed `= true` default initialization from `UpdateTemplateRequest.IsActive` in `EduScope.Contracts/Templates/TemplateContracts.cs`.
  - Added `<input type="hidden" name="IsActive" value="false" />` before `#edit-template-active` in `Views/Templates/Index.cshtml`.
  - Updated `TemplatesController.Update` to parse `Request.Form.ContainsKey("IsActive")` and handle split values, ensuring unchecking persists `IsActive = false` to SQL Server.
  - Implemented non-destructive soft archiving in `TemplateService.ArchiveTemplateAsync`, setting `template.IsActive = false` and archiving draft versions while preserving published versions as `Published` for historical integrity.
  - Added guard in `TeacherFormService.AssignFormAsync` and filtered `TeacherFormsController.Index` to block form assignment for inactive/archived templates.
  - Added status badge for Archived templates (`.tag.muted`) and Active templates (`.tag.green`) in `Views/Templates/Index.cshtml`.
  - Added "Archive" action button and `#modal-archive-template` confirmation dialog with CSRF protection calling `POST /templates/{id}/archive`.

### Added Tests & Verification
- Created `tests/EduScope.IntegrationTests/Phase4FinalHotfixTests.cs` with 4 new SQL Server integration tests.
- Total automated tests: **132 passed, 0 failed (30 Unit Tests + 102 Integration Tests, 100% green)**.
- Authored and ran live browser automation script `docs/browser_verification_puppeteer.cjs` asserting network request payloads, single debounced requests, active status persistence, and archive modal workflow.
- Updated `docs/PHASE_4_MANUAL_TEST_DEFECTS_AND_FIXES.md`, `docs/ASSESSMENT_ENGINE.md`, `docs/API_CONTRACTS.md`, `docs/FRONTEND_GUIDELINES.md`, and `docs/FRONTEND_ROUTING.md`.

---

## [Unreleased] - Phase 4 Critical Hotfix: Template Editing, Hierarchy Reordering, Score Preview, Teacher Forms & Submission Workflow (2026-11-18)

### Fixed & Resolved
- **BUG-401 (Missing Assessment Template Edit)**:
  - Added `[HttpPost("{id}/update")]` action to `TemplatesController.cs` proxying updates to `_apiClient.UpdateTemplateAsync`.
  - Added "Edit" button to template table rows with data attributes.
  - Added `#modal-edit-template` modal in `Views/Templates/Index.cshtml` and `openEditTemplateModal(btn)` JavaScript helper.
- **BUG-402 (Missing Criterion Edit)**:
  - Added Edit action on criterion nodes in `Views/Templates/_CriterionNode.cshtml` carrying criterion metadata.
  - Implemented `#modal-edit-criterion` modal in `Views/Templates/Builder.cshtml` with all criterion fields and rule checkboxes.
  - Added `openEditCriterionModal(btn)` JavaScript helper to populate and open modal.
- **BUG-403 (Move Up/Down breaks criterion hierarchy)**:
  - Added `public bool ChangeParent { get; set; }` to `MoveCriterionRequest` in `EduScope.Contracts`.
  - Decoupled sibling reordering from reparenting in `TemplateService.MoveCriterionAsync`. Sibling reordering strictly operates within identical `ParentId` siblings using continuous 1..N order indexing.
- **BUG-404 (Assessment preview recalculation returns 404)**:
  - Implemented `[HttpPost("preview-calculate")]` action in `TemplatesController.cs` proxying calculation requests to `_apiClient.PreviewCalculateScoreAsync`.
  - Updated `Views/Templates/Preview.cshtml` fetch call to target same-origin `/templates/preview-calculate`.
- **BUG-405 (Teacher Forms missing from sidebar)**:
  - Updated `NavigationService.cs` to add Teacher Forms navigation item for `Principal`, `SeniorCoordinator`, `Coordinator`, `HOD`, and `SchoolAdmin`.
  - Added dedicated navigation entries in desktop sidebar and bottom mobile navigation bar.
- **BUG-406 (Teacher Form assignment dialog scoping)**:
  - Updated `TeacherFormsController.Index` to query `GetGradesAsync()`, deduplicate subjects by Name and Code, and pass grade/section metadata.
  - Added Grade/Class selector (`#assign-grade-select`) and implemented `filterAssignSections()` dynamic section cascading filter in `Views/TeacherForms/Index.cshtml`.
- **BUG-407 & BUG-408 (Teacher Form Save Draft & Submit Workflow Failures)**:
  - Fixed `Views/TeacherForms/_TeacherFormFillItem.cshtml` condition to only treat criteria with children as non-inputs, correctly rendering controls for `NoneGroup` leaf criteria.
  - Fixed `TeacherFormsController.ExtractSubmissionRequest` to reliably extract criterion GUIDs using `parts[^1]`.
  - Updated `TeacherFormService.AssignFormAsync` to eagerly load `Criteria` and populate initial placeholder responses.
  - Updated `TeacherFormService.SaveDraftAsync` and `SubmitFormAsync` with supervisor support, response upserting, required question validation, status setting to `"Submitted"`, and timestamp recording.
- **BUG-409 (Supervisor Review Blocked)**:
  - Added `ReviewTeacherFormAsync` to `IEduScopeApiClient` and `EduScopeApiClient`.
  - Added `[HttpPost("{id}/review")]` action in `TeacherFormsController.cs`.
  - Added Supervisor Review & Approval card in `Views/TeacherForms/View.cshtml` with remarks input and "Complete Review & Acknowledge" button.
  - Updated "Submitted Declarations" tab in `Index.cshtml` to render a "Review Form" action for supervisors.

### Added Tests & Verification
- Created `tests/EduScope.IntegrationTests/Phase4HotfixTests.cs` containing 7 integration tests covering all 9 defects.
- Test suite expanded to **128 passing automated tests (30 Unit + 98 Integration, 100% pass rate)**.
- Authored and verified live simulation script `docs/live_browser_simulation.py` asserting all 9 defects against running servers.
- Produced comprehensive root cause analysis and resolution record in `docs/PHASE_4_MANUAL_TEST_DEFECTS_AND_FIXES.md`.

---

## [Unreleased] - Phase 4: Dynamic Assessment Templates, Scoring Engine & Teacher Forms (2026-11-18)

### Added & Implemented
- **Unified Template & Criteria Engine (TSK-401)**:
  - Domain entities: `AssessmentTemplate`, `TemplateVersion`, `TemplateCriterion` supporting both Scored Assessments (`TemplateType.Assessment`) and Unscored Teacher Declarations (`TemplateType.TeacherForm`).
  - Hierarchical tree structure via `ParentId` with cycle detection (`TemplateHierarchyValidator`).
  - Validation rules: prevents self-parenting, direct circular dependencies ($A \to B \to A$), and indirect deep cycles ($A \to B \to C \to A$) with depth-first descendant collection.
  - Tree integrity checks: non-negative weights and scores, dangling parent references, minimum criterion requirements.
  - Immutability enforcement: once published, template versions are permanently frozen; editing criteria on published versions returns HTTP 400.
  - Version branching: `POST /api/v1/assessment-templates/{id}/versions` clones the entire criteria tree from the latest published version into a new draft version with fresh GUIDs and preserved parent-child pointers.
  - EF Core migration `20261118093127_Phase4AssessmentTemplatesAndForms` applied to SQL Server `EduScopeDb`.
- **Pure Mathematical Scoring Engine (TSK-402)**:
  - Implemented `AssessmentScoreCalculator`:
    - Direct scoring for `Rating1To5`, `YesNo`, `NumericMarks`, `Percentage`.
    - Derived scoring aggregating weighted child contributions.
    - Hybrid scoring combining direct parent score and child scores without double-counting: $\text{Score}_{\text{hybrid}} = \frac{W_{\text{direct}} \cdot S_{\text{direct}} + \sum (W_j \cdot S_j)}{W_{\text{direct}} + \sum W_j}$.
    - None/Group scoring aggregating child contributions.
  - Not Applicable (`N/A`) normalization: excluded from both numerator and denominator; weights dynamically re-normalized across remaining applicable items; zero applicable criteria returns `null` (unscored).
  - Rounding and clamping: all scores clamped to 0.00%–100.00%, rounded to 2 decimal places using `MidpointRounding.AwayFromZero`.
  - Live score preview calculation API: `POST /api/v1/assessment-templates/preview-calculate`.
- **Teacher Forms & Declarations (TSK-403)**:
  - Domain entities: `TeacherForm`, `TeacherFormResponse`, `FileAttachment`.
  - Application services: `ITeacherFormService` / `TeacherFormService`, `IFileStorageService` / `FileStorageService`.
  - REST endpoints: `GET /api/v1/teacher-forms`, `POST /api/v1/teacher-forms/assign`, `PUT /api/v1/teacher-forms/{id}/draft`, `POST /api/v1/teacher-forms/{id}/submit`, `POST /api/v1/teacher-forms/{id}/review`, `POST /api/v1/attachments/upload`.
  - Security authorization: Teacher role strictly scoped to their own assigned forms; supervisors (Principal, Coordinator, HOD, SchoolAdmin) can review and assign across branches; cross-teacher editing rejected with HTTP 403.
- **Web MVC & Interactive UI**:
  - `TemplatesController.cs`:
    - `/templates`: template roster, metrics badges, filter tabs, "+ New Template" modal.
    - `/templates/{id}/builder`: visual hierarchical rubric tree editor, version indicator, version switcher, "+ Add Root Criterion", "+ Add Sub-Item", reordering, publish modal, and branch version action.
    - `/templates/{id}/preview`: interactive form preview with real-time live score calculation.
  - `TeacherFormsController.cs`:
    - `/teacher-forms`: teacher forms roster, tabs (All, Drafts, Submitted, Reviewed), "+ Assign New Form" modal.
    - `/teacher-forms/{id}/edit`: dynamic form filler with criteria inputs, N/A toggles, evidence uploads, draft autosaving, and required criteria submission validation.
    - `/teacher-forms/{id}`: read-only completed declaration report.
- **Database Seeding**:
  - Seeded 4 authoritative Greenfield templates in `DatabaseSeeder.cs`:
    - `TMP-101`: Teacher Classroom Observation Rubric (Scored, Hybrid/Derived, 12 criteria).
    - `TMP-102`: Student Notebook & Homework Inspection Rubric (Scored, 5 criteria).
    - `TMP-103`: Weekly Syllabus Progress Tracking Form (Teacher Form, Unscored, Choice/Percentage).
    - `TMP-104`: Daily Lesson Completion & Reflection Log (Teacher Form, Unscored).
  - Seeded realistic teacher form instances for Ayesha Malik, Bilal Ahmed, and Hina Tariq in various lifecycle states (`Draft`, `Submitted`, `Reviewed`).
- **Automated Verification**:
  - 13 new unit tests in `Phase4ScoringUnitTests.cs` (Rating, Yes/No, Numeric Marks, N/A normalization, Derived, Hybrid, cycle detection, tree integrity).
  - 5 new integration tests in `Phase4TemplateIntegrationTests.cs` (Template lifecycle, cycle detection rejection, version immutability, branching, preview score calculation, teacher form assignment, draft saving, submission, cross-teacher security, cross-tenant isolation).
  - 2 new MVC routing integration tests in `MvcRoutingIntegrationTests.cs` (`/templates`, `/teacher-forms`).
  - Total automated test suite: **121 passed, 0 failed, 0 skipped (30 Unit + 91 Integration, 100% green)**.

---

## [Unreleased] - Phase 3 Final Hotfix: Academic Session Checkbox Regression (2026-11-18)

### Fixed & Enhanced
- **BUG-301 Checkbox Model Binding & Activation Hotfix**:
  - Diagnosed regression where checking "Set as current active session" in the session creation modal failed to activate the session because `<input type="hidden" name="IsCurrent" value="false" />` had been positioned prior to `<input type="checkbox" name="IsCurrent" value="true" />`.
  - When checked, the browser submitted `IsCurrent=false&IsCurrent=true`, causing ASP.NET Core `BooleanModelBinder` (`ValueProviderResult.FirstValue`) to resolve `false`.
  - Removed duplicate hidden input in `Views/Academic/Index.cshtml`, relying on standard checkbox semantics and controller fallback.
  - Hardened `EduScope.Web.Controllers.AcademicController.CreateSession`: added explicit check of `Request.Form["IsCurrent"]` parsing `values.Any(v => v is "true" or "on" or "1")` for absolute reliability across any browser or form serialization scheme.
  - Verified `AcademicStructureService.CreateSessionAsync` atomic activation on SQL Server: deactivates any existing active session in the branch and activates the newly created session.
- **Automated Verification**:
  - Added 3 browser/form submission integration tests in `MvcRoutingIntegrationTests.cs`:
    - `Academic_CreateSession_MvcForm_WhenCheckboxChecked_BindsIsCurrentTrue`
    - `Academic_CreateSession_MvcForm_WhenCheckboxUnchecked_BindsIsCurrentFalse`
    - `Academic_CreateSession_MvcForm_WhenDuplicateFalseAndTrueSubmitted_BindsIsCurrentTrue`
  - Added 2 SQL Server integration tests in `Phase3AcademicTests.cs`:
    - `Phase3_BUG301_CreateSession_WithIsCurrentTrue_DeactivatesPreviousCurrentSessionAtomically`
    - `Phase3_Academic_TenantAndBranchIsolation_SessionActivationPreservesOtherBranchScope`
  - Test suite status: **101/101 tests passing (17 unit + 84 integration, 100% green)**.

---

## [Unreleased] - Phase 3 Final Reconciliation & Bug Fixes (2026-11-18)

### Fixed & Enhanced
- **BUG-301: Academic Session Activation Flag**:
  - Resolved issue where creating a new session with "Set as current active session" unchecked still activated the session.
  - Set `CreateAcademicSessionRequest.IsCurrent` and `AcademicSession.IsCurrent` defaults to `false`.
  - Added hidden fallback `<input type="hidden" name="IsCurrent" value="false" />` in Razor form to support unchecked browser submissions.
  - Added dual HTTP routing support (`[HttpPut]` & `[HttpPost]`) on `/api/v1/academic/sessions/{id}/set-current`.
  - Verified that creating an inactive session leaves existing current active sessions intact.
- **BUG-302: Unenrolled Student Workflow & Transfer Validation**:
  - Resolved "Invalid transfer request parameters" error when opening profile and attempting transfer on unenrolled students.
  - Added dedicated MVC action `POST /students/enroll-existing` and `#modal-enroll-existing` dialog for enrolling existing student records without duplicate registration.
  - Updated `TransferSectionAsync` to reject unenrolled transfers with an explicit exception: *"This student has no active enrollment. Please enroll the student first."*
  - Added `WithdrawStudentAsync` (`POST /api/v1/students/{id}/enrollments/{enrollmentId}/withdraw` and `/students/withdraw`) to support complete student lifecycle (`Active` -> `Withdrawn` / `Transferred` / `Promoted`).
  - Added conditional action buttons in student table: unenrolled students feature prominent `+ Enroll` and `Profile` buttons; enrolled students display `Profile & Transfer`.
  - Added warning banner in student profile modal when no active enrollment exists, hiding the transfer form and offering 1-click enrollment.
  - Updated `DatabaseSeeder.cs` to seed both enrolled (`st1`, `st2`) and unenrolled (`st3`, `st4`) students to test both operational workflows out of the box.
- **Requirements Reconciliation & Gap Analysis**:
  - Published comprehensive gap analysis report at `docs/PHASE_3_REQUIREMENTS_GAP_ANALYSIS.md`.
  - Confirmed 100% Phase 3 requirements coverage across M05, M06, M07, and M08.
- **Automated Verification**:
  - Added 3 unit tests (`AcademicSession_Defaults_IsCurrentIsFalse`, `CreateAcademicSessionRequest_Defaults_IsCurrentIsFalse`, `StudentEnrollment_Withdrawal_TransitionsToWithdrawnStatus`).
  - Added 5 integration tests (`Phase3_BUG301_CreateSession_WithIsCurrentFalse_DoesNotDeactivateCurrentSession`, `Phase3_BUG301_SetCurrentSession_ActivatesTargetAndDeactivatesOthers`, `Phase3_BUG302_EnrollUnenrolledStudent_SucceedsAndEnablesActiveEnrollment`, `Phase3_BUG302_TransferUnenrolledStudent_FailsWithDescriptiveError`, `Phase3_Students_WithdrawEnrollment_TransitionsStatusToWithdrawn`).
  - Test suite status: **96/96 tests passing (17 unit + 79 integration, 100% green)**.

---

## [Unreleased] - Phase 3: Academic Structure & Scope Management (2026-11-18)

### Added & Enhanced
- **Academic Hierarchy & Master Data (TSK-301)**:
  - Enriched domain entities in `EduScope.Domain.Entities.Academic`: `AcademicSession`, `AcademicTerm`, `GradeClass`, `ClassSection`, `SubjectMaster`.
  - Added EF Core Code First migration `20261117193836_Phase3AcademicStructure` and applied it to SQL Server `EduScopeDb`.
  - Created `IAcademicStructureService` and `AcademicStructureService` in `EduScope.Application` / `EduScope.Infrastructure` managing Sessions, Terms, Grades, Sections, and Subjects.
  - Implemented versioned REST API `AcademicController` (`/api/v1/academic/...`).
  - Implemented MVC `AcademicController.cs` and view `Views/Academic/Index.cshtml` with tabs (Classes & Sections, Subjects, Academic Sessions, Teacher Offerings), capacity visual indicators, and creation modals.
- **Staff, Roles & Scope Grants (TSK-302)**:
  - Created `IStaffManagementService` and `StaffManagementService` synchronizing Identity and Domain user records.
  - Granular multi-branch scope grants via `UserScopeGrant` supporting branch, grade, section, and subject scoping.
  - Implemented versioned REST API `StaffController` (`/api/v1/staff`, `/api/v1/staff/{userId}/scopes`).
  - Implemented MVC `StaffController.cs` and view `Views/Staff/Index.cshtml` with role filters, staff roster table, "+ Add Staff Member" modal, and dynamic "Manage Scopes" modal allowing live scope grant assignment and revocation.
- **Student Registry & Historical Enrollments (TSK-303)**:
  - Created `Student` registry and `StudentEnrollment` tracking with status lifecycle (`Active`, `Promoted`, `Transferred`, `Withdrawn`).
  - Section capacity validation and quota checking via `IFeatureEntitlementService` (`LimitKey.MaxEnrolledStudents`).
  - Section transfer workflow: prior enrollment marked `Transferred` with audit reason and new enrollment created with status `Active`, preserving permanent academic history.
  - Implemented versioned REST API `StudentsController` (`/api/v1/students`, `/api/v1/students/{id}/enrollments`, `/transfer`, `/sections/{sectionId}/roster`).
  - Implemented MVC `StudentsController.cs` and view `Views/Students/Index.cshtml` with search and section filter bar, "+ Enroll Student" modal, and "Student Profile, History & Transfer" modal displaying full historical logs and section transfer form.
- **Academic & Coordinator Scope Mappings (TSK-304)**:
  - Teacher-subject offering allocation via `TeacherSubjectMapping`.
  - Coordinator scope evaluation engine `ICoordinatorScopeService` / `CoordinatorScopeService` implementing additive union rules, wildcard grade/subject matching, and cross-branch denial.
  - Implemented versioned REST API `CoordinatorScopesController` (`/api/v1/coordinatorscopes/...`).
- **Automated Tests**:
  - `tests/EduScope.UnitTests/Phase3AcademicUnitTests.cs`: 5 unit tests covering wildcard matching, specific scope denial, additive union, student status transitions, and capacity boundaries.
  - `tests/EduScope.IntegrationTests/Phase3AcademicTests.cs`: 6 integration tests running against SQL Server testing sessions, grade/section creation, subject duplicate validation, staff listing, scope grant assignment, coordinator evaluation permission checks, and student enrollment/transfer history.
  - Test suite status: **88/88 tests passing (14 unit + 74 integration, 100% green)**.

---

## [Unreleased] - Phase 2 Hotfix: Authentication, Role-Based Redirects, Dynamic Menus & Platform Authorization (2026-11-18)

### Fixed & Enhanced
- **Identity & Cookie Authentication Scheme Reconciliation**:
  - `src/EduScope.Web/Program.cs`: Fixed scheme challenge conflict between ASP.NET Core Identity (`Identity.Application`) and MVC Cookie authentication. Explicitly configured `AuthenticationOptions` setting `DefaultScheme`, `DefaultAuthenticateScheme`, `DefaultChallengeScheme`, and `DefaultSignInScheme` to `CookieAuthenticationDefaults.AuthenticationScheme`.
  - Configured `builder.Services.ConfigureApplicationCookie` to set `LoginPath = "/auth/login"` and `AccessDeniedPath = "/auth/access-denied"`, permanently preventing redirect challenges to the nonexistent `/Account/Login`.
- **Role-Based Landing Page Resolution Service (`ILandingPageService`)**:
  - `src/EduScope.Web/Services/ILandingPageService.cs` & `LandingPageService.cs`: Implemented centralized landing page resolution with deterministic role priority (`PlatformAdmin` → `/platform`, `Owner` → `/organization/dashboard`, `Principal` → `/dashboard`, `Coordinator` → `/tasks`, `Teacher` → `/teacher-forms`, `SchoolAdmin` → `/academic`, `ManagementViewer` → `/analytics`).
  - Added safe `IsAuthorizedForUrl` evaluation preventing unauthorized access loops and open redirect exploitation.
- **PlatformAdmin Dashboard & Organization Dashboard**:
  - `src/EduScope.Web/Controllers/PlatformController.cs`: Added `GET /platform` with `[Authorize(Roles = "PlatformAdmin")]` and `GET /organization/dashboard` with `[Authorize(Roles = "Owner,PlatformAdmin")]`.
  - `src/EduScope.Web/Views/Platform/Index.cshtml`: Built Platform Admin global dashboard with metric cards (Total Organizations, Schools, Campuses, Packages, Subscriptions) and operational shortcuts.
  - `src/EduScope.Web/Views/Platform/OrganizationDashboard.cshtml`: Built Organization Owner executive overview displaying current plan, quota consumption, and campus hierarchy.
- **Dynamic Role-Based Sidebar Navigation Service (`INavigationService`)**:
  - `src/EduScope.Web/Services/INavigationService.cs` & `NavigationService.cs`: Centralized role-filtered navigation provider delivering sections and items tailored to caller roles and effective permissions.
  - `src/EduScope.Web/Views/Shared/_Layout.cshtml`: Replaced static hardcoded navigation with dynamic server-rendered menu sections and role-tailored phone mode bottom navigation.
  - `src/EduScope.Web/TypeScript/main.ts`: Eliminated destructive mock client-side `filterNavigationByRole()` script that previously overwrote server-rendered names, avatars, and navigation links.
- **Controller Authorization**:
  - Applied `[Authorize]` across all 19 workspace and management controllers in `EduScope.Web`.
  - Restricted platform actions (`/platform/packages`, `/platform/organizations`) with explicit role checks (`[Authorize(Roles = "PlatformAdmin")]` and `[Authorize(Roles = "PlatformAdmin,Owner")]`).
  - Protected against cross-tenant data leakage by enforcing tenant ID validation on Owner requests.
- **Demo Persona Switching Security**:
  - Enforced `IsDevelopment()` environment check on `/auth/switch-demo`.
  - On switch, completely invalidates the previous session (`SignOutAsync` and cookie clearing), logs in via API with authentic persona credentials, and establishes fresh claims and cookie session.
- **Automated Tests**:
  - `tests/EduScope.IntegrationTests/Phase2HotfixAuthTests.cs`: Added 26 automated integration tests validating authentication challenge paths, credentials validation, logout, open redirect prevention, landing pages, dynamic menu filtering, and tenant isolation.
  - Test suite result: 77/77 tests passing (9 unit + 68 integration).

---

## [Unreleased] - Phase 2: Multi-Tenant SaaS, Packages, Subscriptions & Security Verification (2026-11-17)

### Added & Resolved
- **Mandatory Security Gate**:
  - `src/EduScope.Web/Program.cs`: Removed all insecure server certificate bypass callbacks (`DangerousAcceptAnyServerCertificateValidator`). Web-to-API communication enforces standard HTTPS TLS validation using trusted localhost development certificates (`CN=localhost`).
  - `src/EduScope.Api/Controllers/v1/TasksController.cs`: Added `[Authorize]` attribute to all endpoints. Removed insecure `query.IgnoreQueryFilters()` bypass. Unauthenticated requests strictly return HTTP 401 Unauthorized.
  - `src/EduScope.Infrastructure/Services/CurrentTenantContext.cs`: Implemented robust header branch context authorization to prevent `X-Branch-Context` spoofing. Verified branch against database records and caller role scope (PlatformAdmin, Owner, Principal, or explicit UserScopeGrant); foreign headers are rejected and fall back to authentic claims.
  - `src/EduScope.Infrastructure/Persistence/DatabaseSeeder.cs`: Seeded second tenant `Beacon Education Network` (`beacon`), school `Beacon Academy`, branch `Gulberg Campus`, demo users (`owner@beacon.edu.pk`, `principal@beacon.edu.pk`, `coordinator@beacon.edu.pk`), and task `T-2001`. Verified Greenfield users cannot access Beacon data (returns HTTP 404 non-disclosing).
  - `src/EduScope.Web/Program.cs` & `AuthController.cs`: Configured server-side cookie authentication (`EduScope.Auth`). Implemented `Login`, `Logout`, `SwitchDemo`, and `AccessDenied` endpoints. Added `AuthHeaderHandler` to securely forward JWT Bearer token and active branch context to Web API.
  - `src/EduScope.Web/Views/Auth/Login.cshtml`: Created sign-in view with credentials form and 1-click demo persona quick login.
- **SaaS Application Services & Entitlement Engine**:
  - `src/EduScope.Application/Interfaces/`: Defined `IFeatureEntitlementService`, `ITenantService`, `ISchoolBranchService`, `IPackageService`, and `ISubscriptionService`.
  - `src/EduScope.Application/Common/Exceptions/EntitlementExceptions.cs`: Added `QuotaExceededException`, `SubscriptionSuspendedException`, and `CrossTenantViolationException`.
  - `src/EduScope.Infrastructure/Services/FeatureEntitlementService.cs`: Implemented transactional quota enforcement (`EnsureWithinQuotaAsync`), feature enablement checks (`IsFeatureEnabledAsync`), and aggregate capacity usage calculation (`GetCurrentUsageAsync`).
  - `src/EduScope.Infrastructure/Services/TenantService.cs`: Implemented organizations CRUD, slug uniqueness, and initial package assignment.
  - `src/EduScope.Infrastructure/Services/SchoolBranchService.cs`: Implemented school and branch management with transactional `MaxSchools` and `MaxBranches` quota enforcement and soft-delete safe archival.
  - `src/EduScope.Infrastructure/Services/PackageService.cs`: Implemented package tier management with version immutability (published versions cannot be altered).
  - `src/EduScope.Infrastructure/Services/SubscriptionService.cs`: Implemented subscription lifecycle state machine (`Trial` → `Active` → `Grace` → `Suspended` / `Expired` / `Cancelled`) with zero data loss on expiration.
- **Web API Endpoints**:
  - `src/EduScope.Api/Controllers/v1/OrganizationsController.cs`: REST endpoints for organizations listing, details, status update, and usage metrics.
  - `src/EduScope.Api/Controllers/v1/SchoolsController.cs`: REST endpoints for school management and quota validation.
  - `src/EduScope.Api/Controllers/v1/BranchesController.cs`: REST endpoints for branch/campus management and quota validation.
  - `src/EduScope.Api/Controllers/v1/PackagesController.cs`: REST endpoints for package catalog and version publishing.
  - `src/EduScope.Api/Controllers/v1/SubscriptionsController.cs`: REST endpoints for subscription assignment and status transitions.
- **MVC Platform Administration Console**:
  - `src/EduScope.Web/Controllers/PlatformController.cs`: Controller for organizations, packages, subscriptions, and campus management.
  - `src/EduScope.Web/Views/Platform/Organizations.cshtml`: Organizations list with status badges, capacity, Add Organization modal, and Change Status modal.
  - `src/EduScope.Web/Views/Platform/OrganizationDetail.cshtml`: Organization detail with active plan card, quota progress bars, and schools & campuses hierarchy.
  - `src/EduScope.Web/Views/Platform/Packages.cshtml`: SaaS packages tier cards, version history, limits, pricing, and Create Package modal.
  - `src/EduScope.Web/Views/Platform/Subscriptions.cshtml`: Subscriptions ledger, Assign Package modal, and Status Transition modal.
  - `src/EduScope.Web/Views/Shared/_Layout.cshtml`: Dynamic active organization branding, user initials, role badge, quick persona switcher, and sign-out button.
- **Automated Tests**:
  - `tests/EduScope.IntegrationTests/SecurityGateIntegrationTests.cs`: 4 automated tests verifying 401 on anonymous tasks, cross-tenant isolation, branch spoofing prevention, and owner multi-school access.
  - `tests/EduScope.IntegrationTests/Phase2SaaSTests.cs`: 3 automated tests verifying package version immutability, quota enforcement (403 Forbidden on exceeding limits), and safe archival soft-deleting without data loss.
  - Complete test suite: 51 tests (9 unit + 42 integration) 100% green.

---

## [Unreleased] - Phase 1B: MVC Frontend Routing, Navigation and Interaction Foundation (2026-11-17)

### Added
- **MVC Routing & Controller Architecture**:
  - `src/EduScope.Web/Controllers/`: Added 18 dedicated MVC controllers (`DashboardController`, `TasksController`, `CalendarController`, `AssessmentsController`, `TeacherFormsController`, `ObservationsController`, `AcademicController`, `StudentsController`, `StaffController`, `TemplatesController`, `AssignmentsController`, `ReviewsController`, `CorrectiveActionsController`, `ReportsController`, `AnalyticsController`, `NotificationsController`, `SettingsController`, `AuditController`, `PlatformController`).
  - `src/EduScope.Web/Controllers/HomeController.cs`: Configured root request redirect (`/` -> 302 Found -> `/dashboard`).
  - `src/EduScope.Web/Views/`: Extracted all 19 module views into dedicated Razor view templates under corresponding controller folders.
  - `src/EduScope.Web/Views/Shared/_Layout.cshtml`: Replaced static button-only navigation with semantic `<a href="/...">` links featuring dynamic active menu highlighting driven by `ViewBag.ActiveModule`.
  - `src/EduScope.Web/Views/Shared/NotFound.cshtml` & `AccessDenied.cshtml`: Created styled 404 and 403 error pages.
- **Task Details View (`/tasks/{id}`)**:
  - `src/EduScope.Contracts/Tasks/TaskContracts.cs`: Added shared contracts `TaskDto` and `TaskCriterionDto`.
  - `src/EduScope.Api/Controllers/v1/TasksController.cs`: Added `GET /api/v1/tasks` and `GET /api/v1/tasks/{id}` endpoints reading real task occurrences and criteria from SQL Server.
  - `src/EduScope.Web/Services/IEduScopeApiClient.cs` & `EduScopeApiClient.cs`: Implemented typed HTTP client service in Web consuming API endpoints with SSL bypass for local development.
  - `src/EduScope.Web/Views/Tasks/Details.cshtml`: Implemented comprehensive evaluation and inspection view with breadcrumbs, task metadata, assignment context card, criteria rubric tree (`C1`, `C2`, `C3`, `C7`), recorded responses, remarks, and Phase 5 badged submission controls.
  - `src/EduScope.Web/Views/Tasks/Index.cshtml`: Wired table rows with active `<a href="/tasks/@task.Code" class="btn sm primary">Open →</a>` links.
- **Client-Side Navigation & Honesty**:
  - `src/EduScope.Web/TypeScript/main.ts`: Updated navigation handler with `PAGE_ROUTES` mapping; un-intercepted real link navigation so browser Back/Forward, direct URL entry, bookmarks, and refresh operate naturally.
  - Badged all future creation and execution controls (`[Phase 4]`, `[Phase 5]`, `[Phase 6]`, `[Phase 7]`) with informative modals instead of misleading dummy success toasts.
  - Recompiled TypeScript bundle `bundle.iife.js` in 154ms.
- **Automated Test Coverage**:
  - `tests/EduScope.IntegrationTests/MvcRoutingIntegrationTests.cs`: Added 22 integration tests verifying root redirect, dashboard rendering, task list rendering, task details rendering, 404 handling, and all major module routes.
  - `tests/EduScope.IntegrationTests/TasksApiIntegrationTests.cs`: Added 3 integration tests verifying API tasks listing, task details by friendly code (`T-1001`), and 404 behavior.
  - All 43 automated tests passing (9 unit + 34 integration).
- **Documentation**:
  - `docs/FRONTEND_ROUTING.md`: Documented the complete MVC routing, controller, client service, and view catalog.

---

## [Unreleased] - Phase 0 & Phase 1 Inception (2026-11-17)

### Added
- **Phase 1 Validation & Visual Studio 2026 Startup Configuration**:
  - `EduScope.slnLaunch` & `EduScope.slnLaunch.user`: Configured shared multi-project startup profile `EduScope - API + Web` for Visual Studio 2026, starting `EduScope.Api` (Debug on port 7055, no browser) and `EduScope.Web` (Debug on port 7172, auto-open browser).
  - `docs/LOCAL_DEVELOPMENT.md`: Authored comprehensive local development guide for Visual Studio 2026 and CLI with database connection info, ports, dev credentials, and troubleshooting.
  - `src/EduScope.Web/Views/Shared/_Layout.cshtml`: Added live topbar API connectivity status badge (`#btn-api-status`).
  - `src/EduScope.Web/TypeScript/main.ts`: Implemented `checkSession()` latency/status reporter and `runApiSmokeTest()` 3-step interactive modal (Health check, Login token generation, Protected `/me` claims extraction).
  - `tests/EduScope.IntegrationTests/AuthApiIntegrationTests.cs`: Added `Login_WithSchoolPrincipal_AndAccessProtectedMeEndpoint_ReturnsUserProfile` integration test verifying authenticated claims and tenant resolution (total 14 automated tests).
  - `.gitignore`: Added standard Visual Studio, .NET, Node, and user file exclusions (`*.slnLaunch.user` ignored; `*.slnLaunch` tracked).

### Added
- **Phase 1 Frontend & Navigation Fix**:
  - `src/EduScope.Web/vite.config.ts`: Renamed bundle export library name from `EduScope` to `EduScopeBundle` to prevent Rollup IIFE return value from overwriting `window.EduScope` instance.
  - `src/EduScope.Web/TypeScript/main.ts`: Attached `EduScopeApp` singleton instance to `window.EduScope`, bound global navigation click listeners across sidebar, mobile overlay, and phone mode bottom navigation.
  - `src/EduScope.Web/TypeScript/api/apiClient.ts`: Added dynamic API base URL resolution (`getFullUrl`) pointing to `window.EDUSCOPE_API_BASE` (`https://localhost:7055`).
  - `src/EduScope.Web/Views/Shared/_Layout.cshtml`: Injected `IConfiguration` for `ApiSettings:BaseUrl`, added mobile sidebar overlay backdrop.
  - `src/EduScope.Web/Views/Home/Index.cshtml`: Scaffolded all 19 functional module views (`view-overview`, `view-tasks`, `view-calendar`, `view-assessments`, `view-teacherForms`, `view-observations`, `view-academic`, `view-students`, `view-directory`, `view-templates`, `view-assignments`, `view-reviews`, `view-actions`, `view-reports`, `view-insights`, `view-notifications`, `view-settings`, `view-audit`, `view-tenants`).
  - `src/EduScope.Web/wwwroot/css/site.css`: Added complete prototype component styles (`.callout`, `.tabs`, `.tab`, `.scopebox`, `.rubric-row`, `.pillbtn`, `.rating`, etc.).

### Added
- **Phase 0 — Repository Audit and Architecture Blueprint**:
  - `AGENTS.md`: Authoritative agent workflow, naming, reuse, and safety directives.
  - `docs/PRODUCT_VISION.md`: Executive summary and user personas.
  - `docs/REQUIREMENTS.md`: Detailed functional and non-functional requirements.
  - `docs/ROLE_PERMISSION_MATRIX.md`: Granular roles and permission catalog.
  - `docs/MODULE_CATALOG.md`: Complete specification of 24 functional modules.
  - `docs/ARCHITECTURE.md`: Clean Architecture modular monolith blueprint.
  - `docs/DATA_MODEL.md`: Entity relationship model and database schema design.
  - `docs/TENANCY_AND_SCOPE.md`: Multi-tenant isolation and 4-layer security design.
  - `docs/SAAS_PACKAGES_AND_SUBSCRIPTIONS.md`: Package versioning and quota rules.
  - `docs/ASSESSMENT_ENGINE.md`: Scoring modes, normalization, and rubric tree specification.
  - `docs/WORKFLOW_AND_RECURRENCE.md`: Task recurrence, working calendar, and review flow.
  - `docs/API_CONTRACTS.md`: REST API design, envelopes, and endpoint catalog.
  - `docs/FRONTEND_GUIDELINES.md`: TypeScript, Vite, and UI design system guidelines.
  - `docs/REPORTING.md`: Server-side document export and analytics specifications.
  - `docs/SECURITY_AND_PRIVACY.md`: Threat model, student data protection, and auditing.
  - `docs/TEST_STRATEGY.md`: Test pyramid, unit/integration testing standards.
  - `docs/DEPLOYMENT.md`: Windows VPS / IIS deployment guide.
  - `docs/DECISIONS.md`: Initial Architecture Decision Records (ADRs 001–005).
  - `TASKS.md`: Complete backlog spanning Phases 0 through 9 with acceptance criteria.
  - `IMPLEMENTATION_PLAN.md`: Phased milestone plan and module dependencies.
  - `PROGRESS.md`: Live tracking of progress, test verification, and next actions.
  - `README.md`: Project introduction, setup instructions, and quickstart guide.
