using EduScope.Application.Common.Interfaces;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EduScope.IntegrationTests;

public class TestTenantContext : ICurrentTenantContext
{
    public Guid TenantId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? ActiveBranchId { get; set; }
    public Guid? UserId { get; set; }
    public string? UserEmail { get; set; }
    public Guid? SupportSessionId => null;
    public bool IsPlatformAdmin { get; set; }
    public bool IsAuthenticated => true;

    public bool HasRole(SystemRole role) => false;
    public void SetExplicitContext(Guid tenantId, Guid? schoolId, Guid? branchId)
    {
        TenantId = tenantId;
        SchoolId = schoolId;
        ActiveBranchId = branchId;
    }
}

[Collection(EduScopeTestCollection.Name)]
public class SqlServerTenantIsolationTests
{
    private static string ConnectionString => TestDatabaseManager.CurrentConnectionString;

    [Fact]
    public async Task GlobalQueryFilter_StrictlyIsolatesData_BetweenTenantsOnSqlServer()
    {
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();

        // 1. Seed two tenants and schools using a context without filter bypass
        var seedOptions = new DbContextOptionsBuilder<EduScopeDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

        var adminContext = new TestTenantContext { IsPlatformAdmin = true };
        try
        {
            await using (var db = new EduScopeDbContext(seedOptions, adminContext))
            {
                var tenantA = new Tenant { Id = tenantAId, Name = "Tenant A School System", Code = $"TA_{Guid.NewGuid():N}" };
                var schoolA = new School { TenantId = tenantAId, Name = "School A", Code = "SCH-A" };

                var tenantB = new Tenant { Id = tenantBId, Name = "Tenant B School System", Code = $"TB_{Guid.NewGuid():N}" };
                var schoolB = new School { TenantId = tenantBId, Name = "School B", Code = "SCH-B" };

                db.Tenants.AddRange(tenantA, tenantB);
                db.Schools.AddRange(schoolA, schoolB);
                await db.SaveChangesAsync();
            }

            // 2. Query as Tenant A: MUST ONLY see School A, NEVER School B
            var tenantAContext = new TestTenantContext { TenantId = tenantAId, IsPlatformAdmin = false };
            await using (var dbA = new EduScopeDbContext(seedOptions, tenantAContext))
            {
                var visibleSchools = await dbA.Schools.ToListAsync();

                Assert.Contains(visibleSchools, s => s.TenantId == tenantAId && s.Name == "School A");
                Assert.DoesNotContain(visibleSchools, s => s.TenantId == tenantBId);
                Assert.DoesNotContain(visibleSchools, s => s.Name == "School B");
            }

            // 3. Query as Tenant B: MUST ONLY see School B, NEVER School A
            var tenantBContext = new TestTenantContext { TenantId = tenantBId, IsPlatformAdmin = false };
            await using (var dbB = new EduScopeDbContext(seedOptions, tenantBContext))
            {
                var visibleSchools = await dbB.Schools.ToListAsync();

                Assert.Contains(visibleSchools, s => s.TenantId == tenantBId && s.Name == "School B");
                Assert.DoesNotContain(visibleSchools, s => s.TenantId == tenantAId);
                Assert.DoesNotContain(visibleSchools, s => s.Name == "School A");
            }
        }
        finally
        {
            // Clean up test records
            await using var cleanDb = new EduScopeDbContext(seedOptions, adminContext);
            var schools = await cleanDb.Schools.IgnoreQueryFilters()
                .Where(s => s.TenantId == tenantAId || s.TenantId == tenantBId).ToListAsync();
            var tenants = await cleanDb.Tenants.IgnoreQueryFilters()
                .Where(t => t.Id == tenantAId || t.Id == tenantBId).ToListAsync();
            cleanDb.Schools.RemoveRange(schools);
            cleanDb.Tenants.RemoveRange(tenants);
            await cleanDb.SaveChangesAsync();
        }
    }
}

