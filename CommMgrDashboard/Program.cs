using CommMgrDashboard.Controllers;
using CommMgrDashboard.Data;
using CommMgrDashboard.Infrastructure;
using CommMgrDashboard.Services;
using Microsoft.Extensions.Hosting.WindowsServices;
using SqlCatalog;

// The app runs two ways:
//   - from Visual Studio or the command line, as before, and
//   - as the Windows service "CommMgrDashboard" (installed by tools\Install-DashboardService.ps1),
//     which keeps it running in the background; the browser only opens and closes the page.
// A service starts in System32, so its files (appsettings.json, wwwroot, App_Data) are found beside the exe.
var runningAsService = WindowsServiceHelpers.IsWindowsService();

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = runningAsService ? AppContext.BaseDirectory : null
});

// As a service: report start and stop to Windows, and log problems to the Windows Event Log
// (Event Viewer > Windows Logs > Application, source "CommMgrDashboard").
builder.Services.AddWindowsService(options => options.ServiceName = "CommMgrDashboard");

// appsettings.Local.json can hold a single connection string (shown as "Local" in the
// database picker). It is git-ignored and optional: databases normally come from SqlCatalog.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services
    .AddControllersWithViews(options => options.Filters.Add<TargetFilter>())
    .AddJsonOptions(options =>
    {
        // dashboard.js expects PascalCase names (Type, Data, ErrorMessage, ...), which is
        // what the original ASP.NET MVC 5 app sent.
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
    });

builder.Services.Configure<DashboardOptions>(builder.Configuration.GetSection(DashboardOptions.SectionName));

builder.Services.AddHttpClient(HttpClientNames.CommMgr, client =>
{
    client.DefaultRequestHeaders.Accept.Add(
        new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
});

// SqlCatalog: the shared list of SQL instances, databases and passwords (R:\Apps\SqlCatalog).
var catalogOptions = builder.Configuration.GetSection("SqlCatalog").Get<CatalogOptions>() ?? new CatalogOptions();
builder.Services.AddSingleton(new SqlCatalogService(catalogOptions));
builder.Services.AddSingleton<DatabaseTargets>();

// The database each request works on, picked by TargetFilter.
builder.Services.AddScoped<CurrentTarget>();
builder.Services.AddScoped<TargetFilter>();
builder.Services.AddScoped<IDbConnectionFactory, TargetConnectionFactory>();
builder.Services.AddScoped<DashboardRepository>();
builder.Services.AddScoped<DashboardService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Dashboard/Error");
    app.UseHsts();
}

// The service listens on http://localhost only (see the install script), so there is no https to redirect to.
if (!runningAsService)
    app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();
