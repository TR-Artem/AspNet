namespace MedCenter.Middleware;

/// <summary>
/// Security headers + CSP. Для страниц приложения CSP строгий (без inline-скриптов),
/// для Swagger UI делается послабление, т.к. его UI содержит inline-скрипты.
/// </summary>
public static class SecurityHeadersExtensions
{
    private const string AppCsp =
        "default-src 'self'; " +
        "script-src 'self' https://cdn.jsdelivr.net; " +
        "style-src 'self'; " +
        "img-src 'self' data:; " +
        "font-src 'self'; " +
        "connect-src 'self' ws: wss:; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "frame-ancestors 'none'; " +
        "form-action 'self'";

    private const string SwaggerCsp =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; " +
        "font-src 'self'";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;

                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";

                headers["Content-Security-Policy"] =
                    context.Request.Path.StartsWithSegments("/swagger")
                        ? SwaggerCsp
                        : AppCsp;

                return Task.CompletedTask;
            });

            await next();
        });
    }
}
