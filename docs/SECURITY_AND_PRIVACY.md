# EduScope — Security & Privacy Architecture

## 1. Threat Model & Security Posture

EduScope processes sensitive institutional evaluations, teacher performance records, and student academic data.

### Threat Mitigations:
1. **Tenant Data Leakage / IDOR**:
   - Mitigated by EF Core Global Query Filters + explicit service-layer ownership validation.
   - Forged `TenantId`, `SchoolId`, or `BranchId` parameters are completely ineffective.
2. **Privilege Escalation**:
   - Role claims and permissions verified via ASP.NET Core Policy-based authorization.
   - Client-side role selection is purely a UI convenience in demo mode; all API endpoints enforce cryptographically signed claims.
3. **Cross-Site Request Forgery (CSRF)**:
   - Antiforgery tokens validated on all state-modifying MVC cookie requests.
   - API endpoints using Bearer tokens are immune to CSRF.
4. **Data Tampering & Concurrency**:
   - Concurrency tokens (`RowVersion`) on assessment and subscription records prevent lost updates and race conditions.
5. **Unauthorized File Access**:
   - Uploaded evidence and generated reports are stored outside public web roots.
   - File download endpoints stream files only after verifying that the requesting user has valid tenant and scope permissions.

---

## 2. Student Privacy & Minor Data Protection

- Student personal identifiers are strictly minimized to educational necessities: Roll Number, Full Name, Grade, Section, Guardian Name, Emergency Phone.
- No sensitive biometric or non-academic data is collected.
- Student notebook evaluations focus on academic work quality, not personal student tracking.
- Access to student rosters is restricted to authorized school staff.

---

## 3. Auditing & Compliance

- Sensitive operations write to an append-only `AuditLog`:
  - `Id`, `TenantId`, `UserId`, `Action`, `EntityType`, `EntityId`, `OldValues`, `NewValues`, `IpAddress`, `TimestampUtc`.
- Audited actions include:
  - User sign-in and failed login attempts.
  - Role and scope assignment changes.
  - Template version publishing.
  - Assessment approvals and returns.
  - Subscription and package overrides.
  - Bulk report exports and data downloads.

---

## 4. Authentication Architecture & Scheme Reconciliation

### Dual-Scheme Architecture
EduScope uses a cleanly separated, cooperative authentication architecture:
1. **MVC Web Shell (`EduScope.Web`)**:
   - Primary Scheme: `CookieAuthenticationDefaults.AuthenticationScheme` (`"Cookies"` / `EduScope.Auth`).
   - Cookie Settings: `HttpOnly = true`, `SameSiteMode.Lax`, `SecurePolicy = Always`, `SlidingExpiration = true`, `ExpireTimeSpan = 8 hours`.
   - Default Challenge Scheme: Explicitly set to `CookieAuthenticationDefaults.AuthenticationScheme`.
   - Identity Cookie Override: `builder.Services.ConfigureApplicationCookie(...)` explicitly aligns `LoginPath = "/auth/login"`, `LogoutPath = "/auth/logout"`, and `AccessDeniedPath = "/auth/access-denied"`, ensuring ASP.NET Core Identity never issues challenges pointing to the nonexistent `/Account/Login`.
2. **Web API (`EduScope.Api`)**:
   - Primary Scheme: `JwtBearerDefaults.AuthenticationScheme` (`"Bearer"`).
   - Token validation: Cryptographically validated using HMAC-SHA256 with configured issuer, audience, and signing key.
3. **Web-to-API Bridging (`AuthHeaderHandler`)**:
   - An ASP.NET Core `DelegatingHandler` automatically forwards the authenticated user's JWT Bearer token and active `X-Branch-Context` header to all outgoing API calls.

### Open Redirect Defense
- The MVC login endpoint validates `returnUrl` using `Url.IsLocalUrl(returnUrl)`.
- In addition to local URL syntax checks, `ILandingPageService.IsAuthorizedForUrl(user, returnUrl)` evaluates whether the authenticated user holds valid role permissions for the target route. If unauthorized or external, the application redirects safely to the user's role-based landing page, preventing open redirect vulnerabilities and authorization loops.

### Demo Persona Switching Restrictions
- The `/auth/switch-demo` endpoint is strictly guarded by `IWebHostEnvironment.IsDevelopment()` or an explicit `EnableDemoQuickLogin == true` configuration flag.
- On switching personas:
  - The previous session is completely invalidated via `HttpContext.SignOutAsync()`.
  - Both `EduScope.Auth` and `eduscope_jwt` cookies are cleared.
  - A new authenticated session with fresh claims and JWT is established against the API.
  - Prevents prior session or cross-tenant claim leakage.
