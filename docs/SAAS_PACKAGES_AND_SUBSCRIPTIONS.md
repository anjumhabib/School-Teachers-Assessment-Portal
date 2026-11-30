# EduScope — SaaS Packages, Subscriptions & Entitlements

## 1. Package Architecture & Versioning

SaaS packages define the commercial boundaries, resource quotas, and feature availability for subscriber organizations.

### Package Immutability Principle
When a package is modified by a Platform Admin, existing subscriptions are **never silently overwritten**. A new `PackageVersion` is published. Existing subscriber tenants remain anchored to their subscribed `PackageVersion` snapshot until explicitly renewed, migrated, or upgraded.

---

## 2. Default Seed Packages

| Package Name | Code | Max Schools | Max Branches | Max Users | Max Students | Max Storage | Monthly Assessments | Advanced Features Enabled |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **Free Trial** | `TRIAL` | 1 | 1 | 10 | 100 | 1 GB | 100 | Basic Rubrics, Single Review |
| **Starter** | `STARTER` | 1 | 2 | 25 | 500 | 5 GB | 500 | Basic Rubrics, Single Review, CSV Export |
| **Professional** | `PRO` | 3 | 10 | 150 | 3,000 | 25 GB | 3,000 | Nested Rubrics, Multi-tier Approval, DOCX/PDF, Analytics |
| **Enterprise** | `ENTERPRISE` | Unlimited | Unlimited | Unlimited | Unlimited | 200 GB | Unlimited | Custom Branding, API Access, Full Multi-School Comparison |

---

## 3. Quota & Limit Enforcement

Resource limits are enforced in `IFeatureEntitlementService`:

```csharp
public interface IFeatureEntitlementService
{
    Task<bool> IsFeatureEnabledAsync(Guid tenantId, string featureKey, CancellationToken ct);
    Task EnsureWithinQuotaAsync(Guid tenantId, LimitKey limitKey, int requestedCount = 1, CancellationToken ct = default);
    Task<TenantQuotaUsageDto> GetCurrentUsageAsync(Guid tenantId, CancellationToken ct);
}
```

### Concurrency-Safe Quota Checks
To prevent two simultaneous requests from exceeding tenant limits (e.g., creating 3 branches when the limit is 2):
1. Quota checks use database-level count queries inside an active transaction.
2. In high-concurrency environments, a pessimistic lock or optimistic version check on `TenantSubscription` guarantees atomic allocation.

---

## 4. Subscription State Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Trial : New Tenant Onboarding
    Trial --> Active : Payment / Admin Activation
    Trial --> Expired : 14-day Trial Ends
    Active --> PastDue : Renewal Due / Payment Fails
    PastDue --> Grace : Configured Grace Period (7 days)
    Grace --> Suspended : Grace Period Exceeded
    Suspended --> Active : Payment Received
    Suspended --> Cancelled : Owner Cancellation
    Cancelled --> [*]
```

### Policy on Lapsed or Downgraded Subscriptions
- When a subscription expires or is suspended:
  - **Read-Only Preservation**: Existing schools, branches, staff, assessments, and historical reports remain intact.
  - **Write Restrictions**: Creation of new assessments, tasks, and users is blocked.
  - **Zero Data Loss**: EduScope **never** silently deletes tenant data upon downgrade or cancellation.
