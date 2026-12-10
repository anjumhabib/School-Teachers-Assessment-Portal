# EduScope — STAFF-DEBT-01 Final Independent Security & Acceptance Audit

**Audit Date**: December 10, 2026  
**Audit Type**: Strictly Audit-Only (Zero code, schema, branch, or protected DB changes)  
**Final Recommendation**: **NOT READY FOR ACCEPTANCE / MERGE** (1 Confirmed Critical Cross-Tenant Security Blocker + 1 Medium Security Header Gap)

---

## 1. Git State & Baseline Verification
- **Feature Branch**: `feature/staff-debt-01-management-completion`
- **Verified Local & Remote HEAD**: `68a2f1fb406dbc7872da929249cd0b4f9eda1d39`
- **Verified `main` & `origin/main`**: `d88522f9276a4574d8cd964d90a748cfb59c264b`
- **Prior Reported Automated Baseline**: 136/136 Unit PASS, 301/301 Integration PASS, 19/19 Browser E2E PASS, zero migrations.
- **Task Status Preserved**: `STAFF-DEBT-01 = InReview — Awaiting Product Owner Acceptance`; `TSK-801..TSK-804 = NotStarted`.

---

## 2. Confirmed Security Blockers & Gaps

### BLOCKER-01 (CRITICAL): Cross-Tenant Account Attachment & Global Account Takeover / Deactivation
- **Root Cause**:
  - EduScope's Identity model (`ApplicationUser`) is single-tenant (`CurrentTenantId` is a single `Guid?`, `AspNetUserRoles` is global per user, `ApplicationUser.IsActive` is global, and `PasswordHash`/`SecurityStamp` are global).
  - However, `StaffManagementService.CreateStaffAsync` (`src/EduScope.Infrastructure/Services/StaffManagementService.cs`) allows an administrator in Tenant B to call `POST /api/v1/staff` using the email address of an existing `ApplicationUser` belonging to Tenant A. Because no `UserTenantMembership` exists for Tenant B yet, `CreateStaffAsync` attaches Tenant A's `ApplicationUser` to Tenant B (`HTTP 201 Created`).
  - Once attached, Tenant B's administrator passes the `UserTenantMemberships` check in `UpdateStaffAsync`, `DeactivateStaffAsync`, `RequestPasswordResetAsync`, and `AdminResetPasswordAsync`, allowing Tenant B to **globally deactivate Tenant A's user**, **revoke Tenant A's active sessions**, **overwrite global `AspNetUserRoles`**, or **reset Tenant A's user password**.
- **Live Proof (`artifacts/staff-debt-01-final-audit/audit-results.json`)**:
  - Beacon `Owner` (`owner@beacon.edu.pk`) called `POST /api/v1/staff` with Greenfield Teacher's email -> **`HTTP 201 Created`** (`crossTenantAttachSuccess: true`).
  - Beacon `Owner` called `POST /api/v1/staff/{greenfieldUserId}/deactivate` -> **`HTTP 200 OK`**.
  - Greenfield Teacher's active JWT session calling `GET /api/v1/auth/me` immediately returned **`HTTP 401 Unauthorized`**.
- **Minimal Remediation Plan**:
  1. In `StaffManagementService.CreateStaffAsync`: enforce the single-tenant Identity invariant — if `existingIdentityUser != null`, **always reject** with `InvalidOperationException("An account with this email address already exists.")` (never attach an existing Identity user from another tenant).
  2. In `UpdateStaffAsync`, `SetStaffActiveStateAsync`, `RequestPasswordResetAsync`, and `AdminResetPasswordAsync`: add a defense-in-depth check that `identityUser.CurrentTenantId == tenantId` (unless actor is `PlatformAdmin`) before mutating global Identity fields (`IsActive`, `AspNetUserRoles`, `Email`, `PasswordHash`, `SecurityStamp`).
  3. Add an integration test verifying that Tenant B cannot attach Tenant A's email via `POST /api/v1/staff`.

### GAP-02 (MEDIUM): Missing `Cache-Control: no-store` and `Referrer-Policy: no-referrer` on Password Reset Endpoints/Pages
- **Observation**:
  - Live HTTP inspection of `POST /api/v1/staff/{userId}/password-reset/request` confirmed `Cache-Control: null` and `Referrer-Policy: null`.
  - `GET /auth/reset-password?userId=...&token=...` carries the single-use reset token in the URL query string without `Cache-Control: no-store, no-cache, must-revalidate, private` or `Referrer-Policy: no-referrer`.
- **Minimal Remediation Plan**:
  - Set `Cache-Control: no-store, no-cache, must-revalidate, private`, `Pragma: no-cache`, and `Referrer-Policy: no-referrer` on `StaffController.RequestPasswordReset` (API & Web) and `AuthController.ResetPassword` (Web).

---

## 3. Account Role Synchronization & Multi-Membership Audit
- **Authoritative Invariant**: EduScope operates as 1 `ApplicationUser` per Tenant (`CurrentTenantId`), with `UserTenantMemberships.PrimaryRole` and `AspNetUserRoles` synchronized by `UpdateStaffAsync`.
- **Single-Tenant Behavior**: Verified clean — updating Account Role updates both `UserTenantMemberships.PrimaryRole` and `AspNetUserRoles`, updates `SecurityStamp`, and preserves `UserScopeGrant` history without promoting scope grants to Account Roles.
- **Multi-Membership Risk**: Confirmed via `BLOCKER-01` above; must be closed by enforcing the single-tenant invariant in `CreateStaffAsync` and verifying `identityUser.CurrentTenantId == tenantId` on mutations.

---

## 4. Account Deactivation Audit
- **Scope**: Deactivation is **global** (`ApplicationUser.IsActive = false`, `DomainUsers.IsActive = false`, `UserTenantMemberships.IsActive = false`, `SecurityStamp` rotated).
- **Single-Tenant Behavior**: Verified clean — immediately rejects old JWT (`401`), invalidates old MVC cookie (redirects to `/auth/login`), blocks new logins (`401`), preserves historical assessments/audits, enforces self-deactivation and last-admin/last-Principal-or-Owner guards, and allows reactivation followed by fresh login.
- **Cross-Tenant Risk**: Because deactivation is global, `BLOCKER-01` must be fixed so no tenant admin can ever attach or globally disable another tenant's Identity account.

---

## 5. Password Reset Audit
- **Verified Passing**:
  - ASP.NET Identity `GeneratePasswordResetTokenAsync` / `ResetPasswordAsync` used throughout (no custom hashing).
  - Cross-user token replay (`targetTeacher`'s token submitted with `ayesha`'s `userId`) rejected with **`HTTP 400 Bad Request`**.
  - Single-use token enforcement, password policy enforcement, session revocation, zero secret logging in `AuditLogs`, and UI warning for manual sharing until Phase 8 email delivery all verified.
  - Admin-assisted password reset (`POST /api/v1/staff/{userId}/password-reset`) verified end-to-end in both API and live Chrome UI (`artifacts/staff-debt-01-final-audit/01-admin-assisted-reset-tab-1280.png`).
- **Nonblocking Limitations**:
  - Manual out-of-band link sharing until Phase 8 (`TSK-801`).
  - No rate limiting on anonymous `POST /api/v1/auth/reset-password` (mitigated by Identity DataProtection cryptographic tokens; recommend adding rate limiting in Phase 9 `TSK-901`).
  - Minor error wording difference between unknown/inactive user (`"Invalid or expired password reset link."`) and invalid token (`"Invalid token."`).

---

## 6. Session Revocation & SQL Performance Benchmark
- **Mechanism**: `JwtBearerEvents.OnTokenValidated` (API) and `CookieAuthenticationEvents.OnValidatePrincipal` (Web) execute 1 `AsNoTracking()` PK lookup on `AspNetUsers` (`IsActive`, `SecurityStamp`) per authenticated request.
- **Live Benchmark (`EduScope_IT_STAFF_DEBT01_AUDIT`)**:
  - **50/50** authenticated `GET /api/v1/auth/me` requests succeeded.
  - **Total Elapsed**: `196 ms` (**`3.92 ms/request`** average).
  - **Extra SQL Queries**: `1` lightweight PK lookup per request.
  - **Assessment**: Immediate revocation is effective and the per-request SQL overhead is low and acceptable.

---

## 7. Live Role & Privilege Escalation Matrix (Actual API Endpoints)
Executed live against `EduScope_IT_STAFF_DEBT01_AUDIT` (`artifacts/staff-debt-01-final-audit/audit-results.json`):

| Actor Role | Edit Staff (`PUT`) | Request Reset (`POST`) | Admin Reset (`POST`) | Deactivate (`POST`) | Reactivate (`POST`) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| `Owner` | `200` | `200` | `200` | `200` | `200` |
| `Principal` | `200` | `200` | `200` | `200` | `200` |
| `AcademicHead` | `200` | `200` | `200` | `200` | `200` |
| `SchoolAdmin` | `200` | `200` | `200` | `200` | `200` |
| `BranchManager` (same branch) | `200` | `200` | `200` | `200` | `200` |
| `SeniorCoordinator` | `403` | `403` | `403` | `403` | N/A |
| `HOD` | `403` | `403` | `403` | `403` | N/A |
| `Coordinator` | `403` | `403` | `403` | `403` | N/A |
| `Teacher` | `403` | `403` | `403` | `403` | N/A |
| `ManagementViewer` | `403` | `403` | `403` | `403` | N/A |

---

## 8. Live Browser Verification & UI/UX
- **Admin-Assisted Password Reset (Tab 2)**: Verified in live Chrome CDP (`artifacts/staff-debt-01-final-audit/01-admin-assisted-reset-tab-1280.png`) — UI updated password cleanly (`"Password updated and existing sessions revoked."`) and fresh API login with the new password returned `HTTP 200`.
- **Prior Visual Evidence**: `artifacts/staff-debt-01-acceptance/` screenshots (`320px`, `375px`, `1280px`) verified clean with zero horizontal overflow or button clipping.

---

## 9. Protected Database Confirmation
- Verified after disposable `EduScope_IT_STAFF_DEBT01_AUDIT` was dropped:
  - `EduScopeDb`: `ONLINE` (untouched)
  - `EduScopeDb_New`: `ONLINE` (untouched)
  - `EduScope_IT_20261130_074913_77806c05`: `ONLINE` (untouched)

---

## 10. Final Recommendation
**NOT READY** — Withhold formal acceptance and `main` merge until **`BLOCKER-01`** (cross-tenant account attachment in `CreateStaffAsync` + `CurrentTenantId` guard on global Identity mutations) and **`GAP-02`** (`Cache-Control: no-store` / `Referrer-Policy: no-referrer` on password reset endpoints/pages) are remediated under Product Owner authorization.

---

## 11. Remediation Addendum (December 10, 2026)
- **BLOCKER-01 Remediated**: `StaffManagementService.CreateStaffAsync` now enforces the single-tenant Identity invariant (unconditionally rejecting existing emails/usernames across all tenants with `"An account with this email address already exists."` and handling concurrent creations safely). `EnsureGlobalIdentityOwnership` now validates `identityUser.CurrentTenantId == tenantId` (unless `PlatformAdmin`) before any mutation in `UpdateStaffAsync`, `SetStaffActiveStateAsync`, `RequestPasswordResetAsync`, `AdminResetPasswordAsync`, and `CreateScopeGrantAsync`.
- **GAP-02 Remediated**: `Cache-Control: private, no-store, no-cache, must-revalidate`, `Pragma: no-cache`, and `Referrer-Policy: no-referrer` are now applied on all password-reset API and MVC endpoints (success and error paths), plus `<meta name="referrer" content="no-referrer" />` on `ResetPassword.cshtml`.
- **Post-Remediation Verification**: Clean Debug/Release builds (`0` errors), **136/136** Unit tests, **303/303** SQL Server Integration tests (including `Blocker01_*` and `Gap02_*`), and **5/5** live Chrome CDP remediation checks (`artifacts/staff-debt-01-remediation/`). Protected databases untouched. See [EDUSCOPE_STAFF_DEBT_01_SECURITY_REMEDIATION_REPORT.md](EDUSCOPE_STAFF_DEBT_01_SECURITY_REMEDIATION_REPORT.md).
- **Updated Status**: **REMEDIATED — Ready for Final Product Owner Acceptance** (`STAFF-DEBT-01 = InReview — Awaiting Product Owner Acceptance`).

---

## 12. Formal Product Owner Acceptance Closure (December 11, 2026)
- **Acceptance Scope**: Formal Product Owner acceptance covers **only** the security-remediated implementation (`BLOCKER-01`, `GAP-02`, and DB-verified `PlatformAdmin` support-scope isolation); the earlier vulnerable commit (`68a2f1fb406dbc7872da929249cd0b4f9eda1d39`) is preserved in audit history as not accepted.
- **PlatformAdmin Exception Hardening**: `IsVerifiedPlatformAdmin()` verifies `AspNetUsers.IsPlatformAdmin && IsActive` in SQL Server, resolves active support tenant strictly from `X-Branch-Context` / `SchoolId`, rejects `PlatformAdmin` calls lacking support context (`403 Forbidden`), and enforces `identityUser.CurrentTenantId == tenantId` across all callers so accounts outside the active support tenant can never be modified (`PlatformAdmin_SupportContext_RequiresSupportScope_AllowsInScope_BlocksOutOfScopeAndForgedHeaders`, **304/304** Integration PASS).
- **Final Status**: **`STAFF-DEBT-01 = Done — Formally Accepted by Product Owner`**. Remaining deferred items: manual reset-link sharing until `TSK-801` (no email notifications implemented) and password-reset rate limiting under `TSK-901`. `TSK-801..TSK-804` and `TSK-901..TSK-903` remain `NotStarted`.
