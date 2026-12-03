using Microsoft.Extensions.Configuration;

namespace EduScope.IntegrationTests.Infrastructure;

/// <summary>
/// Dedicated integration test configuration provider.
/// Reads from tests/EduScope.IntegrationTests/appsettings.json or environment variables.
/// Fails closed if configuration is missing or disabled.
/// </summary>
public class TestConfiguration
{
    private static readonly Lazy<TestConfiguration> _instance = new(Load);

    public static TestConfiguration Current => _instance.Value;

    public bool Enabled { get; private set; }
    public string SqlServerConnectionString { get; private set; } = string.Empty;
    public string DatabasePrefix { get; private set; } = DatabaseSafetyGuard.AllowedPrefix;
    public IReadOnlyList<string> AllowedServers { get; private set; } = Array.Empty<string>();

    public static TestConfiguration Load()
    {
        var configBuilder = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddEnvironmentVariables();

        return LoadFromConfiguration(configBuilder.Build());
    }

    public static TestConfiguration LoadFromConfiguration(IConfiguration configuration)
    {
        var enabledStr = configuration["IntegrationTests:Enabled"] ?? Environment.GetEnvironmentVariable("EDUSCOPE_TEST_ENABLED");
        var enabled = string.Equals(enabledStr, "true", StringComparison.OrdinalIgnoreCase);

        if (!enabled)
        {
            throw new DatabaseSafetyException(
                "CRITICAL SAFETY VIOLATION: Integration tests are disabled or 'IntegrationTests:Enabled' is not true. Automated tests fail closed.");
        }

        var sqlServer = configuration["IntegrationTests:SqlServer"] ?? Environment.GetEnvironmentVariable("EDUSCOPE_TEST_SQLSERVER");
        var prefix = configuration["IntegrationTests:DatabasePrefix"] ?? DatabaseSafetyGuard.AllowedPrefix;
        var allowedServersRaw = configuration["IntegrationTests:AllowedServers"] ?? Environment.GetEnvironmentVariable("EDUSCOPE_TEST_ALLOWED_SERVERS");
        var allowedServers = string.IsNullOrWhiteSpace(allowedServersRaw)
            ? Array.Empty<string>()
            : allowedServersRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (string.IsNullOrWhiteSpace(sqlServer))
        {
            throw new DatabaseSafetyException(
                "CRITICAL SAFETY VIOLATION: Integration test SQL Server connection string is missing! " +
                "Please configure 'IntegrationTests:SqlServer' in tests/EduScope.IntegrationTests/appsettings.json " +
                "or set the EDUSCOPE_TEST_SQLSERVER environment variable. Automated tests fail closed to protect dev databases.");
        }

        // Validate prefix
        if (!prefix.StartsWith(DatabaseSafetyGuard.AllowedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new DatabaseSafetyException(
                $"SAFETY VIOLATION: Configured database prefix '{prefix}' must start with mandatory safety prefix '{DatabaseSafetyGuard.AllowedPrefix}'.");
        }

        DatabaseSafetyGuard.ValidateServerConnection(sqlServer.Trim(), allowedServers);

        return new TestConfiguration
        {
            Enabled = enabled,
            SqlServerConnectionString = sqlServer.Trim(),
            DatabasePrefix = prefix.Trim(),
            AllowedServers = allowedServers
        };
    }
}
