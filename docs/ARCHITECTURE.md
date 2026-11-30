# EduScope — System Architecture Blueprint

## 1. Architectural Style & Boundaries

EduScope is engineered as a **pragmatic Clean Architecture Modular Monolith** in ASP.NET Core on **.NET 10 LTS**. It delivers an API-first backend with an ASP.NET Core MVC Razor + TypeScript frontend.

```
                              ┌────────────────────────────────────────┐
                              │  Client Applications                   │
                              │  - Web Browser (MVC + TypeScript)      │
                              │  - Mobile Apps (Future Flutter Client) │
                              └───────────────────┬────────────────────┘
                                                  │ HTTPS / JSON REST
                                                  ▼
┌────────────────────────────────────────────────────────────────────────────────────────┐
│ EduScope.Api (Presentation / API Gateway Layer)                                        │
│ - REST Controllers (/api/v1/...)                                                       │
│ - Swagger / OpenAPI Documentation                                                      │
│ - Global Exception Handling & ProblemDetails                                           │
│ - JWT / Cookie Authentication & Tenant Context Middleware                              │
└─────────────────────────┬───────────────────────────────┬──────────────────────────────┘
                          │                               │
                          ▼                               ▼
┌───────────────────────────────────────┐   ┌────────────────────────────────────────────┐
│ EduScope.Web (MVC Host Layer)         │   │ EduScope.Contracts (Shared DTOs & Models)  │
│ - Razor Layouts, Views, ViewComponents│   │ - Request / Response DTOs                  │
│ - TypeScript Bundles (Vite + TS)      │   │ - Enums & System Constants                 │
│ - Strongly-typed API Client (Fetch)   │   │ - Route Templates                          │
└───────────────────┬───────────────────┘   └─────────────────────┬──────────────────────┘
                    │                                             │
                    └─────────────────────┬───────────────────────┘
                                          │
                                          ▼
┌────────────────────────────────────────────────────────────────────────────────────────┐
│ EduScope.Application (Core Use Cases & Business Logic)                                 │
│ - CQRS Handlers / Service Interfaces                                                   │
│ - FluentValidation Pipeline Behaviors                                                  │
│ - Scoring Engine (AssessmentScoreCalculator)                                           │
│ - Recurrence & Planning Engine (TaskRecurrenceService)                                 │
│ - SaaS Entitlement & Quota Verification (FeatureEntitlementService)                    │
│ - Document / Report Orchestrator (ReportService)                                       │
└─────────────────────────┬───────────────────────────────┬──────────────────────────────┘
                          │                               │
                          ▼                               ▼
┌───────────────────────────────────────┐   ┌────────────────────────────────────────────┐
│ EduScope.Domain (Pure Enterprise Core)│   │ EduScope.Infrastructure (External Adapters)│
│ - Root Entities & Value Objects       │   │ - EF Core 10 DbContext (EduScopeDbContext) │
│ - Domain Enums & Constants            │   │ - SQL Server Migrations & Configurations   │
│ - Business Rules & Invariants         │   │ - Identity & Token Management              │
│ - No External Dependencies            │   │ - Storage Providers (Disk / Cloud)         │
└───────────────────────────────────────┘   │ - Email & Notification Dispatchers         │
                                            │ - Recurring Background Workers             │
                                            └────────────────────────────────────────────┘
```

---

## 2. Dependency Inversion Rules

1. **`EduScope.Domain`**: Pure C# domain model. Zero dependencies on external NuGet packages, EF Core, HTTP, or UI frameworks.
2. **`EduScope.Application`**: References only `Domain` and `Contracts`. Contains application use cases, interfaces, validators, and domain calculation services.
3. **`EduScope.Infrastructure`**: Implements interfaces defined in `Application` using EF Core 10, SQL Server, ASP.NET Core Identity, file I/O, etc.
4. **`EduScope.Api`**: References `Application` and `Infrastructure` (for DI composition root). Exposes versioned REST APIs.
5. **`EduScope.Web`**: References `Contracts`. Serves MVC Razor views that consume APIs via TypeScript client.
6. **`EduScope.Worker`**: Headless background worker for durable recurring task generation and notifications.

---

## 3. Data Storage & Tenancy Model

- **Database Engine**: Microsoft SQL Server.
- **ORM**: Entity Framework Core 10 Code First with strongly-typed Fluent API configurations.
- **Tenancy Architecture**: Discriminator-based multi-tenancy.
  - Multi-tenant entities implement `ITenantScopedEntity` (`TenantId`).
  - Campus entities implement `IBranchScopedEntity` (`TenantId`, `SchoolId`, `BranchId`).
  - EF Core Global Query Filters automatically filter queries by `CurrentTenantContext.TenantId` and authorized branch scopes.
  - Explicit service-level checks validate tenant and branch ownership on all write and mutation paths.
- **Concurrency**: Critical transactional entities (`Assessments`, `Subscriptions`, `Tasks`) use optimistic concurrency (`byte[] RowVersion`).

---

## 4. API & Frontend Strategy

- **API-First Contract**: All business actions execute through versioned `/api/v1/` endpoints.
- **Frontend Architecture**:
  - ASP.NET Core MVC Razor renders the outer shell, authentication state, and layout.
  - High-interactivity features (Rubric Editor, Assessment Execution, Autosave, Calendar Planner, Filterable Tables, Modals) are powered by clean TypeScript modules compiled with Vite.
  - Zero heavy business logic duplicated in JavaScript. Interactivity is orchestrated by calling the API.

---

## 5. Assessment Execution, Recurrence & Review Services (Phase 5)

The Phase 5 subsystem bridges academic scheduling, evaluation execution, and supervisory quality control:

1. **`IAssignmentPlanService` / `AssignmentPlanService`**:
   - Manages recurring and one-time assignment blueprints (`AssignmentPlan`).
   - Enforces coordinator scope compliance (`ICoordinatorScopeService`) and package limits (`MaxAssessmentsPerMonth`).
   - Implements occurrence generation loop, target expansion (Teacher, Student Roster, Class/Subject), and plan lifecycle (Pause, Resume, Reassign, Close).
2. **`TaskRecurrenceService`**:
   - Pure recurrence calculation engine supporting `OneTime`, `Daily` (working days), `Weekly`, `Monthly`, and `Quarterly`.
   - Incorporates academic calendar rules (weekend skipping, holiday exclusions, due date offsets).
   - Generates deterministic idempotency keys: `{planId}_{targetType}_{targetId}_{scheduledDate:yyyyMMdd}`.
3. **`IAssessmentExecutionService` / `AssessmentExecutionService`**:
   - Powers `/tasks` filtering and `/tasks/{id}` dynamic rubric evaluation view.
   - Loads immutable published template version criteria hierarchies.
   - Handles autosave draft persistence preserving numeric `0` values without duplicate-key errors.
   - Invokes `AssessmentScoreCalculator` for authoritative server-side score calculation and consumes monthly quota upon submission.
   - Manages batch assessment navigation and per-student evaluations for class sections.
4. **`IAssessmentReviewService` / `AssessmentReviewService`**:
   - Powers the supervisory review queue (`/reviews`, `/api/v1/assessment-reviews`).
   - Restricts review actions to authorized supervisor roles (`Principal`, `SeniorCoordinator`, `HOD`, `SchoolAdmin`).
   - Enforces the strict **No Self-Approval** invariant.
   - Executes approve actions and return actions with mandatory justification remarks.
