using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// Custom WebApplicationFactory for EduScope.Web (MVC) integration tests.
/// Guarantees that the web application host uses the isolated SQL Server test database
/// and never touches protected databases (EduScopeDb or EduScopeDb_New).
/// </summary>
public class EduScopeWebTestFactory : WebApplicationFactory<EduScope.Web.Program>, IAsyncLifetime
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
        EduScopeApiTestFactory.ConfigureIsolatedHost(builder, enableDemoQuickLogin: true);
    }
}
