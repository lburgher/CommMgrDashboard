namespace CommMgrDashboard.Infrastructure;

public static class HttpClientNames
{
    public const string CommMgr = "commmgr";
}

public static class DateFormats
{
    /// <summary>Timestamps in the log grids and the Overview tab.</summary>
    public const string ForDashboard = "yyyy-MM-dd HH:mm:ss.fff";

    /// <summary>The date and time in the page header.</summary>
    public const string ForHeader = "dddd, MMMM d, yyyy hh:mm tt";
}

/// <summary>
/// CommLog.LogType codes that have their own log grid.
/// Every other code uses the general process log grid.
/// </summary>
public static class LogTypes
{
    public const string Qmsg = "QMSG";
    public const string Qivr = "QIVR";
    public const string Trak = "TRAK";
}
