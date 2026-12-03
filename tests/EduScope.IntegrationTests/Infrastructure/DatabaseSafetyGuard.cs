using Microsoft.Data.SqlClient;

namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// Authoritative database safety validator.
/// Strictly enforces that automated integration tests only ever interact with disposable
/// databases prefixed with 'EduScope_IT_' and positively registered as owned by the current run.
/// Fails closed if any condition is violated.
/// </summary>
public static class DatabaseSafetyGuard
{
    public const string AllowedPrefix = "EduScope_IT_";

    public static readonly string[] ProtectedDatabaseNames = 
    [
        "EduScopeDb",
        "EduScopeDb_New"
    ];

    /// <summary>
    /// Validates that a target database name strictly adheres to disposable integration test rules.
    /// </summary>
    public static void ValidateTestDatabaseName(string? databaseName)
    {
        if (string.IsNullOrWhiteSpace(databaseName))
        {
            throw new DatabaseSafetyException(
                "SAFETY VIOLATION: Database name cannot be null or whitespace. Tests fail closed.");
        }

        var trimmed = databaseName.Trim();

        // Check against protected database names (exact match first)
        foreach (var protectedDb in ProtectedDatabaseNames)
        {
            if (string.Equals(trimmed, protectedDb, StringComparison.OrdinalIgnoreCase))
            {
                throw new DatabaseSafetyException(
                    $"CRITICAL SAFETY VIOLATION: Attempted to target protected database '{trimmed}'. " +
                    "Automated integration testing against protected databases is strictly prohibited!");
            }
        }

        // Also prevent names like 'EduScopeDb_Copy' or 'EduScopeDb_New_Test' unless prefixed with EduScope_IT_
        foreach (var protectedDb in ProtectedDatabaseNames)
        {
            if (trimmed.IndexOf(protectedDb, StringComparison.OrdinalIgnoreCase) >= 0 &&
                !trimmed.StartsWith(AllowedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new DatabaseSafetyException(
                    $"CRITICAL SAFETY VIOLATION: Database name '{trimmed}' contains protected token '{protectedDb}' without the mandatory '{AllowedPrefix}' prefix.");
            }
        }

        // Must strictly start with the allowed prefix
        if (!trimmed.StartsWith(AllowedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new DatabaseSafetyException(
                $"SAFETY VIOLATION: Database '{trimmed}' does not use the required integration test prefix '{AllowedPrefix}'.");
        }

        // Must include a non-empty unique run identifier suffix
        if (trimmed.Length <= AllowedPrefix.Length)
        {
            throw new DatabaseSafetyException(
                $"SAFETY VIOLATION: Database name '{trimmed}' must include a unique run identifier suffix following '{AllowedPrefix}'.");
        }
    }

    /// <summary>
    /// Validates base server connection settings (non-empty DataSource, no AttachDBFilename, optional server allowlist)
    /// and rejects any protected database name if InitialCatalog is already set.
    /// </summary>
    public static void ValidateServerConnection(string? connectionString, IReadOnlyCollection<string>? allowedServers = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new DatabaseSafetyException(
                "SAFETY VIOLATION: Integration test connection string is missing or empty. Automated tests fail closed.");
        }

        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (Exception ex)
        {
            throw new DatabaseSafetyException(
                $"SAFETY VIOLATION: Failed to parse integration test connection string: {ex.Message}", ex);
        }

        if (string.IsNullOrWhiteSpace(builder.DataSource))
        {
            throw new DatabaseSafetyException(
                "SAFETY VIOLATION: Integration test connection string does not specify a SQL Server DataSource (Server).");
        }

        if (!string.IsNullOrWhiteSpace(builder.AttachDBFilename))
        {
            throw new DatabaseSafetyException(
                "CRITICAL SAFETY VIOLATION: AttachDBFilename is prohibited in automated integration test connection strings.");
        }

        if (allowedServers is { Count: > 0 } &&
            !allowedServers.Any(s => string.Equals(s.Trim(), builder.DataSource.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new DatabaseSafetyException(
                $"CRITICAL SAFETY VIOLATION: SQL Server instance '{builder.DataSource}' is not in the configured allowed test server list.");
        }

        if (!string.IsNullOrWhiteSpace(builder.InitialCatalog))
        {
            ValidateTestDatabaseName(builder.InitialCatalog);
        }
    }

    /// <summary>
    /// Validates that an entire SQL Server connection string targets an approved, disposable integration test database.
    /// </summary>
    public static void ValidateConnectionString(string? connectionString, IReadOnlyCollection<string>? allowedServers = null)
    {
        ValidateServerConnection(connectionString, allowedServers);

        var builder = new SqlConnectionStringBuilder(connectionString!);
        var dbName = builder.InitialCatalog;

        if (string.IsNullOrWhiteSpace(dbName))
        {
            throw new DatabaseSafetyException(
                "SAFETY VIOLATION: Integration test connection string does not specify an InitialCatalog (Database).");
        }

        ValidateTestDatabaseName(dbName);
    }

    /// <summary>
    /// Validates that a database is permitted to be dropped/deleted.
    /// Deletion is ONLY allowed if the database has the proper prefix AND is positively tracked as owned by the current active test run.
    /// </summary>
    public static void ValidateDeletionPermission(string? databaseName, IReadOnlySet<string> ownedDatabases)
    {
        ValidateTestDatabaseName(databaseName);

        if (ownedDatabases == null || !ownedDatabases.Contains(databaseName!.Trim()))
        {
            throw new DatabaseSafetyException(
                $"CRITICAL SAFETY VIOLATION: Database '{databaseName}' is not registered as owned by the current active test run. " +
                "Destructive deletion is strictly forbidden for foreign or untracked databases!");
        }
    }
}
