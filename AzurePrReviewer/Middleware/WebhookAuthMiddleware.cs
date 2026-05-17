using System.Text;
using AzurePrReviewer.Configuration;
using Microsoft.Extensions.Options;

namespace AzurePrReviewer.Middleware;

public class WebhookAuthMiddleware(RequestDelegate next, IOptions<AzureDevOpsOptions> options)
{
    private readonly AzureDevOpsOptions _opts = options.Value;

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/webhook"))
        {
            if (!IsAuthorized(context))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("Unauthorized");
                return;
            }
        }

        await next(context);
    }

    private bool IsAuthorized(HttpContext context)
    {
        // Skip auth if no password configured (dev mode)
        if (string.IsNullOrEmpty(_opts.WebhookPassword))
            return true;

        var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
        if (authHeader is null || !authHeader.StartsWith("Basic "))
            return false;

        try
        {
            var encoded = authHeader["Basic ".Length..].Trim();
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            var parts = decoded.Split(':', 2);
            return parts.Length == 2
                   && parts[0] == _opts.WebhookUsername
                   && parts[1] == _opts.WebhookPassword;
        }
        catch
        {
            return false;
        }
    }
}
