# EduScope — Deployment & Operations Guide

## 1. Hosting Architecture & Prerequisites

EduScope is designed for production deployment on Windows VPS (IIS / Plesk) or Linux/Kestrel servers with Microsoft SQL Server.

### Server Requirements:
- **Operating System**: Windows Server 2022 / Windows 11 Pro or Ubuntu 24.04 LTS.
- **Runtime**: ASP.NET Core Runtime 10.0 (Hosting Bundle for IIS).
- **Database**: Microsoft SQL Server 2019+ (Standard, Developer, or Express).
- **Web Server**: IIS with ASP.NET Core Module v2 (ANCM) or Kestrel reverse-proxied behind Nginx/Caddy.
- **Node.js**: Node 20+ / 22+ LTS (for asset compilation during build/publish).

---

## 2. Environment Configuration

AppSettings structure (`appsettings.Production.json`):
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=EduScope_Prod;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;"
  },
  "JwtSettings": {
    "Secret": "#{JWT_SECRET}#",
    "Issuer": "https://eduscope.app",
    "Audience": "https://eduscope.app",
    "ExpiryMinutes": 60
  },
  "Storage": {
    "Provider": "LocalDisk",
    "BasePath": "C:\\EduScopeStorage\\Files"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "System": "Warning"
      }
    }
  }
}
```

---

## 3. Deployment Steps (IIS / Plesk)

1. **Build & Publish**:
   ```bash
   npm run build --prefix src/EduScope.Web
   dotnet publish src/EduScope.Web/EduScope.Web.csproj -c Release -o ./publish
   ```
2. **Database Migration**:
   ```bash
   dotnet ef database update --project src/EduScope.Infrastructure --startup-project src/EduScope.Api
   ```
3. **IIS Configuration**:
   - Create IIS Application Pool with `.NET CLR Version: No Managed Code`, `Pipeline Mode: Integrated`.
   - Point IIS Site physical directory to `./publish`.
   - Grant IIS AppPool identity read/write permissions to storage directory.
