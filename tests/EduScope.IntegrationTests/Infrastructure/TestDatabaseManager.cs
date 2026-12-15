using EduScope.Application.Common.Interfaces;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// Manages the creation, migration, seeding, and safe destruction of the isolated SQL Server test database.
/// Strictly enforces that only databases registered under positive ownership of the current run can be deleted.
/// </summary>
public static class TestDatabaseManager
{
    private static readonly SemaphoreSlim _lock = new(1, 1);
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);
    private static bool _isInitialized;
    private static string? _activeDatabaseName;
    private static string? _activeConnectionString;

    public static string? ActiveDatabaseName => _activeDatabaseName;
    public static string CurrentConnectionString => _activeConnectionString 
        ?? throw new DatabaseSafetyException("TestDatabaseManager has not been initialized. Active connection string is null.");

    /// <summary>
    /// Initializes the isolated test database: creates database, applies EF Core migrations, and seeds core fixtures.
    /// Thread-safe and executes exactly once per test run.
    /// </summary>
    public static async Task EnsureInitializedAsync()
    {
        if (_isInitialized) return;

        if (!await _lock.WaitAsync(LockTimeout))
        {
            throw new DatabaseSafetyException("Timed out waiting for TestDatabaseManager initialization lock.");
        }

        try
        {
            if (_isInitialized) return;

            var config = TestConfiguration.Current;
            if (!config.Enabled)
            {
                throw new DatabaseSafetyException(
                    "CRITICAL SAFETY VIOLATION: Integration tests are disabled in configuration. Tests fail closed.");
            }

            var uniqueDbName = $"{config.DatabasePrefix}{RunOwnershipTracker.RunId}";

            // Safety check 1: Validate name format & absence of protected tokens
            DatabaseSafetyGuard.ValidateTestDatabaseName(uniqueDbName);

            // Build master connection string to verify non-existence and execute CREATE DATABASE
            var masterBuilder = new SqlConnectionStringBuilder(config.SqlServerConnectionString)
            {
                InitialCatalog = "master"
            };

            await using (var masterConn = new SqlConnection(masterBuilder.ConnectionString))
            {
                await masterConn.OpenAsync();
                await using (var checkCmd = masterConn.CreateCommand())
                {
                    checkCmd.CommandTimeout = 60;
                    checkCmd.CommandText = "SELECT COUNT(1) FROM sys.databases WHERE name = @dbName;";
                    checkCmd.Parameters.AddWithValue("@dbName", uniqueDbName);
                    var existsCount = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
                    if (existsCount > 0)
                    {
                        throw new DatabaseSafetyException(
                            $"CRITICAL SAFETY VIOLATION: Disposable database name '{uniqueDbName}' already exists on SQL Server. " +
                            "Refusing to adopt or migrate an existing database.");
                    }
                }

                await using (var createCmd = masterConn.CreateCommand())
                {
                    createCmd.CommandTimeout = 60;
                    createCmd.CommandText = $"CREATE DATABASE [{uniqueDbName}];";
                    await createCmd.ExecuteNonQueryAsync();
                }
            }

            // Register positive ownership ONLY after confirming fresh creation
            RunOwnershipTracker.Register(uniqueDbName);
            _activeDatabaseName = uniqueDbName;

            // Build full test connection string
            var testDbBuilder = new SqlConnectionStringBuilder(config.SqlServerConnectionString)
            {
                InitialCatalog = uniqueDbName
            };
            var testConnStr = testDbBuilder.ConnectionString;

            // Safety check 2: Validate full connection string & SQL Server target
            DatabaseSafetyGuard.ValidateConnectionString(testConnStr, config.AllowedServers);
            _activeConnectionString = testConnStr;

            // Run EF Core migrations on the isolated test database
            var options = new DbContextOptionsBuilder<EduScopeDbContext>()
                .UseSqlServer(testConnStr, sql => sql.CommandTimeout(60))
                .Options;

            var dummyTenantContext = new InitializerTenantContext();
            await using (var db = new EduScopeDbContext(options, dummyTenantContext))
            {
                await db.Database.MigrateAsync();
            }

            // Seed core test fixtures (roles, SaaS packages, schools, users, templates)
            await SeedInitialDataAsync(testConnStr);

            _isInitialized = true;
        }
        catch (Exception ex)
        {
            // Clean up inside the already-held lock via DisposeDatabaseCoreAsync (avoids non-reentrant _lock deadlock)
            if (!string.IsNullOrWhiteSpace(_activeDatabaseName) && RunOwnershipTracker.IsOwned(_activeDatabaseName))
            {
                try
                {
                    await DisposeDatabaseCoreAsync();
                }
                catch { /* suppress secondary cleanup error to preserve primary exception */ }
            }
            throw new DatabaseSafetyException($"Failed to initialize isolated integration test database: {ex.Message}", ex);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Seeds essential test fixtures using Identity managers, DataProtection, and DbContext.
    /// Seeds baseline demo records expected by integration tests into the isolated test DB only.
    /// </summary>
    private static async Task SeedInitialDataAsync(string connectionString)
    {
        var services = new ServiceCollection();

        var seedConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seeding:SeedDemoTransactions"] = "true"
            })
            .Build();

        services.AddSingleton<IConfiguration>(seedConfiguration);
        services.AddLogging();
        services.AddDataProtection();
        services.AddScoped<ICurrentTenantContext, InitializerTenantContext>();

        services.AddDbContext<EduScopeDbContext>(opt =>
            opt.UseSqlServer(connectionString, sql => sql.CommandTimeout(60)));

        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequiredLength = 6;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequireUppercase = false;
        })
        .AddRoles<ApplicationRole>()
        .AddEntityFrameworkStores<EduScopeDbContext>()
        .AddDefaultTokenProviders();

        await using var provider = services.BuildServiceProvider();
        await DatabaseSeeder.SeedAsync(provider);
        await SeedIntegrationTestSpecificFixturesAsync(provider);
    }

    private static async Task SeedIntegrationTestSpecificFixturesAsync(IServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var tenant = await context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield");
        if (tenant == null) return;

        var grade8 = await context.GradeClasses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.TenantId == tenant.Id && g.Name == "Grade 8");
        var sec8B = grade8 == null
            ? null
            : await context.ClassSections.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.TenantId == tenant.Id && s.GradeClassId == grade8.Id);
        var session = await context.AcademicSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == tenant.Id && s.IsCurrent);

        if (sec8B == null || session == null) return;

        var existingG8Enrollments = await context.StudentEnrollments.IgnoreQueryFilters()
            .CountAsync(e => e.TenantId == tenant.Id && e.ClassSectionId == sec8B.Id && e.IsActive);

        if (existingG8Enrollments >= 2) return;

        // Add dedicated Grade 8 enrolled students without touching st3/st4 (kept unenrolled for Phase 3 tests)
        var g8Students = new[]
        {
            new Student
            {
                TenantId = tenant.Id,
                SchoolId = sec8B.SchoolId,
                BranchId = sec8B.BranchId,
                FullName = "ZainabTariq Test",
                RollNumber = "08-101",
                GuardianName = "Tariq Mahmood",
                GuardianPhone = "0300-000-0201"
            },
            new Student
            {
                TenantId = tenant.Id,
                SchoolId = sec8B.SchoolId,
                BranchId = sec8B.BranchId,
                FullName = "SaadAhmed Test",
                RollNumber = "08-102",
                GuardianName = "Ahmed Nawaz",
                GuardianPhone = "0300-000-0202"
            }
        };

        context.Students.AddRange(g8Students);
        await context.SaveChangesAsync();

        foreach (var student in g8Students)
        {
            context.StudentEnrollments.Add(new StudentEnrollment
            {
                TenantId = tenant.Id,
                SchoolId = sec8B.SchoolId,
                BranchId = sec8B.BranchId,
                StudentId = student.Id,
                AcademicSessionId = session.Id,
                ClassSectionId = sec8B.Id,
                EnrollmentDate = DateTime.UtcNow,
                Status = EnrollmentStatus.Active,
                IsActive = true
            });
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Safely tears down the isolated test database created for this run.
    /// Strictly verifies that the database is registered as owned by this run.
    /// </summary>
    public static async Task DisposeDatabaseAsync()
    {
        if (!await _lock.WaitAsync(LockTimeout))
        {
            throw new DatabaseSafetyException("Timed out waiting for TestDatabaseManager disposal lock.");
        }

        try
        {
            await DisposeDatabaseCoreAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    private static async Task DisposeDatabaseCoreAsync()
    {
        if (string.IsNullOrWhiteSpace(_activeDatabaseName)) return;

        var dbName = _activeDatabaseName;

        try
        {
            // Safety check 3: Verify deletion permission against owned database set
            DatabaseSafetyGuard.ValidateDeletionPermission(dbName, RunOwnershipTracker.GetOwnedDatabases());

            var config = TestConfiguration.Current;
            var masterBuilder = new SqlConnectionStringBuilder(config.SqlServerConnectionString)
            {
                InitialCatalog = "master"
            };

            SqlConnection.ClearAllPools();

            await using (var masterConn = new SqlConnection(masterBuilder.ConnectionString))
            {
                await masterConn.OpenAsync();
                await using var cmd = masterConn.CreateCommand();
                cmd.CommandTimeout = 60;
                cmd.CommandText = $@"
                    IF EXISTS (SELECT * FROM sys.databases WHERE name = '{dbName}')
                    BEGIN
                        ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                        DROP DATABASE [{dbName}];
                    END";
                await cmd.ExecuteNonQueryAsync();
            }

            RunOwnershipTracker.Unregister(dbName);
            _activeDatabaseName = null;
            _activeConnectionString = null;
            _isInitialized = false;
        }
        catch (DatabaseSafetyException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DatabaseSafetyException($"Failed to dispose isolated test database '{_activeDatabaseName}': {ex.Message}", ex);
        }
    }

    private class InitializerTenantContext : ICurrentTenantContext
    {
        public Guid TenantId { get; set; } = Guid.Empty;
        public Guid? SchoolId { get; set; }
        public Guid? ActiveBranchId { get; set; }
        public Guid? UserId { get; set; }
        public string? UserEmail { get; set; } = "system@eduscope.app";
        public Guid? SupportSessionId => null;
        public bool IsPlatformAdmin => true;
        public bool IsAuthenticated => true;
        public bool HasRole(SystemRole role) => true;
        public void SetExplicitContext(Guid tenantId, Guid? schoolId, Guid? branchId)
        {
            TenantId = tenantId;
            SchoolId = schoolId;
            ActiveBranchId = branchId;
        }
    }
}
