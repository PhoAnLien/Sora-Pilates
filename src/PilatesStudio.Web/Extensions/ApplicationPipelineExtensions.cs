using PilatesStudio.Infrastructure.Persistence;
using PilatesStudio.Infrastructure.Services;

namespace PilatesStudio.Web.Extensions;

public static class ApplicationPipelineExtensions
{
    public static IApplicationBuilder UseStudioSecurityHeaders(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
            context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            context.Response.Headers["X-Permitted-Cross-Domain-Policies"] = "none";
            context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
            context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            context.Response.Headers["Content-Security-Policy"] =
                "default-src 'self'; " +
                "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
                "font-src 'self' https://fonts.gstatic.com; " +
                "img-src 'self' data:; " +
                "script-src 'self' 'unsafe-inline' https://www.gstatic.com https://www.googletagmanager.com; " +
                "connect-src 'self' ws: wss: https://*.googleapis.com https://www.gstatic.com https://www.google-analytics.com https://analytics.google.com https://*.google-analytics.com; " +
                "frame-ancestors 'self';";
            await next();
        });
    }

    public static void TriggerFirestoreStartupSync(this WebApplication app)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var store = app.Services.GetRequiredService<InMemoryStudioStore>();
                var firestore = app.Services.GetRequiredService<FirestoreSyncService>();
                await firestore.SyncInitialDataAsync(store);
                Console.WriteLine("[Firestore] Đồng bộ dữ liệu thành công!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Firestore] Lỗi đồng bộ: {ex.Message}");
            }
        });
    }
}

