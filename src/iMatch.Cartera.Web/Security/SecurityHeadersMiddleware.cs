using System.Security.Cryptography;

namespace iMatch.Cartera.Web.Security;

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public const string NonceItemKey = "iMatch.ContentSecurityPolicyNonce";

    public const string PermissionsPolicy =
        "accelerometer=(), autoplay=(), camera=(), display-capture=(), " +
        "encrypted-media=(), fullscreen=(self), geolocation=(), gyroscope=(), " +
        "magnetometer=(), microphone=(), midi=(), payment=(), " +
        "picture-in-picture=(), publickey-credentials-get=(self), " +
        "screen-wake-lock=(), usb=()";

    public Task InvokeAsync(HttpContext context)
    {
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        context.Items[NonceItemKey] = nonce;

        var contentSecurityPolicy =
        "default-src 'none'; " +
        "base-uri 'self'; " +
        "connect-src 'self' ws: wss:; " +
        "font-src 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'; " +
        "img-src 'self' data:; " +
        "manifest-src 'self'; " +
        "media-src 'self'; " +
        "object-src 'none'; " +
        $"script-src 'self' 'nonce-{nonce}'; " +
        "script-src-attr 'none'; " +
        "style-src 'self'; " +
        "style-src-attr 'none'; " +
        "worker-src 'self'";

        var headers = context.Response.Headers;
        headers["Content-Security-Policy"] = contentSecurityPolicy;
        headers["Cross-Origin-Embedder-Policy"] = "require-corp";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["X-Frame-Options"] = "DENY";
        headers["X-Content-Type-Options"] = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = PermissionsPolicy;

        return next(context);
    }
}

public static class SecurityHeadersMiddlewareExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        return app.UseMiddleware<SecurityHeadersMiddleware>();
    }
}
