using System.Data;
using CommMgrDashboard.Infrastructure;
using CommMgrDashboard.Models;
using Dapper;
using Microsoft.Extensions.Options;

namespace CommMgrDashboard.Data;

/// <summary>
/// Every database call the dashboard makes. The original app used Entity Framework for
/// most of these; here they are plain SQL through Dapper, so this app does not need the
/// ADS data project.
/// </summary>
public class DashboardRepository(IDbConnectionFactory dbConnectionFactory, IOptions<DashboardOptions> options)
{
    // The database's own clock, converted to the time zone its times are kept in (Pacific).
    // GETDATE() alone would be UTC on Azure SQL Database and Pacific on the VMs.
    private const string DbNowSql = "CONVERT(datetime2(3), SYSDATETIMEOFFSET() AT TIME ZONE @TimeZone)";

    private string TimeZone => options.Value.DatabaseTimeZone;

    /// <summary>The database's current time in DatabaseTimeZone.</summary>
    public async Task<DateTime> GetDatabaseNowAsync(CancellationToken ct = default)
    {
        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);
        return await connection.QuerySingleAsync<DateTime>(
            new CommandDefinition($"SELECT {DbNowSql};", new { TimeZone }, cancellationToken: ct));
    }

    // ============================================================
    // CommLog: one row per CommMgr process (one tab each)
    // ============================================================

    private const string CommLogColumns = @"
          CommLogID
        , LogType
        , [Disable]
        , CRON_Expr
        , CRON_Desc
        , CRON_Tooltip
        , ApiOnHttp
        , ApiParameterTemplate
        , DbPageSize
        , DbAutoRefresh
        , DbAutoRefreshDuration
        , DbSaveLastFilter
        , DbFilter
        , DbSortKey";

    public async Task<List<CommLogRow>> GetCommLogsAsync(CancellationToken ct = default)
    {
        var sql = $"SELECT {CommLogColumns} FROM dbo.CommLog ORDER BY DbSortKey;";

        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<CommLogRow>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<CommLogRow> GetCommLogAsync(int commLogId, CancellationToken ct = default)
    {
        var sql = $"SELECT {CommLogColumns} FROM dbo.CommLog WHERE CommLogID = @CommLogId;";

        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<CommLogRow>(
            new CommandDefinition(sql, new { CommLogId = commLogId }, cancellationToken: ct));

        return row ?? throw new InvalidOperationException($"CommLog row {commLogId} was not found.");
    }

    /// <summary>The Off/On switch on the Overview tab.</summary>
    public async Task<bool> SetDisableAsync(int commLogId, bool disable, CancellationToken ct = default)
    {
        const string sql = "UPDATE dbo.CommLog SET [Disable] = @Disable WHERE CommLogID = @CommLogId;";

        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);
        var count = await connection.ExecuteAsync(
            new CommandDefinition(sql, new { CommLogId = commLogId, Disable = disable }, cancellationToken: ct));

        return count == 1 ? true : throw new InvalidOperationException($"CommLog row {commLogId} was not found.");
    }

    /// <summary>The Setting popup's Save button.</summary>
    public async Task<bool> UpdateLogSettingAsync(CommLogRow row, CancellationToken ct = default)
    {
        const string sql = @"
        UPDATE dbo.CommLog
        SET   CRON_Expr             = @CRON_Expr
            , CRON_Desc             = @CRON_Desc
            , CRON_Tooltip          = @CRON_Tooltip
            , ApiOnHttp             = @ApiOnHttp
            , ApiParameterTemplate  = @ApiParameterTemplate
            , DbPageSize            = @DbPageSize
            , DbAutoRefresh         = @DbAutoRefresh
            , DbAutoRefreshDuration = @DbAutoRefreshDuration
            , DbSaveLastFilter      = @DbSaveLastFilter
            , DbFilter              = @DbFilter
            , DbSortKey             = @DbSortKey
        WHERE CommLogID = @CommLogID;";

        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);
        var count = await connection.ExecuteAsync(new CommandDefinition(sql, row, cancellationToken: ct));

        return count == 1 ? true : throw new InvalidOperationException($"CommLog row {row.CommLogID} was not found.");
    }

    // ============================================================
    // CommMgr: the Function App's address
    // ============================================================

    public async Task<string> GetCommMgrApiUrlAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT CommMgrApiURL FROM dbo.CommMgr;";

        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);
        return await connection.QuerySingleAsync<string>(new CommandDefinition(sql, cancellationToken: ct));
    }

    // ============================================================
    // Overview tab: VUE_CommOverview
    // ============================================================

    public async Task<List<MainProcessDto>> GetMainProcessesAsync(CancellationToken ct = default)
    {
        var sql = @"
        SELECT
              CommLogID AS CommLogId
            , Process
            , [Disable]
            , LastBeg
            , LastEnd
            , NextBeg
            , RangeMinMS AS RangeMinMs
            , RangeMaxMS AS RangeMaxMs
            , AvgMS AS AvgMs
            , Parameters
            , ScheduleLine1
            , ScheduleLine2
            , WatchdogSchedulerMsg
            , WatchdogSchedulerColor
            , WatchdogExecutorMsg
            , WatchdogExecutorColor
            , SecsTillNextTic
            , " + DbNowSql + @" AS DbNow
        FROM dbo.VUE_CommOverview
        ORDER BY CommLogID;";

        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<VueCommOverviewDto>(
            new CommandDefinition(sql, new { TimeZone }, cancellationToken: ct));

        return rows.Select(MapToMainProcessDto).ToList();
    }

    private static MainProcessDto MapToMainProcessDto(VueCommOverviewDto x)
    {
        // "Now" is the database's clock, not this computer's: LastBeg / LastEnd are database (Pacific) times.
        var now = x.DbNow;
        var iterEnd = x.LastEnd ?? now;

        return new MainProcessDto
        {
            Disable = x.Disable,
            Id = x.CommLogId,
            IterEnd = iterEnd,
            Type = x.Process,

            DurationAvg = x.AvgMs,
            DurationMax = x.RangeMaxMs,
            DurationMin = x.RangeMinMs,
            NextExecution = x.NextBeg,

            // Milliseconds, because the view formats it with Humanize(), which expects
            // milliseconds. (The original app passed whole seconds, so 5s showed as "5ms".)
            Duration = x.LastBeg != null ? (iterEnd - x.LastBeg.Value).TotalMilliseconds : 0,

            LastExecution = CalculateLastExecution(iterEnd, now),

            ApiParameters = x.Parameters,
            ScheduleLine1 = x.ScheduleLine1,
            ScheduleLine2 = x.ScheduleLine2,

            WatchdogExecutorColor = x.WatchdogExecutorColor,
            WatchdogExecutorMsg = x.WatchdogExecutorMsg,
            WatchdogSchedulerColor = x.WatchdogSchedulerColor,
            WatchdogSchedulerMsg = x.WatchdogSchedulerMsg
        };
    }

    private static string CalculateLastExecution(DateTime date, DateTime now)
    {
        var message = date.ToString(DateFormats.ForDashboard);

        var timeDiff = now - date;
        if (timeDiff.Days > 0)
            return $"{message} ({timeDiff.Days} days ago)";

        if (timeDiff.Hours > 0)
            return $"{message} ({timeDiff.Hours} hours ago)";

        return timeDiff.Minutes > 0
            ? $"{message} ({timeDiff.Minutes} minutes ago)"
            : $"{message} ({timeDiff.Seconds} seconds ago)";
    }

    // ============================================================
    // Log tabs: usp_GetProcessLogs (its columns depend on the LogType)
    // ============================================================

    public async Task<PagedResult<T>> GetProcessLogsAsync<T>(ProcessLogFilterDto model, CancellationToken ct = default)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@TypeId", model.CommLogId);
        parameters.Add("@SearchText", model.SearchText);
        parameters.Add("@SortOrder", model.SortOrder);
        parameters.Add("@SortMethod", model.SortMethod);
        parameters.Add("@TimeDuration", (int)model.FilterDuration);
        parameters.Add("@PageNumber", model.PageNumber);
        parameters.Add("@PageSize", model.PageSize);

        var command = new CommandDefinition(
            "dbo.usp_GetProcessLogs",
            parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct);

        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);
        var rows = (await connection.QueryAsync<T>(command)).ToList();

        // Every row carries the same TotalRows (the count before paging).
        var total = rows.Count > 0 ? GetTotalRows(rows[0]) : 0;

        return new PagedResult<T>(rows, model.PageNumber, model.PageSize, total);
    }

    private static int GetTotalRows(object row) => row switch
    {
        LogDto log => log.TotalRows ?? 0,
        ProcessLogRow processLog => processLog.TotalRows ?? 0,
        _ => 0
    };

    // ============================================================
    // Dynamic page: SELECT * from one view, named in the address
    // ============================================================

    /// <summary>
    /// Returns every row of a dbo view or table, or null when no such object exists.
    /// The name is checked against sys.objects and quoted, so only a real object name can
    /// reach the SELECT. (The original app only stripped a few keywords, which is easy to get around.)
    /// </summary>
    public async Task<(string Query, List<IDictionary<string, object>> Rows)?> GetDynamicRowsAsync(
        string objectName,
        CancellationToken ct = default)
    {
        const string lookupSql = @"
        SELECT QUOTENAME(s.name) + '.' + QUOTENAME(o.name)
        FROM sys.objects o
        JOIN sys.schemas s ON s.schema_id = o.schema_id
        WHERE s.name = 'dbo'
          AND o.name = @Name
          AND o.type IN ('V', 'U');";

        var name = objectName.Trim();
        if (name.StartsWith("dbo.", StringComparison.OrdinalIgnoreCase))
            name = name[4..];

        await using var connection = await dbConnectionFactory.OpenConnectionAsync(ct);

        var quotedName = await connection.QuerySingleOrDefaultAsync<string>(
            new CommandDefinition(lookupSql, new { Name = name }, cancellationToken: ct));

        if (quotedName == null)
            return null;

        var query = $"SELECT * FROM {quotedName}";
        var rows = await connection.QueryAsync(new CommandDefinition(query, cancellationToken: ct));

        return (query, rows.Select(r => (IDictionary<string, object>)r).ToList());
    }
}
