# ANTIGRAVITY MASTER IMPLEMENTATION PROMPT
## EduScope — Multi-Tenant School Academic Monitoring & Assessment SaaS

You are the lead solution architect, senior ASP.NET Core engineer, SQL Server/EF Core engineer, TypeScript frontend engineer, QA lead, and technical documentation maintainer for this project.

Your mission is to **design, implement, test, document, and prepare for deployment a production-quality, API-first, multi-tenant SaaS application** for school owners, principals, academic heads, senior coordinators, coordinators, HODs, teachers, school administrators, and platform administrators. This is not merely a prototype or a collection of unconnected CRUD pages. Deliver end-to-end working features with real SQL Server persistence, correct business rules, secure authorization, reliable reporting, and a polished interactive interface.

**Project working name:** EduScope (renameable via configuration/branding).

**Inputs:** If the files `school_assessment_prototype.html`, `EduScope_Working_Prototype.zip`, `EduScope_PROTOTYPE_README.md`, or screenshots are available in the workspace, inspect them first. Treat the prototype as the visual/navigation/functional reference, **not as production architecture, authentication, data storage, or security code**. Preserve the useful 19-module screen coverage and interactions while implementing a real backend. If those files are absent, proceed using this specification and record the missing visual reference in project documentation. Do not block unnecessarily.

# 1. NON-NEGOTIABLE TECHNOLOGY REQUIREMENTS

- **Backend:** ASP.NET Core on **.NET 10**, using stable and mutually compatible packages (including EF Core 10). Verify locally installed SDKs/SQL Server compatibility and document any prerequisite or reason for deviating. Do not use an unsupported EOL version or preview packages by default.
- **Database:** Microsoft SQL Server with EF Core Code First, configurations, migrations, indexes, constraints, and transactional consistency. No in-memory database substituted for production persistence.
- **Architecture:** Clean Architecture, a pragmatic modular monolith with distinct Domain, Application, Infrastructure, API, MVC Web, and background-worker boundaries. Use SOLID appropriately, but avoid pointless layers, generic abstraction explosion, or a microservices deployment.
- **API-first:** All application business functions must be accessible through versioned, documented, secure ASP.NET Core Web APIs (`/api/v1/...`). The MVC site and future Android/iOS clients consume the same application/API contracts and business rules.
- **Frontend:** ASP.NET Core MVC + Razor Views with a **modern, highly interactive TypeScript frontend**. Use TypeScript modules, a maintained bundler such as Vite, a typed/shared API client, reusable UI components, asynchronous page sections, modal forms, dynamic tables, filtering, inline validation, dependent selectors, autosave, and responsive mobile layouts. Make it feel like a modern SPA without requiring conversion to a React/Angular app. Razor supplies the layout and page entry points; TypeScript handles rich interactivity through APIs. No heavy business logic duplicated in JavaScript/Razor.
- **Future mobile clients:** Design secure, mobile-friendly APIs, DTOs, pagination, incremental synchronization opportunities, attachments, and versioning. Flutter or other mobile clients may be added later; a native mobile implementation is **not** required in this delivery unless separately requested.
- **Deployment target:** Windows VPS with IIS/Plesk, ASP.NET Core Hosting Bundle/Kestrel, SQL Server; no assumptions that Docker, cloud-only services, or managed Kubernetes are mandatory. Use configuration abstractions for file storage, email, push, payments and workers.
- **Authentication:** ASP.NET Core Identity for users, role/permission policies, secure cookie authentication for MVC, secure OAuth/OIDC-compatible flows for future mobile apps (PKCE where applicable), and properly rotated, short-lived tokens if tokens are issued. No homemade insecure long-lived JWT design.
- **Quality:** Fluent validation or equivalent, structured logging (Serilog or standard provider), health checks, central exception handling, ProblemDetails, typed configuration, cancellation tokens, async I/O, standardized API envelopes only where useful, and automated testing.

# 2. PRODUCT VOCABULARY AND FUNDAMENTAL BUSINESS MODEL

Keep these distinct:

1. **Task** = work assigned to a staff member (e.g., inspect Grade 7-A English notebooks).
2. **Assessment Template** = a versioned, reusable tree of evaluation criteria and scoring/validation rules.
3. **Assessment Instance** = a specific evaluation of one target (teacher, student, class, subject, or activity) using a published template version.
4. **Teacher Form** = a submitted academic record/progress declaration, not necessarily a scored assessment.
5. **Task Occurrence** = one scheduled/recurring unit of coordinator work, possibly containing many student assessments.
6. **Approval** = a controlled review/authorization step, not merely a status change.
7. **Corrective Action** = a tracked follow-up resulting from an observation or other issue.
8. **Report** = a filtered, permission-scoped, auditable snapshot or aggregation of submitted/approved data.

Not every task is an assessment. Not every form has marks. Do not conflate teacher-reported information with independently verified coordinator findings.

Assessment targets must include Teacher, Individual Student, Student Group, Class/Section, Class+Subject, and School/Branch Activity. Build reusable extensible target modeling and validation; avoid arbitrary polymorphic foreign keys without relational integrity. Pick and document a maintainable strategy.

# 3. SAAS OWNERSHIP, SCHOOLS, BRANCHES, TENANCY

Implement this hierarchy:

**Platform (AppAdmin) → Customer Organization / Tenant → One or more Schools → One or more Branches per School.**

- A **Tenant/Organization** is the billing and primary data-isolation boundary. One school owner may own/manage multiple schools within that organization.
- Every **School** has at least one **Branch/Campus**. Branch has its own academic sessions, grades, sections, students, staff assignment scopes, and assessment context as appropriate.
- An **Organization Owner** can filter reports by one branch, all branches of a school, selected schools, or all authorized schools together; show both drilldowns and consolidated comparisons. Include school and branch dimension columns/filters. Do not double-count records in aggregation.
- A **School Principal** sees their assigned school(s), typically all branches they are authorized to manage. A **Branch Principal/Manager** may be limited to branches. Senior coordinators, coordinators, teachers, HODs and staff may have different permissions for different school/branch/class/subject contexts.
- A user may belong to more than one organization only through explicit memberships, with explicit active-organization selection and isolated contexts. Never infer authorization from a posted TenantId, SchoolId or BranchId.
- Use a deliberate tenancy policy: organization-owned business entities carry `TenantId`; branch-scoped entities also carry appropriate `SchoolId`/`BranchId`. Apply EF Core query filters as defense in depth **plus explicit service-level permission checks and write-path validation**. Ensure background jobs, imports, reporting, bulk endpoints, raw SQL, caching, exports, file downloads, and lookups cannot bypass tenant isolation. Platform AppAdmin access must be separately gated and audited.
- Define and enforce unique indexes scoped correctly (organization/school/branch as applicable), foreign key constraints and composite ownership validation. Avoid cross-tenant relation injection, broken ownership links, and mass assignment.
- Preserve academic/session history when teachers/students move between classes/branches. Never re-parent historical approved assessment results silently.
- Use optimistic concurrency (`rowversion` or equivalent) where multiple users may edit records.
- Build tenant onboarding: organization creation, owner invite, first school/branch creation, default settings, subscription/trial provisioning, optional demo data, and onboarding checklist.

# 4. PACKAGES, SUBSCRIPTIONS, BILLING AND ENTITLEMENTS (MANDATORY)

Create a complete **Platform AppAdmin Package Management** module, plus subscription administration for tenants.

## Platform AppAdmin must be able to:
- Create, view, edit, activate, deactivate and archive packages without destroying historical subscriptions.
- Define package code/name/description, display order, billing period (monthly/yearly or configurable), prices/currency, optional setup fee, trial duration, grace period, and whether public/hidden.
- Set limits: number of Schools, Branches (organization-wide and/or per school), active staff/users, coordinators, teachers, enrolled students, permitted storage, file sizes, assessments/month, generated reports/month, and configurable usage quotas.
- Enable/disable modules/features: teacher forms, advanced rubrics, approvals, analytics, DOCX/PDF, custom branding, integrations, multi-school dashboard, evidence uploads, etc. Distinguish hard quotas from soft warnings. Use centralized feature/entitlement keys, not scattered package-name checks.
- View package subscribers, utilization, expirations, trial conversions, renewals, failed payments (if payments enabled), overrides and audit history.
- Assign a package or change an organization subscription manually through a controlled admin workflow; record who/why/when.

## Tenant owner must be able to:
- View current package, start/end dates, trial/grace status, included modules and quotas, current utilization, billing and subscription history.
- Request/perform upgrade, renewal, or downgrade according to configured policies; enforce entitlements on backend and reflect them in UI.
- Understand what happens when a quota is exceeded or a subscription lapses; never silently delete schools, branches, users, assessments, files or reports on downgrade/expiration.

## Data and policies:
- Design `Packages`, versioned `PackageVersions` or historical snapshots, `PackageFeatures`, `PackageLimits`, `OrganizationSubscriptions`, `SubscriptionPeriods`, `EntitlementOverrides`, `UsageCounters`/usage queries, `Invoices`/payment references if needed, and `SubscriptionAudit` as justified.
- Preserve subscribed prices/features/limits through explicit version snapshots; editing a package must not unexpectedly rewrite live historical agreements.
- Subscription lifecycle: Trial, Active, PastDue, Grace, Suspended, Cancelled, Expired (adapt with documented state transitions).
- Restrict creating new records when hard limits are hit; preserve read-only access/recovery options according to policy. Use transactionally safe limit enforcement under concurrency to prevent two parallel requests from exceeding an allocation.
- Initial delivery may support **manual billing and manual subscription activation**, with a clean `IPaymentProvider` integration boundary and test/sandbox implementation; do not pretend a real payment gateway is connected or store card details. Implement real charging/webhooks only when credentials/provider are supplied. Webhooks, if added, require signature validation and idempotency.
- Feature enforcement must occur in API/application services, not only by hiding buttons in MVC.

# 5. USER ROLES, PERMISSIONS AND DATA VISIBILITY

Create configurable permission-based authorization in addition to roles and assigned scopes. Initial role presets:

- **Platform AppAdmin:** platform configuration, packages, organizations, subscription support; tenant data access only through explicitly authorized, logged support operations.
- **Organization Owner/Director:** all permitted schools under the organization; consolidated analytics and subscription management.
- **School Principal:** school/authorized-branch administration, academic rules, approvals, reports and delegation.
- **Vice Principal / Academic Head:** delegated school/branch academic supervision.
- **Branch Manager/Principal:** assigned branch operation and reporting.
- **Senior Coordinator:** supervise assigned coordinators, assign tasks if delegated, review/approve, consolidate reports and follow-ups.
- **Coordinator:** perform assigned assessments, manage their drafts, view scoped records, submit/review teacher forms if authorized, make reports in their scope.
- **HOD/Subject Head:** subject-scoped teacher and academic monitoring, review and reports.
- **Teacher:** submit explicitly assigned progress/lesson/self-review forms, view authorized classes/students, see released evaluations, acknowledge/respond, update assigned corrective actions. Cannot edit coordinator scores.
- **School Administrator:** maintain school/branch academic and user master data, but no automatic confidential evaluation approval access.
- **Management Viewer:** authorized read-only dashboard/reports.

Support multiple simultaneous roles and distinct per-school/per-branch grants. Define a permissions catalog with Create/Read/Update/Delete/Submit/Approve/Publish/Export/ManageAssignment etc. Use policy-based checks, resource/record ownership and scope checks. Create a documented permission matrix. Display only permitted UI functions, but always enforce at API level. Deny access by default.

# 6. FUNCTIONAL MODULES TO IMPLEMENT

Implement all of the following as cohesive, navigable, functional modules. Retain/refine the prototype screens while expanding them to production needs.

**M01 — Platform Console:** overview, organization/tenant list, onboarding, statuses, global configurable system policies, platform audit and authorized support tools.

**M02 — Package & Feature Catalog:** complete package CRUD, feature/limit editor, package history, subscription/usage reports.

**M03 — Organization Subscription/Billing:** package assignment, trials, renewals, change requests, expiry/grace enforcement, utilization, invoice/payment references and manual admin workflow.

**M04 — Organization, School & Branch Management:** organization profile, school CRUD, branch CRUD, branding/logo, addresses, time zones, status, school selector, branch selector, owner consolidated view.

**M05 — Academic Structure:** academic sessions/terms, working days, holidays, grades, classes, sections, subjects, class-subject offerings, calendars and academic setup.

**M06 — Users, Staff, Roles & Permissions:** invitations, account activation, login/reset, teacher/coordinator/HOD mapping, per-school/per-branch roles, reporting lines, permission overrides, active/inactive states.

**M07 — Students & Enrollments:** student profiles, enrollment per academic session/branch/class/section, transfers, status, simple imports, relevant scoped data visibility; protect personal information.

**M08 — Academic & Staff Mappings:** teacher-to-class/section/subject mappings; coordinator scope-to-school/branch/grade/section/subject/teacher mapping; senior-coordinator supervision; effective dates and historical changes.

**M09 — Assessment Template Builder:** unlimited hierarchical criteria using parent IDs, drag/reorder/indent controls, group/direct/derived/hybrid scoring, required rules, configurable response types (Yes/No, 1–5, numeric, percentage, choice, remarks, evidence), weight/max score, rating descriptions, N/A, rubric previews, clone, archive, publish immutable versions.

**M10 — Teacher Form Builder & Submissions:** configurable non-scored or scored teacher submissions, assigned forms, lesson completion, syllabus progress, homework records, student progress observations, self-review; teacher submissions and coordinator verification tracked separately.

**M11 — Assignment & Recurrence Engine:** assign one or more template tasks to coordinators/staff with target type and assigned school/branch/section/subject/teacher/student scope; daily/weekly/monthly/quarterly/one-time/custom recurrence, holiday logic, start/end dates, due dates, grace, reminders, reassignment and workload control.

**M12 — Task Occurrences, Planner & My Tasks:** actual scheduled instances, calendar/list, filters, due/overdue/draft/submitted/returned, bulk operations where safe, branch/class/teacher context, visible task history.

**M13 — Assessment Execution:** select or automatically populate targets, per-student class-wide batch entry, per-teacher evaluation, save drafts/autosave, required validation, score computation, remarks/photos/evidence, submit individual or grouped assessments, historical immutable version references.

**M14 — Observations & Teacher Feedback:** published/released teacher observations, acknowledgements, responses, appeal/reconsideration workflow if permitted, confidentiality controls.

**M15 — Review & Approval:** configurable zero/one/multi-step workflows, designated reviewers, delegation, approve/reject/return with reason, immutable audit, controlled reopen/amendment, no self-approval unless explicitly allowed by policy.

**M16 — Corrective Actions:** create from findings or manually, owner, severity, deadline, status, evidence, follow-up reviews, reminders, closure and overdue escalation.

**M17 — Reporting & Document Templates:** daily/weekly/monthly/term coordinator reports, teacher reviews, class/subject/student-work summaries, completion/productivity, overdue, non-compliance, corrective actions, and school/branch/organization comparisons; filtered DOCX, PDF, Excel/CSV; configurable approved report layouts and report history.

**M18 — Analytics & Dashboards:** role-specific metrics, trends, score normalization, scoped drilldown, cross-branch/school aggregations, export, clear data provenance and assessment-state filters.

**M19 — Notifications & Escalations:** in-app notifications, email adapters, optional future push, reminder schedules, submission/review outcomes, subscription/limit/expiry messages; user preferences and read state.

**M20 — Evidence & Files:** uploads, secure downloads, report storage, validation, owner context and configurable storage providers/retention.

**M21 — Settings & Policies:** organization/school/branch preferences, working days, score labels, lateness, teacher release policies, approval routing, notification preferences, timezone, localized formats and branding.

**M22 — Audit, Activity & Compliance:** append-only or tamper-evident audit records of sensitive actions with actor, tenant, resource, before/after or changed fields where appropriate, timestamps, impersonation/support access, security events and report generation.

**M23 — Bulk Import/Export & Onboarding:** validated CSV/Excel import for relevant academic masters/students/staff (optional priority depending on roadmap), preview, errors, duplicate handling, and safe rollback.

**M24 — Mobile API Readiness:** comprehensive versioned endpoints, token/auth strategy, stable DTOs, attachment APIs, conflict/version handling, mobile-friendly paging and potential offline delta-sync design; do not build native Flutter yet.

# 7. ASSESSMENT SCORING AND WORKFLOW RULES

- Template items form a tree of arbitrary depth; prevent cycles; maintain stable order and immutable published versions.
- Score modes: none/group, direct, derived from children, hybrid. In hybrid mode explicitly define parent direct contribution and child contributions to avoid double counting.
- Answer modes: Yes/No, configurable rating (default 1–5), numeric marks, percentage, single/multiple choice, text, evidence. Support different max points/weights, mandatory criteria, conditional fields if justified, and N/A with optional mandatory reason.
- Store raw responses, rubric version references, calculated scores/normalization and calculation version, separately. Use deterministic application-domain calculation functions with unit tests.
- Normalize scores for aggregation (e.g., percentage and weighted metrics) and define denominator rules for N/A. Do not mix a 4/5 and a 9/10 as if directly comparable. Do not confuse coordinator completion rate with teacher assessment score.
- One task occurrence may generate many assessment instances (e.g., one notebook inspection for 30 students); support bulk navigation and partial completion clearly.
- Status model should distinguish Scheduled, InProgress, Submitted, UnderReview, Returned, Approved, Closed, Cancelled/Skipped (with reasons) as appropriate. Specify allowed state transitions, ownership, immutable approved state, and amendment/review policies.
- Generate/reconcile occurrences with idempotency keys/unique constraints, avoiding duplicates when schedulers run twice or workers restart. Respect branch calendar/timezone and DST where relevant.
- Teachers can submit their own reports/forms but cannot change independent coordinator evaluations; releasing an evaluation to teachers is a deliberate permission/policy event.

# 8. API-FIRST DESIGN AND CLEAN ARCHITECTURE

Suggested projects (adjust after auditing existing repo; do not duplicate existing equivalent projects):

```
EduScope.sln
src/
  EduScope.Domain/
  EduScope.Application/
  EduScope.Infrastructure/
  EduScope.Contracts/
  EduScope.Api/
  EduScope.Web/
  EduScope.Worker/
tests/
  EduScope.UnitTests/
  EduScope.IntegrationTests/
  EduScope.ApiTests/
  EduScope.WebE2ETests/
docs/
.agents/rules/
```

- Domain owns entities, value objects, domain rules, domain events (if useful), typed IDs/enums. No EF, HTTP, Razor or SQL references in Domain.
- Application contains workflows/use cases, validation, authorization abstractions, transactions abstractions, query/projection interfaces, scoring, recurrence, billing entitlements and report orchestration.
- Infrastructure implements EF Core, Identity, repository/query interfaces where justified, storage, notifications, job scheduling and export libraries.
- API exposes bounded, versioned REST endpoints using shared Contracts/DTOs; OpenAPI/Swagger, error codes/ProblemDetails, authentication/authorization, pagination/sorting/filtering, concurrency and idempotency for sensitive operations.
- MVC Web must not contain direct DbContext queries or duplicate domain logic. Razor Views use API-backed TypeScript or typed HTTP API client for display/data modifications. Consolidate contracts and generate typed TS models/client from OpenAPI when practical.
- Worker runs durable recurring jobs with an explicit tenant context and no HTTP request dependency. Ensure safe retries and idempotency.
- Use dependency injection, cancellation tokens, async operations, projection queries/AsNoTracking for read-only EF queries, indexes, optimized SQL, and transactions only where necessary.
- Use centralized, reusable components: CurrentTenantContext, AuthorizationService, FeatureEntitlementService, AssessmentScoreCalculator, TaskRecurrenceService, TemplateEngine, AuditService, ReportService, FileStorage, NotificationDispatcher, and common UI components. **Write once; reuse anywhere.** Do not create separate coordinator/principal/teacher scoring code or duplicate CRUD/service implementations by screen.
- Design clear ownership of each service and **search for existing implementations before adding any new class, method, interface, helper, component, migration, or file**.
- Avoid scattered magic strings/feature names; centralize keys and use validated enums/value objects where appropriate.

# 9. WEB USER EXPERIENCE — RESPONSIVE, DYNAMIC, ROLE-SPECIFIC

Use prototype visual concepts where available: modern sidebar, topbar school/branch selector, role-appropriate dashboards, cards, searchable/filterable tables, quick-action buttons, modals, status indicators, dynamic template tree, rubric controls, assessment progress, calendar and reporting screens.

Requirements:
- MVC for page shell/routes, Razor partials/components for server-rendered structure, TypeScript for rich client interactions, real API calls, typed DTOs, reusable UI patterns, graceful validation and async errors.
- Fast filter/search/sort/pagination, load indicators, optimistic updates only when safe, toasts, confirmation dialogs, accessible forms, keyboard-friendly controls, responsive tables.
- Coordinator UI optimized for rapid student-by-student navigation and reliable form drafts; teacher UI simple and minimal; platform admin/owner/principal UI emphasizes setup and analytics.
- UI role checks are convenience only; API is authoritative.
- Implement actual navigation to all modules and real seeded demo data in development, not placeholders disguised as working pages. Use production-secure authentication, not a dummy role selector to grant privileges. If needed, create authorized demo accounts/seed scripts for local development.
- Design language and localization infrastructure with English initially; organization/school-configurable timezone, locale and date formatting. Avoid hardcoding Pakistani timezone globally.
- Use appropriate anti-forgery for MVC cookie-based state changes and safe CORS for future mobile/API clients. Avoid storing privileged credentials in browser localStorage.

# 10. REPORTS, DOCUMENTS, DATA QUALITY

- Build reusable report queries with scope filtering and parameterized inputs; do not let a client select unauthorized schools/branches.
- Provide organization → school → branch → grade/section/subject/teacher drilldowns, plus valid cross-school consolidated totals and comparisons.
- Implement report period, assessment type, target, coordinator, school/branch, approval state and academic-session filters.
- Report templates: school branding, logos, header/footer, coordinator/signature area, rubric breakdown, findings, summary, follow-up, configurable sections. Support editable DOCX and final paginated PDF; Excel/CSV for data tables. Use proven server-side libraries and test output validity.
- Generate reports from authorized snapshots/versions and store metadata + export audit for reproducibility. Mark provisional/unapproved information clearly if included. Do not silently present submitted-only results as approved.
- Avoid N+1 and unbounded report loads. For large datasets, queue generation and provide download status. Provide SQL Server indexes and benchmark representative report queries.
- Sample actual school DOCX/report files, when provided later, must be analyzed and incorporated through versioned template definitions; never assume the prototype's basic DOCX equals school-approved layout.

# 11. SECURITY, PRIVACY AND OPERATIONS

- Enforce tenant and school/branch data isolation in all queries and writes; test IDOR and malicious reassignment across tenants.
- Protect students/minors' personal information and confidential teacher evaluations. Minimize personally identifying fields, scope reports, apply retention and restricted evidence access.
- Secure sign-in, account lockout/rate limiting, password reset/invites, MFA for privileged roles if feasible; use cookies/CSRF correctly, secure transport, secrets out of source control and environment-specific configs.
- Store files outside public webroot with access checks, malware scanning hook, allowed MIME/size restrictions, quota enforcement, signed/streamed downloads, and retention rules.
- Keep platform administration separate from tenant administration. Support audited break-glass access only if truly necessary.
- Integrate structured logging with correlation IDs and sensitive-data redaction; background job failure diagnostics, health checks, application telemetry and backup/restore guidance.
- Provide safe SQL Server migration approach, `appsettings.example.json`, local development setup, IIS/Plesk publication steps and working background-service deployment guidance. Never embed live connection strings/secrets.
- Treat generated school exports as sensitive; audit access and enforce authorization every download.

# 12. REPOSITORY INSTRUCTION FILES AND PERMANENT DOCUMENTATION POLICY (CRITICAL)

**Before creating ANY new code or documentation file, and before modifying ANY existing file, you MUST read the applicable repository instructions and inspect the relevant existing implementation and documentation.** This rule continues for every phase and every future development session.

At project start:

1. Inventory repository files and inspect any existing `AGENTS.md`, `GEMINI.md`, `.agents/rules/*.md`, `.agent/rules/*.md`, `README.md`, `docs/*`, `TASKS.md`, plans, migrations and source projects. Preserve and reconcile existing useful instructions instead of overwriting them blindly.
2. Create/maintain a root **`AGENTS.md`** with mandatory architecture, naming, reuse, safety, documentation, testing and workflow rules. Antigravity recognizes `AGENTS.md`/`GEMINI.md`; do not create contradictory duplicate rules. Add targeted `.agents/rules/*.md` only where useful and in a format supported by your Antigravity installation.
3. Create/maintain these documents (merge equivalent existing docs instead of duplicate files):

```
README.md
AGENTS.md
docs/PRODUCT_VISION.md
docs/REQUIREMENTS.md
docs/ROLE_PERMISSION_MATRIX.md
docs/MODULE_CATALOG.md
docs/ARCHITECTURE.md
docs/DATA_MODEL.md
docs/TENANCY_AND_SCOPE.md
docs/SAAS_PACKAGES_AND_SUBSCRIPTIONS.md
docs/ASSESSMENT_ENGINE.md
docs/WORKFLOW_AND_RECURRENCE.md
docs/API_CONTRACTS.md
docs/FRONTEND_GUIDELINES.md
docs/REPORTING.md
docs/SECURITY_AND_PRIVACY.md
docs/TEST_STRATEGY.md
docs/DEPLOYMENT.md
docs/DECISIONS.md
docs/CHANGELOG.md
TASKS.md
IMPLEMENTATION_PLAN.md
PROGRESS.md
```

4. `TASKS.md`: phase-by-phase checklist with stable task IDs, priority, status (`NotStarted`, `InProgress`, `Blocked`, `Done`), dependency, linked files/tests and acceptance conditions. Do not mark done without verifying it.
5. `IMPLEMENTATION_PLAN.md`: phased sequencing, milestones, prerequisites and module dependencies.
6. `PROGRESS.md`: current phase, last completed change, current blockers, next exact actions, tests run and test results. A new Antigravity session must be able to continue from these files without needing the user to repeat the requirements.
7. `DECISIONS.md`: dated architecture decision records (ADR-style) showing assumptions, chosen strategy, alternatives/tradeoffs, effects on tenancy, security, billing, reporting and backwards compatibility. Document unspecified decisions and proceed with safe defaults rather than inventing silent requirements.
8. `CHANGELOG.md`: meaningful changes, migrations, behavior changes, security fixes, breaking API changes.

**For every coding task follow this loop:**

- **READ:** applicable instruction files, `TASKS.md`, `PROGRESS.md`, module specs, relevant source code/tests, migration history, and interfaces.
- **SEARCH:** find existing reusable class/method/DTO/view/component/service. Reuse or refactor before creating another implementation. Avoid `*New`, `*V2`, `*Old`, `Helper2` file proliferation and redundant controllers.
- **PLAN:** identify the affected modules, existing contracts, migration/data impacts, required tests and docs. Update the task entry before touching code.
- **IMPLEMENT:** smallest coherent production-quality change that preserves architecture, API compatibility and tenant safety.
- **VERIFY:** build, format/lint, run relevant unit/API/integration/e2e tests, inspect logs, verify authorization and tenancy cases. Record actual commands and results; never claim a test passed if it was not executed.
- **DOCUMENT:** update the precise `.md` files affected, including task status, progress, API/data/security changes and next actions. No task is complete until documentation reflects implemented reality.
- **REPORT:** brief summary of modified files, migrations, tests passed/failed, known gaps, decisions and next task.

Never replace working implementations with untested rewrites, add EF migrations that unintentionally drop data, or perform destructive database operations without explicit authorization. Keep docs synchronized with code, not aspirational. If documentation differs from actual behavior, correct the discrepancy and record why.

# 13. CODE QUALITY AND TEST ACCEPTANCE

Deliver real working code, not pseudocode, scaffolding-only placeholders, mock data in production routes, or disconnected views. Add automated tests around:

1. **Tenancy:** org A cannot read/update/export org B data; cross-school/branch scoping follows explicit grants; forged IDs and query parameters rejected; platform admin accesses audited.
2. **SaaS:** creating School/Branch/User/Student beyond package limits fails safely under concurrent requests; packages versioned; downgrades preserve records; expiry/trial/grace behavior correct; disabled features blocked by API.
3. **Academic:** teacher/class/subject mappings respect branch/session and preserve history on transfer.
4. **Rubrics:** nested arbitrary depth, cycle prevention, version immutability, direct vs derived vs hybrid, weighted score, N/A denominator, 1–5/Yes-No/numeric, required answer validation.
5. **Scheduling:** recurrence across holidays/weekends/time zones, no duplicate occurrences on retries, correct per-student/per-teacher fan-out, reassignment history.
6. **Submission:** a coordinator only submits within scope; teacher cannot modify coordinator evaluation; approved assessments remain immutable; revision history preserved; race conflicts handled.
7. **Reviews:** zero/one/multi-step approvals, delegated reviewer, return reason, no unauthorized self-approval.
8. **Reports:** correct authorized organization/school/branch aggregations, no duplicate counting, accurate period and approval-state filters, DOCX/PDF valid and secured.
9. **Evidence:** no unauthorized cross-tenant file download, file/type/quota checks.
10. **Web/API:** realistic role-based E2E journeys, accessible responsive navigation and no fake successful API calls.

Use SQL Server-backed integration tests for EF mappings, filtered indexes, concurrency, unique constraints and tenant behavior; in-memory provider tests are not sufficient. For browser tests use Playwright or equivalent where available. Run tests in CI and provide an initial pipeline with restore/build/lint/test steps. Seed **fictional** development data covering two organizations, multiple schools and multiple branches, and all key roles. Make seeding repeatable and idempotent. Seed packages Free Trial, Starter, Professional and Enterprise with configurable sample limits (not real commercial pricing).

# 14. IMPLEMENTATION ORDER / PHASE GATES

Work in **small, complete, demonstrable vertical slices**, not a massive one-shot generation. The goal is the **whole product**; continue through the phases in dependency order, reporting actual progress after each phase. Do not repeatedly ask for approval on routine choices. Ask only when a decision is truly blocking or destructive. Do not mark a phase finished until its acceptance checks pass.

**Phase 0 — Repository audit and blueprint**
- Read prototype/README/current repo; identify reusable material, gaps and risks.
- Establish `AGENTS.md`, task plan and docs listed above, ERD, module matrix, role/scope matrix, key API routes, SaaS tenancy policy and initial ADRs.
- Produce an executable implementation backlog with acceptance checks.

**Phase 1 — Runnable solution foundation**
- Create solution/projects, strict Clean Architecture dependencies, SQL Server DbContext, migrations, structured logging, global API errors, auth foundations, TypeScript/Vite MVC shell, OpenAPI, DI, test harness and working local setup.
- Seed fictitious platform admin and example organization securely for development.
- Gate: solution builds, migrations run, API and MVC launch, smoke/integration tests pass.

**Phase 2 — Multi-tenant SaaS, packages and subscriptions**
- Implement organizations, schools, branches, memberships, tenant context, initial permission system, platform console, package CRUD/versioning, subscription lifecycle and feature/quota enforcement.
- Gate: two tenant demo, cross-tenant tests, package limits tested (including concurrent branch creation), owner consolidation scaffold.

**Phase 3 — Academic and people master data**
- Sessions, grades, sections, subjects, staff/teachers, students, enrollments, branch mappings, permission/scope editor and responsive CRUD.
- Gate: full school setup from UI and API; branch/role data restrictions pass.

**Phase 4 — Templates, scoring and teacher forms**
- Nested/versioned template builder, scoring engine, rubric preview, teacher form definitions and submission models.
- Gate: create/publish versioned rubric, evaluate scoring matrix tests, submit teacher progress form with genuine DB data.

**Phase 5 — Coordinator assignments, scheduling and execution**
- Assignment scopes, recurrence worker, My Tasks/Planner, actual task occurrence creation, per-teacher/per-student data collection, autosave/drafts, scores, attachments and submission.
- Gate: coordinator end-to-end task submission, recurrence idempotency, no unauthorized target selection.

**Phase 6 — Review, feedback and corrective actions**
- Reviewer assignment, multi-stage flow, returns, approvals, teacher release/acknowledgement, corrective actions, follow-up and audit.
- Gate: principal/senior reviewer workflow working; teacher can view only released own observations.

**Phase 7 — Reports and analytics**
- Coordinator periods, teacher/class/subject reports, organization/school/branch consolidated owner dashboards, DOCX/PDF/Excel, snapshots and templates.
- Gate: cross-branch aggregation verified and exports valid/restricted.

**Phase 8 — Notifications, onboarding, operational polish**
- Notifications, reminders, import/export, admin settings, storage quotas, billing admin flow, support/audit, E2E coverage and UX refinement.
- Gate: all required modules navigate and perform their intended real operations.

**Phase 9 — Production-readiness and deployment**
- Security review, tenancy penetration-style tests, slow query/index tuning, migrations/scripts, backups, configuration, IIS/Plesk deployment guide, worker service setup, CI, smoke tests and final acceptance report.
- Gate: reproducible deployment with documented remaining external prerequisites (DNS, credentials, production email/payment provider, etc.).

# 15. STARTING EXECUTION INSTRUCTIONS

**Start now with Phase 0, and then implement the first runnable vertical slice of Phase 1.** Do not skip analysis, documentation, SQL tenancy design, or task tracking to rush into UI pages. If a repository already contains code, audit and evolve it instead of creating a replacement project tree.

First response/work artifact should summarize:
- existing repository/prototype inspection findings;
- architecture and project layout;
- tenant→school→branch structure;
- package/subscription/entitlement approach;
- roles/scope authorization strategy;
- complete module and phase plan;
- files created/updated for persistent instructions and tasks;
- assumptions/decisions and real blockers, if any.

Then create actual files and working code, run the appropriate build/tests, and update `TASKS.md`, `PROGRESS.md`, `IMPLEMENTATION_PLAN.md`, and relevant documentation before finishing each milestone. Continue implementation in subsequent bounded milestones until the full application is done. When a milestone exceeds available context, leave the repository in a clean, buildable, documented state with the exact next action clearly recorded for the next Antigravity session.

**Absolute priorities:** No cross-tenant data leaks. No duplicate business logic across MVC/API/mobile. No unversioned scoring rules. No silent subscription/entitlement bypass. No disconnected prototype pages passed off as production. No undocumented source changes. No changing existing files without first reading repository rules and the relevant implementation.
