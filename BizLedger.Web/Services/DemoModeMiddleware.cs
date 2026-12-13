namespace BizLedger.Web.Services;

/// <summary>
/// Public-demo guard. Enabled only when <c>Demo:Enabled = true</c> (the live demo site); a normal installation
/// never registers it. Visitors can use every day-to-day screen (billing, vouchers, stock, fleet, HR, reports),
/// because the demo database is restored every night, but they cannot:
/// <list type="bullet">
/// <item>upload files (multipart forms),</item>
/// <item>change users, passwords, branding, company set-up or the public website,</item>
/// <item>create or close financial years.</item>
/// </list>
/// </summary>
public sealed class DemoModeMiddleware
{
    private static readonly string[] BlockedPrefixes =
    {
        "/Master/Users",
        "/Master/Branding",
        "/Master/Company",
        "/Master/Backup",
        "/Admin/Portfolio",
        "/Admin/FinancialYear",
    };

    private readonly RequestDelegate _next;

    public DemoModeMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var writes = HttpMethods.IsPost(request.Method) || HttpMethods.IsPut(request.Method)
                     || HttpMethods.IsPatch(request.Method) || HttpMethods.IsDelete(request.Method);

        if (writes && !request.Path.StartsWithSegments("/Account") && IsBlocked(request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            const string message = "This action is turned off in the public demo. Billing, vouchers, stock, fleet, HR and reports all work; the demo data resets every night.";
            if (WantsJson(request))
            {
                await context.Response.WriteAsJsonAsync(new { success = false, message });
            }
            else
            {
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.WriteAsync($$"""
                    <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
                    <title>Not available in the demo · BizLedger ERP</title>
                    <style>body{font-family:system-ui,sans-serif;background:#f4f6fb;display:grid;place-items:center;min-height:100vh;margin:0;color:#1e293b}
                    .box{background:#fff;max-width:440px;padding:2rem;border-radius:16px;box-shadow:0 10px 30px rgba(15,23,42,.08);text-align:center}
                    a{display:inline-block;margin-top:1rem;background:#2563eb;color:#fff;padding:.6rem 1.1rem;border-radius:10px;text-decoration:none}</style></head>
                    <body><div class="box"><h2>Not available in the demo</h2><p>{{message}}</p><a href="javascript:history.back()">Go back</a></div></body></html>
                    """);
            }
            return;
        }

        await _next(context);
    }

    private static bool IsBlocked(HttpRequest request)
    {
        if (request.HasFormContentType && request.ContentType!.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase))
        {
            return true; // no file uploads on the public demo
        }

        foreach (var prefix in BlockedPrefixes)
        {
            if (request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static bool WantsJson(HttpRequest request) =>
        request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase)
        || string.Equals(request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
}
