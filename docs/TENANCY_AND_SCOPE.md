# EduScope — Tenancy & Scoping Architecture

## 1. Multi-Tenant Philosophy

EduScope employs a **Shared Database, Isolated Schema / Discriminator** tenancy model optimized for high-density SaaS economics while maintaining strict, auditable boundary isolation.

```
┌────────────────────────────────────────────────────────┐
│ Tenant / Organization (Primary Data & Billing Boundary)│
├────────────────────────────────────────────────────────┤
│ - TenantId (GUID) present on all tenant-owned entities │
│ - EF Core Global Query Filter: e.TenantId == CurrentId │
│ - Cross-tenant queries blocked at DB query engine      │
└───────────────────────────┬────────────────────────────┘
                            │
            ┌───────────────┴───────────────┐
            ▼                               ▼
┌─────────────────────────┐   ┌─────────────────────────┐
│ School A                │   │ School B                │
├─────────────────────────┤   ├─────────────────────────┤
│ - SchoolId (GUID)       │   │ - SchoolId (GUID)       │
└───────────┬─────────────┘   └───────────┬─────────────┘
            │                             │
     ┌──────┴──────┐               ┌──────┴──────┐
     ▼             ▼               ▼             ▼
┌──────────┐ ┌──────────┐     ┌──────────┐ ┌──────────┐
│ Branch 1 │ │ Branch 2 │     │ Branch 3 │ │ Branch 4 │
└──────────┘ └──────────┘     └──────────┘ └──────────┘
```

---

## 2. Multi-Level Defense in Depth

To prevent data leakage, cross-tenant IDOR, and unauthorized branch access, EduScope implements **four mandatory layers of isolation**:

### Layer 1: Context Resolution (`ICurrentTenantContext`)
- Resolved on every HTTP request by `TenantContextMiddleware`.
- Reads authenticated user claims (`tenant_id`, `school_id`, `branch_id`).
- For multi-school/multi-branch users (e.g. Owners, Area Coordinators), active context can be switched explicitly via the verified `X-Branch-Context` header or session state, strictly validated against the user's `UserScopeGrant` records.
- **Rule**: Never trust client-supplied `TenantId` from request bodies or URL routes without validation against the authenticated context.

### Layer 2: EF Core Global Query Filters
- Configured in `EduScopeDbContext.OnModelCreating`:
  ```csharp
  modelBuilder.Entity<School>()
      .HasQueryFilter(e => !e.IsDeleted && (_tenantContext.IsPlatformAdmin || e.TenantId == _tenantContext.TenantId));

  modelBuilder.Entity<TaskOccurrence>()
      .HasQueryFilter(e => !e.IsDeleted && (_tenantContext.IsPlatformAdmin || 
          (e.TenantId == _tenantContext.TenantId && 
           (!_tenantContext.ActiveBranchId.HasValue || e.BranchId == _tenantContext.ActiveBranchId.Value))));
  ```
- Any query automatically appends `WHERE TenantId = @TenantId` at the SQL level.

### Layer 3: Service-Layer Ownership Verification
- Every command handler in `EduScope.Application` explicitly verifies entity ownership before applying mutations:
  ```csharp
  if (entity.TenantId != _tenantContext.TenantId)
      throw new SecurityException("Cross-tenant resource modification rejected.");
  ```

### Layer 4: Platform Admin Break-Glass Auditing
- Platform AppAdmin users bypass standard tenant query filters **only** when performing explicitly authorized support sessions.
- Every support action records an immutable record in `AuditLog` capturing `ActorUserId`, `TargetTenantId`, `Reason`, `TimestampUtc`, and `ActionDetails`.
