# EduScope — STAFF-DEBT-01 Security Remediation Report

**Status**: `Done — Formally Accepted by Product Owner (December 11, 2026)`  
**Date**: December 10, 2026  
**Branch**: `feature/staff-debt-01-management-completion`  

---

## 1. Original Findings & Root Cause
1. **BLOCKER-01 (Critical — Cross-Tenant Account Attachment & Global Takeover/Deactivation)**:
   - `StaffManagementService.CreateStaffAsync` attached an existing `ApplicationUser` belonging to Tenant A to Tenant B when Tenant B submitted that email in `POST /api/v1/staff` (`HTTP 201`). Because `ApplicationUser.IsActive`, `AspNetUserRoles`, `PasswordHash`, and `SecurityStamp` are global Identity fields, Tenant B could then deactivate Tenant A's user, revoke Tenant A's active sessions, or reset Tenant A's password.
2. **GAP-02 (Medium — Missing Password-Reset Cache & Referrer Protections)**:
   - Password-reset API endpoints and `/auth/reset-password` MVC actions did not emit `Cache-Control: private, no-store, no-cache, must-revalidate`, `Pragma: no-cache`, and `Referrer-Policy: no-referrer`.

## 2. Code Changes Applied
- **`src/EduScope.Infrastructure/Services/StaffManagementService.cs`**:
  - `CreateStaffAsync`: Enforced the single-tenant Identity invariant by checking `FindByEmailAsync` and `FindByNameAsync` and unconditionally rejecting any existing account with `InvalidOperationException("An account with this email address already exists.")` (never attaching to another tenant, never creating cross-tenant `UserTenantMembership`, and handling concurrent duplicate errors cleanly).
  - Added `EnsureGlobalIdentityOwnership(ApplicationUser identityUser, Guid tenantId)` enforcing `identityUser.CurrentTenantId == tenantId` (unless `PlatformAdmin`) before any global Identity mutation in `UpdateStaffAsync`, `SetStaffActiveStateAsync`, `RequestPasswordResetAsync`, `AdminResetPasswordAsync`, and `CreateScopeGrantAsync`. Forged or historical cross-tenant memberships fail closed with `404 NotFound` without revealing unauthorized account data or reparenting records.
  - Enforced `BranchManager` branch restriction on `CreateStaffAsync`.
- **Password Reset Header Hardening**:
  - Added `Cache-Control: private, no-store, no-cache, must-revalidate`, `Pragma: no-cache`, and `Referrer-Policy: no-referrer` to:
    - `src/EduScope.Api/Controllers/v1/StaffController.cs` (`RequestPasswordReset`, `AdminResetPassword`)
    - `src/EduScope.Api/Controllers/v1/AuthController.cs` (`CompletePasswordReset`)
    - `src/EduScope.Web/Controllers/StaffController.cs` (`RequestPasswordReset`, `SetPassword`)
    - `src/EduScope.Web/Controllers/AuthController.cs` (`ResetPassword` GET & POST)
  - Added `<meta name="referrer" content="no-referrer" />` to `src/EduScope.Web/Views/Auth/ResetPassword.cshtml`.

## 3. Security Regression & Verification Evidence
- **Unit Tests**: **136/136 Passed**.
- **SQL Server Integration Tests**: **304/304 Passed** (298 baseline + 3 original `STAFF-DEBT-01` + 3 security regression suites: `Blocker01_*`, `Gap02_*`, and `PlatformAdmin_SupportContext_*` in `StaffDebt01ManagementIntegrationTests.cs` and `StaffDebt01WebIntegrationTests.cs`), covering:
  - Test A: Original cross-tenant attachment exploit rejected (`400`), zero Beacon membership created, Greenfield session (`200`) and credentials untouched.
  - Test B: Case-insensitive email collision rejected (`400`).
  - Test C: Forged/existing cross-tenant `UserTenantMembership` denied (`404`) across Edit, Deactivate, Reactivate, Request Reset, and Admin Reset; Greenfield session untouched.
  - Test D: 4 concurrent same-email creations yield exactly 1 `201 Created` and 3 `400 Bad Request`.
  - Test E/G/H: Same-tenant lifecycle, immediate JWT/cookie revocation, and zero secret leakage preserved.
  - Test F: `Cache-Control: private, no-store, no-cache, must-revalidate`, `Pragma: no-cache`, and `Referrer-Policy: no-referrer` verified on API & Web success and error responses.
- **Browser Security Verification (`artifacts/staff-debt-01-remediation/`)**: **5/5 Passed** in live Chrome CDP (Beacon Owner attempting Greenfield Teacher's email sees safe `"An account with this email address already exists."` without leaking tenant name; Greenfield Teacher remains active in separate browser context; `320px` zero overflow; `/auth/reset-password` headers verified).
- **Builds**: Debug and Release builds succeeded with `0` errors.
- **Migrations**: Zero migrations added.
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` confirmed `ONLINE` and strictly untouched.

## 4. Remaining Limitations
- Manual out-of-band sharing of single-use password reset links remains until Phase 8 (`TSK-801` Notifications / SMTP).
- Anonymous `POST /api/v1/auth/reset-password` rate limiting remains a Phase 9 (`TSK-901`) hardening item (mitigated by Identity DataProtection cryptographic tokens).
