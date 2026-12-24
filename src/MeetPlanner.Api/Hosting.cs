using Microsoft.AspNetCore.HttpOverrides;

namespace MeetPlanner.Api;

public static class Hosting
{
    /// <summary>
    /// Behind a host's proxy, every request seems to come from the proxy. ClientIpHeader names the header with the
    /// visitor's real address. Set it only where the proxy always overwrites that header, or visitors could fake it.
    /// </summary>
    public static void UseHostProxy(this WebApplication app)
    {
        if (app.Configuration["ClientIpHeader"] is not { Length: > 0 } header) return;

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardedForHeaderName = header,
        };
        // The proxy's own address is not fixed, and nothing else can reach the app.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        app.UseForwardedHeaders(options);
    }

    public static void UseSecurityHeaders(this WebApplication app) => app.Use((context, next) =>
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = "default-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        return next(context);
    });

    /// <summary>Serves the built React app from wwwroot. In development, Vite serves it instead.</summary>
    public static void UseWebApp(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            // Built files have a hash in their name, so they can be cached forever. The page itself cannot.
            OnPrepareResponse = file => file.Context.Response.Headers.CacheControl =
                file.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
        });
    }
}
