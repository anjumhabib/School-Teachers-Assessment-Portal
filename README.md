# EduScope — Multi-Tenant School Academic Monitoring & Assessment SaaS

EduScope is an enterprise-grade academic monitoring and quality assurance SaaS platform built for school owners, principals, senior coordinators, coordinators, heads of departments, teachers, and school administrators.

---

## Technology Stack

- **Backend**: ASP.NET Core on **.NET 10 LTS** (`net10.0`)
- **Database**: Microsoft SQL Server with EF Core 10 Code First
- **Architecture**: Pragmatic Clean Architecture Modular Monolith
- **Frontend**: ASP.NET Core MVC Razor Views + Modern TypeScript Modules bundled with Vite
- **API**: Versioned RESTful API (`/api/v1/`) with OpenAPI/Swagger & RFC 7807 ProblemDetails
- **Multi-Tenancy**: 4-Layer Defense in Depth (Context -> EF Core Query Filters -> Service Verification -> Break-glass Audit)

---

## Solution Structure

```
EduScope.sln
├── src/
│   ├── EduScope.Domain/           # Pure domain entities, value objects, domain rules
│   ├── EduScope.Application/      # CQRS/Use cases, scoring engine, recurrence, validators
│   ├── EduScope.Infrastructure/   # EF Core DbContext, Identity, migrations, file storage
│   ├── EduScope.Contracts/        # Shared DTOs, request/response models, route constants
│   ├── EduScope.Api/              # ASP.NET Core Web API, REST endpoints, OpenAPI
│   └── EduScope.Web/              # ASP.NET Core MVC host, Razor views, TypeScript client
└── tests/
    ├── EduScope.UnitTests/        # Scoring, recurrence, and domain unit tests
    └── EduScope.IntegrationTests/ # Real SQL Server persistence & tenancy tests
```

---

## Quickstart & Local Setup

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Microsoft SQL Server](https://www.microsoft.com/sql-server/) (Developer or Express edition)
- [Node.js](https://nodejs.org/) (v20+ LTS)

### Database Configuration
Ensure SQL Server is running locally. Update connection string in `src/EduScope.Api/appsettings.json` if needed:
```json
"ConnectionStrings": {
  "DefaultConnection": "Server=localhost;Database=EduScopeDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;"
}
```

### Build & Run
1. Restore and build:
   ```bash
   dotnet restore
   dotnet build
   ```
2. Apply database migrations:
   ```bash
   dotnet ef database update --project src/EduScope.Infrastructure --startup-project src/EduScope.Api
   ```
3. Run tests:
   ```bash
   dotnet test
   ```
4. Start the application:
   ```bash
   dotnet run --project src/EduScope.Web
   ```

---

## Documentation Index
- [Product Vision](docs/PRODUCT_VISION.md)
- [Requirements Specification](docs/REQUIREMENTS.md)
- [Role & Permission Matrix](docs/ROLE_PERMISSION_MATRIX.md)
- [Module Catalog (M01 – M24)](docs/MODULE_CATALOG.md)
- [Clean Architecture Blueprint](docs/ARCHITECTURE.md)
- [Data Model & Schema Design](docs/DATA_MODEL.md)
- [Tenancy & Scoping Architecture](docs/TENANCY_AND_SCOPE.md)
- [SaaS Packages & Entitlements](docs/SAAS_PACKAGES_AND_SUBSCRIPTIONS.md)
- [Assessment & Scoring Engine](docs/ASSESSMENT_ENGINE.md)
- [Workflow & Recurrence Engine](docs/WORKFLOW_AND_RECURRENCE.md)
- [REST API Contracts](docs/API_CONTRACTS.md)
- [Frontend Guidelines & UI Tokens](docs/FRONTEND_GUIDELINES.md)
- [Reporting & Document Exports](docs/REPORTING.md)
- [Security & Privacy](docs/SECURITY_AND_PRIVACY.md)
- [Automated Test Strategy](docs/TEST_STRATEGY.md)
- [Deployment Guide](docs/DEPLOYMENT.md)
- [Architecture Decision Records (ADRs)](docs/DECISIONS.md)
- [Changelog](docs/CHANGELOG.md)
