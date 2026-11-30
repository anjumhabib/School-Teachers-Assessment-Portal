# AGENTS.md — EduScope Repository Directives & Agent Rules

This file is the authoritative set of rules and architectural policies for any AI agent or software engineer working in the **EduScope** repository.

---

## 1. Prime Directives

1. **Read Before Touch**:
   - Before creating ANY new code or documentation file, and before modifying ANY existing file, you **MUST** read the applicable repository instructions (`AGENTS.md`, `TASKS.md`, `PROGRESS.md`), relevant architectural docs in `docs/`, and inspect existing implementation and interfaces.
2. **Write Once, Reuse Anywhere**:
   - Search the existing codebase before creating any new class, service, helper, component, DTO, view, or interface.
   - Prohibit duplicate implementations (e.g., `*Helper2`, `*ServiceV2`, redundant screen-specific CRUD).
3. **No Mocks or Disconnected Demos in Production Routes**:
   - All implemented features must be functional end-to-end: database persistence (SQL Server), domain rules, application use case, API endpoint, MVC view / TypeScript client, authorization, and automated tests.
4. **Tenant Isolation is Absolute**:
   - Every multi-tenant entity must carry `TenantId`.
   - Branch-scoped entities must also carry `SchoolId` and `BranchId`.
   - Tenant isolation must be enforced at both the EF Core Global Query Filter level and explicit service-layer validation on every read and write.
   - Cross-tenant data leaks or unauthorized cross-branch mutations are critical security bugs.
5. **API-First Architecture**:
   - All business logic lives in `EduScope.Application` and is exposed via versioned, secure REST endpoints in `EduScope.Api` (`/api/v1/...`).
   - The MVC Razor web frontend and future mobile apps consume the exact same APIs and business logic.
   - Never place direct database queries or duplicate domain logic in MVC controllers or Razor views.
6. **Task & Progress Synchronization**:
   - Update `TASKS.md` and `PROGRESS.md` after completing each task or milestone.
   - Record actual files changed, commands run, test execution results, remaining tasks, and next actions.

---

## 2. Technology Stack & Standards

- **Runtime**: ASP.NET Core on **.NET 10 LTS** (`net10.0`).
- **Database**: Microsoft SQL Server with EF Core Code First (migrations, indexed constraints, rowversion concurrency tokens).
- **Architecture**: Pragmatic Clean Architecture:
  - `EduScope.Domain`: Pure domain entities, value objects, domain enums, domain rules. Zero dependencies on EF Core, HTTP, or UI.
  - `EduScope.Application`: CQRS/Use cases, interfaces, validators (FluentValidation), business engines (Scoring, Recurrence, Entitlements).
  - `EduScope.Infrastructure`: EF Core DbContext, Identity, persistence implementations, file storage, email/notification adapters, background workers.
  - `EduScope.Contracts`: Shared DTOs, request/response models, API routes, enums used across API, Web, and mobile.
  - `EduScope.Api`: ASP.NET Core Web API, versioned endpoints (`/api/v1`), Swagger/OpenAPI, central ProblemDetails error handling.
  - `EduScope.Web`: ASP.NET Core MVC (server-rendered shell & layouts) + TypeScript modules (interactive UI, dynamic tables, modals, rubric tree, autosave, API client).
  - `EduScope.UnitTests`: Domain and application unit tests.
  - `EduScope.IntegrationTests`: SQL Server-backed integration and API tests.
- **Frontend Interactivity**:
  - TypeScript modules compiled via Vite.
  - Typed API client communicating with `/api/v1/...`.
  - Responsive layouts maintaining the EduScope UI design system (desktop + phone preview mode).

---

## 3. SaaS Hierarchy & Tenancy Policy

```
Platform (AppAdmin)
  └── Organization / Tenant (Billing & Root Data Isolation Boundary)
        └── School (One or more per Organization)
              └── Branch / Campus (One or more per School)
                    ├── Academic Sessions & Terms
                    ├── Grades, Classes & Sections
                    ├── Subjects & Class-Subject Offerings
                    ├── Students & Enrollments
                    └── Staff Mappings & Coordinator Scopes
```

- **CurrentTenantContext**: Scoped service resolving active `TenantId`, `SchoolId`, and `BranchId` from authenticated user claims and explicit context headers.
- **Platform AppAdmin**: System-wide administrative access for packages, tenants, subscriptions, and platform audit. Access to tenant data requires audited break-glass support mode.
- **Owner / Director**: Consolidated cross-school and cross-branch analytics, package subscription management.
- **School Principal**: Full school and authorized branch academic administration.
- **Coordinator**: Scoped strictly to assigned branch/classes/subjects/teachers.
- **Teacher**: Submits own forms, views released observations. Never has write access to coordinator evaluations.

---

## 4. Assessment Engine Core Principles

1. **Hierarchy**: Assessment templates support an arbitrary tree of criteria via `ParentId`. Cycle detection is mandatory.
2. **Scoring Modes**:
   - `None/Group`: Header category, aggregates child criteria.
   - `Direct`: Explicit score entered on this criterion.
   - `Derived`: Calculated dynamically from child criteria scores.
   - `Hybrid`: Combines direct parent score and child scores with explicit weights to prevent double-counting.
3. **Response Types**: Rating (1–5), Yes/No, Percentage, Numeric Marks, Choice, Text/Remarks, Evidence Upload.
4. **Immutability**: Once an assessment template is published and instances are created, that template version is immutable. Changes create a new version.
5. **Separation of Concerns**: Teacher progress declarations (Teacher Forms) are distinct from independent coordinator evaluations (Assessments).

---

## 5. Development Workflow Loop

For every task:
1. **READ**: Review relevant docs in `docs/`, `TASKS.md`, `PROGRESS.md`, and existing code.
2. **SEARCH**: Check for existing implementations, services, and models to reuse.
3. **PLAN**: Verify affected modules, contracts, and migration impacts.
4. **IMPLEMENT**: Write clean, production-ready code respecting Clean Architecture.
5. **VERIFY**:
   - Build the complete solution (`dotnet clean`, `dotnet build EduScope.slnx --configuration Debug`, and `dotnet build EduScope.slnx --configuration Release`).
   - Confirm 0 compilation errors and zero duplicate-member definitions across all classes and interfaces.
   - Run unit and integration tests against real SQL Server (`dotnet test EduScope.slnx --configuration Debug --no-build`).
   - Verify actual application and API startup.
   - Never mark a milestone complete without compiling the final saved source tree.
6. **DOCUMENT**: Update `docs/`, `TASKS.md`, `PROGRESS.md`, and `CHANGELOG.md`.
7. **REPORT**: Summary of files changed, tests run, test results, and next actions.
