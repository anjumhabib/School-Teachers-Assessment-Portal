# EduScope — Local Development & Visual Studio 2026 Guide

This guide describes how to configure, run, debug, and test the **EduScope** multi-tenant SaaS application locally using **Visual Studio 2026** (or Visual Studio 2022 v17.11+) and the .NET 10 LTS CLI.

---

## 1. System Requirements & Environment

| Component | Minimum Version | Verified Local Environment |
| :--- | :--- | :--- |
| **Operating System** | Windows 10 / 11 / Server 2022 | Windows 11 Pro 64-bit |
| **IDE** | Visual Studio 2026 (or 2022 v17.11+) | Visual Studio 2026 Preview / Community |
| **.NET SDK** | .NET 10.0 LTS | `10.0.300` |
| **Database** | Microsoft SQL Server 2019+ or LocalDB | SQL Server 2019 Developer Edition (`.`) |
| **Node.js** *(Optional for TS edits)* | Node.js v20+ LTS | Node.js v26.13.1 / npm 11.20.0 |

---

## 2. Visual Studio 2026 Multi-Project Startup (`F5`)

EduScope uses the modern Visual Studio solution format (`EduScope.slnx`) paired with a shared multi-project launch profile (`EduScope.slnLaunch`).

### Launch Profile: `EduScope - API + Web`

The shared profile is configured in `EduScope.slnLaunch` in the solution root:
- **`EduScope.Api`**: Action = `Start` (Debug), Profile = `https` (`https://localhost:7055`). Browser window is suppressed (`launchBrowser: false`).
- **`EduScope.Web`**: Action = `Start` (Debug), Profile = `https` (`https://localhost:7172`). Default browser launches automatically (`launchBrowser: true`).
- **All other projects**: Action = `None`.

### Step-by-Step Instructions to Run:

1. **Open Solution**:
   Double-click `EduScope.slnx` or open it from Visual Studio 2026 via **File > Open > Project/Solution**.

2. **Select Multi-Project Launch Profile**:
   On the Visual Studio Standard toolbar, click the Startup Projects dropdown (next to the green **Start** button).
   Select **`EduScope - API + Web`**.
   *(If not visible in the dropdown, right-click the solution in Solution Explorer > **Configure Startup Projects...** > choose **Multiple startup projects** > select **EduScope - API + Web**).*

3. **Start Debugging (`F5`)**:
   Press **`F5`** (or click the green **Start** button).
   - Visual Studio builds all 8 projects.
   - `EduScope.Api` starts listening on `https://localhost:7055` and verifies SQL Server connection/migrations.
   - `EduScope.Web` starts listening on `https://localhost:7172` (and `http://localhost:5001`).
   - Your default browser automatically opens `https://localhost:7172/`.

---

## 3. Application URLs & Endpoints

| Application | Protocol | Local Address | Description |
| :--- | :--- | :--- | :--- |
| **EduScope.Web** (MVC UI) | HTTPS | `https://localhost:7172` | Main SaaS user interface & layouts |
| **EduScope.Web** (HTTP fallback) | HTTP | `http://localhost:5001` | Local HTTP binding |
| **EduScope.Api** (REST API) | HTTPS | `https://localhost:7055` | Versioned REST API (`/api/v1/...`) |
| **EduScope.Api** (HTTP fallback) | HTTP | `http://localhost:5035` | Local HTTP binding |
| **API Health Check** | HTTPS | `https://localhost:7055/api/v1/health` | Live JSON health check probe |

---

## 4. API-to-Web Communication & Live Smoke Test

### Configuration
In `src/EduScope.Web/appsettings.json`:
```json
"ApiSettings": {
  "BaseUrl": "https://localhost:7055"
}
```
The MVC application injects this into the browser global context via `_Layout.cshtml`:
```javascript
window.EDUSCOPE_API_BASE = 'https://localhost:7055';
```
All client API calls (`src/EduScope.Web/TypeScript/api/apiClient.ts`) automatically prepend `EDUSCOPE_API_BASE`.

### Visual Live Connectivity Verification
When `EduScope.Web` opens in the browser:
1. **Top Bar Status Indicator**: An **API Status** button displays in the top-right header:
   - Green indicator `● API Online (xx ms)`: Web application has successfully pinged `https://localhost:7055/api/v1/health`.
   - Red indicator `● API Offline`: The API is unreachable.
2. **Interactive End-to-End Smoke Test**:
   - Click the **API Status** button in the top bar.
   - An interactive modal appears and executes 3 live tests:
     - **Step 1: Health Check** (`GET /api/v1/health`) — Verifies status, version, and latency.
     - **Step 2: Database Authentication** (`POST /api/v1/auth/login`) — Authenticates `nadia@greenfield.edu.pk` against SQL Server Identity and returns a signed JWT token.
     - **Step 3: Protected Claims Verification** (`GET /api/v1/auth/me`) — Transmits the JWT Bearer token to the protected endpoint, verifying user claims and tenant authorization.
   - A green confirmation banner indicates full end-to-end operation across Web, API, and SQL Server.

---

## 5. Development Credentials

The database automatically seeds development accounts upon initial startup. All accounts are active and ready:

### Platform Administrator (Super Admin)
- **Email**: `admin@eduscope.app`
- **Password**: `Admin@123!`
- **Role**: `PlatformAdmin` (Multi-tenant SaaS & package administration)

### Greenfield Public School (Main Campus)
All school accounts use the password: **`Password123!`**

| Name | Email | Role | Scope |
| :--- | :--- | :--- | :--- |
| **Nadia Siddiqui** | `nadia@greenfield.edu.pk` | `Principal` | Full Campus Oversight |
| **Farah Iqbal** | `farah@greenfield.edu.pk` | `SeniorCoordinator` | Middle School (Grades 6–8) |
| **Sana Fatima** | `sana@greenfield.edu.pk` | `Coordinator` | English & Mathematics |
| **Usman Khan** | `usman@greenfield.edu.pk` | `Coordinator` | Science |
| **Ayesha Malik** | `ayesha@greenfield.edu.pk` | `Teacher` | Grade 7-A (English) |
| **Bilal Ahmed** | `bilal@greenfield.edu.pk` | `Teacher` | Grade 8-B (Mathematics) |
| **Hina Tariq** | `hina@greenfield.edu.pk` | `Teacher` | Grade 6-A (Science) |
| **Kamran Saeed** | `kamran@greenfield.edu.pk` | `HOD` | Science Department |
| **Zoya Aslam** | `zoya@greenfield.edu.pk` | `SchoolAdmin` | Campus Operations & Data |

---

## 6. Database Verification & SQL Server Setup

- **Connection String** (`src/EduScope.Api/appsettings.json` and `src/EduScope.Web/appsettings.json`):
  ```
  Server=.;Database=EduScopeDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;
  ```
- **Automatic Migration**: `DatabaseSeeder.SeedAsync` executes `context.Database.MigrateAsync()` on startup, creating the schema and applying any pending migrations.
- **Seeded Entities**:
  - 40 tables with indexed foreign keys, global query filters, and decimal precisions.
  - 2 SaaS Packages: `TRIAL` (Free Trial), `PRO` (Professional with multi-campus limits).
  - 1 Organization Tenant: `greenfield` (Greenfield Public School).
  - 1 Campus Branch: `CAMPUS-1` (Main Campus, Lahore).
  - 3 Grades with Sections: Grade 6 (A, B), Grade 7 (A, B), Grade 8 (A, B).
  - 3 Core Subjects: English, Mathematics, Science.
  - 4 Enrolled Students: Ali Raza, Fatima Zahra, Hamza Ali, Maryam Noor.
  - 2 Published Rubric Templates: `TMP-101` (Classroom Observation), `TMP-102` (Notebook Inspection).

---

## 7. TypeScript & Frontend Compilation Workflow

The compiled frontend assets are committed directly to `src/EduScope.Web/wwwroot/dist/bundle.iife.js`.
- **Zero Node.js dependency for runtime**: Visual Studio runs the application immediately without requiring Node.js to be installed or running.
- **Modifying TypeScript**: When editing files in `src/EduScope.Web/TypeScript`:
  - **One-off build**:
    ```powershell
    pwsh src/EduScope.Web/build-assets.ps1
    ```
    or
    ```powershell
    cd src/EduScope.Web
    npm run build
    ```
  - **Watch mode** (automatically recompiles on file save):
    ```powershell
    cd src/EduScope.Web
    npm run watch
    ```
- **No separate Vite server required**: The compiled bundle is loaded directly by ASP.NET Core via `<script src="~/dist/bundle.iife.js" asp-append-version="true"></script>`.

---

## 8. CLI Alternative (Running Without Visual Studio)

If developing outside Visual Studio:

```powershell
# Terminal 1 — Start REST API
dotnet run --project src/EduScope.Api/EduScope.Api.csproj --launch-profile https

# Terminal 2 — Start MVC Web
dotnet run --project src/EduScope.Web/EduScope.Web.csproj --launch-profile https
```

---

## 9. Running Automated Tests

Run the complete solution test suite (14 tests across unit and integration suites):

```powershell
dotnet test
```

Or run targeted suites:
```powershell
# 1. Scoring & Recurrence Unit Tests (9 tests)
dotnet test tests/EduScope.UnitTests/EduScope.UnitTests.csproj

# 2. SQL Server Isolation & Live API Tests (5 tests)
dotnet test tests/EduScope.IntegrationTests/EduScope.IntegrationTests.csproj
```

---

## 10. Troubleshooting

| Issue | Cause | Resolution |
| :--- | :--- | :--- |
| **Port Conflict (7055 / 7172)** | Another process is holding the port. | Run `Get-NetTCPConnection -LocalPort 7055` in PowerShell, identify PID, and terminate it. |
| **SSL Certificate Untrusted** | .NET dev cert not trusted on the machine. | Run `dotnet dev-certs https --trust` in an elevated terminal. |
| **SQL Server Connection Error** | SQL Server service stopped or instance name different. | Ensure SQL Server is running. Update `Server=.` in `appsettings.json` if using a named instance like `Server=.\SQLEXPRESS`. |
| **Locked EXE on Build** | Visual Studio or dotnet process running. | Stop debugging in Visual Studio before rebuilding the project. |
