using CommMgrDashboard.Infrastructure;

namespace CommMgrDashboard.Models;

// The four log grids. Each reads dbo.usp_GetProcessLogs, which returns different
// columns depending on the CommLog row's LogType.

public abstract class LogDto
{
    public string MsgType { get; set; }
    public string UseTester { get; set; }
    public string TesterType { get; set; }

    public int? TotalRows { get; set; }
}

public abstract class LogVm<T>
{
    public PagedResult<T> ProcessLogs { get; set; }
    public string SortMethod { get; set; }
    public string SortOrder { get; set; }
}

/// <summary>A row as usp_GetProcessLogs returns it for the general log types.</summary>
public class ProcessLogRow
{
    public DateTime Created { get; set; }
    public DateTime? Updated { get; set; }
    public int? ReturnCode { get; set; }
    public string ReturnDesc { get; set; }
    public string Source { get; set; }
    public string Msg { get; set; }
    public int? TotalRows { get; set; }
}

/// <summary>A general log row, with its dates already formatted for display.</summary>
public class ProcessLogDto
{
    public string Created { get; set; }
    public string Updated { get; set; }
    public string Source { get; set; }
    public string Msg { get; set; }
    public int? TotalRows { get; set; }
    public int? ReturnCode { get; set; }
    public string ReturnDesc { get; set; }
}

public class ProcessLogVm : LogVm<ProcessLogDto>;

public class QueMsgLogDto : LogDto
{
    public DateTime EmailDate { get; set; }
    public string EmailDateTxt => EmailDate.ToString(DateFormats.ForDashboard);
    public string EmailType { get; set; }
    public int? WorkerId { get; set; }
    public string EmailTo { get; set; }
}

public class QueMsgLogVm : LogVm<QueMsgLogDto>;

public class QueIvrLogDto : LogDto
{
    public DateTime DateAdd { get; set; }
    public string DateAddTxt => DateAdd.ToString(DateFormats.ForDashboard);
    public int? WorkerId { get; set; }
    public string PhoneNumberCalled { get; set; }
    public bool Manual { get; set; }
}

public class QueIvrLogVm : LogVm<QueIvrLogDto>;

public class TrakLogDto : LogDto
{
    public DateTime DateAdd { get; set; }
    public string DateAddTxt => DateAdd.ToString(DateFormats.ForDashboard);
    public string Status { get; set; }
    public string FailureReason { get; set; }
    public string Provider { get; set; }
    public string TrackingNo { get; set; }
    public string EmailTo { get; set; }
}

public class TrakLogVm : LogVm<TrakLogDto>;
