# EduScope — Architecture Decision Records (ADRs)

## ADR-001: Architecture Style Selection — Modular Monolith over Microservices
- **Date**: 2026-11-17
- **Status**: Accepted
- **Context**: The requirements specify a multi-tenant SaaS application covering 24 functional modules. A distributed microservices architecture would introduce severe networking latency, deployment complexity, distributed transaction hurdles, and high operational overhead on standard Windows VPS / IIS hosting.
- **Decision**: Adopt a Clean Architecture Modular Monolith with distinct Domain, Application, Infrastructure, API, Web, and Worker layers.
- **Consequences**: Fast in-process communication, transactional consistency via EF Core, straightforward deployment, while preserving clean modular boundaries for future microservices extraction if ever needed.

---

## ADR-002: Multi-Tenancy Strategy — Discriminator with Global Query Filters
- **Date**: 2026-11-17
- **Status**: Accepted
- **Context**: Tenancy requires isolation between subscriber organizations and their subordinate schools and campuses.
- **Decision**: Implement shared-database multi-tenancy with `TenantId` discriminator column on all tenant-owned entities, reinforced by EF Core Global Query Filters and explicit application service verification on all commands.
- **Consequences**: Optimal database connection pooling and low cost per tenant, with four-layer defense in depth preventing cross-tenant data leakage.

---

## ADR-003: Assessment Criteria Tree & Cycle Detection
- **Date**: 2026-11-17
- **Status**: Accepted
- **Context**: Assessment templates require arbitrary nested depth of criteria (categories, sub-skills, specific rubrics).
- **Decision**: Use an adjacency list model (`ParentId` pointing to parent `TemplateCriterion`) with programmatic cycle detection and deterministic tree traversal. Versions are frozen upon publication to ensure historical evaluations reference immutable rubric snapshots.
- **Consequences**: High flexibility for diverse rubrics without schema changes; zero mutation risk for historical evaluations.

---

## ADR-004: Frontend Approach — Razor Host + Modern TypeScript Client
- **Date**: 2026-11-17
- **Status**: Accepted
- **Context**: Need a responsive, modern, app-like frontend that retains the 19 prototype screens and visual fidelity without introducing heavy SPA framework churn or duplicating business logic.
- **Decision**: Use ASP.NET Core MVC Razor views for server-rendered page shells, layout, and authentication, combined with TypeScript modules compiled by Vite. TypeScript calls `/api/v1/` endpoints for all data operations.
- **Consequences**: Fast initial page loads, seamless API reuse for future mobile apps, modern developer experience, clean separation of concerns.

---

## ADR-005: Task Recurrence Idempotency
- **Date**: 2026-11-17
- **Status**: Accepted
- **Context**: Background recurrence generation might restart or run concurrently, risking duplicate task creation.
- **Decision**: Implement deterministic `IdempotencyKey` formatted as `AssignmentId_TargetType_TargetId_YYYYMMDD` enforced by a unique database index.
- **Consequences**: Retried jobs gracefully skip existing occurrences; duplicate tasks are impossible.
