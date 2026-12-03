using System.Diagnostics;
using CommMgrDashboard.Data;
using CommMgrDashboard.Infrastructure;
using CommMgrDashboard.Models;
using CommMgrDashboard.Services;
using Microsoft.AspNetCore.Mvc;

namespace CommMgrDashboard.Controllers;

/// <summary>
/// Ported from ADS/Controllers/DashboardController.cs. Action names and URLs are the same,
/// so dashboard.js works unchanged apart from two small fixes.
/// </summary>
public class DashboardController(
    DashboardService dashboardService,
    IDbConnectionFactory dbConnectionFactory,
    DatabaseTargets targets,
    CurrentTarget currentTarget,
    Microsoft.Extensions.Options.IOptions<DashboardOptions> options,
    ILogger<DashboardController> logger)
    : Controller
{
    /// <param name="embed">1 = this page is one pane of the Panes page: no top bar, a compact header.</param>
    public async Task<IActionResult> Index(string embed, CancellationToken cancellationToken)
    {
        ViewData["Embed"] = embed == "1";

        if (!dbConnectionFactory.IsConfigured)
        {
            ViewBag.Problems = targets.Problems;
            ViewBag.SqlDanceFolder = targets.SqlDanceFolder;
            ViewBag.CatalogFolder = targets.CatalogFolder;
            return View("NotConfigured");
        }

        DashboardVm vm;
        try
        {
            vm = await dashboardService.GetDashboardModelAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Unreachable server, missing password ...: still show the page, so another database can be picked.
            logger.LogError(ex, "Could not load the dashboard for {Target}", currentTarget.Value?.Key);
            vm = new DashboardVm
            {
                CurrentDate = DateTime.Now.ToString(DateFormats.ForHeader),
                DatabaseTimeLabel = options.Value.DatabaseTimeLabel,
                AdsDatabaseName = currentTarget.Value?.Database,
                CommMgrDatabaseName = "<unknown>",
                LoadError = ex.Message
            };
        }

        vm.Target = currentTarget.Value;
        vm.RejectedKey = currentTarget.RejectedKey;
        vm.Targets = await targets.ListAsync(findPrevious: false, cancellationToken);
        return View(vm);
    }

    /// <summary>
    /// Several dashboards side by side, each with its own database and tab. Each pane is this
    /// app's own page, embedded (Index?embed=1), so it refreshes on its own.
    /// </summary>
    public async Task<IActionResult> Panes(CancellationToken cancellationToken)
    {
        // The Panes page itself belongs to no single database: no colors, no "current database" label.
        ViewData["Target"] = null;

        var list = await targets.ListAsync(findPrevious: false, cancellationToken);
        if (list.Count == 0)
        {
            ViewBag.Problems = targets.Problems;
            ViewBag.SqlDanceFolder = targets.SqlDanceFolder;
            ViewBag.CatalogFolder = targets.CatalogFolder;
            return View("NotConfigured");
        }

        ViewBag.DefaultKey = (await targets.DefaultAsync(cancellationToken))?.Key ?? list[0].Key;
        return View(list);
    }

    /// <summary>
    /// The databases for the picker, including the previous copies found on each server.
    /// The page asks for this after it has loaded, because asking the servers can take a few seconds.
    /// </summary>
    public async Task<IActionResult> Databases(CancellationToken cancellationToken)
    {
        var list = await targets.ListAsync(findPrevious: true, cancellationToken);
        return Json(list.Select(d => new
        {
            d.Key,
            d.Label,
            d.Environment,
            d.EnvironmentLabel,
            d.Copy,
            d.Protected,
            d.Color
        }));
    }

    public async Task<IActionResult> GetMainProcesses(CancellationToken cancellationToken)
    {
        var mainProcesses = await dashboardService.GetMainProcessesAsync(cancellationToken);
        return PartialView("_MainProcesses", mainProcesses);
    }

    [HttpPost]
    public async Task<IActionResult> GetProcessLogs(ProcessLogFilterDto model, CancellationToken cancellationToken)
    {
        // The log view is chosen from the tab's own CommLog row, not from its CommLogID.
        var commLog = await dashboardService.GetCommLogAsync(model.CommLogId, cancellationToken);

        switch (commLog.LogType?.Trim().ToUpperInvariant())
        {
            case LogTypes.Qmsg:
                return PartialView("_QueMsgLogs", await dashboardService.GetQueMessageLogsAsync(model, cancellationToken));

            case LogTypes.Qivr:
                return PartialView("_QueIvrLogs", await dashboardService.GetQueIvrLogsAsync(model, cancellationToken));

            case LogTypes.Trak:
                return PartialView("_TrakLogs", await dashboardService.GetTrakLogsAsync(model, cancellationToken));

            default:
                return PartialView("_Logs", await dashboardService.GetProcessLogsAsync(model, cancellationToken));
        }
    }

    public async Task<IActionResult> UpdateProcessStatus(int commLogId, bool status, CancellationToken cancellationToken)
    {
        Result<bool> result;

        try
        {
            result = Result<bool>.Ok(await dashboardService.UpdateProcessStatusAsync(commLogId, status, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while updating status for CommLogID {CommLogId}", commLogId);
            result = Result<bool>.Fail(ex.Message);
        }

        return Json(result);
    }

    public async Task<IActionResult> ExecuteProcess(
        int commLogId,
        int debug,
        string qParams = null,
        CancellationToken cancellationToken = default)
    {
        Result<string> result;

        try
        {
            result = Result<string>.Ok(await dashboardService.ExecuteProcessAsync(commLogId, debug, qParams, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while executing process for CommLogID {CommLogId}", commLogId);
            result = Result<string>.Fail(ex.Message);
        }

        return Json(result);
    }

    public async Task<IActionResult> GetMiscellaneousEndPoint(CancellationToken cancellationToken)
    {
        var miscEndpoint = await dashboardService.GetMiscEndpointAsync(cancellationToken);
        return PartialView("_MiscEndPoint", miscEndpoint);
    }

    public async Task<IActionResult> ExecuteEndpoint(string path, int debug, CancellationToken cancellationToken)
    {
        Result<string> result;

        try
        {
            result = Result<string>.Ok(await dashboardService.ExecuteEndpointAsync(path, debug, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while executing end point {Path}", path);
            result = Result<string>.Fail(ex.Message);
        }

        return Json(result);
    }

    public async Task<IActionResult> GetLogSetting(int commLogId, CancellationToken cancellationToken)
    {
        Result<LogSetting> result;

        try
        {
            result = Result<LogSetting>.Ok(await dashboardService.GetLogSettingAsync(commLogId, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while retrieving log setting for CommLogID {CommLogId}", commLogId);
            result = Result<LogSetting>.Fail(ex.Message);
        }

        return Json(result);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateLogSetting([FromBody] LogSetting model, CancellationToken cancellationToken)
    {
        if (model == null)
            return Json(Result<bool>.Fail("The settings could not be read. Check that every number field has a number in it."));

        Result<bool> result;

        try
        {
            result = Result<bool>.Ok(await dashboardService.UpdateLogSettingAsync(model, cancellationToken));
            result.SuccessMessage = $"{model.ProcessName} setting updated successfully!";
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while updating log setting for {Process}", model.ProcessName);
            result = Result<bool>.Fail(ex.Message);
        }

        return Json(result);
    }

    /// <summary>
    /// Shows every row of one view in a plain table. Reached as /Dashboard/Dynamic?key=VUE_X
    /// (the MONITOR links and Open Multiple) or /Dynamic/VUE_X/Title/AutoLoad.
    /// </summary>
    [Route("Dashboard/Dynamic")]
    [Route("Dynamic/{key}/{title?}/{autoLoad?}")]
    public async Task<IActionResult> Dynamic(
        string key = "",
        string title = "",
        string autoLoad = "0",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
            return Content("Missing Key");

        if (string.IsNullOrWhiteSpace(title))
            title = key.Replace("VUE_", "");

        try
        {
            var data = await dashboardService.GetDynamicRowsAsync(key, cancellationToken);

            if (data == null)
                return Content($"Invalid Key '{key}': no dbo view or table has that name.");

            ViewBag.Title = title;
            ViewBag.Key = key;
            ViewBag.Qry = data.Value.Query;
            ViewBag.AutoLoad = autoLoad ?? "0";

            return View(data.Value.Rows);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while reading Dynamic key {Key}", key);
            return Content($"Error reading '{key}': {ex.Message}");
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        ViewBag.RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View();
    }
}
