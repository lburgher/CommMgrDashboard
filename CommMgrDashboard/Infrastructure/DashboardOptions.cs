namespace CommMgrDashboard.Infrastructure;

/// <summary>
/// Settings from the "Dashboard" section of appsettings.json.
/// </summary>
public class DashboardOptions
{
    public const string SectionName = "Dashboard";

    /// <summary>
    /// Shows the Debug buttons, which call a local copy of the CommMgr Function App.
    /// Replaces the original app's check that the Windows user name is "Larry".
    /// </summary>
    public bool ShowDebugButtons { get; set; }

    /// <summary>
    /// Base address of the local CommMgr Function App, used by the Debug buttons.
    /// </summary>
    public string LocalFunctionsBaseUrl { get; set; } = "http://localhost:7000/api";

    /// <summary>
    /// The MONITOR tab's endpoint list, relative to the project folder.
    /// </summary>
    public string MiscEndpointsFile { get; set; } = "App_Data/DashboardMiscEndpoints.json";

    /// <summary>
    /// How long to wait for a Run or Monitor call before reporting that it is taking longer than expected.
    /// </summary>
    public int RequestTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// The name of this app's access list in SqlCatalog (apps\CommMgrDashboard.json),
    /// which says which databases the picker shows.
    /// </summary>
    public string CatalogAppName { get; set; } = "CommMgrDashboard";

    /// <summary>
    /// Ask "Are you sure?" before Run, the Off/On switch and Save settings on a protected
    /// database (real production, such as Live).
    /// </summary>
    public bool ConfirmOnProtected { get; set; } = true;

    /// <summary>
    /// The time zone the ADS databases keep their times in. The database's own clock is read and
    /// converted to it (SYSDATETIMEOFFSET() AT TIME ZONE ...), so it is right on Azure SQL (UTC) and on the VMs alike.
    /// A Windows time zone name, as SQL Server's AT TIME ZONE takes it.
    /// </summary>
    public string DatabaseTimeZone { get; set; } = "Pacific Standard Time";

    /// <summary>The short name shown beside the database time, e.g. "Pacific".</summary>
    public string DatabaseTimeLabel { get; set; } = "Pacific";
}
