using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// Mandatory negative safety tests verifying that DatabaseSafetyGuard strictly fails closed
/// and prevents any automated tests from ever targeting, migrating, modifying, or deleting
/// protected development databases (EduScopeDb, EduScopeDb_New) or untracked databases.
/// </summary>
public class DatabaseSafetyGuardTests
{
    private const string ServerInstance = "Server=Anjum-Mac;Trusted_Connection=True;TrustServerCertificate=True;";

    [Theory]
    [InlineData("EduScopeDb")]
    [InlineData("eduscopedb")]
    [InlineData("EDUSCOPEDB")]
    public void ValidateTestDatabaseName_TargetingEduScopeDb_ThrowsDatabaseSafetyException(string dbName)
    {
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateTestDatabaseName(dbName));
        Assert.Contains("CRITICAL SAFETY VIOLATION", ex.Message);
        Assert.Contains("protected database", ex.Message);
    }

    [Theory]
    [InlineData("EduScopeDb_New")]
    [InlineData("eduscopedb_new")]
    [InlineData("EDUSCOPEDB_NEW")]
    public void ValidateTestDatabaseName_TargetingEduScopeDb_New_ThrowsDatabaseSafetyException(string dbName)
    {
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateTestDatabaseName(dbName));
        Assert.Contains("CRITICAL SAFETY VIOLATION", ex.Message);
        Assert.Contains("protected database", ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateTestDatabaseName_MissingOrEmpty_ThrowsDatabaseSafetyException(string? dbName)
    {
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateTestDatabaseName(dbName));
        Assert.Contains("cannot be null or whitespace", ex.Message);
    }

    [Theory]
    [InlineData("MyTestDb")]
    [InlineData("Test_EduScope")]
    [InlineData("EduScope_Test")]
    [InlineData("EduScopeDb_Temp")]
    [InlineData("TempDb")]
    [InlineData("EduScope_IT_")] // Prefix without unique run suffix
    public void ValidateTestDatabaseName_InvalidPrefixOrMissingSuffix_ThrowsDatabaseSafetyException(string dbName)
    {
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateTestDatabaseName(dbName));
        Assert.Contains("SAFETY VIOLATION", ex.Message);
    }

    [Fact]
    public void ValidateConnectionString_TargetingEduScopeDb_ThrowsDatabaseSafetyException()
    {
        var connStr = $"{ServerInstance}Database=EduScopeDb;";
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateConnectionString(connStr));
        Assert.Contains("CRITICAL SAFETY VIOLATION", ex.Message);
    }

    [Fact]
    public void ValidateConnectionString_TargetingEduScopeDb_New_ThrowsDatabaseSafetyException()
    {
        var connStr = $"{ServerInstance}Database=EduScopeDb_New;";
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateConnectionString(connStr));
        Assert.Contains("CRITICAL SAFETY VIOLATION", ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateConnectionString_MissingOrEmpty_ThrowsDatabaseSafetyException(string? connStr)
    {
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateConnectionString(connStr));
        Assert.Contains("missing or empty", ex.Message);
    }

    [Fact]
    public void ValidateConnectionString_MissingDataSource_ThrowsDatabaseSafetyException()
    {
        var connStr = "Database=EduScope_IT_20261203_test;Trusted_Connection=True;";
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateConnectionString(connStr));
        Assert.Contains("DataSource", ex.Message);
    }

    [Fact]
    public void ValidateConnectionString_WithAttachDbFilename_ThrowsDatabaseSafetyException()
    {
        var connStr = $"{ServerInstance}Database=EduScope_IT_20261203_test;AttachDBFilename=C:\\temp\\EduScopeDb_New.mdf;";
        var ex = Assert.Throws<DatabaseSafetyException>(() => DatabaseSafetyGuard.ValidateConnectionString(connStr));
        Assert.Contains("AttachDBFilename", ex.Message);
    }

    [Fact]
    public void ValidateConnectionString_DisallowedServerInstance_ThrowsDatabaseSafetyException()
    {
        var connStr = "Server=prod-sql.example.com;Database=EduScope_IT_20261203_test;Trusted_Connection=True;";
        var ex = Assert.Throws<DatabaseSafetyException>(() =>
            DatabaseSafetyGuard.ValidateConnectionString(connStr, new[] { "Anjum-Mac", "localhost" }));
        Assert.Contains("allowed test server", ex.Message);
    }

    [Fact]
    public void TestConfiguration_Disabled_FailsClosed()
    {
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IntegrationTests:Enabled"] = "false",
                ["IntegrationTests:SqlServer"] = ServerInstance,
                ["IntegrationTests:DatabasePrefix"] = "EduScope_IT_"
            })
            .Build();

        var ex = Assert.Throws<DatabaseSafetyException>(() => TestConfiguration.LoadFromConfiguration(cfg));
        Assert.Contains("disabled", ex.Message);
    }

    [Fact]
    public void TestConfiguration_MissingSqlServer_FailsClosed()
    {
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IntegrationTests:Enabled"] = "true",
                ["IntegrationTests:DatabasePrefix"] = "EduScope_IT_"
            })
            .Build();

        var ex = Assert.Throws<DatabaseSafetyException>(() => TestConfiguration.LoadFromConfiguration(cfg));
        Assert.Contains("missing", ex.Message);
    }

    [Fact]
    public void TestConfiguration_BaseConnectionTargetingProtectedDb_FailsClosed()
    {
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IntegrationTests:Enabled"] = "true",
                ["IntegrationTests:SqlServer"] = $"{ServerInstance}Database=EduScopeDb_New;",
                ["IntegrationTests:DatabasePrefix"] = "EduScope_IT_"
            })
            .Build();

        var ex = Assert.Throws<DatabaseSafetyException>(() => TestConfiguration.LoadFromConfiguration(cfg));
        Assert.Contains("CRITICAL SAFETY VIOLATION", ex.Message);
    }

    [Fact]
    public void ValidateConnectionString_ValidPrefixedDatabase_Succeeds()
    {
        var validDb = "EduScope_IT_20261130_unit_test";
        var connStr = $"{ServerInstance}Database={validDb};";

        // Must not throw
        DatabaseSafetyGuard.ValidateConnectionString(connStr);
    }

    [Fact]
    public void ValidateDeletionPermission_DatabaseNotOwnedByCurrentRun_ThrowsDatabaseSafetyException()
    {
        var foreignDb = "EduScope_IT_foreign_run_123";
        var ownedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "EduScope_IT_current_run_456"
        };

        var ex = Assert.Throws<DatabaseSafetyException>(() => 
            DatabaseSafetyGuard.ValidateDeletionPermission(foreignDb, ownedSet));

        Assert.Contains("CRITICAL SAFETY VIOLATION", ex.Message);
        Assert.Contains("not registered as owned by the current active test run", ex.Message);
    }

    [Fact]
    public void ValidateDeletionPermission_InterruptedOrPreExistingDatabase_CannotBeDeleted()
    {
        var preExistingDb = "EduScope_IT_20261129_leftover_db";
        var ownedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // Current run owns nothing

        var ex = Assert.Throws<DatabaseSafetyException>(() => 
            DatabaseSafetyGuard.ValidateDeletionPermission(preExistingDb, ownedSet));

        Assert.Contains("CRITICAL SAFETY VIOLATION", ex.Message);
    }

    [Fact]
    public void ValidateDeletionPermission_ProtectedDatabase_ThrowsEvenIfAttemptedToRegister()
    {
        var protectedDb = "EduScopeDb_New";
        var ownedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { protectedDb };

        var ex = Assert.Throws<DatabaseSafetyException>(() => 
            DatabaseSafetyGuard.ValidateDeletionPermission(protectedDb, ownedSet));

        Assert.Contains("CRITICAL SAFETY VIOLATION", ex.Message);
    }

    [Fact]
    public void RunOwnershipTracker_RegistersAndVerifiesRunOwnership()
    {
        var testDb = $"EduScope_IT_{Guid.NewGuid():N}";
        RunOwnershipTracker.Register(testDb);

        Assert.True(RunOwnershipTracker.IsOwned(testDb));
        Assert.Contains(testDb, RunOwnershipTracker.GetOwnedDatabases());

        RunOwnershipTracker.Unregister(testDb);
        Assert.False(RunOwnershipTracker.IsOwned(testDb));
    }
}
