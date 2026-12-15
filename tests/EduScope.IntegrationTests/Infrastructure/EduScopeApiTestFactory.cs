using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// Custom WebApplicationFactory for EduScope.Api integration tests.
/// Guarantees that the application host uses the isolated SQL Server test database
/// and never connects to protected databases (EduScopeDb or EduScopeDb_New).
/// </summary>
public class EduScopeApiTestFactory : WebApplicationFactory<EduScope.Api.Program>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await TestDatabaseManager.EnsureInitializedAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ConfigureIsolatedHost(builder, enableDemoQuickLogin: false);
    }

    internal static void ConfigureIsolatedHost(IWebHostBuilder builder, bool enableDemoQuickLogin)
    {
        TestDatabaseManager.EnsureInitializedAsync().GetAwaiter().GetResult();
        var testConnStr = TestDatabaseManager.CurrentConnectionString;
        var allowedServers = TestConfiguration.Current.AllowedServers;

        DatabaseSafetyGuard.ValidateConnectionString(testConnStr, allowedServers);

        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((context, config) =>
        {
            var overrides = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = testConnStr,
                ["ConnectionStrings:DefaultConnection0"] = testConnStr,
                ["Seeding:SeedDemoTransactions"] = "false",
                ["Notifications:BackgroundWorker:Enabled"] = "false",
                ["Notifications:Email:Enabled"] = "false",
                ["Storage:LocalRootPath"] = Path.Combine(Path.GetTempPath(), "EduScope_IT_Storage", new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(testConnStr).InitialCatalog)
            };
            if (enableDemoQuickLogin)
            {
                overrides["EnableDemoQuickLogin"] = "true";
            }

            config.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<EduScopeDbContext>));
            if (descriptor != null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<EduScopeDbContext>((sp, options) =>
            {
                var hostConfig = sp.GetRequiredService<IConfiguration>();
                var configuredConn = hostConfig.GetConnectionString("DefaultConnection");
                DatabaseSafetyGuard.ValidateConnectionString(configuredConn, allowedServers);
                DatabaseSafetyGuard.ValidateConnectionString(testConnStr, allowedServers);

                options.UseSqlServer(testConnStr, sql =>
                {
                    sql.MigrationsAssembly(typeof(EduScopeDbContext).Assembly.FullName);
                    sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
                    sql.CommandTimeout(60);
                });
            });
        });
    }
}
