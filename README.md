# CommMgr Dashboard

A stand-alone copy of the ADS Dashboard for the Communications Manager (CommMgr).
It reads and changes the same database tables as the ADS Dashboard page, but the ADS app itself is not changed.

ASP.NET Core MVC on .NET 10. Data access uses Dapper. No Entity Framework, and nothing from the ADS projects.

## First run

1. **Open** `CommMgrDashboard.slnx` in Visual Studio. It also opens the shared **SqlCatalog** project (`R:\Apps\SqlCatalog`).
2. **Press F5.** The browser opens at https://localhost:7720, on Live.

The first build downloads two NuGet packages (Dapper and Microsoft.Data.SqlClient).

## Databases

The database picker in the header lists the databases from **SqlCatalog**, which reads SqlDance's settings
(SQL instances, tracks, environments, passwords). Which ones appear is set in SqlCatalog's
`settings\apps\CommMgrDashboard.json` (now: every ADS environment, plus previous copies found on the servers).

- **Passwords** come from SqlDance's Configure > Secrets on this computer. A missing one shows as a red message naming it.
- **The address carries the database and tab**, e.g. `/?db=DevTarget/IATSE720_Dev&tab=OBM`, so several browser tabs can show
  different databases, and a bookmark opens straight there. The last database chosen opens next time.
- **Colors** follow SqlSleuth: the SQL instance's color on the header tile, the database's color as a band round the dashboard.
  Without a color of its own, each environment has one (Live red, Work purple, Future Prod orange, Stage amber, Dev green).
- **Live (protected)** gets a striped warning bar, and Run, the Off/On switches and Save settings ask "Go ahead?" first.
  Turn the question off with `Dashboard:ConfirmOnProtected` = false.
- **CommMgr's database** is shown beside ADS's. If they differ, it turns amber: the Run buttons act on CommMgr's database.

A single connection string in `appsettings.Local.json` still works too; it shows in the picker as LOCAL.

## Tabs and clocks

- **Tabs are a dropdown** beside the database picker, to save space. Beside it: open this tab as a full page in a new
  browser tab, refresh it, and its settings (the gear, on tabs that have settings).
  Hover over the dropdown to see the selected tab's schedule description; while the list is open, each tab shows its short label.
- **The browser tab's title** shows the tab and the environment, e.g. `OBM | LIVE PROD - CommMgr`. On the Panes page
  it lists every pane's tab, e.g. `QMSG+QIVR+MSG+IVR - CommMgr`.
- **Clocks:** local time and database time, each with its time zone. On the single page, when they show the same time
  they share one line: "Local and database time".

## Panes

**Panes** in the top bar (or `/Dashboard/Panes`) shows several dashboards at once:
one, two side by side, two stacked, three side by side, or four (two by two).

- Each pane is a full dashboard with its **own database and tab**. Pick them inside the pane, as on the single page.
  Each pane refreshes on its own, with its own auto-refresh settings.
- Each pane's bar takes its database's color, with a shield on Live.
- The bar's buttons: **reload** the pane, **fill the window** with it (click again to go back), and **open it as a full page** in a new browser tab.
  The arrow button beside a pane's tab picker does the same.
- The layout and every pane's database and tab are kept in the address, so a bookmark brings back the same set,
  and in the browser, so `/Dashboard/Panes` opens the way you left it.
- Switching to fewer panes hides the extra ones without forgetting them; switching back brings them back.

## Running it as a Windows service

The dashboard can run in the background as the Windows service **CommMgr Dashboard**, so it is always there:
the browser only opens and closes the page.

- **Install, or update after a change:** double-click `Install or Update the Dashboard Service.cmd`.
  It publishes the dashboard, copies it to `C:\Program Files\SQL Tools\CommMgrDashboard`, and starts the service.
  The first time, it asks for your **Windows password** (not your PIN): the service logs on as you, so it can read
  your SqlCatalog passwords and settings. Later runs don't ask again.
- **Open it:** the **CommMgr Dashboard** shortcut (Start menu and Desktop), or http://localhost:5720.
  If the service is stopped, the shortcut offers to start it.
- **It starts with Windows**, before anyone signs in, and restarts itself if it stops unexpectedly.
- **Problems** are logged in Event Viewer > Windows Logs > Application, source **CommMgrDashboard**.
- **After changing your Windows password:** run `Install or Update the Dashboard Service.cmd -ChangeAccount`
  from a Command Prompt in this folder, or the service can't log on.
- **Remove it:** `Uninstall the Dashboard Service.cmd`. SqlCatalog's settings and your passwords stay.

The service uses http://localhost:5720, so running from Visual Studio now uses http://localhost:5721 (and https://localhost:7720),
and both can run at the same time.

## Settings

In `appsettings.json`, under `Dashboard`:

| Setting | What it does |
|---|---|
| `CatalogAppName` | This app's access list in SqlCatalog. Default `CommMgrDashboard`. |
| `ConfirmOnProtected` | Ask before Run, the switches and Save settings on Live. Default true. |
| `ShowDebugButtons` | Shows the Debug buttons, which call a local copy of the CommMgr Function App. On when running from Visual Studio (`appsettings.Development.json`), off otherwise. |
| `LocalFunctionsBaseUrl` | Where the Debug buttons send requests. Default `http://localhost:7000/api`. |
| `MiscEndpointsFile` | The MONITOR tab's list of links. Default `App_Data/DashboardMiscEndpoints.json`. |
| `RequestTimeoutSeconds` | How long Run and Monitor wait before saying a call is taking longer than expected. Default 30. |

## What it talks to

- **The chosen ADS database** (from SqlCatalog): tables `CommLog` and `CommMgr`, view `VUE_CommOverview`,
  procedure `usp_GetProcessLogs`, and the `VUE_`/`vw_` views the Dynamic pages show.
- **The CommMgr Function App**, at the address in `CommMgr.CommMgrApiURL`. The Run buttons, the MONITOR links and
  the CommMgr database name in the header all call it.

## Differences from the ADS Dashboard

- **It works on any ADS database**, picked in the header (ADS's page only ever shows its own database).
- **No sign-in.** It is meant to run on your own machine for now. Add sign-in before anyone else uses it.
  Run and the switches only answer the page's own calls, so a link on another web site cannot trigger them.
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
| `Controllers` | `DashboardController` (the same actions and URLs as ADS's) and `TargetFilter` (picks each request's database) |
| `Services` | `DashboardService`: the logic, ported from ADS.Services/Dashboard |
| `Data` | `DashboardRepository` (every SQL statement); the database picker's targets and connections (`SqlConnectionFactory.cs`) |
| `Models` | The view models and DTOs, copied from ADS.Models/Dashboard |
| `Views/Dashboard` | The page and its partials, copied from ADS with small changes |
| `wwwroot/js`, `wwwroot/css` | `dashboard.js` and `dashboard.css` from ADS, plus the few shared helpers they need; `panes.js` / `panes.css` for the Panes page |
| `wwwroot/lib` | jQuery, Bootstrap 4.5, Popper, toastr, Summernote and the Inspinia theme, copied from the ADS repo |
