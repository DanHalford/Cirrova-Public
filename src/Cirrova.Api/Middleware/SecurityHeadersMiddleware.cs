namespace Cirrova.Api.Middleware;

/// <summary>
/// Adds browser security headers to every response (pages, static files and API responses).
///
/// HSTS is not set here — it comes from <c>app.UseHsts()</c> outside Development so that
/// localhost never gets pinned to HTTPS.
///
/// The Content-Security-Policy still allows <c>'unsafe-inline'</c> for scripts and styles because
/// the Razor pages use inline &lt;script&gt; blocks, <c>onclick=</c> attributes and <c>style=</c>
/// attributes throughout. It nonetheless blocks scripts from any origin not listed, plugins,
/// &lt;base&gt; hijacking, off-site form posts and framing. Tightening it to nonces is tracked in TODO.md.
///
/// The Scalar API reference (<c>/api/public/docs</c>) gets no CSP: it is a third-party page with its
/// own inline bootstrapping and is outside our control. It still gets the other headers.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://fonts.googleapis.com; " +
        "font-src 'self' data: https://cdn.jsdelivr.net https://fonts.gstatic.com; " +
        "img-src 'self' data: blob:; " +
        "connect-src 'self'; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'";

    // publickey-credentials-get/create are deliberately left at their default ('self') — passkeys need them.
    private const string PermissionsPolicy =
        "accelerometer=(), camera=(), display-capture=(), geolocation=(), gyroscope=(), " +
        "magnetometer=(), microphone=(), midi=(), payment=(), usb=()";

    private static readonly PathString CspExemptPrefix = new("/api/public/docs");

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        if (!context.Request.Path.StartsWithSegments(CspExemptPrefix))
            headers.ContentSecurityPolicy = ContentSecurityPolicy;

        headers.XContentTypeOptions  = "nosniff";
        headers.XFrameOptions        = "DENY";
        headers["Referrer-Policy"]   = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = PermissionsPolicy;
        headers["Cross-Origin-Opener-Policy"]   = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";

        return next(context);
    }
}
