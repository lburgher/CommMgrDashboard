using CommMgrDashboard.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using SqlCatalog;

namespace CommMgrDashboard.Data;

// ============================================================
// Which database a page is working on (the "target")
//
//   DatabaseTargets      every database this app may use: SqlCatalog's list for
//                        CommMgrDashboard, plus the old DispatchDb connection
//                        string if one is set (shown as "Local").
//   CurrentTarget        the database for this request, chosen by TargetFilter
//                        from the X-CommMgr-Db header, ?db=, or the last choice.
//   IDbConnectionFactory opens connections to the current target.
// ============================================================

/// <summary>One database the dashboard can work on.</summary>
public sealed class TargetDatabase
{
    public const string LocalKey = "local";

    /// <summary>"Instance/Database" from SqlCatalog, or "local".</summary>
    public string Key { get; init; } = "";

    /// <summary>For the picker, e.g. "LIVE PROD - DispatchProdDB01".</summary>
    public string Label { get; init; } = "";

    public string Environment { get; init; } = "";

    /// <summary>e.g. "LIVE PROD".</summary>
    public string EnvironmentLabel { get; init; } = "";

    public string Database { get; init; } = "";
    public string Server { get; init; } = "";
    public string InstanceLabel { get; init; } = "";

    /// <summary>Real production (SqlDance marks the environment Protected).</summary>
    public bool Protected { get; init; }

    /// <summary>0 = active, 1+ = previous copy, -1 = listed by hand.</summary>
    public int Copy { get; init; }

    /// <summary>"#RRGGBB": the database's color (SqlSleuth style).</summary>
    public string Color { get; init; } = CatalogColors.FallbackColor;

    /// <summary>"#RRGGBB": the SQL instance's color.</summary>
    public string InstanceColor { get; init; } = CatalogColors.FallbackColor;

    internal CatalogDatabase Catalog { get; init; }

    /// <summary>A pale version of a color, as SqlSleuth tints its tiles and lists.</summary>
    public static string Tint(string hex, double amount)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(hex ?? "", "^#[0-9A-Fa-f]{6}$")) return "#FFFFFF";
        int r = Convert.ToInt32(hex.Substring(1, 2), 16);
        int g = Convert.ToInt32(hex.Substring(3, 2), 16);
        int b = Convert.ToInt32(hex.Substring(5, 2), 16);
        int Mix(int c) => (int)Math.Round(255 + (c - 255) * amount);
        return $"#{Mix(r):X2}{Mix(g):X2}{Mix(b):X2}";
    }
}

/// <summary>Every database this app may use. One for the whole app.</summary>
public sealed class DatabaseTargets(
    SqlCatalogService catalog,
    IConfiguration configuration,
    IOptions<DashboardOptions> options)
{
    public const string ConnectionStringName = "DispatchDb";
    public const string ApplicationName = "CommMgr Dashboard";

    private readonly string _appName = options.Value.CatalogAppName;

    /// <summary>The databases for the picker. <paramref name="findPrevious"/> also asks the servers for previous copies.</summary>
    public async Task<List<TargetDatabase>> ListAsync(bool findPrevious, CancellationToken ct = default)
    {
        var list = new List<TargetDatabase>();
        if (Local() is { } local) list.Add(local);

        foreach (var db in await catalog.GetDatabasesAsync(_appName, findPrevious, ct))
            list.Add(From(db));

        return list;
    }

    /// <summary>The database with this key, if this app may use it.</summary>
    public async Task<TargetDatabase> FindAsync(string key, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        if (key.Trim().Equals(TargetDatabase.LocalKey, StringComparison.OrdinalIgnoreCase)) return Local();

        var db = await catalog.FindAsync(_appName, key, ct);
        return db == null ? null : From(db);
    }

    /// <summary>The app's default: SqlCatalog's Default for this app, else the first database.</summary>
    public async Task<TargetDatabase> DefaultAsync(CancellationToken ct = default)
    {
        var db = await catalog.GetDefaultAsync(_appName, ct);
        return db != null ? From(db) : Local();
    }

    /// <summary>Settings files that could not be read, and similar.</summary>
    public IReadOnlyList<string> Problems => catalog.Snapshot.Problems;

    public string SqlDanceFolder => catalog.Snapshot.SqlDanceFolder;
    public string CatalogFolder => catalog.Snapshot.SettingsFolder;

    public string ConnectionString(TargetDatabase target)
    {
        if (target.Key == TargetDatabase.LocalKey)
            return LocalConnectionString();

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("SqlCatalog's passwords can only be read on Windows.");

        return catalog.BuildConnectionString(target.Catalog, ApplicationName);
    }

    private static TargetDatabase From(CatalogDatabase db) => new()
    {
        Key = db.Key,
        Label = db.Label,
        Environment = db.Environment,
        EnvironmentLabel = db.EnvironmentLabel,
        Database = db.Database,
        Server = db.ServerAddress,
        InstanceLabel = db.Instance.DisplayName,
        Protected = db.Protected,
        Copy = db.Copy,
        Color = db.Color,
        InstanceColor = db.InstanceColor,
        Catalog = db
    };

    // --- The old single connection string (appsettings.Local.json), kept as "Local" ---

    private string LocalConnectionString()
    {
        var raw = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("PASTE-", StringComparison.OrdinalIgnoreCase))
            return null;

        var builder = new SqlConnectionStringBuilder(raw);
        if (!builder.ShouldSerialize("Application Name"))
            builder.ApplicationName = ApplicationName;
        return builder.ConnectionString;
    }

    private TargetDatabase Local()
    {
        var cs = LocalConnectionString();
        if (cs == null) return null;

        var builder = new SqlConnectionStringBuilder(cs);
        return new TargetDatabase
        {
            Key = TargetDatabase.LocalKey,
            Label = $"LOCAL - {builder.InitialCatalog} (appsettings.Local.json)",
            Environment = "Local",
            EnvironmentLabel = "LOCAL",
            Database = builder.InitialCatalog,
            Server = builder.DataSource,
            InstanceLabel = builder.DataSource,
            Color = CatalogColors.FallbackColor,
            InstanceColor = CatalogColors.FallbackColor
        };
    }
}

/// <summary>The database for this request. Set by TargetFilter before the action runs.</summary>
public sealed class CurrentTarget
{
    public TargetDatabase Value { get; set; }

    /// <summary>Set when ?db= named a database this app may not use (or that no longer exists).</summary>
    public string RejectedKey { get; set; }
}

public interface IDbConnectionFactory
{
    /// <summary>True when there is a database to work on.</summary>
    bool IsConfigured { get; }

    /// <summary>The current database's name.</summary>
    string DatabaseName { get; }

    Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}

/// <summary>Opens connections to the current target database.</summary>
public sealed class TargetConnectionFactory(CurrentTarget current, DatabaseTargets targets) : IDbConnectionFactory
{
    public bool IsConfigured => current.Value != null;

    public string DatabaseName => current.Value?.Database;

    public async Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var target = current.Value
            ?? throw new InvalidOperationException("No database is chosen, and none is configured. See README.md.");

        var connection = new SqlConnection(targets.ConnectionString(target));
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
        return connection;
    }
}
