using System.Collections.Concurrent;

namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// In-memory tracker of databases created and owned by the current active integration test run.
/// Prevents deletion of databases created by other processes or pre-existing databases.
/// </summary>
public static class RunOwnershipTracker
{
    private static readonly ConcurrentDictionary<string, byte> _ownedDatabases = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Unique run identifier generated once per test execution process.
    /// </summary>
    public static string RunId { get; } = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}"[..24];

    /// <summary>
    /// Registers a newly created test database under positive ownership of this run.
    /// </summary>
    public static void Register(string databaseName)
    {
        DatabaseSafetyGuard.ValidateTestDatabaseName(databaseName);
        _ownedDatabases.TryAdd(databaseName.Trim(), 0);
    }

    /// <summary>
    /// Checks if a database is owned by this run.
    /// </summary>
    public static bool IsOwned(string databaseName)
    {
        if (string.IsNullOrWhiteSpace(databaseName)) return false;
        return _ownedDatabases.ContainsKey(databaseName.Trim());
    }

    /// <summary>
    /// Unregisters an owned database after successful cleanup.
    /// </summary>
    public static void Unregister(string databaseName)
    {
        if (string.IsNullOrWhiteSpace(databaseName)) return;
        _ownedDatabases.TryRemove(databaseName.Trim(), out _);
    }

    /// <summary>
    /// Returns the snapshot of all databases owned by this run.
    /// </summary>
    public static IReadOnlySet<string> GetOwnedDatabases()
    {
        return new HashSet<string>(_ownedDatabases.Keys, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// For testing purposes only: clears the ownership tracker.
    /// </summary>
    internal static void ResetForTesting()
    {
        _ownedDatabases.Clear();
    }
}
