using CommMgrDashboard.Controllers;
using CommMgrDashboard.Data;
using CommMgrDashboard.Infrastructure;
using CommMgrDashboard.Services;
using SqlCatalog;

var builder = WebApplication.CreateBuilder(args);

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

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();
