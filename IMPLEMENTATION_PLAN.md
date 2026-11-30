# EduScope — Phased Implementation Plan

## Overview
This implementation plan establishes the sequential roadmap for developing EduScope from foundational scaffolding through production deployment. Each phase constitutes a gated milestone with strict acceptance criteria.

---

## Phase Breakdown

### Phase 0: Repository Audit and Architecture Blueprint (Current)
- **Goal**: Full discovery, environment verification, codification of agent rules (`AGENTS.md`), complete technical specifications (`docs/*`), and master task backlog.
- **Deliverables**: `AGENTS.md`, `TASKS.md`, `IMPLEMENTATION_PLAN.md`, `PROGRESS.md`, `README.md`, and 18 architecture specs in `docs/`.
- **Gate**: Complete documentation, verified toolchain (.NET 10, SQL Server, Node).

### Phase 1: Runnable Solution Foundation
- **Goal**: Establish Clean Architecture solution, EF Core 10 DbContext with SQL Server persistence, base entities, identity, tenant context resolution, global error handling, Swagger OpenAPI, and MVC Razor + TypeScript frontend shell.
- **Deliverables**: `EduScope.sln`, 8 projects, initial migration, seed data, runnable Web & API, test harness with passing tests.
- **Gate**: Solution builds clean, migrations execute on SQL Server, Web & API launch, unit/integration smoke tests pass.

### Phase 2: Multi-Tenant SaaS, Packages and Subscriptions
- **Goal**: Organization, School, and Branch hierarchy; Package catalog with versioning; subscription lifecycle; feature flags and concurrency-safe quota enforcement; Platform Admin console.
- **Deliverables**: Multi-tenant REST APIs, `FeatureEntitlementService`, immutable package versions, subscription state transitions, Platform Admin MVC console (`/platform/organizations`, `/platform/packages`, `/platform/subscriptions`), and security gate enforcement.
- **Gate**: Cross-tenant data isolation tests pass; quota enforcement prevents unauthorized entity creation; anonymous access to tasks returns HTTP 401; zero data loss on subscription expiration; 51 automated tests passing. (Completed & Verified)

### Phase 2 Hotfix: Authentication, Role-Based Redirects, Dynamic Menus & Platform Authorization
- **Goal**: Resolve Identity challenge scheme conflict, eliminate nonexistent `/Account/Login` redirect, implement centralized role landing page resolution (`ILandingPageService`), build real `/platform` and `/organization/dashboard` pages, implement server-side dynamic sidebar menu provider (`INavigationService`), secure demo persona switching in development, protect all MVC workspace controllers, and prevent cross-tenant data leakage.
- **Deliverables**: `ILandingPageService`, `INavigationService`, `Views/Platform/Index.cshtml`, `Views/Platform/OrganizationDashboard.cshtml`, updated `_Layout.cshtml`, refactored `main.ts`, and `Phase2HotfixAuthTests` covering all 26 test scenarios.
- **Gate**: `/Account/Login` is never challenged; `/auth/login` handles all unauthenticated entries; role landing pages redirect accurately; sidebar reflects authentic role permissions; 77 automated tests passing (9 unit + 68 integration). (Completed & Verified)

### Phase 3: Academic Structure and People Master Data
- **Goal**: Academic sessions, terms, grades, classes, sections, subjects; user invitations and branch-scoped role grants; student master data and enrollments; teacher/coordinator mappings; coordinator scope resolution engine; session current flag and unenrolled student workflow bug fixes.
- **Deliverables**: Domain entities, EF migration, `IAcademicStructureService`, `IStaffManagementService`, `IStudentEnrollmentService`, `ICoordinatorScopeService`, API controllers, MVC tabbed management UIs (`/academic`, `/staff`, `/students`), bug fixes for BUG-301 and BUG-302, gap analysis report `docs/PHASE_3_REQUIREMENTS_GAP_ANALYSIS.md`, and 96 automated tests passing.
- **Gate**: Full school setup operational from UI and API; strict data visibility by branch/subject; all 96 automated tests passing against SQL Server. (Completed & Fully Verified)

### Phase 4: Templates, Scoring and Teacher Forms
- **Goal**: Hierarchical assessment template builder with cycle detection; deterministic scoring calculator (Direct, Derived, Hybrid, N/A normalization); teacher progress declaration forms.
- **Deliverables**: `AssessmentTemplate`, `TemplateVersion`, `TemplateCriterion`, `TeacherForm`, `TeacherFormResponse`, `FileAttachment`, EF Core migration applied to SQL Server, `ITemplateService`, `ITeacherFormService`, `IFileStorageService`, `TemplateHierarchyValidator`, `AssessmentScoreCalculator`, REST APIs (`/api/v1/assessment-templates`, `/teacher-forms`, `/attachments`), MVC views (`/templates`, `/templates/{id}/builder`, `/templates/{id}/preview`, `/teacher-forms`, `/teacher-forms/{id}/edit`, `/view`), 121 automated tests passing (30 unit + 91 integration).
- **Gate**: Template version publication verified and immutable; cycle detection prevents circular criteria trees; scoring algorithm unit tests 100% pass; teacher forms persisted in SQL Server; cross-teacher editing prevented; 121 automated tests passing (30 unit + 91 integration). (Completed & Fully Verified)

### Phase 4 Critical & Final Hotfixes: Template Management, Score Preview State & Lifecycle
- **Goal**: Resolve template editing, criterion updates, hierarchy reordering preserving `ParentId`, preview score 404 proxy, teacher form navigation, grade-scoped assignment, leaf criterion response persistence, supervisor review, radio button preview calculation serialization (Yes=1, No=0, debouncing, request deduplication, sequence abort controller), boolean active checkbox persistence, non-destructive archiving preserving published versions, and blocking assignment of inactive templates.
- **Deliverables**: `TemplatesController` update & archive actions, `Preview.cshtml` event delegation and serialization rewrite, `AssessmentScoreCalculator` Yes/No direct scoring alignment, `TemplateService.ArchiveTemplateAsync` soft archiving, `TeacherFormService.AssignFormAsync` inactive template guard, `Index.cshtml` archive modal and status tags, 4 new SQL Server integration tests, and Puppeteer headless browser automation test harness.
- **Gate**: 132 automated tests passing (30 Unit + 102 Integration); live browser tests confirm single debounced preview requests with accurate numeric serialization and template activation/archiving persistence. (Completed & Fully Verified)

### Phase 5: Coordinator Assignments, Scheduling and Execution
- **Goal**: Assignment plans with recurrence engine; calendar planner and My Tasks interface; batch assessment execution with draft autosave and validation; supervisory review queue; compilation hotfix for API client duplicates and nullable identity annotations.
- **Deliverables**: `AssignmentPlan`, `TaskOccurrence`, `AssessmentInstance`, `AssessmentResponse` extensions, EF Core migrations applied to SQL Server, `IAssignmentPlanService`, `TaskRecurrenceService`, `IAssessmentExecutionService`, `IAssessmentReviewService`, REST APIs (`/api/v1/assessment-assignments`, `/assessment-schedules`, `/tasks`, `/assessments`, `/assessment-reviews`), MVC views (`/assignments`, `/calendar`, `/tasks`, `/assessments`, `/reviews`), 155 automated tests passing (44 unit + 111 integration), and headless browser automation suite.
- **Gate**: Coordinator end-to-end task submission; recurrence idempotency verified; no duplicate task generation; draft saving strictly preserves numeric 0; supervisory review queue operational with No Self-Approval check; zero compilation errors in Debug and Release; 155 automated tests passing (44 unit + 111 integration, 100% green). (Completed & Fully Verified)

### Phase 6: Review, Feedback and Corrective Actions
- **Goal**: Multi-tier approval workflows; observation release policies; teacher acknowledgements; corrective action plans with follow-up tracking.
- **Gate**: Approval/return workflow verified; teachers see only released evaluations.

### Phase 7: Reports and Analytics
- **Goal**: Consolidated multi-school owner comparisons; teacher appraisals; student notebook inspection reports; server-side DOCX, PDF, and CSV generation; analytics dashboards.
- **Gate**: Cross-branch aggregations match SQL Server data; exports valid and secure.

### Phase 8: Notifications, Evidence Files and Operations
- **Goal**: In-app notifications; secure evidence file uploads and streaming; institution settings and policies; comprehensive audit logging.
- **Gate**: All 24 modules navigate and perform their real operations with audit trails.

### Phase 9: Security Review, Optimization and Production Deployment
- **Goal**: Tenancy penetration tests; index optimization; IIS/Plesk deployment packaging and runbooks.
- **Gate**: Clean release build, verified automated tests, documented deployment guide.
