namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// Exception thrown whenever an integration test database safety policy is violated.
/// Any attempt to target a protected database (EduScopeDb, EduScopeDb_New) or non-test database fails closed.
/// </summary>
public class DatabaseSafetyException : Exception
{
    public DatabaseSafetyException(string message) : base(message)
    {
    }

    public DatabaseSafetyException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
