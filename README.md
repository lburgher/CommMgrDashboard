# CommMgr Dashboard

A stand-alone copy of the ADS Dashboard for the Communications Manager (CommMgr).
It reads and changes the same database tables as the ADS Dashboard page, but the ADS app itself is not changed.

ASP.NET Core MVC on .NET 10. Data access uses Dapper. No Entity Framework, and nothing from the ADS projects.

## First run

1. **Open** `CommMgrDashboard.slnx` in Visual Studio.
2. **Connect it to the database.** In Solution Explorer, copy `appsettings.Local.template.json`
   and name the copy `appsettings.Local.json`. Open the copy and paste the Dev database
   connection string in place of `PASTE-THE-DEV-DATABASE-CONNECTION-STRING-HERE`. Save.
   (This file is git-ignored, so the connection string stays on your machine.)
3. **Press F5.** The browser opens at https://localhost:7720.

If step 2 is skipped, the app still starts and shows a page that explains what to do.

The first build downloads two NuGet packages (Dapper and Microsoft.Data.SqlClient).

## Settings

In `appsettings.json`, under `Dashboard`:

| Setting | What it does |
|---|---|
| `ShowDebugButtons` | Shows the Debug buttons, which call a local copy of the CommMgr Function App. On when running from Visual Studio (`appsettings.Development.json`), off otherwise. |
| `LocalFunctionsBaseUrl` | Where the Debug buttons send requests. Default `http://localhost:7000/api`. |
| `MiscEndpointsFile` | The MONITOR tab's list of links. Default `App_Data/DashboardMiscEndpoints.json`. |
| `RequestTimeoutSeconds` | How long Run and Monitor wait before saying a call is taking longer than expected. Default 30. |

## What it talks to

- **The ADS database** (connection string `DispatchDb`): tables `CommLog` and `CommMgr`, view `VUE_CommOverview`,
  procedure `usp_GetProcessLogs`, and the `VUE_`/`vw_` views the Dynamic pages show.
- **The CommMgr Function App**, at the address in `CommMgr.CommMgrApiURL`. The Run buttons, the MONITOR links and
  the CommMgr database name in the header all call it.

## Differences from the ADS Dashboard

- **No sign-in.** It is meant to run on your own machine for now. Add sign-in before anyone else uses it.
- **No ADS menus or header.** It has its own small page frame with the same theme.
- **The MONITOR list comes only from the JSON file.** ADS reads it from blob storage first and falls back to the file.
- **Dynamic pages only accept real view or table names.** ADS built the SQL straight from the address.
- **Elapsed on the Overview tab shows the real time.** ADS showed seconds as milliseconds (5 seconds read "5ms").
- **The Debug buttons follow a setting** instead of checking for the Windows user name "Larry".
- **Saving settings works from any page address.** ADS's save call broke if the address was /Dashboard/Index.

Both apps write to the same `CommLog` rows (the Off/On switches and the Setting popup),
so a change in either one shows up in both.

## Where things are

| Folder | Contents |
|---|---|
| `Controllers` | `DashboardController`: the same actions and URLs as ADS's |
| `Services` | `DashboardService`: the logic, ported from ADS.Services/Dashboard |
| `Data` | `DashboardRepository` (every SQL statement) and the connection factory |
| `Models` | The view models and DTOs, copied from ADS.Models/Dashboard |
| `Views/Dashboard` | The page and its partials, copied from ADS with small changes |
| `wwwroot/js`, `wwwroot/css` | `dashboard.js` and `dashboard.css` from ADS, plus the few shared helpers they need |
| `wwwroot/lib` | jQuery, Bootstrap 4.5, Popper, toastr, Summernote and the Inspinia theme, copied from the ADS repo |
