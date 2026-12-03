using CommMgrDashboard.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CommMgrDashboard.Controllers;

/// <summary>
/// Picks the database for each request, before the action runs:
///   1. the X-CommMgr-Db header (every AJAX call from the page sends it),
///   2. ?db= in the address,
///   3. the last database chosen in this browser (cookie),
///   4. the app's default from SqlCatalog (ADS.Live).
///
/// Also guards the actions that change things (Run, the Off/On switch, Save settings,
/// Monitor calls): they must come from the page's own AJAX calls, which carry the header.
/// A link or image on another web site cannot add that header, so it cannot trigger them.
/// </summary>
public sealed class TargetFilter(DatabaseTargets targets, CurrentTarget current) : IAsyncActionFilter
{
    public const string HeaderName = "X-CommMgr-Db";
    public const string QueryName = "db";
    public const string CookieName = "commmgr-db";

    private static readonly HashSet<string> ChangingActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "ExecuteProcess", "ExecuteEndpoint", "UpdateProcessStatus", "UpdateLogSetting"
    };

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var ct = http.RequestAborted;
        string action = (context.ActionDescriptor as ControllerActionDescriptor)?.ActionName ?? "";

        string header = http.Request.Headers[HeaderName].ToString();
        string query = http.Request.Query[QueryName].ToString();
        string cookie = http.Request.Cookies[CookieName] ?? "";

        if (ChangingActions.Contains(action) && string.IsNullOrWhiteSpace(header))
        {
            context.Result = new BadRequestObjectResult("This action can only be used from the dashboard page.");
            return;
        }

        string requested = FirstNonBlank(header, query, cookie);
        TargetDatabase target = null;

        if (requested != null)
        {
            target = await targets.FindAsync(requested, ct);
            if (target == null && requested != cookie)
                current.RejectedKey = requested;
        }

        target ??= await targets.DefaultAsync(ct);
        current.Value = target;

        // Remember a database chosen in the address, for the next visit.
        if (target != null && !string.IsNullOrWhiteSpace(query) && current.RejectedKey == null)
        {
            http.Response.Cookies.Append(CookieName, target.Key, new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                IsEssential = true
            });
        }

        // Let every page (and the layout) know the target.
        if (context.Controller is Controller controller)
        {
            controller.ViewData["Target"] = target;
            controller.ViewData["RejectedKey"] = current.RejectedKey;
        }

        await next();
    }

    private static string FirstNonBlank(params string[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
