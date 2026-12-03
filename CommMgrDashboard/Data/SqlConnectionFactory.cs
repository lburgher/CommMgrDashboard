using Microsoft.Data.SqlClient;

namespace CommMgrDashboard.Data;

public interface IDbConnectionFactory
{
    /// <summary>True when a connection string has been provided.</summary>
    bool IsConfigured { get; }

    /// <summary>The database named in the connection string.</summary>
    string DatabaseName { get; }

    Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Opens connections to the ADS (dispatch) database, using ConnectionStrings:DispatchDb.
/// </summary>
public sealed class SqlConnectionFactory : IDbConnectionFactory
{
    public const string ConnectionStringName = "DispatchDb";
    private const string ApplicationName = "CommMgr Dashboard";

    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        var raw = configuration.GetConnectionString(ConnectionStringName);

        if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("PASTE-", StringComparison.OrdinalIgnoreCase))
            return;

        var builder = new SqlConnectionStringBuilder(raw);

        // Name the app in sys.dm_exec_sessions, as ADS does for itself.
        // ShouldSerialize is true only when the connection string sets it.
        if (!builder.ShouldSerialize("Application Name"))
            builder.ApplicationName = ApplicationName;

        _connectionString = builder.ConnectionString;
        DatabaseName = builder.InitialCatalog;
    }

    public bool IsConfigured => _connectionString != null;

    public string DatabaseName { get; }

    public async Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
            throw new InvalidOperationException(
                $"The connection string '{ConnectionStringName}' is not set. See README.md, step 2.");

        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
