# EduScope — Automated Test Strategy & Verification Standards

## 1. Testing Pyramid

EduScope mandates a comprehensive, automated testing strategy spanning unit, integration, and API tests.

```
                  ┌──────────────────────┐
                  │ Web & API End-to-End │  (10%)
                  ├──────────────────────┤
                  │ Integration Tests    │  (30%)
                  │ (Real SQL Server)    │
                  ├──────────────────────┤
                  │ Unit Tests           │  (60%)
                  │ (Domain, Engines)    │
                  └──────────────────────┘
```

---

## 2. Test Suites

### 2.1 Unit Tests (`EduScope.UnitTests`)
- **Scoring Engine**:
  - Direct criteria calculation.
  - Derived criteria rollups.
  - Hybrid criteria with parent direct score + weighted child criteria.
  - N/A criteria handling (accurate denominator subtraction).
  - Normalization to percentage scale (0–100%).
- **Template Hierarchy**:
  - Tree construction and traversal.
  - Cycle detection validation.
- **Recurrence Engine**:
  - Daily, weekly, monthly schedule generation.
  - Working day and holiday calendar filtering.
  - Idempotency key generation and collision avoidance.
- **Entitlement Service**:
  - Quota verification logic (schools, branches, users, assessments).
  - Feature flag evaluation.

### 2.2 Integration Tests (`EduScope.IntegrationTests`)
- **Persistence & EF Core Mapping**:
  - Executed against real Microsoft SQL Server instance (`Server=.;Database=EduScope_TestDb;...`).
  - No in-memory provider substitutions.
  - Verifies foreign keys, cascading constraints, unique indexes, and `RowVersion` concurrency tokens.
- **Multi-Tenant Isolation**:
  - Tenant A cannot view or modify Tenant B data.
  - Branch-level scoping blocks cross-branch mutations.
  - Global query filter verification.
- **Package Limits**:
  - Creating entities beyond package limits throws validation errors.
  - Concurrent creation tests verify atomic enforcement.

### 2.3 API Integration Tests (`EduScope.ApiTests`)
- End-to-end HTTP tests using `WebApplicationFactory<Program>`.
- Tests `/api/v1/...` routes for authentication, authorization policies, and ProblemDetails responses.

### 2.4 Headless Browser Automation Testing
- Executed against running ASP.NET Core Kestrel processes (`https://localhost:7172` and `https://localhost:7055`).
- Uses Puppeteer / Chrome DevTools Protocol (CDP) connected to Edge / Chromium headless instances.
- Verifies real DOM state, event propagation, dynamic form serialization, request interception (payload inspection and request count assertion), and full round-trip SQL Server persistence across page refreshes.
- Essential for catching browser-specific issues such as checkbox omission in form POSTs, radio button DOM query selector precedence, and client debounce behavior.
