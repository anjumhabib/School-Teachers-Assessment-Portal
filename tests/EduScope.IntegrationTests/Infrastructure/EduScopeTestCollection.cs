using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// xUnit collection fixture that manages the lifecycle of the isolated SQL Server test database.
/// Ensures the database is created and seeded before any test in the collection runs,
/// and safely torn down after all tests in the collection complete.
/// </summary>
public class EduScopeTestDatabaseFixture : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await TestDatabaseManager.EnsureInitializedAsync();
    }

    public async Task DisposeAsync()
    {
        await TestDatabaseManager.DisposeDatabaseAsync();
    }
}

[CollectionDefinition(Name)]
public class EduScopeTestCollection : ICollectionFixture<EduScopeTestDatabaseFixture>
{
    public const string Name = "EduScopeIntegrationTestCollection";
}
