# EduScope — Implementation Progress Tracking (PROGRESS.md)

## Current Status Overview
- **Completed Phases**:
  - **Phase 0 — Repository Audit and Architecture Blueprint**
  - **Phase 1 — Runnable Solution Foundation**
  - **Phase 1B — MVC Frontend Routing, Navigation and Interaction Foundation**
  - **Phase 2 — Multi-Tenant SaaS, Packages, Subscriptions & Security Verification**
  - **Phase 2 Hotfix — Authentication, Role-Based Redirects, Dynamic Menus & Platform Authorization**
  - **Phase 3 — Academic Structure & Scope Management**
  - **Phase 4 — Dynamic Assessment Templates, Scoring Engine & Teacher Forms**
  - **Phase 4 Critical Hotfix — Template Editing, Hierarchy Reordering, Score Preview, Teacher Forms & Submission Workflow**
  - **Phase 4 Final Hotfix — Preview Scoring State, Duplicate Requests & Template Archiving**
  - **Phase 5 — Coordinator Task Assignments, Scheduling & Academic Assessment Execution**
  - **Phase 5 Compilation Hotfix — Duplicate API Client Methods & Nullable Identity Resolution**
  - **Phase 5 Integration Test Hotfix — Scenario05 Save Draft Preserves Numeric Zero & State Isolation**
  - **Phase 5 Manual Testing Failures Investigation & Hotfix — Occurrence Generation UI, CriterionId Persistence, Refresh State & Submission**
  - **Phase 5 Test 3 Critical Hotfix — Assessment Form Rendering, Hierarchy, Validation, and Save Draft (TSK-507)**
  - **Phase 5 Authorization, Independent Weekly Approval & Multi-User Verification (TSK-508)**
  - **Phase 5 Test 11 Critical — Student Batch Assessment Execution, Coordinator Reassignment & Roster Expansion (TSK-509)**
  - **Phase 5 Test 11 Critical Hotfix — Student Batch Review and Approval Workflow, Supervisory Actions & Review Queue (TSK-510)**
  - **Phase 5 Test 11 Critical Hotfix — Repeated Return/Resubmission Workflow, Preserved Ratings Display & Coordinator Re-editing (TSK-511)**
  - **Phase 5 Master Handoff — Phase 5 Officially Accepted & Handoff Authored (`docs/EDUSCOPE_MASTER_PROJECT_HANDOFF_PHASE_1_TO_5.md`)**
  - **Fresh Manual Testing Environment Preparation (`EduScopeDb_New` Clean Slate Option A, DatabaseSeeder concurrency lock, backup, connection update, and verification report `docs/EDUSCOPE_FRESH_MANUAL_TEST_DATABASE_PREPARATION_REPORT.md`)**
  - **Phase 5.5 — UX Simplification and Workflow Audit (`docs/EDUSCOPE_PHASE_5_5_UX_SIMPLIFICATION_AUDIT.md`)**
  - **Phase 5.5.1 — Simplified Navigation & Live Role-Based Dashboard (`docs/EDUSCOPE_PHASE_5_5_1_NAVIGATION_DASHBOARD_COMPLETION_REPORT.md`)**
  - **Phase 5.5.1 Manual Testing Hotfix — Role Authorization, Dashboard Routing, Quick Actions & Mobile Responsiveness (`docs/EDUSCOPE_PHASE_5_5_1_MANUAL_TESTING_HOTFIX_REPORT.md`)**
  - **Phase 5.5.1 HT-09 Global Mobile Responsiveness Hotfix (`docs/EDUSCOPE_PHASE_5_5_1_HT09_GLOBAL_MOBILE_HOTFIX_REPORT.md`) — Phase 5.5.1 Formally Accepted (HT-01 through HT-10 Passed on 24 November 2026)**
  - **Phase 5.5.2 — Simplified Principal Assignment Creation & Automatic Occurrence Generation (`docs/EDUSCOPE_PHASE_5_5_2_SIMPLIFIED_ASSIGNMENT_COMPLETION_REPORT.md`) — Formally Completed & Accepted**
  - **Phase 5.5.2 Manual Testing Findings Hotfix — Timezone Dates, Past-Date Guard, Occurrence Feedback, Due Preview & Mobile Dropdown (`docs/EDUSCOPE_PHASE_5_5_2_MANUAL_TESTING_HOTFIX_REPORT.md`) — Completed & Accepted**
  - **Phase 5.5.2 Final Acceptance Blocker Hotfix — One-Time Assignment Single Occurrence Guarantee, Deduplication & Feedback (`docs/EDUSCOPE_PHASE_5_5_2_FINAL_ONETIME_OCCURRENCE_VERIFICATION_REPORT.md`) — Formally Completed & Accepted**
  - **Pre-Phase 5.5.3 Safe SQL Server Integration Testing Infrastructure (`docs/EDUSCOPE_SAFE_INTEGRATION_TEST_INFRASTRUCTURE_REPORT.md`) — Completed & Verified on branch `chore/isolated-integration-test-infrastructure`**
  - **Phase 5.5.3 (TSK-519) — Coordinator Task Queue & Pedagogical Rubric Simplification (`docs/EDUSCOPE_PHASE_5_5_3_COORDINATOR_UX_COMPLETION_REPORT.md`) — Completed, Automated Tests Passed & Formally Accepted by Product Owner on December 3, 2026 (`main` commit `ca65ebd`)**
  - **Phase 5.5.4 (TSK-520) — Principal Review Drawer & One-Click Approval Workflow (`docs/EDUSCOPE_PHASE_5_5_4_PRINCIPAL_REVIEW_UX_COMPLETION_REPORT.md`) — Completed, Automated Tests Passed & Formally Accepted by Product Owner on December 3, 2026**
  - **Phase 5.5.5 (TSK-521) — Print Stylesheet & Clean Observation Sheets — Done — Formally Accepted by Product Owner (December 14, 2026); originally conditionally accepted & merged (`0456e171140122603585131fbaf2d796bce7b95d`) with refinements `PRINT-DEBT-01`..`PRINT-DEBT-04` now Accepted**
  - **Phase 6.1 (TSK-601) — Review & Multi-Tier Approval Workflow + Template Builder Correctness (`docs/EDUSCOPE_PHASE_6_1_MULTI_TIER_APPROVAL_COMPLETION_REPORT.md`, `docs/EDUSCOPE_TEMPLATE_BUILDER_CORRECTNESS_AND_REORDERING_REPORT.md`) — Done & Formally Accepted by Product Owner on December 5, 2026**
  - **Phase 6.2 (TSK-602) — Observation Release, Teacher Visibility, Acknowledgement & Feedback (`docs/EDUSCOPE_PHASE_6_2_OBSERVATION_RELEASE_TEACHER_FEEDBACK_COMPLETION_REPORT.md`) — Done & Formally Accepted by Product Owner on December 6, 2026**
  - **Phase 6.3 (TSK-603) — Corrective Actions Tracker (`docs/EDUSCOPE_PHASE_6_3_CORRECTIVE_ACTIONS_TRACKER_COMPLETION_REPORT.md`) — Done & Formally Accepted by Product Owner on December 8, 2026**
  - **Phase 7.1 (`TSK-701`) — Reporting Engine & Aggregations (`docs/EDUSCOPE_PHASE_7_1_REPORTING_ENGINE_COMPLETION_REPORT.md`, `docs/EDUSCOPE_TSK701_FINAL_VISUAL_ACCEPTANCE.md`) — Done & Formally Accepted by Product Owner on December 9, 2026**
  - **Phase 7.2 (`TSK-702`) — Server-side Document Export (DOCX, PDF, CSV) (`docs/EDUSCOPE_PHASE_7_2_DOCUMENT_EXPORT_COMPLETION_REPORT.md`, `docs/EDUSCOPE_PHASE_7_2_FINAL_EXPORT_ACCEPTANCE_AUDIT.md`, `docs/EDUSCOPE_TSK702_POST_IDM_PDF_DOWNLOAD_VERIFICATION.md`) — Done & Formally Accepted by Product Owner on December 10, 2026**
  - **Phase 7.3 (`TSK-703`) — Dashboards & Real-time Analytics (`docs/EDUSCOPE_PHASE_7_3_DASHBOARDS_ANALYTICS_COMPLETION_REPORT.md`, `docs/EDUSCOPE_PHASE_7_3_FINAL_DASHBOARD_ACCEPTANCE_AUDIT.md`) — Done & Formally Accepted by Product Owner on December 10, 2026**
  - **STAFF-DEBT-01 — Staff Management UI & Secure Account Lifecycle Completion (`docs/EDUSCOPE_STAFF_DEBT_01_MANAGEMENT_COMPLETION_REPORT.md`, `docs/EDUSCOPE_STAFF_DEBT_01_FINAL_ACCEPTANCE_AUDIT.md`, `docs/EDUSCOPE_STAFF_DEBT_01_SECURITY_REMEDIATION_REPORT.md`) — Done & Formally Accepted by Product Owner on December 11, 2026 (Security-Remediated Implementation Only)**
- **Next Active Milestone**: **Phase 9.2 (`TSK-902` — Done — Formally Accepted for Code Merge on December 16, 2026)**; `TSK-903` (Production Deployment Packaging) next (`NotStarted`) (`PRINT-DEBT-01..04` Accepted; `P73-PERF-01` Resolved — TSK-902; open/deferred items: `PRINT-COS-01`, `PRINT-COS-02`, `UX-DEBT-01`, `HIST-CA-01`, `P73-UX-01..05`, `TEACHER-FORMS-ENH-01`, `EVIDENCE-DEBT-02` live `clamd` Production gate, `EVIDENCE-DEBT-03..04`, `EVIDENCE-QA-01`, External SMTP provider verification: Deferred; Audit SIEM/WORM & automated retention purging: Deferred).
- **Overall Completion**: Phase 0–Phase 8 Complete (`TSK-801`–`TSK-804` Formally Accepted); `TSK-901` & `TSK-902` Code Accepted (Production Release Gates Open)
- **Last Updated**: 2026-12-16
- **Test Suite Status**: Latest (`TSK-902` **Done — Formally Accepted for Code Merge (December 16, 2026)** on `feature/phase-9-2-performance-optimization`): clean Debug & Release builds (`0 errors, 0 warnings`); **206/206 Unit Tests (100% Green)**; **two consecutive 349/349 SQL Server Integration Tests (100% Green)**; **16/16 canonicalized JSON parity (`main` vs `feature`) + controlled mismatch negative test**; **33/33 Browser QA checks (`1280px` & `320px`)**; `0` vulnerable NuGet packages; `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` remain strictly untouched. See `docs/EDUSCOPE_PHASE_9_2_PERFORMANCE_OPTIMIZATION_COMPLETION_REPORT.md`, `docs/EDUSCOPE_PHASE_9_2_PRE_ACCEPTANCE_PERFORMANCE_AUDIT.md`, and `docs/EDUSCOPE_PHASE_9_2_FINAL_PERFORMANCE_ACCEPTANCE_GATE.md`.

### TSK-901 Accepted Code — Production Release Gates Still Open
1. Provision and verify live ClamAV (`clamd`).
2. Prove clean-file acceptance and known harmless antivirus test-signature (`EICAR`) detection.
3. Verify scanner outage/timeout causes fail-closed behavior.
4. Confirm historical attachments are safely handled before schools rely on them.
5. Complete a fresh NuGet vulnerability advisory scan.
6. Configure a strong production JWT signing secret (`>= 32` chars, non-default).
7. Configure exact permitted CORS origins (`Cors:AllowedOrigins`).
8. Configure TLS, secure cookies, known reverse proxies, and forwarded headers.
9. Verify effective database-user permissions and storage-root permissions.
10. Verify Production demo authentication is disabled.
11. Confirm production-facing malware scanning cannot be disabled accidentally or bypassed through alternative file-serving routes.
- **Manual Acceptance Status**: Phase 5 officially accepted by user (T-100247). Phase 5.5.1 officially accepted on 24 November 2026 (HT-01 through HT-10 PASS). Phase 5.5.2 (TSK-516, TSK-517, TSK-518) formally accepted by Product Owner on 30 November 2026. Phase 5.5.3 (TSK-519) formally accepted on 3 December 2026 (`MT-553-01`–`MT-553-07`: ALL PASS). Phase 5.5.4 (TSK-520) formally accepted on 3 December 2026 (`MT-554-01`–`MT-554-09`: ALL PASS). Phase 6.1 (TSK-601) formally accepted on 5 December 2026. Phase 6.2 (TSK-602) formally accepted on 6 December 2026. Phase 6.3 (TSK-603) formally accepted on 8 December 2026. Phase 7.1 (TSK-701) formally accepted on 9 December 2026. Phase 7.2 (TSK-702) formally accepted on 10 December 2026. **Phase 7.3 (TSK-703) formally accepted by Product Owner on 10 December 2026** based on delegated automated SQL/API/browser verification (`130/130` Unit, `298/298` Integration, `38/38` browser, `53/53` independent audit checks) and independent review of all 12 supplied dashboard screenshots with ChatGPT (preserving pragmatic on-demand HTTP freshness and `HasStructuredSyllabusData = false`).

---

## Deferred Technical Debt & Future UX Backlog

| Item ID | Source Phase | Description | Proposed Solution | Target Milestone | Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **UX-DEBT-01** | Phase 5.5.2 | Mobile native `<select>` dropdown menu popup expands wider than the screen viewport on narrow devices (320px–375px) when template titles are long. Input box itself is constrained (`max-width: 100%`), but the operating system / browser popup extends horizontally. | Replace native `<select>` with a searchable modal selector or Select2 dropdown with input filtering and auto-truncation. | Future UX Polish / Select2 Enhancement | **Deferred (Explicit Product Owner Acceptance)** |
| **PRINT-DEBT-01..04** | Phase 5.5.5 | Student print identity/status accuracy, pagination fragmentation, professional PDF/print design, and full print validation matrix (`docs/EDUSCOPE_PRINT_DEBT_01_04_FINAL_RELEASE_SCOPE_SECURITY_CLOSURE.md`). | **Accepted** by Product Owner on Dec 14, 2026 (`148/148` Unit + `308/308` Integration + 5/5 release-policy + `MT-PRINT-01..10` automated parity + 9 PDFs). Manual testing: **Waived by Product Owner — covered by independent Codex automated acceptance**. | Print Refinement | **Accepted (Done)** |
| **PRINT-COS-01** | Phase 5.5.5 | Supervisor observation signatures sometimes occupy a separate page. | Nonblocking print polish. | Future Print Polish | **Deferred (Non-blocking)** |
| **PRINT-COS-02** | Phase 5.5.5 | Long N/A reason pagination can split across pages. | Nonblocking print polish. | Future Print Polish | **Deferred (Non-blocking)** |
| **STAFF-DEBT-01** | Phase 6.2 | **High Priority** — Staff Management UI (`/staff`) completion: edit user details, change Account Role with immediate `SecurityStamp` session revocation, activate/deactivate accounts with safety guards, Identity-backed password reset (`/auth/reset-password` + admin-assisted Identity reset; manual sharing until `TSK-801`, rate limiting tracked under `TSK-901`), `AuditLog` tracking, `BLOCKER-01` single-tenant Identity ownership & `PlatformAdmin` support-scope verification, and `GAP-02` `no-store`/`no-referrer` reset response headers. | Security-remediated implementation accepted (earlier vulnerable commit not accepted; `docs/EDUSCOPE_STAFF_DEBT_01_SECURITY_REMEDIATION_REPORT.md`). | Staff Management Completion | **Done — Formally Accepted by Product Owner** |
| **HIST-CA-01** | Phase 6.3 | Historical corrective-action data-review item: `P63-ACTION-06 — Student Notebook Follow-up` (`1A3D9FF6-3850-4C35-8C19-A14DECC25AEF`) in `EduScopeDb_New` is currently linked to `Adan Saeed`; intended student is not independently confirmed. | Manual Product Owner / administrator review only; do not automatically relink, delete, or modify. | Historical Data Review | **Open (Non-blocking for TSK-603)** |
| **P73-UX-01** | Phase 7.3 | **High UX** — Consolidate duplicate 6-card analytics and 4-card operational KPI strips on Principal/Coordinator `/dashboard`. | Reduce redundant cards, retain quick actions, clearly distinguish scheduled tasks vs individual assessments, and preserve `/dashboard` & 4-bucket `/tasks`. | Future Dashboard UX Polish | **Deferred (Non-blocking)** |
| **P73-UX-02** | Phase 7.3 | **High UX** — Replace developer terminology (`TaskOccurrences`, `AssessmentApprovalHistory`, `Grain`) in chart subtitles/legends. | Use educator-friendly labels (*Scheduled Tasks*, *Individual Assessments*, *Final Approvals Recorded*). | Future Dashboard UX Polish | **Deferred (Non-blocking)** |
| **P73-UX-03** | Phase 7.3 | **Medium UX** — Mobile filter height on `320px–390px` phones before reaching charts. | Keep period/session primary controls visible and collapse secondary filters under *"More Filters"*. | Future Mobile UX Polish | **Deferred (Non-blocking)** |
| **P73-UX-04** | Phase 7.3 | **Medium UX** — Singular/plural text polish (`1 assessments`, `5 task(s)`, `2 campus(es)`). | Count-aware singular/plural label formatting. | Future Dashboard UX Polish | **Deferred (Non-blocking)** |
| **P73-UX-05** | Phase 7.3 | **Medium UX** — Manual `/auth/login` defaults Coordinator to `/dashboard` while demo switcher lands on `/tasks`. | Align default landing via `LandingPageService` while preserving explicit `returnUrl`. | Future Auth/Nav UX Polish | **Deferred (Non-blocking)** |
| **P73-PERF-01** | Phase 7.3 | **Performance (`TSK-902`)** — Historical Phase 7.3 audit measured `60` bounded SQL commands per snapshot (`4669 ms` cold, `452–541 ms` warm on 1,500 occ / 3,000 inst). | Consolidated sequential aggregate queries in `TSK-902` (`62 → 31` SQL commands, `-50.0%`). Remaining: roster-placeholder `EXISTS`/`OUTER APPLY` cost at larger scale, ongoing index/write-amp monitoring, minor `RPT-02`/`04` variance. | Phase 9 (`TSK-902`) | **Resolved — TSK-902** |
| **TEACHER-FORMS-ENH-01** | Phase 4 / Backlog | **Dedicated Teacher Self-Reporting Forms & Review Workflow** (`Medium`; depends on `TSK-403`, `TSK-703`): Dedicated teacher self-reporting templates, multi-teacher assignment, draft/submit/evidence, supervisor review/return/resubmission, and compliance monitoring (self-reported coverage != verified attainment; structured curriculum/unit tracking out of scope). | Audit existing `TeacherForm`/`TeacherFormResponse`, `/teacher-forms`, `/templates`, and review/scope services first; reuse existing infrastructure. Preserve `TSK-403 = Done` and existing `/teacher-forms`. | Future Teacher Forms Enhancement — After Core Module Completion | **Deferred — Future Development** |

---

## Phase Execution Summary

### Phase 7.3: Dashboards & Real-time Analytics (`TSK-703` — `Done — Formally Accepted by Product Owner on December 10, 2026`)
- **Reports**: [EDUSCOPE_PHASE_7_3_DASHBOARDS_ANALYTICS_COMPLETION_REPORT.md](docs/EDUSCOPE_PHASE_7_3_DASHBOARDS_ANALYTICS_COMPLETION_REPORT.md), [EDUSCOPE_PHASE_7_3_FINAL_DASHBOARD_ACCEPTANCE_AUDIT.md](docs/EDUSCOPE_PHASE_7_3_FINAL_DASHBOARD_ACCEPTANCE_AUDIT.md)
- **Branch**: `feature/phase-7-3-dashboards-analytics` (from `main` @ `7edc55264e160f4d95f5a03b366e69dd852b7b99`; accepted for non-fast-forward merge into `main`)
- **Implemented**:
  - Contracts & Calculator: `src/EduScope.Contracts/Dashboard/DashboardAnalyticsContracts.cs`, `src/EduScope.Application/Common/Helpers/DashboardAnalyticsCalculator.cs`, `src/EduScope.Application/Interfaces/IDashboardService.cs`.
  - Backend SQL-backed Analytics: `src/EduScope.Infrastructure/Services/DashboardService.Analytics.cs` (partial `DashboardService`, reusing `ReportingService`, `ReportingScopeResolver`, `ReportingMetricsCalculator`, and `SchoolDateTimeHelper`, `AsNoTracking()`, `CachePolicy = "private, no-store"`, zero migrations).
  - API & Web Proxy: `GET /api/v1/dashboard/analytics` in `src/EduScope.Api/Controllers/v1/DashboardController.cs` (with `Cache-Control: private, no-store, no-cache, must-revalidate` and `Pragma: no-cache`), `EduScopeApiClient.GetDashboardAnalyticsAsync`, `AnalyticsController` (`/analytics`, `/insights`, `/analytics/data`), embedded `_AnalyticsDashboardPartial.cshtml` in `/dashboard` and `/platform/organization-dashboard`, plus `NavigationService` links.
  - Client Charts & Styles: Accessible inline SVG charts and interactive filter/refresh controller in `src/EduScope.Web/TypeScript/charts/dashboardAnalytics.ts` compiled via Vite (`wwwroot/dist/bundle.iife.js`) and responsive mobile CSS (`src/EduScope.Web/wwwroot/css/site.css`).
  - Also resolved the two minor historical TSK-702 documentation clarifications in `EDUSCOPE_PHASE_7_2_DOCUMENT_EXPORT_COMPLETION_REPORT.md` and `EDUSCOPE_PHASE_7_2_FINAL_EXPORT_ACCEPTANCE_AUDIT.md`.
- **Verification**: Debug & Release builds `0 errors, 0 warnings`; **130/130 Unit Tests**, **298/298 Integration Tests** (disposable `EduScope_IT_*` DBs, including multi-role security, TSK-701 metric reconciliation, live mutation freshness, and 1,500-occurrence / 3,000-instance scale test), **38/38** Puppeteer browser checks across roles and `320px–1280px` viewports; protected DBs verified intact.

### Phase 7.2: Server-side Document Export (TSK-702)
- **Status**: **Done — Formally Accepted by Product Owner on December 10, 2026**
- **Branch**: `feature/phase-7-2-document-export` (branched from `main` `94a8a78f57ecd1e863204be42ba64eb0893caf11`)
- **Deliverables**: `docs/EDUSCOPE_PHASE_7_2_DOCUMENT_EXPORT_COMPLETION_REPORT.md`, `docs/EDUSCOPE_PHASE_7_2_FINAL_EXPORT_ACCEPTANCE_AUDIT.md`, `docs/EDUSCOPE_TSK702_POST_IDM_PDF_DOWNLOAD_VERIFICATION.md`
- **Implemented Changes**:
  1. **Contracts, Helpers & Full-Dataset Reuse (`ReportExportContracts.cs`, `IReportExportService.cs`, `ReportExportHelper.cs`, `ReportingService.cs`)**: Reused all TSK-701 queries, KPIs, scope filters, and metrics without duplication; added bounded full-dataset export retrieval (`MaxExportRows = 10,000`) with deterministic tie-breaker ordering, safe filename sanitization, MIME type mapping, and CSV formula-injection neutralization.
  2. **DOCX, PDF & CSV Renderers (`ReportDocxRenderer.cs`, `ReportPdfRenderer.cs`, `ReportCsvRenderer.cs`, `SchoolBrandingResolver.cs`, `ReportExportService.cs`)**: Implemented all 18 report/format combinations (6 reports × 3 formats) using `DocumentFormat.OpenXml` 3.5.1 (native Word tables, `TableHeader` repeating headers, `CantSplit`, page X of Y), `PDFsharp-MigraDoc` 6.2.0 (MIT, A4 landscape, repeating headers, page numbers, clean typography), and UTF-8 BOM RFC 4180 CSV. Enforced `Reports.ExportDOCX`/`PDF`/`CSV` + role/scope/privacy rules (`SchoolAdmin` read-only by default, `Teacher` own released observations only, `PlatformAdmin` support-context gated) and `AuditLog` (`ReportExport.Generated` / `ReportExport.Denied`).
  3. **API, MVC Proxy & UI (`ReportsController.cs` API & Web, `EduScopeApiClient.cs`, `Views/Reports/Index.cshtml`, `site.css`)**: Added `/api/v1/reports/export/{docx,pdf,csv}` and `/reports/export` proxy with `Cache-Control: no-store, private` and `X-Content-Type-Options: nosniff`; added responsive **Export Report** dropdown using applied filters only.
- **Verification**: Clean Debug & Release builds (`0 warnings, 0 errors`), **121/121 Unit tests**, **283/283 Integration tests** (including 18-combination reconciliation, 65-row & 500-row scale benchmarks, OpenXML/PdfPig/CSV parsing, and role/audit/concurrency checks), and headless Chrome CDP verification (`320px–1280px`) + rendered PDF visual inspection. `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` remain untouched.

### Phase 7.1: Reporting Engine & Aggregations (TSK-701)
- **Status**: **Done — Formally Accepted by Product Owner on December 9, 2026**
- **Branch**: `feature/phase-7-1-reporting-engine` (branched from `main` `13f53c49036110e119f03597d2562d9a9ca0b5f8`)
- **Deliverable**: `docs/EDUSCOPE_PHASE_7_1_REPORTING_ENGINE_COMPLETION_REPORT.md`
- **Implemented Changes**:
  1. **Contracts & Metric Helpers (`ReportContracts.cs`, `ReportingMetricsCalculator.cs`, `IReportingService.cs`)**: Authoritative reporting DTOs and pure deterministic formulas for completion rates, weighted average approved scores (preserving `0.00%`, excluding All-N/A `null`), school-local timezone inclusive UTC date-range boundaries, and overdue checks.
  2. **Query-Based Reporting Engine (`ReportingScopeResolver.cs`, `ReportingService.cs`, `/api/v1/reports/*`)**: Implemented 6 live SQL-aggregated reports (`RPT-701-01` School Assessment Summary, `RPT-701-02` Coordinator Work Summary, `RPT-701-03` Teacher Observation Summary, `RPT-701-04` Student Assessment Summary, `RPT-701-05` Corrective Actions Summary, `RPT-701-06` Organization / Multi-School Comparison) plus `/api/v1/reports/metadata`, zero schema changes, strict tenant/school/branch/`UserScopeGrant`/release-privacy isolation, and no placeholder or join double-counting.
  3. **Simple MVC UI (`/reports`, `ReportsController.cs`, `Index.cshtml`, partials, `EduScopeApiClient.cs`, `TasksController.cs`, `NavigationService.cs`)**: Plain-language report tabs, report-specific filters, quick date presets, active scope/period/date-basis header, KPI cards, paged tables with authorized drill-downs, zero fake export buttons, and full mobile responsiveness (`320px–1280px`).
- **Verification**: Clean Debug & Release builds (`0 warnings, 0 errors`), **76/76 Unit tests**, **274/274 Integration tests** (including scale benchmark over 1,500 `TaskOccurrence`s / 3,000 `AssessmentInstance`s: `413ms` comparison / `411ms` summary), and **11/11 headless Chrome Puppeteer browser checks** passing across `320px–1280px`. `EduScopeDb` and `EduScopeDb_New` remain untouched (`20261206170811_Phase63CorrectiveActionsTracker`).

### Phase 6.3: Corrective Actions Tracker (TSK-603)
- **Status**: **Done — Formally Accepted by Product Owner on December 8, 2026**
- **Branch**: `feature/phase-6-3-corrective-actions-tracker` (branched from `main` `5985a40434efb377c263049b1d34c0489697cdfe`)
- **Deliverable**: `docs/EDUSCOPE_PHASE_6_3_CORRECTIVE_ACTIONS_TRACKER_COMPLETION_REPORT.md`
- **Implemented Changes**:
  1. **Domain & Migration**: Extended `CorrectiveAction` (`AssessmentInstanceId`, `CriterionId`, `ExpectedOutcome`, `SubmittedForVerificationAtUtc`, `VerifiedAtUtc`, `VerifiedByUserId`, `VerifiedByName`, `ClosureRemarks`, `LastReturnReason`, `WasClosedLate`, `RowVersion`), `ActionStatus` (`ReturnedForWork`, `Cancelled`), `CorrectiveActionUpdateType` (including `SupervisorComment = 10`), append-only `CorrectiveActionUpdate` and `CorrectiveActionHistory`, and EF Core migration `20261206170811_Phase63CorrectiveActionsTracker` + idempotent SQL script `docs/migrations/20261206170811_Phase63CorrectiveActionsTracker_Idempotent.sql` (applied to `ANJUM-MAC / EduScopeDb_New` following verified backup `EduScopeDb_New_PrePhase63_20261206_224951.bak`).
  2. **Service, REST API & Evidence Security**: Implemented `ICorrectiveActionService` / `CorrectiveActionService` with deterministic state transitions, school-local timezone due date & overdue calculation, concurrency checks, `AuditLog` entries, teacher observation release privacy isolation, student assessment linkage, `/api/v1/corrective-actions/*` endpoints, and action-scoped evidence download (`/api/v1/corrective-actions/{id}/evidence/{fileId}`).
  3. **MVC UI & Acceptance Hotfix (`P63-01`–`P63-05`)**: Built live `/corrective-actions` board & `/corrective-actions/{id}` timeline view, locked submitted work in `UnderReview` (`409 Conflict`), separated `SupervisorComment` / `Review Comment` from assignee progress, blocked self-assigned supervisor management & post-reassignment self-verification, fixed dynamic student batch `AssessmentInstanceId` linking in `switchStudent`, and standardized deduplicated `Daily Operations` navigation.
- **Automated Verification**: Debug & Release builds clean (`0 warnings, 0 errors`), `70/70` Unit tests, `260/260` Integration tests, and `14/14` initial + `7/7` hotfix headless Chrome CDP browser checks passing on disposable `EduScope_IT_*` databases.
- **Product Owner Manual Acceptance**: `HT-63-01` through `HT-63-08` ALL PASS (December 8, 2026), alongside earlier Phase 6.3 end-to-end workflow, privacy, scope, validation, deadline, and responsive UI verification.
- **Historical Data-Review Item (`HIST-CA-01`)**: `P63-ACTION-06 — Student Notebook Follow-up` (`1A3D9FF6-3850-4C35-8C19-A14DECC25AEF`) in `EduScopeDb_New` remains linked to `Adan Saeed` (intended student not independently confirmed); preserved untouched as a non-blocking historical review item.

### Phase 6.2: Observation Release, Teacher Visibility, Acknowledgement & Feedback (TSK-602)
- **Status**: **Done — Formally Accepted by Product Owner on December 6, 2026**
- **Branch**: `feature/phase-6-2-observation-release-feedback` (branched from `main` `579a5c97c099f7f19143de5726fbd709b298170b`)
- **Deliverable**: `docs/EDUSCOPE_PHASE_6_2_OBSERVATION_RELEASE_TEACHER_FEEDBACK_COMPLETION_REPORT.md`
- **Implemented Changes**:
  1. **School-Level Release Policy**: Added `ObservationReleaseMode` (`AutoOnApproval` default, `ManualRelease` optional) on `School`, `PUT /api/v1/schools/{id}/release-policy`, and `/settings` policy selector.
  2. **Release & Acknowledgement Persistence**: Added `IsReleased`, `ReleasedAtUtc`, `ReleasedByUserId`, `ReleasePolicySnapshot`, `AcknowledgedAtUtc`, `AcknowledgedByUserId`, and `TeacherReflectionNotes` (max 2000 chars) on `AssessmentInstance` with composite index and EF Core migration `20261205085216_Phase62ObservationReleaseAndFeedback` + idempotent SQL script.
  3. **Historical Compatibility**: Deterministic SQL upgrade rule sets `IsReleased = 1` for pre-Phase-6.2 `Approved` (`Status = 4`) `Teacher` (`TargetType = 1`) observations without fabricating `ReleasedAtUtc` or `ReleasedByUserId`, while leaving unapproved and student records unreleased.
  4. **Service, Auto-Release & Security**: Implemented `IObservationService` / `ObservationService`, integrated auto-release at final approval in `AssessmentReviewService` (respecting `TwoTier` Tier 2 finalization), hardened `AssessmentExecutionService` teacher queries, enforced idempotent/immutable release & acknowledgement with concurrency handling and `AuditLog` entries.
  5. **REST API & MVC UI**: Added `ObservationsController` (`/api/v1/observations/*`) and replaced the placeholder `/observations` screen with Teacher **My Observations** (`All Observations`, `New Feedback`, `Awaiting Acknowledgement`, `Acknowledged`), `/observations/{id}` feedback & **Acknowledge Observation** + **My Reflection (Optional)** reusing `_TaskCriterionItem.cshtml`, and Supervisor **Awaiting Release** / **Release to Teacher** queue.
- **Database Safety**: Migration `20261205085216_Phase62ObservationReleaseAndFeedback` was applied cleanly to `ANJUM-MAC / EduScopeDb_New` under explicit Product Owner authorization after taking verified backup `EduScopeDb_New_PrePhase62_20261205_154727.bak` (16 historical approved teacher observations marked `IsReleased = 1` with `NULL` release timestamps/actors). `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` remain `ONLINE` and strictly untouched by automated tests.

### Phase 6.1: Review & Multi-Tier Approval Workflow (TSK-601)
- **Status**: **Done — Formally Accepted by Product Owner on December 5, 2026**
- **Branch**: `feature/phase-6-1-multi-tier-approval` (branched from `main` `0456e171140122603585131fbaf2d796bce7b95d`)
- **Deliverable**: `docs/EDUSCOPE_PHASE_6_1_MULTI_TIER_APPROVAL_COMPLETION_REPORT.md`
- **Implemented Changes**:
  1. **School-Level Approval Policy**: Added `ApprovalMode` (`SingleTier` default, `TwoTier` optional) on `School`, `PUT /api/v1/schools/{id}/approval-policy`, and `/settings` policy selector.
  2. **Policy Snapshot & Tier Tracking**: Added `ApprovalPolicySnapshot`, `RequiredApprovalTiers`, and `CurrentApprovalTier` on `AssessmentInstance`, captured on initial submission and preserved across return/resubmission cycles (restarting at Tier 1 on resubmission).
  3. **Append-Only Approval History**: Added `AssessmentApprovalHistory` entity (`AssessmentApprovalHistories` table) and surfaced chronological history in `ReviewDetailDto` and the `/reviews` Review Drawer.
  4. **Tier-Aware Queue & Security**: `SeniorCoordinator`/`HOD` act on Tier 1 (advances to `UnderReview` Tier 2 without finalizing); `Principal`/`AcademicHead` act on Tier 2 (`Approved`). Enforced tier-skipping prevention, duplicate-decision/concurrency protection, No Self-Approval/No Self-Return, and independent per-student batch progression.
- **Database Safety**: Migration `20261203190722_Phase6MultiTierApproval` was applied cleanly to `ANJUM-MAC / EduScopeDb_New` under explicit Product Owner authorization with verified backup `EduScopeDb_New_PrePhase61_20261204_010854.bak`; `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` remain strictly untouched by automated tests (which run exclusively on disposable `EduScope_IT_*` databases).

### Phase 5.5.4: Principal Review Drawer & One-Click Approval Workflow (TSK-520)
- **Status**: **Done — Formally Accepted by Product Owner on December 3, 2026 & Merged into `main` (`9b4348f6a18241daf3f38da33f0748086668e313`)**
- **Branch**: `feature/phase-5-5-4-principal-review-ux` (branched from `main` commit `ca65ebd`)
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_4_PRINCIPAL_REVIEW_UX_COMPLETION_REPORT.md`
- **Implemented Changes**:
  1. **Lightweight Review Queue (`/reviews`)**: Summary-only `PendingReviewDto` queue (`Submitted` / `UnderReview` only, excluding `Draft`, `Returned`, and `Approved`), Student/Teacher KPI breakdown cards, search/filter tabs, and **Review Assessment →** CTA per row.
  2. **Slide-Over Principal Review Drawer**: Lazy-loaded `ReviewDetailDto` (`GET /api/v1/assessment-reviews/{id}`, `GET /reviews/{id}/details`) rendered read-only in a `580px` desktop slide-over drawer (near-full-screen panel on mobile) with rating pills, Yes/No badges (`No` / `0`), numeric zero marks, remarks, N/A reasons, attachments, prior return notes, full accessibility (`role="dialog"`, Escape, focus trap, background `inert`, focus restore), and `AbortController` + request-ID stale-response guard.
  3. **One-Click Approval & Mandatory-Reason Return**: Inline confirmation approve flow with optional remarks, inline mandatory return reason flow with client + server validation, duplicate-submit locking, independent single-student batch state preservation, and dynamic row/count updates.
  4. **Full-Page & Security Compatibility**: Preserved `/tasks/{id}?instanceId={instanceId}` link & actions, consolidated supervisory guards (`EnsureSupervisoryAuthority`), and enforced Coordinator/Teacher `403`, cross-tenant/cross-branch isolation, and No Self-Approval / No Self-Return rules.
- **Verification Evidence**:
  - **Builds & Automated Tests**: Release build clean (`0 warnings, 0 errors`); **51/51 Unit + 184/184 Integration = 235/235 Passed**.
  - **Styled Browser Verification**: Puppeteer Chrome checks passed across `320px`, `375px`, `390px`, `768px`, and `1280px` with zero horizontal overflow, zero table clipping, zero button overlap, rapid switch stale guard verified, and live approve/return verified.
  - **Databases Preserved**: `EduScopeDb` and `EduScopeDb_New` strictly untouched.

---

### Phase 5.5.3: Coordinator Task Queue & Pedagogical Rubric Simplification (TSK-519)
- **Status**: **Completed, Automated Tests Passed & Formally Accepted by Product Owner (December 3, 2026)**
- **Branch & Accepted Code Commit**: `feature/phase-5-5-3-coordinator-ux` (`3003527fbb258fc50bcf2b8e32ca997d2520da92`)
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_3_COORDINATOR_UX_COMPLETION_REPORT.md`
- **Product Owner Manual Acceptance Results (All 7 PASS)**:
  - `MT-553-01` (Four Operational Buckets): **PASS**
  - `MT-553-02` (`Submitted — Awaiting Review` vs `Approved` Distinction): **PASS**
  - `MT-553-03` (Clean Pedagogical Rubric): **PASS**
  - `MT-553-04` (Single Sticky Save Draft / Submit Bar): **PASS**
  - `MT-553-05` (Per-Student Batch Isolation): **PASS**
  - `MT-553-06` (Principal Return & Action Needed): **PASS**
  - `MT-553-07` (Mobile Viewport & Bottom Nav Clearance): **PASS**
- **Implemented Changes**:
  1. **Four-Bucket Coordinator Queue (`/tasks`)**: Reorganized `/tasks` into `To Do`, `In Progress`, `Action Needed`, and `Completed` tabs + 4 KPI summary cards while preserving legacy deep-link query filters (`today`, `upcoming`, `overdue`, `pending`, `inprogress`, `returned`, `submitted`, `approved`, `all`).
  2. **Status, Batch & Return Clarity**: Separated `Submitted — Awaiting Review` from finalized `Approved` assessments inside `Completed`, added `X of Y students completed` progress bars for per-student batch tasks, and surfaced Principal return notes inline on returned task cards.
  3. **Pedagogical Rubric Simplification (`/tasks/{id}`)**: Removed developer/technical metadata (`Heading / Group`, criterion codes, `Type:`, `Mode:`, `Weight:`) from `_TaskCriterionItem.cshtml`, implemented touch-friendly Rating (`1 ★..5 ★`) and `Yes/No` pills, and preserved guidance, bounds, hierarchy indentation, N/A reason validation, and file attachments.
  4. **Sticky Action Bar & Mobile Clearance**: Consolidated duplicate header Save/Submit buttons into a single `#sticky-assessment-bar`, replaced `overflow-x: hidden` with `overflow-x: clip` on `html, body` in `site.css`, and adjusted mobile bottom offset (`bottom: 74px`) to clear `.bottom-nav`.
  5. **Batch Student Isolation & Double-Submit Guard**: Fixed `switchStudent` DOM cleanup to avoid leaking notes, N/A states, attachments, or ratings when switching to another student, while keeping unsaved in-memory draft entries intact.
- **Verification Evidence**:
  - **Debug & Release Builds**: Clean (`0 warnings, 0 errors`).
  - **Automated Tests**: `51/51 Unit` + `178/178 Integration` (`41s`, including 5 new Phase 5.5.3 tests) = **229/229 Passed**.
  - **Styled Browser Verification**: Puppeteer Chrome checks passed across `320px`, `375px`, `390px`, `768px`, and `1280px` (`cssLoaded=true`, zero horizontal overflow, `overlapBottomNav=false`) against isolated disposable DB.
  - **Databases Preserved**: `EduScopeDb` and `EduScopeDb_New` verified strictly untouched.

---

### Phase 5.5.2 Final Acceptance Blocker Hotfix: One-Time Single Occurrence Guarantee (TSK-518)
- **Status**: **Completed, Verified & Formally Accepted**
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_2_FINAL_ONETIME_OCCURRENCE_VERIFICATION_REPORT.md`
- **Product Owner Acceptance Date**: November 30, 2026
- **Implemented Fixes**:
  1. **SQL Server Ground-Truth Verification (`EduScopeDb_New`)**: Queried target assignment `New Surprise one-tiime observation of hina` (`4A0F1E80-1FFA-449B-9242-E6394BEBCC83`). Confirmed SQL Server contained strictly **1 TaskOccurrence** (`CC2F1C66-30D7-4879-BDB5-C57BE6671F7A`) and **1 AssessmentInstance** (`53ACAC70-AA7D-475F-97E3-99864B9BE1FB`). No duplicate records or database corruption existed.
  2. **In-Memory Collection Double-Count Resolution**: In `AssignmentPlanService.CreateAssignmentPlanAsync`, EF Core relationship fixup automatically added the new occurrence to `plan.Occurrences`. Immediately after, `plan.Occurrences.Add(occ)` was explicitly invoked, causing `plan.Occurrences.Count` to become 2. Added deduplication guard `!plan.Occurrences.Any(o => o.Id == occ.Id)` before adding.
  3. **DTO Mapping Count Deduplication**: In `AssignmentPlanService.MapToDtoAsync`, applied `.Select(o => o.Id).Distinct().Count()` for both total and completed occurrences to defend against any duplicate references in memory.
  4. **Feedback Message Harmonization**:
     - Creation banner in `AssignmentsController.cs`: `Assignment created successfully. 1 assessment scheduled for [assignee] on [date].` (or `{occCount} assessments scheduled for [assignee] starting on [date].` for multi-target batch).
     - Single-plan generation in `AssignmentPlanService.GenerateDueOccurrencesAsync`: `This One-Time assignment is already scheduled for [date]. No additional assessments were created.`
  5. **Double-Click Prevention**: Added submit listener in `Index.cshtml` immediately disabling `#btn-create-assign` and displaying `<span>⏳ Creating &amp; Scheduling...</span>` on form submission; reset state when opening modal.
  6. **Deferred Mobile Dropdown Limitation**: Documented OS-native `<select>` popup horizontal overflow for long rubric names on small mobile screens; deferred to a future Select2 / custom searchable selector update without installing Select2 now.
- **Verification Evidence**:
  - `Phase552SimplifiedAssignmentIntegrationTests.cs`: 10/10 scenarios passed (100% Green), including `Scenario10_OneTimeAssignment_CreatesExactSingleTaskOccurrence_AndSingleAssessmentInstance`.
  - Total Unit Tests: 51/51 passed (100% Green).
  - Debug and Release builds clean (0 errors, 0 warnings).
  - Live headless Chrome Puppeteer verification: created One-Time assignment, confirmed creation callout text, confirmed table row displays `1 occurrence(s)`, confirmed single-plan `⚡ Generate` callout text, and verified SQL Server count of 1 occurrence and 1 instance. Screenshots captured: `onetime_assignment_success_alert.png` and `onetime_assignment_generate_feedback.png`.
  - Both databases (`EduScopeDb` and `EduScopeDb_New`) preserved intact with zero data loss.

---

### Phase 5.5.2 Hotfix: Manual Testing Findings Resolution (TSK-517)
- **Status**: **Completed & Verified**
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_2_MANUAL_TESTING_HOTFIX_REPORT.md`
- **Implemented Fixes**:
  1. **Issue 1 (Scheduled Date Defaults to Yesterday)**: Introduced `SchoolDateTimeHelper` resolving `Pakistan Standard Time` (UTC+5), defaulting server and client forms to school local date `2026-11-29`, eliminating early-morning date slip.
  2. **Issue 2 (Past-Dated Assignments)**: Enforced strict validation preventing ordinary Principals from creating past-dated assignments (`StartDate < SchoolLocalDate`) on client (`min` attribute + submit guard) and server (`InvalidOperationException` -> 400 Bad Request). Enforced `EndDate >= StartDate`.
  3. **Issue 3 (Misleading Generate Occurrences Feedback)**: Enhanced `AssignmentPlanService.GenerateDueOccurrencesAsync` and `AssignmentsController.GenerateDue` to accurately report one-time assignments already generated, existing up-to-date recurring tasks, and newly created tasks.
  4. **Issue 4 (Due Days Offset Clarification & Live Preview)**: Clarified that due dates offset by working days (skipping weekends & school holidays). Updated UI label to "Due After (Working Days)" with explanatory subtitle and live badge preview: `Scheduled: Dec 1, 2026 · Due: Dec 3, 2026 (2 working days)`.
  5. **Issue 5 (Mobile Template Dropdown Overflow & Template Grouping)**: Resolved select element overflow on 320px viewports with `optgroup` separation between standard assessment rubrics and development/testing rubrics, and added responsive container wrapping.
  6. **Issue 6 (Approved Assessment Still Appears in Dashboard Due Count)**: Corrected `DashboardService` and `AssessmentExecutionService` queries so that approved, cancelled, and under-review tasks are excluded from Coordinator `dueTodayCount` and `activeTasks`, and excluded from Principal `overdueTasksCount`.
- **Verification Evidence**:
  - `Phase552HotfixUnitTests.cs`: 5/5 passed (time zone resolution, fallback, local today, Tuesday+2 and Friday+2 working days calculation).
  - Total Unit Tests: 51/51 passed (100% green).
  - `Phase552SimplifiedAssignmentIntegrationTests.cs`: 9/9 passed (100% green) including past-date rejection (400), end-date validation (400), occurrence feedback reporting, and dashboard active task exclusion.
  - Headless Chrome Puppeteer verification across 7 viewports (320px, 360px, 375px, 390px, 430px, 768px, 1280px): zero horizontal overflow, modal width 304px on 320px viewport, screenshots captured.
  - Databases `EduScopeDb` and `EduScopeDb_New` preserved intact.

---

### Phase 5.5.2: Simplified Principal Assignment Creation & Automatic Occurrence Generation (TSK-516)
- **Status**: **Completed & Formally Accepted (30 November 2026)**
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_2_SIMPLIFIED_ASSIGNMENT_COMPLETION_REPORT.md`
- **Implemented Capabilities**:
  1. **5-Field Primary Assignment Workflow**: Streamlined the 15-field assignment modal into 5 clean primary fields: (1) Assessment Form dropdown with user-friendly names/categories; (2) Dynamic Target Selection container; (3) Assigned Coordinator dropdown; (4) Date & Frequency defaulted to One-Time with single date picker; (5) Optional Instructions.
  2. **Dynamic Target Switching**: Automatically detects whether chosen template is for Teacher observation vs Student assessment. Toggles target container cleanly, automatically setting Execution Mode to `PerStudent` for student templates and stripping inactive input names to prevent stale data binding.
  3. **Automatic Titling Engine**: Implemented live auto-titling formula `{TemplateName} — {TargetDisplayName}` (e.g. `Classroom Observation — Ayesha Malik` or `Student Notebook Inspection — Grade 8-A English`). Added custom title tracking (`data-customized`) so user overrides are strictly preserved.
  4. **Collapsed Advanced Options Drawer**: Moved Title Override, Priority, Execution Mode, Due Days Offset (default 2), and Working Days Only (default true) into a `<details>` collapsible section.
  5. **Backend Automatic Occurrence Generation**: Creation of assignment plans immediately generates the evaluation occurrence for `plan.StartDate`, clears `NextOccurrenceDate` for OneTime assignments (preventing duplicate batch triggers), advances `NextOccurrenceDate` for recurring frequencies, and accurately retrieves ground-truth occurrence counts for DTO responses and feedback messages.
  6. **Enhanced Controller Feedback**: Updated `AssignmentsController.Create` to report exact occurrences scheduled for the coordinator in success alerts.
- **Verification Evidence**:
  - `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - Unit Tests: **46 Passed, 0 Failed, 0 Skipped** (+2 new recurrence tests).
  - Integration Tests: **137 Passed, 0 Failed, 0 Skipped** (+5 new integration tests).
  - Total automated tests: **183 Passed (100% Green)**.
  - Multi-viewport browser automation (`verify_modal_ui.js`): All 5 viewports (320px, 375px, 390px, 768px, 1280px) verified with **0 horizontal overflow**.
  - Database Integrity: `EduScopeDb_New` and `EduScopeDb` preserved with zero modifications.

### Phase 5.5.1 HT-09 Global Mobile Responsiveness Hotfix (TSK-515)
- **Status**: **Completed & Formally Accepted (24 November 2026)**
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_1_HT09_GLOBAL_MOBILE_HOTFIX_REPORT.md`
- **Implemented Capabilities**:
  1. **Root-Cause Architectural Fix for Left Clipping**: Replaced `margin: auto` with `margin: 0; width: 100%;` on `.content` across all mobile media queries (`max-width: 850px`), eliminating negative X translation where wide children were pushed off the left screen edge. Added `html, body { width: 100%; max-width: 100%; overflow-x: hidden; }` and `.app, .main { width: 100%; max-width: 100%; min-width: 0; }`.
  2. **Table Container Wrapping & Responsive Tables**: Wrapped all raw tables across `Organizations.cshtml`, `Subscriptions.cshtml`, `OrganizationDetail.cshtml`, and `Platform/Index.cshtml` in `<div class="table-wrap">` with `-webkit-overflow-scrolling: touch`. Unified `.data-table` and `.tbl` with `min-width: 630px` and clean border formatting.
  3. **Header Stacking & Responsive Grids**: Converted un-wrapped inline flex headers (`module-header`) to responsive `.page-head` stacking vertically on mobile. Added `.package-grid` (`minmax(min(280px, 100%), 1fr)`) and `.platform-grid`.
  4. **Topbar Compacting**: Overhauled topbar styles at 1024px, 850px, 600px, and 360px. Hidden `#btn-phone-toggle` on tablets/laptops <= 1024px; condensed API status to pulse dot; truncated `.top-school` and `.role-select` with ellipsis; hidden notification count badge on ultra-narrow screens (<360px).
  5. **Reviews & Task Search Bar Responsiveness**: Replaced fixed 300px width with `style="width: 100%; max-width: 300px;"` and added `flex-wrap: wrap;` on search wrappers.
  6. **Zero Database Impact**: Both `EduScopeDb` and `EduScopeDb_New` remain untouched.
- **Verification Evidence**:
  - `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - Unit Tests: **44 Passed, 0 Failed, 0 Skipped**.
  - Integration Tests: **132 Passed, 0 Failed, 0 Skipped**.
  - Total automated tests: **176 Passed (100% Green)**.
  - Multi-viewport browser automation: **208 of 208 assertions Passed (100%)** across 8 viewports (320px, 360px, 375px, 390px, 430px, 768px, 1024px, 1280px) and 8 primary screens.
  - 40 screenshots captured and archived.

### Phase 5.5.1 Manual Testing Hotfix: Role Authorization, Dashboard Routing, Quick Actions & Mobile Responsiveness (TSK-514)
- **Status**: **Completed & Fully Verified**
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_1_MANUAL_TESTING_HOTFIX_REPORT.md`
- **Implemented Capabilities**:
  1. **Defense-in-Depth Teacher Authorization**: Enforced role authorization across Web controllers (`AssignmentsController`, `ReviewsController`, `AssessmentsController`), API controllers (`AssessmentAssignmentsController`, `AssessmentReviewsController`), and domain services (`AssignmentPlanService`, `AssessmentExecutionService`). Teacher Ayesha receives 403 Forbidden on assignment and review endpoints; `/assessments` redirects teachers to `/observations`; API filters observation list to strictly approved records where she is the designated target.
  2. **Coordinator Navigation & Work Allocation**: Added "Dashboard" (`/dashboard`) to Coordinator sidebar under `My Evaluations` and to mobile bottom navigation. Hid "Work Allocation" button on `/tasks` from non-management roles.
  3. **Role Dashboard Routing & Landing Pages**: Wired `ILandingPageService` into `HomeController.Index` to route authenticated users to their role landing page (`PlatformAdmin` -> `/platform`, `Owner` -> `/organization/dashboard`, `Principal` -> `/dashboard`, `Teacher` -> `/teacher-forms`, `Coordinator` -> `/tasks`). Added guards to `DashboardController.Index` preventing platform admin, owner, and teachers from accessing uncontextualized school dashboards.
  4. **Clickable Dashboard Cards & Relabeled Metric**: Relabeled third metric card to "Submitted for Review" (subtitle: "Awaiting supervisory sign-off") matching `SubmittedTasksCount` and eliminating confusion with total assignment plans. Wrapped all 4 KPI cards in clickable links to their filtered queues. Built `.quick-action-card` components with icons, titles, descriptions, hover elevation, and focus-visible rings.
  5. **Mobile Responsiveness Overhaul**: Added CSS media queries for 1024px, 850px, and 600px. `.cols4` collapses to 2 columns on tablet and 1 column on mobile (eliminating 70px crushing); `.layout2` collapses to 1 column; `.page-head` stacks vertically; `#btn-phone-toggle` hidden on physical mobile devices; status and role controls condensed; 44px minimum touch targets preserved.
  6. **Zero Database Schema Changes**: Both `EduScopeDb` and `EduScopeDb_New` remain protected.
- **Verification Evidence**:
  - `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - Unit Tests: **44 Passed, 0 Failed, 0 Skipped**.
  - Integration Tests: **132 Passed, 0 Failed, 0 Skipped** (including Scenarios 05, 06, 07 verifying teacher denial and observation scoping).
  - Total automated tests: **176 Passed (44 Unit + 132 Integration, 100% Green)**.

### Phase 5.5.1: Simplified Navigation & Live Role-Based Dashboard (TSK-513)
- **Status**: **Completed & Fully Verified**
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_1_NAVIGATION_DASHBOARD_COMPLETION_REPORT.md`
- **Implemented Capabilities**:
  1. **Role-Based Navigation Simplification**: Streamlined sidebar into prominent *Daily Operations* (Dashboard, Assign Assessments, Pending Reviews, Reports, My Tasks, Planner) and an accessible collapsible *Administration & Setup* drawer (Academic, Students, Staff, Templates, Teacher Forms, Corrective Actions, Settings, Audit).
  2. **Live Database-Driven Dashboard**: Replaced all static placeholder numbers and mock activity with live database queries via versioned REST endpoint `GET /api/v1/dashboard/summary` and `IDashboardService`.
  3. **Role-Tailored Metrics & Anti-Double-Counting**:
     - *Principal*: Pending Reviews, Overdue Assessments, Assigned Assessments, Approved Assessments, and Recent Activity.
     - *Coordinator*: Requires Action, Due Today, Returned for Revision, Completed / Submitted, and real assigned active tasks.
     - Batch student assessments inspect parent `TaskOccurrence` to ensure student rosters are never double-counted.
     - Clean empty states when counts are zero.
  4. **Clean Architecture Preserved**: Zero EF Core queries in MVC Web. Web calls `IEduScopeApiClient.GetDashboardSummaryAsync()`, which calls `/api/v1/dashboard/summary`.
  5. **Zero Database Schema Changes**: Both `EduScopeDb` and `EduScopeDb_New` remain protected.
- **Verification Evidence**:
  - `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - Added new integration regression test file `Phase551DashboardIntegrationTests.cs` (4 passing tests).
  - Complete automated test suite: **173 passed, 0 failed, 0 skipped (44 Unit + 129 Integration, 100% Green)**.

---

## Phase Execution Summary

### Phase 5.5: UX Simplification and Workflow Audit (TSK-512)
- **Status**: **Completed & Fully Documented**
- **Deliverable**: `docs/EDUSCOPE_PHASE_5_5_UX_SIMPLIFICATION_AUDIT.md`
- **Scope & Findings**:
  1. **Three-Step Operational Model Focus**: Evaluated Principal Assigns -> Coordinator Fills -> Principal Reviews against the current codebase.
  2. **Principal Assignment Simplification**: Proposed reducing the 15-field `#createPlanModal` to 5 essential inputs with smart defaults for title, template-driven execution mode, and automatic immediate occurrence generation.
  3. **Coordinator Task Experience**: Proposed replacing 8 filter tabs and 7 table columns with 4 clear action buckets (*To Do*, *In Progress*, *Action Needed*, *Completed*).
  4. **Rubric Simplification**: Proposed stripping internal engine metadata (`Weight`, `Mode`, `Max points`, internal codes) from evaluator views while preserving all scoring math, validation, and Yes/No/Rating/Numeric bounds.
  5. **Principal Review Experience**: Proposed a unified review drawer and clear return feedback on `/tasks/{id}` alongside student-level approval for batch inspections.
  6. **Printing & Reports Strategy**: Diagnosed zero print CSS in `site.css` and specified an additive `@media print` stylesheet with school header and signatures (zero external dependencies).
  7. **Role-Based Navigation**: Streamlined daily operational links (Dashboard, Assignments, Reviews, Reports) away from deep administrative configuration menus.
  8. **Safety & Zero Regression Guarantee**: Confirmed zero database schema changes, zero API contract breakage, zero changes to scoring/recurrence logic, preserving all 169 tests.

---

## Phase Execution Summary

### Phase 5 Test 11 Critical Hotfix: Repeated Return/Resubmission Workflow, Preserved Ratings Display & Coordinator Re-editing (TSK-511)
- **Status**: **Completed & Fully Verified**
- **Investigated Defects & Resolved Root Causes**:
  1. **Defect 1 — Saved Ratings/Marks Not Displayed During Supervisory Inspection**:
     - *User Observation*: Principal Nadia opens Hamza Ali's resubmitted assessment. Rubric fields are read-only (correct for supervisory review), but none of the selected rating stars or options appeared highlighted/selected.
     - *Root Cause*:
       - `GetTaskDetailsAsync` in `AssessmentExecutionService.cs` previously ignored `instanceId` and defaulted to `instances.FirstOrDefault(i => Draft || Returned) ?? instances.FirstOrDefault()`. When Hamza was `Submitted` and Adan was `Approved`, it picked Adan Saeed as `primaryInstance`, populating `CriteriaTree` with Adan's responses instead of Hamza's.
       - `_context.AssessmentInstances` was not loading `TemplateVersion.Criteria`, causing `r.CriterionCode` to be an empty string in DTOs, breaking JavaScript response matching on `criterionCode`.
       - On `DOMContentLoaded`, `switchStudent` called `gatherPayload()` before restoring DOM values, reading blank DOM values and overwriting the in-memory response map.
       - Disabled rating buttons lacked visual contrast in read-only mode, and `clearRating` erased all star styling without distinct active indicators.
     - *Resolution*:
       - Updated `IAssessmentExecutionService.GetTaskDetailsAsync`, `AssessmentExecutionService`, `TasksController` (API and Web), and `IEduScopeApiClient` to accept optional `Guid? instanceId = null`.
       - Priority resolution: explicitly matches `instanceId` if provided, then falls back to Draft/Returned instance, then first instance.
       - Eager-loaded `TemplateVersion.Criteria` when retrieving instances, populating `CriterionCode` and `CriterionTitle` in all instance response DTOs.
       - Added `isInitialLoad` guard in `switchStudent` preventing premature DOM scraping.
       - Updated `_TaskCriterionItem.cshtml` and `Details.cshtml`: selected rating buttons in read-only mode render with `background: var(--blue) !important; color: white !important; opacity: 1 !important; cursor: default;`, while unselected buttons dim to `#f8fafc; color: #94a3b8; opacity: 0.6;`.
  2. **Defect 2 — Coordinator Cannot Correct Assessment on Second Return**:
     - *User Observation*: Nadia returned Hamza a second time. Coordinator Sana logged in and opened Hamza's Returned assessment. All rating/marks fields remained disabled, and Sana could not correct or resubmit Hamza's assessment.
     - *Root Cause*:
       - An obsolete placeholder dummy instance (`Grade 8- Roster`) with 0 responses existed with `Status = 1 (Draft)`. In coordinator view, `GetTaskDetailsAsync` selected this dummy instance as `primaryInstance`.
       - In `updateUIForStudentState`, `if (isSupervisor)` was evaluated before `else if (isEvaluator)`. A session with supervisory claims locked form editability.
       - Form editability was tied to parent occurrence status rather than individual student status.
       - `saveActiveDraft()` never updated `inst.responses` in memory with `payload.responses`, wiping edits on student tab switches.
     - *Resolution*:
       - In `AssessmentExecutionService.cs`, filtered out obsolete dummy placeholder instances when active individual student instances exist.
       - Form editability is evaluated strictly per student: `var isStudentEditable = isEvaluator && (isDraft || isReturned);`.
       - When `isStudentEditable`: calls `setFormEditable(true)`, displays `#btn-save-draft` and `#btn-submit-assessment`, and renders `#callout-returned` with the supervisor's return reason.
       - Synchronized in-memory draft responses on `saveActiveDraft()` so edits persist across student tab switches.
- **Verification Evidence**:
  - `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - Added new integration regression test `Scenario19_StudentBatch_RepeatedReturnAndResubmission_PreservesRatingsAndEditability` in `Phase5AssignmentAndExecutionIntegrationTests.cs`, covering the full two-round return, correction, rating preservation, and resubmission lifecycle.
  - Complete automated test suite: **169 passed, 0 failed, 0 skipped (44 Unit + 125 Integration, 100% Green)**.
  - Inspected real database state on `Anjum-Mac` (`EduScopeDb`): Adan Saeed `Status = 4 (Approved)`, Hamza Ali `Status = 5 (Returned)`, ReturnReason `'aaaaaa'`, dummy roster instance safely excluded.

---

### Phase 5 Test 11 Critical Hotfix: Student Batch Review and Approval Workflow, Supervisory Actions & Review Queue (TSK-510)
- **Status**: **Completed & Fully Verified**
- **Investigated Defects & Resolved Root Causes**:
  1. **Absence of Supervisor Approve & Return Actions on `/tasks/{id}` (`Tasks/Details.cshtml`)**:
     - *User Observation*: After the coordinator completed and submitted assessments for both students in task `T-100247` (`Class8 Student Notebook Inspection`), the Principal opened the task to inspect it and could not find any Approve or Return buttons.
     - *Root Cause*: `Tasks/Details.cshtml` only evaluated `Model.CanExecute` and `Model.IsEvaluator`. If the logged-in user was a supervisor (e.g., Principal Nadia), the page entered a passive read-only monitoring mode displaying *"⏳ Submitted for Supervisory Review: This assessment is currently locked awaiting approval..."*, but contained **zero** Approve or Return buttons. A supervisor inspecting answers in the detail view was forced to navigate back to `/reviews` to take action.
     - *Resolution*: 
       - Added supervisor role identification: `isSupervisor = User.IsInRole("Principal") || User.IsInRole("SeniorCoordinator") || User.IsInRole("Owner") || User.IsInRole("PlatformAdmin") || User.IsInRole("HOD") || User.IsInRole("SchoolAdmin")`.
       - Added dynamic `#supervisor-actions-bar` in the header with `✓ Approve Assessment` and `⚑ Return for Revision` buttons visible when the active student assessment is in `Submitted` status.
       - Added `#callout-supervisor-review` banner at the top of the rubric displaying: *"⏳ Ready for Supervisory Review & Approval: Evaluation for {StudentName} has been submitted by {CoordinatorName} and is ready for your quality review."* with direct Approve and Return action buttons.
       - Implemented `#modal-supervisor-approve` and `#modal-supervisor-return` dialogs posting to `/tasks/{task.Id}/assessments/{instanceId}/approve` and `/return`, with return reason validation and endorsement remarks.
  2. **Review Queue Discoverability & Missing Parent Task Titles (`Reviews/Index.cshtml`)**:
     - *User Observation*: Principal looked in the `/reviews` page and could not identify which rows belonged to `Class8 Student Notebook Inspection`.
     - *Root Cause*: Column 1 of `/reviews` only rendered the template name (`Student Notebook Inspection`) and code (`TMP-102`), completely omitting the user's plan/task title (`Class8 Student Notebook Inspection`). Furthermore, `SectionName` in `PendingReviewDto` was unpopulated, and the review table (containing 69 seeded and user rows) had no search box or target filters, making it hard to find specific student submissions.
     - *Resolution*:
       - Added instant client-side search toolbar (`#review-search-input`) filtering live rows by student name, roll number, task title, template name, evaluator, and grade/section.
       - Added category filter pills: `All`, `Students`, and `Teachers`.
       - In Column 1, prominently rendered `TaskTitle` (`Class8 Student Notebook Inspection`) in bold with template code subtitle.
       - In Column 3, rendered `GradeName` and `SectionName` badges alongside the student roll number.
       - Updated the "Inspect" button to route directly to `/tasks/{taskOccurrenceId}?instanceId={assessmentInstanceId}`, automatically focusing the inspected student.
  3. **Multi-Student Batch Review Lifecycle & Status Decoupling**:
     - *Root Cause*: In student batch occurrences, individual students can be in different states (e.g. Student 1 Approved, Student 2 Submitted; or Student 1 Approved, Student 2 Returned). The previous UI evaluated banners and actions against the *parent* task occurrence status (`task.Status`), which locked all students if parent status was not `Submitted`.
     - *Resolution*:
       - In `Details.cshtml`, decoupled review actions to inspect the active student's status (`primaryStatus` / `targetStatus`).
       - Updated `switchStudent` in JavaScript: switching students dynamically toggles the supervisor action buttons and callout banners based on the selected student's individual status (`Submitted`, `Approved`, `Returned`, `Draft`).
       - Implemented `setFormEditable`: when viewing an Approved student, inputs and save/submit buttons are disabled; when viewing a Returned student, inputs are enabled and Save/Submit buttons appear.
       - Updated `AssessmentReviewService.cs` parent task occurrence status aggregation: sets `Approved` only if all sibling students are approved; `Returned` if any sibling is returned; `Submitted` if all remaining are submitted/approved; and `InProgress` if any sibling is draft.
  4. **Tasks Controller Web Review Actions & Return URL**:
     - *Resolution*: Added `ApproveAssessment` and `ReturnAssessment` POST actions to `TasksController.cs`, routing to `_apiClient.ApproveAssessmentAsync` and `_apiClient.ReturnAssessmentAsync` with CSRF protection and TempData success/error alerts, redirecting back to `/tasks/{id}?instanceId={instanceId}`.
- **Verification Evidence**:
  - `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - Added new integration regression test `Scenario22_StudentBatch_BothSubmitted_IndependentReviewLifecycle` in `Phase5AssignmentAndExecutionIntegrationTests.cs`, testing the full 12-step lifecycle.
  - Complete automated test suite: **168 passed, 0 failed, 0 skipped (44 Unit + 124 Integration, 100% Green)**.
  - Executed end-to-end browser test automation via Microsoft Edge (`docs/phase5_test11_review_browser_verification.cjs`):
    - Phase 1: Principal Nadia logged in, opened `/reviews`. Found `Adan Saeed` and `Hamza Ali` with task title `Class8 Student Notebook Inspection` and Inspect, Approve, and Return buttons. Verified instant search filtering.
    - Phase 2: Principal inspected `Adan Saeed` (`/tasks/02a296c4...?instanceId=c3a40761...`). Verified Adan selected on load with "Ready for Supervisory Review & Approval" callout and header action buttons.
    - Phase 3: Principal approved `Adan Saeed` with remarks. Page refreshed: Adan displayed "Approved" status badge and finalized banner. Supervisor actions hidden for Adan.
    - Phase 4: Switched to `Hamza Ali`. Verified Hamza was `Submitted` and supervisor action buttons and callout immediately appeared. Principal returned Hamza with reason. Hamza displayed "Returned for Revision by Supervisor" with the return reason.
    - Phase 5: Switched back to `Adan Saeed`. Verified Adan REMAINED `Approved`.
    - Phase 6: Coordinator Sana logged in, opened task. Hamza was `Returned`, inputs were enabled, and Submit button was visible. Sana updated remarks and submitted. Hamza transitioned to `Submitted`.
    - Phase 7: Principal logged back in, opened `/reviews`. Hamza was present in queue; Adan was excluded. Principal approved Hamza directly from `/reviews`. Parent task occurrence transitioned to `Approved`.
  - Re-verified draft isolation via `docs/phase5_test11_browser_verification.cjs` (passed 100%).
  - Restored database state for task `02a296c4-46e9-4741-a807-6cc34859c814` to Status 2 (`Submitted`) for both students, ready for manual verification.

---

### Phase 5 Test 11 Critical: Student Batch Assessment Execution, Coordinator Reassignment & Roster Expansion (TSK-509)
- **Status**: **Completed & Fully Verified**
- **Investigated Defects & Resolved Root Causes**:
  1. **Student Roster Auto-Expansion across Sections of a Grade**:
     - *User Observation*: Opening task `T-100247` (`Class8 Student Notebook Inspection`, template `TMP-102 v1`, target `Grade 8 – Roster`) presented a single generic form without student selector/tabs; user could not identify which student was being evaluated.
     - *Root Cause*: When creating an assignment plan with target `Grade 8` and `-- All Sections --`, `plan.ClassSectionId` was null. `AssignmentPlanService.GenerateOccurrenceForPlanAsync` previously checked `if (plan.ClassSectionId.HasValue)`, failing to match when `ClassSectionId == null`. It fell through to the default branch, creating a single dummy placeholder instance pointing to the Grade 8 entity (`TargetDisplayName = "Grade 8- Roster"`) with 0 responses. In `Details.cshtml`, `isBatchStudentMode` checked `Model.AssessmentInstances.Count > 1`. Because only 1 placeholder instance existed, it defaulted to single-target mode and hid the student roster.
     - *Resolution*: Updated `AssignmentPlanService.GenerateOccurrenceForPlanAsync`, `AssessmentExecutionService.GetTaskDetailsAsync`, and `AssessmentExecutionService.GetStudentBatchRosterAsync` to expand active enrolled students either from `ClassSectionId` or across all sections belonging to `GradeClassId`. On task details load, if only a 0-response placeholder instance exists for a batch student task, it automatically expands the enrolled students (`Adan Saeed` and `Hamza Ali`), removes the dummy instance, and persists individual `AssessmentInstance` records in SQL Server.
  2. **Student Batch Roster UI, Header Context & Response Isolation**:
     - *Resolution*: Updated `Details.cshtml` to evaluate `isBatchStudentMode = task.ExecutionMode == "PerStudent" || task.ExecutionMode == "Batch" || task.TargetType == "Student" || Model.AssessmentInstances.Count > 1`. Rendered interactive Student Roster card with individual student tabs, displaying roll numbers and status badges (`Draft`, `Submitted`, `Approved`, `Returned`). Dynamically updated rubric header to show the active student name. Implemented in-memory response caching in `switchStudent`: switching between students saves the current student's form responses in memory and populates the selected student's responses, strictly preventing cross-student draft leakage.
  3. **Coordinator Reassignment `Guid.Empty` Failure**:
     - *User Observation*: Submitting reassignment from `/assignments` failed with `Error: New coordinator '00000000-0000-0000-0000-000000000000' was not found.`
     - *Root Cause*: Reassignment modal in `Assignments/Index.cshtml` had `<select name="NewCoordinatorUserId">` while `ReassignCoordinatorRequest` contract had property `NewAssigneeUserId`. ASP.NET Core model binding failed to match, defaulting to `Guid.Empty`.
     - *Resolution*: Added `NewCoordinatorUserId` and `ReassignmentReason` alias properties with dual getters/setters in `ReassignCoordinatorRequest` (`EduScope.Contracts/Tasks/TaskContracts.cs`). Harmonized the modal form fields in `Index.cshtml` to use `name="NewAssigneeUserId"` and `name="Reason"`, ensuring compatibility across both API endpoints and MVC form posts.
  4. **Recurrence Engine Occurrence Generation Semantics**:
     - *User Observation*: User wondered why a task existed prior to clicking Generate, and why clicking Generate returned `0 new occurrence(s) across 1 plan(s) (0 existing skipped)`.
     - *Root Cause*: `CreateAssignmentPlanRequest.GenerateImmediateOccurrence` defaults to `true`. Creating a plan immediately schedules and generates its first occurrence. When clicking Generate on a One-Time plan afterwards, the single occurrence is already created, so the recurrence horizon legitimately finds 0 due occurrences. The feedback message was overly technical.
     - *Resolution*: Clarified user feedback in `AssignmentPlanService` and `AssignmentsController`: if 0 occurrences are generated because occurrences are already up to date, it displays an informative banner explaining that all active plans already have occurrences generated for the scheduling horizon.
- **Automated Verification**:
  - Added `Scenario21_StudentBatchRoster_GradeScope_Reassignment_AndIndividualLifecycle` in `Phase5AssignmentAndExecutionIntegrationTests.cs`.
  - Baseline: **167 passing tests** (44 Unit + 123 Integration, 0 failed, 0 skipped).
  - Executed end-to-end browser automation script `docs/phase5_test11_browser_verification.cjs` via Puppeteer, verifying login, occurrence generation, coordinator reassignment modal, student roster rendering, student draft isolation, and persistence.
  - Clean Debug and Release builds (0 errors, 0 warnings).

---

### Phase 5 Authorization, Independent Weekly Approval & Multi-User Verification (TSK-508)
- **Status**: **Completed & Fully Verified**
- **Core Architectural Invariants Enforced**:
  1. **Principal vs. Evaluator Separation of Concerns**:
     - *Issue*: A School Principal could open Coordinator-assigned assessments, fill inputs, and save/submit drafts, violating the principle that Principal is a supervisor/monitor, not an automatic evaluator.
     - *Resolution*: Implemented multi-layered defense-in-depth:
       - `Details.cshtml`: In supervisory view (`!isEvaluator && task.Status != "Submitted" && task.Status != "Approved"`), renders an informational **Supervisory Monitoring Mode** callout: *"You are viewing this assessment in monitoring mode as an authorized supervisor. Direct response scoring and submission are reserved for the assigned evaluator: Sana Fatima."* Evaluator action buttons (`#btn-save-draft`, `#btn-submit-assessment`, `#btn-batch-save-draft`, `#btn-batch-submit`) are completely hidden. Form inputs are disabled.
       - `AssessmentExecutionService.cs`: In `SaveDraftAssessmentAsync`, `SubmitAssessmentAsync`, `BatchSaveDraftAsync`, and `BatchSubmitAsync`, enforces that only the designated evaluator (`EvaluatorUserId == UserId` or `AssigneeUserId == UserId`) or Platform Admin can mutate or submit assessments. Unauthorized attempts throw `UnauthorizedAccessException`.
       - `AssessmentsController.cs`: Catches `UnauthorizedAccessException` and maps it to HTTP `403 Forbidden` with a standardized ProblemDetails response.
       - `TasksController.cs`: Passes `isEvaluator` and `canExecute` flags to the view and maps `403 Forbidden` API responses.
  2. **Independent Weekly Occurrence Approval**:
     - *Verification*: Evaluated recurrence assignment plans with 3 weekly occurrences (Week 1, Week 2, Week 3). Confirmed that when Week 1 is submitted and approved by Principal Nadia in `/reviews`, Week 1 transitions to `Approved`, while Weeks 2 and 3 remain in `Scheduled` status, completely independent and without series-level locking.
  3. **Multi-Role Scoping & Isolation Invariants**:
     - *Teacher Isolation*: Teachers can only view tasks where `AssigneeUserId == UserId`. Accessing coordinator observation tasks returns `404 Not Found`.
     - *Non-Supervisory Review Prevention*: Coordinators cannot self-approve or access supervisor review queue approvals. Attempts return `403 Forbidden`.
     - *Cross-Tenant Isolation*: Cross-tenant modification attempts return `403 Forbidden` or `404 Not Found`.
     - *Student Batch Expansion*: Updated `AssignmentPlanService` to auto-expand student roster instances when `ExecutionMode` is `Batch` or `PerStudent`.
- **Automated Verification**:
  - Added 4 comprehensive integration test scenarios (`Scenario17` through `Scenario20`) in `Phase5AssignmentAndExecutionIntegrationTests.cs`.
  - Baseline: **166 passing tests** (44 Unit + 122 Integration).
  - Clean Debug and Release builds (0 errors, 0 warnings).
  - Real browser automation executed via `docs/phase5_multiuser_browser_verification.cjs` covering all 6 live user workflows.

---

### Phase 5 Test 3 Hotfix: Assessment Form Hierarchy, Heading Exclusion, Specific Controls, Numeric Bounds & Save Draft Concurrency (TSK-507)
- **Status**: **Completed & Fully Verified**
- **Investigated Defects & Resolved Root Causes**:
  1. **Issue 1: Question/Criteria Hierarchy Rendering**:
     - *Root Cause*: `Details.cshtml` rendered a flat criteria loop, ignoring `ParentId` and child relationships. `TaskContracts.cs` had `ParentCode` but lacked explicit hierarchy metadata.
     - *Resolution*: Extended `TaskCriterionDto` with `CriterionId`, `ParentId`, `Level`, `MinScore`, `MaxScore`, `AllowNotApplicable`, `AllowRemarks`, `RequireRemarks`, `Description`, `ChoiceOptionsJson`, and `Children` list. Created recursive partial `_TaskCriterionItem.cshtml` that renders parent headings and indents nested child criteria by `Level * 20px`.
  2. **Issue 2: Marks, Weights & Scoring Controls on Heading Criteria**:
     - *Root Cause*: Criteria where `ScoringMode == "NoneGroup"` or `ResponseType == "Informational"` were treated like scored items, displaying marks, weights, and input controls.
     - *Resolution*: Structural headings are now rendered as pure category headers (`rubric-heading-block`) displaying only code, title, and description, with **zero** inputs, weights, or score badges. Server-side persistence explicitly excludes heading criteria from `AssessmentResponses` and submission required validation.
  3. **Issue 3: Generic Evaluator Response Input for Every Criterion**:
     - *Root Cause*: A single generic `<input type="text">` was rendered regardless of `ResponseType`.
     - *Resolution*: Implemented distinct, tailored controls matching each type:
       - `Rating1To5` / `Rating`: 5 interactive star rating buttons (`1 ★` to `5 ★`).
       - `YesNo`: Color-coded Yes (Green) / No (Red) radio buttons.
       - `NumericMarks`: Numeric input bounded by `min` and `max`.
       - `Percentage`: Numeric input bounded to `0–100%`.
       - `Choice`: Select dropdown parsing options from `ChoiceOptionsJson`.
       - `RemarksOnly`: Full-width qualitative feedback textarea without score marks.
       - `EvidenceUpload`: File selector + document metadata.
  4. **Issue 4: Numeric Input Bounds & Exact Zero Preservation**:
     - *Root Cause*: Numeric inputs allowed unconstrained values and omitted bounds validation.
     - *Resolution*: Configured `<input type="number">` with `min="@minVal"` and `max="@maxVal"`. Added client-side `validateNumericInput` enforcing allowed range. Added server-side validation in `AssessmentExecutionService.SubmitAssessmentAsync` validating `MinScore <= score <= MaxScore`. Preserved exact numeric `0.0` vs `null` across draft save, reload, and calculation.
  5. **Issue 5: Differentiating Remarks Criteria vs Per-Criterion Notes**:
     - *Root Cause*: Confusion between qualitative criteria, evaluator notes, and N/A reasons.
     - *Resolution*: Clear four-tier separation: (a) `RemarksOnly` criterion is a qualitative question; (b) Scored criteria support optional/mandatory specific evaluator notes via `remarks_@id`; (c) N/A checkbox prompts for mandatory exclusion reason; (d) Overall coordinator feedback at bottom of page (`#overall-remarks`).
  6. **Issue 6 & 7: Save Draft vs Submit Validation & Required Field Highlighting**:
     - *Root Cause*: Save Draft previously required answers or lacked clear separation from submission validation. Missing fields had no inline visual feedback.
     - *Resolution*: Save Draft now explicitly permits incomplete responses and partial progress. Submit validates that all required non-heading criteria are answered. If invalid, displays `#validation-summary-box` at top, adds red border to invalid rows with inline error message (`#error_@id`), and smoothly scrolls to the first invalid criterion.
  7. **Issue 8: Crash on Save Draft with Duplicate Codes / Concurrency Exception**:
     - *Root Cause*: `AssessmentExecutionService.cs` built dictionaries keyed by `CriterionCode` (`criteria.ToDictionary(c => c.Code)`), throwing `ArgumentException: An item with the same key has already been added. Key: A` when templates had duplicate codes under different headings. Additionally, `AssessmentResponse` inherits from `BaseEntity` with pre-generated GUIDs; adding to a tracked collection without calling `_context.AssessmentResponses.Add(...)` caused EF Core to treat them as `Modified`, throwing `DbUpdateConcurrencyException`.
     - *Resolution*: Keyed all lookups by `CriterionId` GUID with secondary `ToLookup` for code fallback. Explicitly called `_context.AssessmentResponses.Add(...)` for newly added responses. Deduplicated responses by GUID in DTO mapping.
- **Automated Verification**:
  - Added 4 new integration scenarios (`Scenario13` to `Scenario16`) in `Phase5AssignmentAndExecutionIntegrationTests.cs`.
  - Added `.AsSplitQuery()` in `TeacherFormService.cs` resolving SQL Server EF Core query timeout.
  - Handled section capacity saturation in `Phase3AcademicTests.cs`.
  - 162 total tests passing: **44 Unit Tests + 118 Integration Tests (100% green)**.
  - Headless browser verification: All 5 scenarios (A, B, C, D, E) verified in Microsoft Edge Chromium.

### Phase 5 Manual Testing Failures Investigation & Hotfix (TSK-506)
- **Status**: **Completed & Fully Verified**
- **Investigated Defects & Resolved Root Causes**:
  1. **Issue 1: Occurrence Generation UI Discoverability**:
     - *Root Cause*: Occurrence generation endpoint existed, but the button in `/assignments` was ambiguously labeled `⚡ Generate Due Tasks`, lacked row-level plan actions, and was absent from `/calendar`.
     - *Resolution*: Updated `/assignments` toolbar with prominent `⚡ Generate Occurrences` button with descriptive tooltip; added dedicated row-level `⚡ Generate` button to each active assignment plan; added `⚡ Generate Occurrences` button in `/calendar` toolbar; updated Web controllers to accept optional `planId` for targeted single-plan generation.
  2. **Issue 2: Coordinator Save Draft Error ("Failed to save draft.")**:
     - *Root Cause*: Foreign key constraint violation on `FK_AssessmentResponses_TemplateCriteria_CriterionId`. In `Details.cshtml`, `criteriaMeta` only contained `code` and omitted `id: '@c.CriterionId'`, causing ASP.NET Core model binding to instantiate `CriterionId = Guid.Empty`. EF Core inserted `00000000-0000-0000-0000-000000000000` into `AssessmentResponses`, throwing a foreign key violation in SQL Server and returning HTTP 500. Additionally, JavaScript payload sent `remarks` instead of `evaluatorRemarks`.
     - *Resolution*: Bound `c.id` into `criteriaMeta` and `instances`; updated `AssessmentExecutionService.SaveDraftAssessmentAsync` with dynamic resolution fallback to lookup criteria by `CriterionCode` if `CriterionId == Guid.Empty`; accepted both `EvaluatorRemarks` and `Remarks` alias; forwarded detailed error messages from API through Web controller.
  3. **Issue 3: Coordinator Refresh Persistence & Second Save Error**:
     - *Root Cause*: Due to the failure of the first save (Issue 2), nothing was saved to the database. Upon page reload, criteria rendered empty. Additionally, HTML input rendering in `Details.cshtml` inspected `crit.ExistingResponse` while ignoring `crit.ExistingNumericScore` (meaning numeric score `0` was rendered as blank `""` on reload), and N/A checkbox state was omitted. Attempting to save again repeated the exact same foreign key crash.
     - *Resolution*: Resolved the root save crash; updated `Details.cshtml` to render `ExistingNumericScore` (specifically checking for `0.00`), set radio button checked states for `Yes` (1) and `No` (0), and restored N/A checkbox state and reason input visibility on reload. Verified second save succeeds smoothly without error.
  4. **Issue 4: Coordinator Unable to Submit Assessment**:
     - *Root Cause*: `submitActiveAssessment()` called `gatherPayload()`, crashing on the exact same foreign key violation as Issue 2. Additionally, `TasksController.SubmitAssessment` defaulted to the primary instance rather than checking `request.InstanceId`, and batch submit DTO had key discrepancies.
     - *Resolution*: Fixed payload criteria ID and code resolution; aligned query and body `instanceId` parameters in `TasksController`; harmonized `studentDrafts` / `items` and `instanceIds` / `assessmentInstanceIds` in `TaskContracts.cs` and batch methods.
- **Verification Evidence**:
  - `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - Added 3 new SQL Server regression integration tests to `Phase5AssignmentAndExecutionIntegrationTests.cs`:
    - `Scenario10_AssessmentExecution_SaveDraft_WithCriterionCode_ResolvesAndPersistsSuccessfully`: Verified backend resolves criterion code and persists draft with numeric score without foreign key crash.
    - `Scenario11_GenerateOccurrences_WithSpecificPlanId_GeneratesOccurrencesForPlan`: Verified generating occurrences for a specific `PlanId`.
    - `Scenario12_AssessmentExecution_Submit_WithCriterionCode_ResolvesAndSubmitsSuccessfully`: Verified submission with criterion code resolution.
  - Complete automated test suite: **158 passed, 0 failed (44 Unit + 114 Integration, 100% Green)**.
  - Live headless browser verification via Puppeteer/Edge (`docs/phase5_browser_verification.cjs`):
    - Principal login (`nadia@greenfield.edu.pk`) -> verified `⚡ Generate Occurrences` button in `/assignments` header, verified row-level `⚡ Generate` button, clicked row-level button and received recurrence success banner.
    - Verified `/calendar` planner toolbar has `⚡ Generate Occurrences` button.
    - Coordinator login (`sana@greenfield.edu.pk`) -> opened active editable task `/tasks/T-1004` -> entered numeric score 0 -> clicked `💾 Save Draft` -> verified success alert `Success: Draft saved successfully at 10:09:35 PM`.
    - Refreshed browser page -> verified preserved values: `NoChecked=true`, remarks preserved.
    - Edited score, clicked `💾 Save Draft` again -> verified second save success alert `Success: Draft saved successfully at 10:09:37 PM`.
    - Clicked `✓ Submit Assessment` -> accepted confirmation dialog -> verified status transitioned to `Submitted` and inputs locked.
    - Principal login -> `/reviews` -> verified pending review queue rendered 4 items awaiting review.
  - Updated `docs/PHASE_5_MANUAL_TESTING_GUIDE.md` with exact navigation steps and button labels.

### Phase 5 Integration Test Hotfix: Scenario05 Save Draft Preserves Numeric Zero & State Isolation (TSK-505)
- **Status**: **Completed & Fully Verified**
- **Root Cause & Resolution**:
  1. **HTTP 400 Bad Request on Scenario05 (`Scenario05_AssessmentExecution_SaveDraft_PreservesNumericZero`)**:
     - *Cause*: On persistent SQL Server (`EduScopeDb`), `Scenario06` submitted the primary assessment instance on task `95c8822e...`. When `Scenario05` ran, both scenarios used `tasks.First(...)` and `det.AssessmentInstances.First()`. Since `GetTasksAsync` ordered deterministically by IdempotencyKey, `Scenario05` picked the already-submitted instance (`220846ee...`). `SaveDraftAssessmentAsync` correctly threw `InvalidOperationException: Assessment is in 'Submitted' status and cannot be edited as draft`, returning HTTP 400.
     - *Fix*: Implemented `GetEditableAssessmentAsync` in `Phase5AssignmentAndExecutionIntegrationTests.cs` to dynamically inspect tasks and select an instance specifically in `Draft` or `Returned` status. If all tasks have been submitted, it uses Principal Nadia to dynamically provision a dedicated assignment plan with `GenerateImmediateOccurrence = true` for Sana Fatima, guaranteeing an editable instance for the test.
  2. **Active Draft Preference in Service & Web MVC Controller**:
     - *Cause*: `AssessmentExecutionService.GetTaskDetailsAsync` and `TasksController.cs` used `instances.FirstOrDefault()` without checking status, binding criteria trees to submitted instances if multiple instances existed.
     - *Fix*: Updated `GetTaskDetailsAsync` and `TasksController` to use `instances.FirstOrDefault(i => i.Status == AssessmentStatus.Draft || i.Status == AssessmentStatus.Returned) ?? instances.FirstOrDefault()`.
  3. **Preservation of Numeric Zero Semantics**:
     - Verified that saving `NumericScore = 0.0m` (e.g. Yes/No No = 0 pts, or 0 marks) strictly persists in SQL Server `AssessmentResponses` as `0.00` and is distinguished from `null` or unanswered.
     - Formally asserted in `Scenario05`: `Assert.NotNull(savedResp)`, `Assert.NotNull(savedResp.NumericScore)`, `Assert.Equal(0.0m, savedResp.NumericScore.Value)`.
- **Verification Evidence**:
  - `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - `Scenario05` in isolation: **Passed** (7s).
  - `Scenario06` in isolation: **Passed** (6s).
  - `Scenario05` re-run immediately after `Scenario06`: **Passed** (6s).
  - All 9 Phase 5 Integration tests: **Passed (9/9, 100%)**.
  - Full solution test suite Run 1: **155 Passed, 0 Failed, 0 Skipped (44 Unit + 111 Integration, 100% Green)**.
  - Full solution test suite Run 2: **155 Passed, 0 Failed, 0 Skipped (44 Unit + 111 Integration, 100% Green)**.
  - Direct SQL Server inspection confirmed `NumericScore = .00` on `AssessmentResponses`.
  - Comprehensive defect analysis documented in `docs/PHASE_5_NUMERIC_ZERO_TEST_FAILURE_ANALYSIS.md`.

### Phase 5 Compilation Hotfix: Duplicate API Client Methods & Nullable Identity Resolution (TSK-504)
- **Status**: **Completed & Fully Verified**
- **Root Cause & Resolution**:
  1. **117 CS0111 Duplicate Member Errors**:
     - *Cause*: Automated multi-occurrence replacement during prior editing inserted `#region Phase 5 Assignments...` at 7 separate `#endregion` anchors in `EduScopeApiClient.cs` and duplicated early task methods.
     - *Fix*: Cleanly consolidated `EduScopeApiClient.cs` into exactly 97 unique methods matching `IEduScopeApiClient` (removing 1,907 lines of duplicate implementations).
  2. **CS8604 Nullable UserEmail Diagnostic**:
     - *Cause*: `_tenantContext.UserEmail` (`string?`) passed to `ITemplateService.CreateNewDraftVersionAsync` without non-null guard.
     - *Fix*: Added explicit `string.IsNullOrWhiteSpace(userEmail)` check returning `401 Unauthorized` (`"Authenticated user identity is required to create a template version."`).
  3. **CS0219 Unused Variable Warning**:
     - Removed unused `var isNa = false;` in `Views/Tasks/Details.cshtml`.
  4. **Route & Service Loop Harmonization**:
     - Added `[HttpPost("{id:guid}/draft")]` on `AssessmentsController.SaveDraft`.
     - Added `[HttpGet]` on `AssessmentReviewsController.GetPendingReviews`.
     - Aligned `AssessmentAssignmentsController.CreateAssignment` to return HTTP 200 `Ok(ApiResponse<AssignmentPlanDto>.Ok(created))`.
     - Updated recurrence generation loop in `AssignmentPlanService.GenerateDueOccurrencesAsync` with `while (plan.NextOccurrenceDate.HasValue && plan.NextOccurrenceDate.Value.Date <= cutoff)`.
     - Safeguarded in-memory response dictionaries in `AssessmentExecutionService.cs` using `.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.Last())` and explicit `_context.AssessmentResponses.Add(...)`.
     - Maintained task order prioritizing `IdempotencyKey.StartsWith("INIT_TASK_") ? 0 : 1`.
- **Verification Evidence**:
  - `dotnet clean EduScope.slnx --configuration Debug`: 0 errors.
  - `dotnet restore EduScope.slnx`: Succeeded.
  - `dotnet build EduScope.slnx --configuration Debug --no-restore`: **0 Errors, 0 Warnings**.
  - `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.
  - `dotnet test EduScope.slnx --configuration Debug --no-build`: **155 Passed, 0 Failed, 0 Skipped (100% Green)**.
  - Live API (`https://localhost:7055`) and Web (`https://localhost:7172`) verified via HTTP smoke test: login, `/assignments`, `/calendar`, `/tasks`, `/tasks/T-1001`, `/assessments`, and `/reviews`.
  - Migrations verified: `20261119040607_Phase5CoordinatorAssignmentsAndExecution` and `20261119045647_Phase5AssignmentPlansFix` applied with 0 pending.

### Phase 5: Coordinator Task Assignments, Scheduling & Academic Assessment Execution
- **Status**: **Completed & Fully Verified**
- **Architecture & Workflow Enforced**:
  - Full end-to-end assignment plan lifecycle (`IAssignmentPlanService`): Create, Edit, Pause, Resume, Reassign, Close, Archive with scope compliance and SaaS package limit checks (`MaxAssessmentsPerMonth`).
  - Recurrence and scheduling engine (`TaskRecurrenceService`): OneTime, Daily (working days only), Weekly, Monthly, and Quarterly with academic calendar awareness (weekend and holiday skipping, configurable due offsets) and deterministic idempotency keys (`{planId}_{targetType}_{targetId}_{scheduledDate:yyyyMMdd}`).
  - My Tasks workspace (`/tasks`) and 7-day Academic Work Planner (`/calendar`) with rich filtering (Today, Upcoming, Pending, InProgress, Submitted, Returned, Approved, Overdue, All).
  - Dynamic rubric execution on `/tasks/{id}` loading immutable published template versions, dynamic scoring inputs (Rating 1–5, Yes/No, Numeric Marks, Percentage, Choice, Remarks, Evidence attachment, and N/A with mandatory reason).
  - Draft autosaving strictly preserving numeric 0 (No = 0 pts) without data loss or duplicate key errors.
  - Authoritative server-side score calculation via `AssessmentScoreCalculator` with monthly quota consumption upon submission.
  - Student batch assessment workflow with section roster expansion, tabbed per-student navigation, individual draft autosave, and individual/batch submission.
  - Supervisory review queue (`IAssessmentReviewService`, `/reviews`, `/api/v1/assessment-reviews`) with role-based scoping, No Self-Approval check, approve action, and return action with mandatory reason.
- **Key Modules Implemented End-to-End**:
  1. **Assignment Plan & Recurrence Engine (TSK-501)**:
     - Entities extended: `AssignmentPlan`, `TaskOccurrence`.
     - EF Core migrations: `20261119040607_Phase5CoordinatorAssignmentsAndExecution` and `20261119045647_Phase5AssignmentPlansFix`.
     - Application services: `IAssignmentPlanService` / `AssignmentPlanService`, `TaskRecurrenceService`.
     - REST API controllers: `AssessmentAssignmentsController` (`/api/v1/assessment-assignments`), `AssessmentSchedulesController` (`/api/v1/assessment-schedules`).
     - Web UI: `AssignmentsController.cs`, `Views/Assignments/Index.cshtml` with plan filter tabs, create modal with published template dropdown, pause/resume/reassign actions, manual occurrence trigger.
  2. **Planner & My Tasks Workspace (TSK-502)**:
     - REST API controller: `TasksController` (`/api/v1/tasks`, `/my`).
     - Web UI: `CalendarController.cs`, `Views/Calendar/Index.cshtml` (7-day academic planner), `TasksController.cs`, `Views/Tasks/Index.cshtml` (filter tabs, search, progress badges).
  3. **Assessment Execution, Autosave & Review (TSK-503)**:
     - Entities extended: `AssessmentInstance`, `AssessmentResponse` (AttachmentFileId, AttachmentFileName, cascade delete).
     - Application services: `IAssessmentExecutionService` / `AssessmentExecutionService`, `IAssessmentReviewService` / `AssessmentReviewService`.
     - REST API controllers: `AssessmentsController` (`/api/v1/assessments`, `/{id}/draft`, `/{id}/submit`, `/{id}/batch-submit`), `AssessmentReviewsController` (`/api/v1/assessment-reviews`, `/pending`, `/{id}/approve`, `/{id}/return`).
     - Web UI: `Views/Tasks/Details.cshtml` (interactive rubric form, instant preview, Save Draft preserving 0, Submit Assessment, read-only/returned banners, student roster tabs), `AssessmentsController.cs` & `Views/Assessments/Index.cshtml` (assessment records), `ReviewsController.cs` & `Views/Reviews/Index.cshtml` (supervisor review queue with approve/return modals).
  4. **Automated Test Suite Expansion**:
     - 14 new unit tests in `Phase5RecurrenceUnitTests.cs` (OneTime, Daily working day skipping, Weekly, Monthly, Quarterly, due date offsets, holiday skipping, deterministic idempotency keys, duplicate prevention).
     - 9 new integration tests in `Phase5ExecutionIntegrationTests.cs` (Plan creation, scope validation, quota checks, recurrence idempotency, draft saving preserving 0, submit calculation, supervisory review approve & return, student batch grading).
     - Solution test total expanded from **132 to 155 passed (44 Unit + 111 Integration, 100% green)**.
  5. **Live Headless Browser Verification**:
     - Script `docs/phase5_browser_verification.cjs` executed via Chromium/Edge CDP verifying Scenarios A–F against running Kestrel instances (ports 7055 and 7172).
     - Created comprehensive manual testing guide `docs/PHASE_5_MANUAL_TESTING_GUIDE.md`.

### Phase 4: Dynamic Assessment Templates, Scoring Engine & Teacher Forms
- **Status**: **Completed & Fully Verified**
- **Architecture & Scoring Engine Enforced**:
  - Single unified template and form engine supporting both scored evaluations (`AssessmentTemplate`) and unscored data collection forms (`TeacherForm`).
  - Unlimited hierarchical criteria tree depth via `ParentId` with cycle detection (`TemplateHierarchyValidator`).
  - Pure mathematical scoring engine (`AssessmentScoreCalculator`) implementing Direct, Derived, Hybrid (no double-counting), and None/Group modes with 0–100% normalization, N/A exclusion, and zero-applicable handling.
  - Immutable versioning lifecycle: once published, template versions are frozen; changes create new draft versions with deep-cloned criteria hierarchies.
  - Strict separation of concerns: teacher self-review and syllabus progress forms are distinct from coordinator evaluations.
- **Key Modules Implemented End-to-End**:
  1. **Template & Criteria Domain & Persistence (TSK-401)**:
     - Entities: `AssessmentTemplate`, `TemplateVersion`, `TemplateCriterion`.
     - EF Core Code First migration applied to SQL Server `EduScopeDb` (`20261118093127_Phase4AssessmentTemplatesAndForms`).
     - Validation: `TemplateHierarchyValidator` cycle detection (self-parent, direct cycle, deep indirect cycle), descendant validation, tree integrity checks.
     - Application service: `ITemplateService` / `TemplateService`.
     - REST API controller: `AssessmentTemplatesController` (`/api/v1/assessment-templates`, `/versions`, `/criteria`, `/reorder`, `/move`, `/publish`, `/new-version`).
     - Web UI: `TemplatesController.cs`, `Views/Templates/Index.cshtml`, `Builder.cshtml`, `_CriterionNode.cshtml` with visual hierarchical tree, badges, and modals.
  2. **Assessment Score Calculator Engine (TSK-402)**:
     - Mathematical scoring engine (`AssessmentScoreCalculator`): Direct (Rating 1-5, Yes/No, Numeric marks, Percentages), Derived (weighted average of children), Hybrid ($(W_{\text{direct}} \cdot S_{\text{direct}} + \sum W_i \cdot S_i) / (W_{\text{direct}} + \sum W_i)$), and None/Group.
     - N/A criteria normalization: excluded from numerator and denominator, weights dynamically re-normalized; all N/A returns null/unscored.
     - Live preview calculation: `/api/v1/assessment-templates/preview-calculate` and `Views/Templates/Preview.cshtml` with live score calculation.
  3. **Teacher Forms & Declarations (TSK-403)**:
     - Entities: `TeacherForm`, `TeacherFormResponse`, `FileAttachment`.
     - Application service: `ITeacherFormService` / `TeacherFormService`, `IFileStorageService` / `FileStorageService`.
     - REST API controller: `TeacherFormsController` (`/api/v1/teacher-forms`, `/assign`, `/draft`, `/submit`, `/review`), `AttachmentsController` (`/api/v1/attachments/upload`, `/{id}`).
     - Web UI: `TeacherFormsController.cs`, `Views/TeacherForms/Index.cshtml`, `Fill.cshtml`, `_TeacherFormFillItem.cshtml`, `View.cshtml` with progress slider, evidence upload, draft autosave, and submission validation.
  4. **Automated Test Suite Expansion**:
     - 13 new unit tests in `Phase4ScoringUnitTests.cs` (Rating, Yes/No, Numeric Marks, N/A exclusion, Derived, Hybrid, cycle detection, tree integrity).
     - 5 new integration tests in `Phase4TemplateIntegrationTests.cs` (Template lifecycle, cycle detection rejection, version immutability, branching with cloned criteria, live preview, teacher form assignment, draft saving, submission, cross-teacher security, cross-tenant isolation).
     - 2 new MVC routing integration tests in `MvcRoutingIntegrationTests.cs` (`/templates`, `/teacher-forms`).
     - Test baseline expanded from **101 to 121 passed (30 Unit + 91 Integration, 100% green)**.

### Phase 4 Critical Hotfix: Template Editing, Hierarchy Reordering, Score Preview, Teacher Forms & Submission Workflow (TSK-404)
- **Status**: **Completed & Fully Verified**
- **Defects Investigated & Resolved**:
  1. **BUG-401 (Missing Template Edit)**: Implemented `[HttpPost("{id}/update")]` action in `TemplatesController.cs`, added Edit button and `#modal-edit-template` in `Index.cshtml`.
  2. **BUG-402 (Missing Criterion Edit)**: Added Edit action on criterion nodes in `_CriterionNode.cshtml`, created `#modal-edit-criterion` modal in `Builder.cshtml`.
  3. **BUG-403 (Move Up/Down breaks criterion hierarchy)**: Decoupled sibling reordering from reparenting in `TemplateService.MoveCriterionAsync`. Sibling reordering strictly preserves `ParentId`.
  4. **BUG-404 (Assessment preview recalculation returns 404)**: Implemented `[HttpPost("preview-calculate")]` action on `TemplatesController.cs` proxying to `_apiClient.PreviewCalculateScoreAsync`, updated `Preview.cshtml` fetch call.
  5. **BUG-405 (Teacher Forms missing from sidebar)**: Updated `NavigationService.cs` to add Teacher Forms navigation item for `Principal`, `SeniorCoordinator`, `Coordinator`, `HOD`, and `SchoolAdmin`.
  6. **BUG-406 (Teacher Form assignment dialog scoping)**: Added Grade dropdown (`#assign-grade-select`), dynamic JavaScript section filtering by grade, deduplicated subjects by Name and Code, and populated active teacher options.
  7. **BUG-407 (Teacher Save Draft data persistence)**: Fixed leaf question rendering in `_TeacherFormFillItem.cshtml` (no longer skipping `NoneGroup` questions), corrected GUID parameter extraction in `TeacherFormsController.ExtractSubmissionRequest`, and initialized placeholder criteria responses upon form assignment.
  8. **BUG-408 (Teacher Form Submit does nothing)**: Corrected required leaf question validation in `TeacherFormService.SubmitFormAsync`, properly persisted responses and `SubmittedAtUtc`, updated status to `"Submitted"`.
  9. **BUG-409 (Supervisor Review blocked)**: Added `ReviewTeacherFormAsync` to `IEduScopeApiClient` and `EduScopeApiClient`, added `[HttpPost("{id}/review")]` action in `TeacherFormsController.cs`, added Supervisor Review & Approval card in `View.cshtml`.
- **Test Evidence**:
  - Authoring `tests/EduScope.IntegrationTests/Phase4HotfixTests.cs` with 7 comprehensive integration tests covering all 9 bugs.
  - Full automated suite: **128 passed, 0 failed (30 Unit Tests + 98 Integration Tests)**.
  - Live HTTP & API simulation script `docs/live_browser_simulation.py` verified all 9 defect scenarios on running Kestrel instances (ports 7172 and 7055).
  - Published comprehensive RCA & documentation in `docs/PHASE_4_MANUAL_TEST_DEFECTS_AND_FIXES.md`.

### Phase 4 Final Hotfix: Preview Scoring State, Duplicate Requests & Template Archiving (TSK-405)
- **Status**: **Completed & Fully Verified**
- **Defects Investigated & Resolved**:
  1. **BUG-410 (Preview Scoring State & Duplicate Requests)**:
     - **Serialization Accuracy**: Fixed `collectResponses()` in `Preview.cshtml` to select `input[type="radio"]:checked` within each criterion row rather than blindly calling `querySelector('.preview-score-input')` (which always returned the "Yes" radio button regardless of checked state). Radio value parsing correctly preserves numeric 0 (`value = 0` for "No", `value = 1` for "Yes", `null` for unselected).
     - **Scoring Engine Normalization**: Updated `AssessmentScoreCalculator` to evaluate criteria with binary Yes/No values properly: `NumericScore > 0` awards `MaxScore`, `0` awards `MinScore`.
     - **Request Deduplication**: Replaced dual `input` and `change` element listeners with clean event delegation on `#preview-form`: `change` fires immediately on radios/checkboxes/selects, while `input` is debounced by 250ms for text/number fields. Exactly 1 request is sent per user interaction.
     - **Stale Async Sequence Protection**: Added sequential request ID tracking (`currentCalculationId`) and `AbortController` cancellation to abort in-flight calculations when a new input occurs and ignore out-of-order stale responses.
  2. **BUG-411 (Template Active Checkbox Persistence & Archiving)**:
     - **Boolean Checkbox Persistence**: Removed `= true` default initialization from `UpdateTemplateRequest.IsActive` in `TemplateContracts.cs`. Added companion `<input type="hidden" name="IsActive" value="false" />` preceding the checkbox in `Index.cshtml`. Updated `TemplatesController.Update` to inspect form collection explicitly (`Request.Form.ContainsKey("IsActive")` and handle comma-separated fallback values), guaranteeing unchecking persists `IsActive = false` to SQL Server.
     - **Non-Destructive Archiving**: Implemented non-destructive soft archival in `TemplateService.ArchiveTemplateAsync` setting `template.IsActive = false`. Preserved immutable published versions (`ver.Status = TemplateStatus.Published`), only setting draft versions to `Archived`.
     - **Assignment Blocking**: Updated `TeacherFormService.AssignFormAsync` and `TeacherFormsController.Index` to strictly reject and filter out inactive/archived templates from new form assignments.
     - **UI Roster & Modal**: Added status badge distinguishing Active (`.tag.green`) and Archived (`.tag.muted`) in `Views/Templates/Index.cshtml`. Added "Archive" action button and `#modal-archive-template` confirmation dialog with CSRF protection delegating to `POST /templates/{id}/archive`.
- **Test Evidence**:
  - Authored `tests/EduScope.IntegrationTests/Phase4FinalHotfixTests.cs` with 4 SQL Server integration tests verifying all BUG-410 and BUG-411 scenarios.
  - Complete automated test suite: **132 passed, 0 failed (30 Unit Tests + 102 Integration Tests, 100% green)**.
  - Live headless browser automation script (`docs/browser_verification_puppeteer.cjs`) executed via Chromium/Edge with CDP request interception:
    - Template uncheck Active persisted to DB (`IsActive: false`), status tag verified as "Archived".
    - Template check Active persisted to DB (`IsActive: true`).
    - Archive modal confirmation verified (`IsActive: false`, badge "Archived").
    - Preview Yes/No toggle clicked: exactly 1 request per click, payload confirmed `numericScore: 0` for "No", `numericScore: 1` for "Yes".
    - Preview Rating clicked: exactly 1 request per click, payload confirmed `numericScore: 2` and `numericScore: 5`.
    - Recalculate Score button clicked: single request sent, displayed percentage updated to `87.5% (Earned 14 / 16 pts)`.

### Phase 3: Academic Structure & Scope Management
- **Status**: **Completed & Fully Reconciled**
- **Architecture & SaaS Hierarchy Enforced**:
  - Full institutional data hierarchy: `Organization` → `School` → `Branch` → `AcademicSession` → `AcademicTerm` → `GradeClass` → `ClassSection` → `StudentEnrollment`.
  - Implemented multi-branch scoping, teacher subject offerings, coordinator scope authorization rules, and student registry with permanent enrollment audit history.
- **Key Modules Implemented End-to-End**:
  1. **Academic Master Data (TSK-301)**:
     - Domain entities: `AcademicSession`, `AcademicTerm`, `GradeClass`, `ClassSection`, `SubjectMaster`.
     - Added EF Core Code First migration `20261117193836_Phase3AcademicStructure` and applied it to local SQL Server `EduScopeDb`.
     - Application service: `IAcademicStructureService` / `AcademicStructureService`.
     - REST API controller: `AcademicController` (`/api/v1/academic/sessions`, `/grades`, `/sections`, `/subjects`, `/offerings`, `/summary`).
     - Web UI: `AcademicController.cs` & `Views/Academic/Index.cshtml` with tabs (Classes & Sections, Subjects, Academic Sessions, Teacher Offerings), capacity progress bars, and modal dialogues to create sessions, grades, sections, subjects, and offerings.
  2. **Staff, Roles & Branch Scope Grants (TSK-302)**:
     - Identity and Domain synchronization for staff provisioning.
     - Application service: `IStaffManagementService` / `StaffManagementService`.
     - Scope grant management (`UserScopeGrant`): multi-branch assignments, role-specific grants, time-bounded grants (`EffectiveFromUtc` / `EffectiveToUtc`).
     - REST API controller: `StaffController` (`/api/v1/staff`, `/api/v1/staff/{userId}/scopes`).
     - Web UI: `StaffController.cs` & `Views/Staff/Index.cshtml` with role filters, staff roster table, "+ Add Staff Member" modal, and dynamic "Manage Scopes" modal allowing live scope assignment and revocation.
  3. **Students & Enrollments Module (TSK-303)**:
     - Student profile registry (`Student`) with demographics, guardian information, notes, and active status.
     - Enrollment tracking (`StudentEnrollment`) linking student, academic session, and class section with `EnrollmentStatus` (`Active`, `Promoted`, `Transferred`, `Withdrawn`).
     - Capacity enforcement: class section capacity limits (`Capacity`) checked prior to enrollment. Quota checking via `IFeatureEntitlementService` (`LimitKey.MaxEnrolledStudents`).
     - Historical preservation: Section transfer and advancement create new enrollment records, closing prior enrollments as `Transferred` or `Promoted` with audit reasons without overwriting history.
     - Application service: `IStudentEnrollmentService` / `StudentEnrollmentService`.
     - REST API controller: `StudentsController` (`/api/v1/students`, `/api/v1/students/{id}/enrollments`, `/transfer`, `/sections/{sectionId}/roster`).
     - Web UI: `StudentsController.cs` & `Views/Students/Index.cshtml` with search and section filter bar, "+ Enroll Student" modal, and "Student Profile, History & Transfer" modal displaying full historical logs and section transfer form.
  4. **Academic & Coordinator Scope Mappings (TSK-304)**:
     - Teacher-subject offering allocation: `TeacherSubjectMapping` linking session, section, subject, and teacher.
     - Coordinator scope evaluation engine: `ICoordinatorScopeService` / `CoordinatorScopeService`.
     - Rules:
       - Wildcard matching (null grade/subject/section grants branch-wide coordinator authority).
       - Additive union of multiple grants (any matching grant authorizes action).
       - Cross-branch denial and strict multi-tenant boundary checks.
     - REST API controller: `CoordinatorScopesController` (`/api/v1/coordinatorscopes/summary/{userId}`, `/my`, `/check-evaluation`).
  5. **Phase 3 Bug Fixes, Gap Analysis & Final Verification (TSK-305)**:
     - **BUG-301 Fixed (Session Activation & Checkbox Hotfix)**: Resolved initial session `IsCurrent` default issue and diagnosed the checkbox regression where a preceding hidden `<input type="hidden" name="IsCurrent" value="false" />` caused `IsCurrent=false&IsCurrent=true` on checked submissions, causing ASP.NET Core's `BooleanModelBinder` to take the first value (`false`). Removed duplicate hidden input in `Views/Academic/Index.cshtml`, added safe direct `Request.Form["IsCurrent"]` inspection in `AcademicController.cs` (checking `values.Any(v => v is "true" or "on" or "1")`), verified mutual exclusivity of active sessions in `AcademicStructureService`, and verified cross-branch isolation. Added 3 MVC form binding tests and 2 SQL Server integration tests.
     - **BUG-302 Fixed**: Added dedicated MVC action `POST /students/enroll-existing` and `#modal-enroll-existing` modal dialog to enroll existing student records into classes without duplicate registration errors; updated `TransferSectionAsync` to reject transfers on unenrolled students with an explicit domain exception; added `WithdrawStudentAsync` to support full student lifecycle; added warning banner in history modal for unenrolled students, hiding transfer form; updated `DatabaseSeeder.cs` to seed both enrolled and unenrolled students.
     - Published comprehensive gap analysis report at `docs/PHASE_3_REQUIREMENTS_GAP_ANALYSIS.md`.
     - Full test suite: **101/101 tests passing (17 unit + 84 integration, 100% green)**.
       - Additive union (multiple grants combine additively).
       - Strict cross-branch and cross-tenant denial.
     - REST API controller: `CoordinatorScopesController` (`/api/v1/coordinatorscopes/my-scope`, `/summary/{userId}`, `/check-evaluation`).
- **Automated Verification**:
  - Unit tests: Added `Phase3AcademicUnitTests` (5 new tests) covering wildcard coordinator rules, specific scope denial, additive union, student status transitions, and capacity boundaries. Total unit tests: 14/14 passed.
  - Integration tests: Added `Phase3AcademicTests` (6 comprehensive tests) running against real SQL Server `EduScopeDb` testing sessions, grade/section creation, subject duplicate validation, staff listing, scope grant assignment, coordinator evaluation permission checks, and student enrollment/transfer history. Total integration tests: 74/74 passed.
  - Full test suite: **88/88 tests passing (100% green)**.
- **Strict Stop Condition**: Phase 3 completed; stopping for user review before proceeding to Phase 4.

---

## Phase Execution Summary

### Phase 2 Hotfix: Authentication, Role-Based Redirects, Dynamic Menus & Platform Authorization
- **Status**: **Completed**
- **Root Causes Diagnosed & Resolved**:
  - **Problem A & D (Identity Scheme Collision)**: `services.AddIdentity<ApplicationUser, ApplicationRole>()` registered Identity authentication schemes with `DefaultChallengeScheme = IdentityConstants.ApplicationScheme`, whose default `LoginPath` was `/Account/Login` (which did not exist, returning HTTP 404). Furthermore, cookie authentication registered under `"Cookies"` was not recognized as the default challenge scheme, causing `[Authorize]` to challenge to `/Account/Login`.
    - *Fix*: Explicitly configured `AuthenticationOptions` in `EduScope.Web/Program.cs` setting `DefaultScheme`, `DefaultAuthenticateScheme`, `DefaultChallengeScheme`, and `DefaultSignInScheme` to `CookieAuthenticationDefaults.AuthenticationScheme`. Configured `ConfigureApplicationCookie` to also point `LoginPath` to `/auth/login` and `AccessDeniedPath` to `/auth/access-denied`.
  - **Problem B (Hardcoded `/dashboard` Redirect)**: `AuthController.cs` hardcoded `return Redirect("/dashboard")` on all logins without evaluating user roles.
    - *Fix*: Created centralized `ILandingPageService` / `LandingPageService` implementing deterministic role precedence (`PlatformAdmin` → `/platform`, `Owner` → `/organization/dashboard`, `Coordinator` → `/tasks`, `Teacher` → `/teacher-forms`, `Principal` → `/dashboard`). Created `/platform` home dashboard and `/organization/dashboard` with rich metrics and operational shortcuts.
  - **Problem C (Destructive Client-Side Overwrites & Static Sidebar)**: `_Layout.cshtml` had static sidebar links, and `TypeScript/main.ts` executed a client-side mock `filterNavigationByRole()` on every page load with default `this.currentRole = 'Principal'`, wiping out server-rendered user names, avatars, and navigation links.
    - *Fix*: Implemented `INavigationService` / `NavigationService` generating dynamic role-specific navigation sections in the server-side Razor layout. Refactored `main.ts` to respect server-rendered navigation and authoritative session metadata without client DOM tampering.
- **Security & Authorization Hardening**:
  - Applied `[Authorize]` across all 19 MVC controllers, preventing anonymous access to workspace and management pages.
  - Added role authorization to `PlatformController.cs`: `[Authorize(Roles = "PlatformAdmin")]` on `/platform` and `/platform/packages`, `[Authorize(Roles = "PlatformAdmin,Owner")]` on `/platform/organizations` and `/platform/subscriptions`.
  - Enforced tenant boundary checks on Owner queries, preventing cross-tenant information disclosure.
  - Secured demo persona switching: restricted to Development environment (`IWebHostEnvironment.IsDevelopment()` or `EnableDemoQuickLogin`), invalidating prior session cookies and establishing full authentic credentials.
- **Automated Tests**:
  - Added `Phase2HotfixAuthTests` with 26 integration tests covering authentication challenges, login/logout, role landing pages, dynamic navigation, tenant isolation, persona switching, and antiforgery token handling.
  - Test Suite Result: 77/77 tests passing (100% green).

### Phase 2: Multi-Tenant SaaS, Packages, Subscriptions & Security Verification
- **Status**: **Completed**
- **Security Gate Completed**:
  - **HTTPS Certificate Verification**: Removed all insecure certificate bypass callbacks (`DangerousAcceptAnyServerCertificateValidator`). Localhost development HTTPS is strictly verified via standard trusted root store (`CN=localhost`).
  - **API Authorization**: Enforced `[Authorize]` on `/api/v1/tasks` and `/api/v1/tasks/{id}`. Eliminated insecure `query.IgnoreQueryFilters()` bypass. Anonymous requests return HTTP 401 Unauthorized.
  - **Tenant & Branch Authorization**: Prevented `X-Branch-Context` header spoofing in `CurrentTenantContext.cs`. Header branch is strictly validated against database records and caller role scope (PlatformAdmin, Owner, Principal, or explicit UserScopeGrant). Unauthorized foreign headers are rejected and fall back to authentic claims.
  - **Cross-Tenant Isolation**: Seeded second tenant (`Beacon Education Network` / `beacon`). Greenfield users requesting Beacon tasks or data receive HTTP 404 (non-disclosing).
  - **Server-Side MVC Authentication**: Added genuine cookie authentication in `EduScope.Web` (`EduScope.Auth` cookie), `AuthController.cs`, and `Views/Auth/Login.cshtml` with 1-click persona quick login. Integrated `AuthHeaderHandler` to securely forward JWT Bearer token and active branch context to Web API.
- **SaaS Application Services & Entitlements**:
  - **`FeatureEntitlementService`**: Transactional quota enforcement under concurrency (`EnsureWithinQuotaAsync`), feature enablement (`IsFeatureEnabledAsync`), quota check API (`CheckQuotaAsync`), and aggregate resource usage calculations (`GetCurrentUsageAsync`).
  - **`TenantService`**: Organizations CRUD, code uniqueness, initial subscription assignment, and status transitions.
  - **`SchoolBranchService`**: School and branch management with transactional quota enforcement against `MaxSchools` and `MaxBranches`, and soft-delete safe archival preventing destructive data loss.
  - **`PackageService`**: Package catalog and version immutability (published versions cannot be altered; new version creates v2, v3, etc.).
  - **`SubscriptionService`**: Subscription lifecycle transitions (`Trial` → `Active` → `Grace` → `Suspended` / `Expired` / `Cancelled`) with zero data loss on expiration.
- **Web API Endpoints**:
  - `OrganizationsController` (`/api/v1/organizations`, `/api/v1/organizations/{id}`, `/usage`, `/status`)
  - `SchoolsController` (`/api/v1/schools`, `/api/v1/schools/{id}`)
  - `BranchesController` (`/api/v1/branches`, `/api/v1/branches/{id}`)
  - `PackagesController` (`/api/v1/packages`, `/api/v1/packages/{id}`, `/versions`, `/publish`)
  - `SubscriptionsController` (`/api/v1/subscriptions`, `/api/v1/subscriptions/{id}`, `/status`, `/current`)
- **MVC Platform Administration Console**:
  - `/platform/organizations` & `/platform/tenants`: Organization list, status badges, school/branch counts, Add Organization modal, Change Status modal.
  - `/platform/organizations/{id}`: Organization details, active plan card, quota progress bars, schools & campuses hierarchy with Add School and Add Campus modals.
  - `/platform/packages`: SaaS packages comparison cards, version history, limits, pricing, Create Package modal.
  - `/platform/subscriptions`: Subscriptions ledger, Assign Package modal, Status Transition modal.
  - Dynamic Topbar/Sidebar branding displaying active organization, branch, user initials, role, and logout control.
- **Automated Tests**:
  - `SecurityGateIntegrationTests`: 4 tests (401 on anonymous tasks, cross-tenant isolation, branch spoofing prevention, owner multi-school access).
  - `Phase2SaaSTests`: 3 tests (package version immutability, quota enforcement on MaxSchools returning 403 Forbidden, safe archival soft-deleting without data loss).
  - Solution test total: 51 tests (9 UnitTests + 42 IntegrationTests) 100% green.

### Phase 0: Repository Audit and Architecture Blueprint
- **Status**: **Completed**
- **Artifacts Completed**:
  - Audited `school_assessment_prototype.html`, `EduScope_PROTOTYPE_README.md`, screenshots, and starter kit files.
  - Verified local environment: .NET SDK 10.0.300 LTS, Microsoft SQL Server 2019 Developer Edition, `dotnet-ef` 11.0, Node.js v26.13.1, npm 11.20.0.
  - Created `AGENTS.md` with non-negotiable agent directives and Clean Architecture policies.
  - Authored comprehensive specifications in `docs/`:
    - `docs/PRODUCT_VISION.md`
    - `docs/REQUIREMENTS.md`
    - `docs/ROLE_PERMISSION_MATRIX.md`
    - `docs/MODULE_CATALOG.md` (M01 – M24)
    - `docs/ARCHITECTURE.md`
    - `docs/DATA_MODEL.md`
    - `docs/TENANCY_AND_SCOPE.md`
    - `docs/SAAS_PACKAGES_AND_SUBSCRIPTIONS.md`
    - `docs/ASSESSMENT_ENGINE.md`
    - `docs/WORKFLOW_AND_RECURRENCE.md`
    - `docs/API_CONTRACTS.md`
    - `docs/FRONTEND_GUIDELINES.md`
    - `docs/REPORTING.md`
    - `docs/SECURITY_AND_PRIVACY.md`
    - `docs/TEST_STRATEGY.md`
    - `docs/DEPLOYMENT.md`
    - `docs/DECISIONS.md` (ADRs 001–005)
    - `docs/CHANGELOG.md`
  - Created project trackers: `TASKS.md`, `IMPLEMENTATION_PLAN.md`, `PROGRESS.md`, `README.md`.

### Phase 1: Runnable Solution Foundation
- **Status**: **Completed**
- **Artifacts & Implementation Completed**:
  - Solution `EduScope.slnx` created with 8 projects following strict Clean Architecture dependencies.
  - `EduScope.Domain`: `AuditableEntity`, `BaseEntity`, `ITenantScopedEntity`, `IBranchScopedEntity`, `ISoftDeletable`, domain enums, and complete entity graphs for Tenancy, Packages, Subscriptions, Identity, Academic, Templates, Tasks, Assessments, and Quality.
  - `EduScope.Infrastructure`: `EduScopeDbContext` with EF Core 10, ASP.NET Core Identity integration, RowVersion concurrency tokens, SQL Server cycle prevention, decimal precision mappings, dynamic tenant & soft-delete Global Query Filters, `CurrentTenantContext`, `DatabaseSeeder`.
  - Database Migration: `InitialCreate` migration generated and successfully applied to local Microsoft SQL Server (`EduScopeDb`).
  - Database Seed: Fictional Platform Admin and Greenfield Public School organization seeded with schools, campuses, packages, users, templates, students, and tasks.
  - `EduScope.Api`: ASP.NET Core Web API on .NET 10 with JWT Bearer authentication, OpenAPI, RFC 7807 ProblemDetails, CORS, `AuthController` (`/api/v1/auth/login`, `/api/v1/auth/me`), and `HealthController` (`/api/v1/health`).
  - `EduScope.Web`: ASP.NET Core MVC host with full EduScope visual design system from the prototype (sidebar, topbar, cards, metric counters, responsive layout, phone preview simulation, bottom nav), Vite + TypeScript bundler compiling `TypeScript/main.ts` into `wwwroot/dist/bundle.iife.js`. Resolved IIFE export clobbering bug, added dynamic API base configuration, scaffolded all 19 functional module views with complete interactive navigation, and added topbar API connectivity smoke test.
  - Multi-Project Startup: Configured shared `EduScope.slnLaunch` profile (`EduScope - API + Web`) for simultaneous F5 debugging in Visual Studio 2026 (`EduScope.Api` on `https://localhost:7055` without browser; `EduScope.Web` on `https://localhost:7172` with browser auto-open).
  - Test Suite: 14 automated tests implemented and executing with 100% pass rate:
    - 9 Unit tests in `EduScope.UnitTests`: `AssessmentScoreCalculatorTests` (direct, derived, N/A denominator exclusion), `TemplateHierarchyTests` (cycle detection), `TaskRecurrenceTests` (weekly/daily weekend skipping, idempotency keys).
    - 5 Integration tests in `EduScope.IntegrationTests`: Real SQL Server tenant isolation (`SqlServerTenantIsolationTests`), live WebApplicationFactory API testing (`AuthApiIntegrationTests` including health probe, platform admin login, invalid credentials rejection, and school principal login with authenticated `/api/v1/auth/me` claims verification).
  - Documentation: Created `docs/LOCAL_DEVELOPMENT.md` with step-by-step Visual Studio 2026 execution instructions, URLs, seeded credentials, and troubleshooting.

### Phase 1B: MVC Frontend Routing, Navigation and Interaction Foundation
- **Status**: **Completed**
- **Artifacts & Implementation Completed**:
  - URL-Based Navigation: Created dedicated ASP.NET Core MVC controllers and views for all 19 functional modules (`DashboardController`, `TasksController`, `CalendarController`, `AssessmentsController`, `TeacherFormsController`, `ObservationsController`, `AcademicController`, `StudentsController`, `StaffController`, `TemplatesController`, `AssignmentsController`, `ReviewsController`, `CorrectiveActionsController`, `ReportsController`, `AnalyticsController`, `NotificationsController`, `SettingsController`, `AuditController`, `PlatformController`).
  - Canonical Routing: Supported browser Back/Forward, direct URL bookmarking, page refresh, and automatic root redirect (`/` -> 302 Found -> `/dashboard`).
  - Active Menu Highlighting: Sidebar and mobile bottom nav use semantic `<a>` anchor tags with active highlighting driven by `ViewBag.ActiveModule`.
  - Task Details & Evaluation View: Implemented `/tasks/{id}` (e.g. `/tasks/T-1001`) rendering real seeded data from SQL Server via Web API:
    - Task code, title, template info (`TMP-101`, v1), status badge.
    - Context card: target teacher/student, grade, subject, coordinator, school, campus, timeline dates.
    - Criteria rubric tree: hierarchical criteria display (`C1`, `C2`, `C3`, `C7`), response types, scoring modes, weights, and recorded responses.
    - Evaluator remarks.
    - Disabled submission controls with explicit notice for Phase 5 activation.
    - Return to task list button (`← Back to My Tasks`).
  - Web-to-API Client Service: Added `IEduScopeApiClient` and `EduScopeApiClient` in `EduScope.Web` consuming Web API endpoints (`/api/v1/tasks`, `/api/v1/tasks/{id}`) via typed `HttpClient`.
  - 404 & 403 Error Handling: Created styled `NotFound.cshtml` (for non-existent task records or invalid routes) and `AccessDenied.cshtml`.
  - Honest UI State: Unimplemented actions and future workflow buttons badged with planned milestone phases (`[Phase 4]`, `[Phase 5]`, `[Phase 6]`, `[Phase 7]`) instead of misleading dummy success toasts.
  - TypeScript Recompilation: Updated `TypeScript/main.ts` navigation and route mapping, compiled to `wwwroot/dist/bundle.iife.js` in 154ms.
  - Test Suite Expansion: Added 22 MVC routing integration tests and 3 Tasks API integration tests. Total automated tests increased from 14 to **43 passing tests (0 failures)**.
  - Documentation: Authored `docs/FRONTEND_ROUTING.md`.

---

## Next Exact Actions (Pending Manual Acceptance & Paused Backlog)
- [x] **Phase 5.5.4 Manual Acceptance (`TSK-520`)**: Formally accepted by Product Owner on December 3, 2026 (`MT-554-01`–`MT-554-09`: ALL PASS) and merged into `main` (`9b4348f6a18241daf3f38da33f0748086668e313`).
- [~] **Phase 5.5.5 (`TSK-521` — Conditionally Accepted)**: Print Stylesheet & Clean Observation Sheets conditionally accepted for development progress on Dec 3, 2026 (blank rubric hiding & mobile nav exclusion confirmed; `PRINT-DEBT-01`..`PRINT-DEBT-04` deferred; merged to `main`).
- [ ] **Phase 6 (`TSK-601`..`TSK-603` — Strictly Paused)**: Multi-tier approvals, observation release policies & teacher acknowledgement, and Corrective Actions Tracker (do not begin until authorized).
