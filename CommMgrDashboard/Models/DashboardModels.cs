namespace CommMgrDashboard.Models;

// Copied from ADS.Models/Dashboard. Names are unchanged so the views port as they are.

public class DashboardVm
{
    /// <summary>The time on this computer when the page was made.</summary>
    public string CurrentDate { get; set; }

    /// <summary>The database's time (in DatabaseTimeZone) when the page was made; null if it couldn't be read.</summary>
    public DateTime? DatabaseTime { get; set; }

    /// <summary>e.g. "Pacific".</summary>
    public string DatabaseTimeLabel { get; set; }

    /// <summary>
    /// The name of the database currently used by the CommMgr Function App.
    /// </summary>
    public string CommMgrDatabaseName { get; set; }

    /// <summary>
    /// The name of the database this app reads (the ADS database).
    /// </summary>
    public string AdsDatabaseName { get; set; }

    public List<CommLogViewModel> CommLogs { get; set; } = [];

    /// <summary>The database this page works on.</summary>
    public CommMgrDashboard.Data.TargetDatabase Target { get; set; }

    /// <summary>The databases for the picker (active ones; previous copies are added by the page).</summary>
    public List<CommMgrDashboard.Data.TargetDatabase> Targets { get; set; } = [];

    /// <summary>Why the page could not read the database, if it couldn't.</summary>
    public string LoadError { get; set; }

    /// <summary>A ?db= value that is not available, so the default was opened instead.</summary>
    public string RejectedKey { get; set; }
}

public class MainProcessDto
{
    public int Id { get; set; }
    public string Type { get; set; }

    /// <summary>Elapsed time of the last run, in milliseconds.</summary>
    public double? Duration { get; set; }

    public DateTime IterEnd { get; set; }
    public bool Disable { get; set; }
    public string LastExecution { get; set; }
    public DateTime? NextExecution { get; set; }
    public double? DurationAvg { get; set; }
    public double? DurationMin { get; set; }
    public double? DurationMax { get; set; }
    public string ApiParameters { get; set; }
    public string ScheduleLine1 { get; set; }
    public string ScheduleLine2 { get; set; }
    public string WatchdogSchedulerMsg { get; set; }
    public string WatchdogExecutorMsg { get; set; }
    public string WatchdogSchedulerColor { get; set; }
    public string WatchdogExecutorColor { get; set; }
    public string WatchdogSchedulerCss => MsgColorClass(WatchdogSchedulerColor);
    public string WatchdogExecutorCss => MsgColorClass(WatchdogExecutorColor);

    private static string MsgColorClass(string colorCode) => colorCode switch
    {
        "1" => "label label-success label-lg",
        "2" => "label label-warning label-lg",
        "3" => "label label-danger label-lg",
        _ => ""
    };
}

/// <summary>
/// The columns read from VUE_CommOverview for the Overview tab.
/// </summary>
public class VueCommOverviewDto
{
    public int CommLogId { get; set; }
    public string Process { get; set; }
    public bool Disable { get; set; }

    public DateTime? NextBeg { get; set; }
    public DateTime? LastBeg { get; set; }
    public DateTime? LastEnd { get; set; }

    public int? RangeMinMs { get; set; }
    public int? RangeMaxMs { get; set; }
    public double? AvgMs { get; set; }

    public string Parameters { get; set; }
    public string ScheduleLine1 { get; set; }
    public string ScheduleLine2 { get; set; }

    public string WatchdogSchedulerMsg { get; set; }
    public string WatchdogSchedulerColor { get; set; }
    public string WatchdogExecutorMsg { get; set; }
    public string WatchdogExecutorColor { get; set; }

    /// <summary>BIGINT in SQL: seconds until the next scheduler tick.</summary>
    public long? SecsTillNextTic { get; set; }

    /// <summary>The database's current time, in the same time zone as LastBeg / LastEnd (read in the same query).</summary>
    public DateTime DbNow { get; set; }
}

public class LogSetting
{
    public int CommLogId { get; set; }
    public string ProcessName { get; set; }

    public string CronExpression { get; set; }
    public string CronDescription { get; set; }
    public string CronTooltipLabel { get; set; }
    public string CronTooltipDescription { get; set; }

    public string ApiOnHttp { get; set; }
    public string ApiParameterTemplate { get; set; }

    public short PageSize { get; set; }
    public short? SortKey { get; set; }

    public bool EnableAutoRefresh { get; set; }
    public short AutoRefreshDuration { get; set; }

    public bool SaveLastUsedFilter { get; set; }
    public FilterDuration FilterDuration { get; set; }
}

public enum FilterDuration
{
    Today = 1,
    LastSixtyMinutes = 2,
    LastTwentyFourHours = 3,
    LastFiveDays = 4,
    All = 5
}

public class ProcessLogFilterDto
{
    /// <summary>
    /// CommLogID of the tab's own CommLog row. Sent to usp_GetProcessLogs as @TypeId.
    /// </summary>
    public int CommLogId { get; set; }
    public string SearchText { get; set; }
    public string SortOrder { get; set; }
    public string SortMethod { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public FilterDuration FilterDuration { get; set; }
}

public class PaginationVm
{
    public int TotalItemCount { get; set; }
    public int PageNumber { get; set; }
    public int PageCount { get; set; }
    public int PageSize { get; set; }
}
