using CommMgrDashboard.Data;
using CommMgrDashboard.Infrastructure;
using CommMgrDashboard.Services;

var builder = WebApplication.CreateBuilder(args);

// appsettings.Local.json holds the connection string. It is git-ignored and optional,
// so the app still starts without it and shows a "not configured" page instead.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services
    .AddControllersWithViews()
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

builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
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
