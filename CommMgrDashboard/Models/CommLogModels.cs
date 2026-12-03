namespace CommMgrDashboard.Models;

/// <summary>
/// The dbo.CommLog columns this app reads and writes. One row per CommMgr process (tab).
/// </summary>
public class CommLogRow
{
    public int CommLogID { get; set; }
    public string LogType { get; set; }
    public bool Disable { get; set; }
    public string CRON_Expr { get; set; }
    public string CRON_Desc { get; set; }
    public string CRON_Tooltip { get; set; }
    public string ApiOnHttp { get; set; }
    public string ApiParameterTemplate { get; set; }
    public short DbPageSize { get; set; }
    public bool DbAutoRefresh { get; set; }
    public short DbAutoRefreshDuration { get; set; }
    public bool DbSaveLastFilter { get; set; }
    public short DbFilter { get; set; }
    public short? DbSortKey { get; set; }
}

/// <summary>
/// A CommLog row for the views. CRON_Tooltip holds a label and an HTML description
/// joined by a separator; the two properties below split and join them.
/// Copied from ADS.Models/CommLogViewModel.cs.
/// </summary>
public class CommLogViewModel
{
    private const string TooltipSeparator = "^@@@@^";

    public int CommLogID { get; set; }
    public string LogType { get; set; }
    public string CRON_Tooltip { get; set; }

    public string CRONTooltipLabel
    {
        get => !string.IsNullOrWhiteSpace(CRON_Tooltip)
            ? CRON_Tooltip.Split([TooltipSeparator], StringSplitOptions.None)[0]
            : null;
        set => CRON_Tooltip =
            $"{(!string.IsNullOrWhiteSpace(value) ? value : "")}{TooltipSeparator}{(!string.IsNullOrWhiteSpace(CRONTooltipDescription) ? CRONTooltipDescription : "")}";
    }

    public string CRONTooltipDescription
    {
        get => !string.IsNullOrWhiteSpace(CRON_Tooltip) && CRON_Tooltip.Split([TooltipSeparator], StringSplitOptions.None).Length > 1
            ? CRON_Tooltip.Split([TooltipSeparator], StringSplitOptions.None)[1]
            : null;
        set => CRON_Tooltip =
            $"{(!string.IsNullOrWhiteSpace(CRONTooltipLabel) ? CRONTooltipLabel : "")}{TooltipSeparator}{(!string.IsNullOrWhiteSpace(value) ? value : "")}";
    }

    public static CommLogViewModel From(CommLogRow row) => new()
    {
        CommLogID = row.CommLogID,
        LogType = row.LogType,
        CRON_Tooltip = row.CRON_Tooltip
    };
}
