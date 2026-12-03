using System.Text.Json;
using System.Text.RegularExpressions;
using CommMgrDashboard.Data;
using CommMgrDashboard.Infrastructure;
using CommMgrDashboard.Models;
using Microsoft.Extensions.Options;

namespace CommMgrDashboard.Services;

/// <summary>
/// The dashboard's logic, ported from ADS.Services/Dashboard (DashboardService and
/// DashboardPartialService). Database calls are in DashboardRepository.
/// </summary>
public class DashboardService(
    DashboardRepository repository,
    IDbConnectionFactory dbConnectionFactory,
    IHttpClientFactory httpClientFactory,
    IWebHostEnvironment environment,
    IOptions<DashboardOptions> options,
    ILogger<DashboardService> logger)
{
    private readonly DashboardOptions _options = options.Value;

    // ============================================================
    // Page header and tabs
    // ============================================================

    public async Task<DashboardVm> GetDashboardModelAsync(CancellationToken ct = default)
    {
        var commLogs = await repository.GetCommLogsAsync(ct);

        return new DashboardVm
        {
            CurrentDate = DateTime.Now.ToString(DateFormats.ForHeader),
            DatabaseTime = await GetDatabaseTimeAsync(ct),
            DatabaseTimeLabel = _options.DatabaseTimeLabel,
            CommMgrDatabaseName = await GetCommMgrDatabaseNameAsync(ct),
            AdsDatabaseName = dbConnectionFactory.DatabaseName,
            CommLogs = commLogs.Select(CommLogViewModel.From).ToList()
        };
    }

    private async Task<DateTime?> GetDatabaseTimeAsync(CancellationToken ct)
    {
        try
        {
            return await repository.GetDatabaseNowAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Could not read the database time.");
            return null;
        }
    }

    /// <summary>
    /// Asks the CommMgr Function App's "status" endpoint which database it is using.
    /// The answer has the database name in single quotes.
    /// </summary>
    private async Task<string> GetCommMgrDatabaseNameAsync(CancellationToken ct)
    {
        string result;
        try
        {
            var uri = await GetProcessUriAsync("status", ct);

            var httpClient = httpClientFactory.CreateClient(HttpClientNames.CommMgr);
            using var response = await httpClient.GetAsync(uri, ct);

            result = response.IsSuccessStatusCode
                ? await response.Content.ReadAsStringAsync(ct)
                : "<unknown>";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the CommMgr database name from the status endpoint.");
            result = $"Error: {ex.Message}";
        }

        var match = Regex.Match(result, @"'([^']*)");
        return match.Success ? match.Groups[1].Value : "<unknown>";
    }

    public Task<CommLogRow> GetCommLogAsync(int commLogId, CancellationToken ct = default) =>
        repository.GetCommLogAsync(commLogId, ct);

    public Task<List<MainProcessDto>> GetMainProcessesAsync(CancellationToken ct = default) =>
        repository.GetMainProcessesAsync(ct);

    public Task<bool> UpdateProcessStatusAsync(int commLogId, bool status, CancellationToken ct = default) =>
        repository.SetDisableAsync(commLogId, disable: !status, ct);

    // ============================================================
    // Log grids
    // ============================================================

    public async Task<ProcessLogVm> GetProcessLogsAsync(ProcessLogFilterDto model, CancellationToken ct = default)
    {
        var rows = await repository.GetProcessLogsAsync<ProcessLogRow>(model, ct);

        var logs = rows.Select(x => new ProcessLogDto
        {
            Created = x.Created.ToString(DateFormats.ForDashboard),
            Updated = x.Updated?.ToString(DateFormats.ForDashboard),
            Msg = x.Msg,
            Source = x.Source,
            TotalRows = x.TotalRows,
            ReturnCode = x.ReturnCode,
            ReturnDesc = x.ReturnDesc
        });

        return new ProcessLogVm
        {
            ProcessLogs = new PagedResult<ProcessLogDto>(logs, rows.PageNumber, rows.PageSize, rows.TotalItemCount),
            SortMethod = model.SortMethod,
            SortOrder = model.SortOrder
        };
    }

    public async Task<QueMsgLogVm> GetQueMessageLogsAsync(ProcessLogFilterDto model, CancellationToken ct = default) => new()
    {
        ProcessLogs = await repository.GetProcessLogsAsync<QueMsgLogDto>(model, ct),
        SortMethod = model.SortMethod,
        SortOrder = model.SortOrder
    };

    public async Task<QueIvrLogVm> GetQueIvrLogsAsync(ProcessLogFilterDto model, CancellationToken ct = default) => new()
    {
        ProcessLogs = await repository.GetProcessLogsAsync<QueIvrLogDto>(model, ct),
        SortMethod = model.SortMethod,
        SortOrder = model.SortOrder
    };

    public async Task<TrakLogVm> GetTrakLogsAsync(ProcessLogFilterDto model, CancellationToken ct = default) => new()
    {
        ProcessLogs = await repository.GetProcessLogsAsync<TrakLogDto>(model, ct),
        SortMethod = model.SortMethod,
        SortOrder = model.SortOrder
    };

    // ============================================================
    // Run buttons (Overview tab) and Monitor links
    // ============================================================

    public async Task<string> ExecuteProcessAsync(int commLogId, int debug, string qParams, CancellationToken ct = default)
    {
        // Name and endpoint come from the same CommLog row.
        var process = await repository.GetCommLogAsync(commLogId, ct);

        var endpoint = process.ApiOnHttp;
        endpoint += !string.IsNullOrEmpty(qParams)
            ? $"?{qParams.Replace("~,~", "&")}"
            : "";

        var uri = debug == 0
            ? await GetProcessUriAsync(endpoint, ct)
            : GetLocalUri(endpoint);

        return await ExecuteRequestAsync(uri, process.LogType, ct);
    }

    public async Task<string> ExecuteEndpointAsync(string path, int debug, CancellationToken ct = default)
    {
        // debug = 1 calls a local copy of the CommMgr Function App. Those buttons only show
        // when Dashboard:ShowDebugButtons is true.
        var uri = debug == 0
            ? await GetProcessUriAsync(path, ct)
            : GetLocalUri(path);

        return await ExecuteRequestAsync(uri, path, ct);
    }

    private async Task<Uri> GetProcessUriAsync(string endpoint, CancellationToken ct)
    {
        var commMgrApiUrl = await repository.GetCommMgrApiUrlAsync(ct);
        return new Uri($"{commMgrApiUrl}/{endpoint}");
    }

    private Uri GetLocalUri(string endpoint) =>
        new($"{_options.LocalFunctionsBaseUrl.TrimEnd('/')}/{endpoint}");

    /// <summary>
    /// Calls the Function App and returns its response text. Stops waiting after
    /// RequestTimeoutSeconds (30 by default) and says the call is taking longer than expected.
    /// </summary>
    private async Task<string> ExecuteRequestAsync(Uri uri, string operationName, CancellationToken ct)
    {
        var httpClient = httpClientFactory.CreateClient(HttpClientNames.CommMgr);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(_options.RequestTimeoutSeconds));

        try
        {
            using var response = await httpClient.GetAsync(uri, cts.Token);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadAsStringAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("{Operation} timed out", operationName);
            return $"{operationName} is taking longer than expected.";
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "{Operation} failed", operationName);
            return $"{operationName} failed: {ex.Message}";
        }
    }

    // ============================================================
    // MONITOR tab
    // ============================================================

    /// <summary>
    /// Reads the MONITOR tab's endpoint list. The original app read it from blob storage
    /// first and fell back to this file; this app reads only the file.
    /// </summary>
    public async Task<MiscEndpoint> GetMiscEndpointAsync(CancellationToken ct = default)
    {
        var filePath = Path.Combine(environment.ContentRootPath, _options.MiscEndpointsFile);

        if (!File.Exists(filePath))
            throw new FileNotFoundException($"No file found at path {filePath}");

        await using var stream = File.OpenRead(filePath);
        return await JsonSerializer.DeserializeAsync<MiscEndpoint>(stream, MiscEndpointJsonOptions, ct);
    }

    private static readonly JsonSerializerOptions MiscEndpointJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    // ============================================================
    // Setting popup
    // ============================================================

    public async Task<LogSetting> GetLogSettingAsync(int commLogId, CancellationToken ct = default)
    {
        var commLog = await repository.GetCommLogAsync(commLogId, ct);
        var vm = CommLogViewModel.From(commLog);

        return new LogSetting
        {
            CommLogId = commLog.CommLogID,
            ProcessName = commLog.LogType,

            CronExpression = commLog.CRON_Expr,
            CronDescription = commLog.CRON_Desc,
            CronTooltipLabel = vm.CRONTooltipLabel,
            CronTooltipDescription = vm.CRONTooltipDescription,

            ApiOnHttp = commLog.ApiOnHttp,
            ApiParameterTemplate = commLog.ApiParameterTemplate,

            PageSize = commLog.DbPageSize,
            SortKey = commLog.DbSortKey,

            EnableAutoRefresh = commLog.DbAutoRefresh,
            AutoRefreshDuration = commLog.DbAutoRefreshDuration,
            SaveLastUsedFilter = commLog.DbSaveLastFilter,
            FilterDuration = (FilterDuration)commLog.DbFilter
        };
    }

    public Task<bool> UpdateLogSettingAsync(LogSetting model, CancellationToken ct = default)
    {
        // Setting the label and then the description joins them the same way the original did.
        var tooltip = new CommLogViewModel
        {
            CRONTooltipLabel = model.CronTooltipLabel,
            CRONTooltipDescription = model.CronTooltipDescription
        };

        var row = new CommLogRow
        {
            CommLogID = model.CommLogId,
            CRON_Expr = model.CronExpression ?? string.Empty,
            CRON_Desc = model.CronDescription ?? string.Empty,
            CRON_Tooltip = tooltip.CRON_Tooltip,
            ApiOnHttp = model.ApiOnHttp,
            ApiParameterTemplate = model.ApiParameterTemplate,
            DbPageSize = model.PageSize,
            DbAutoRefresh = model.EnableAutoRefresh,
            DbAutoRefreshDuration = model.AutoRefreshDuration,
            DbSaveLastFilter = model.SaveLastUsedFilter,
            DbFilter = (short)model.FilterDuration,
            DbSortKey = model.SortKey
        };

        return repository.UpdateLogSettingAsync(row, ct);
    }

    // ============================================================
    // Dynamic page
    // ============================================================

    public Task<(string Query, List<IDictionary<string, object>> Rows)?> GetDynamicRowsAsync(
        string objectName,
        CancellationToken ct = default) =>
        repository.GetDynamicRowsAsync(objectName, ct);
}
