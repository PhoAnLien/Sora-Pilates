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
                "img-src 'self' data: blob: https://img.vietqr.io; " +
                "script-src 'self' https://www.gstatic.com https://www.googletagmanager.com; " +
                "connect-src 'self' ws: wss: https://*.googleapis.com https://www.gstatic.com https://www.google-analytics.com https://analytics.google.com https://*.google-analytics.com; " +
                "frame-ancestors 'self';";
            await next();
        });
    }

    public static void TriggerFirestoreStartupSync(this WebApplication app)
    {
        var store = app.Services.GetRequiredService<InMemoryStudioStore>();
        var firestore = app.Services.GetRequiredService<FirestoreSyncService>();
        if (!firestore.IsConnected)
        {
            Console.WriteLine("[Firestore] Không tìm thấy file chứng thực Service Account – đang chạy với dữ liệu In-Memory.");
            return;
        }

        // Đợi đồng bộ ban đầu tối đa 12 giây trước khi nhận request đầu tiên (tránh tình trạng cold-start Render trả về dữ liệu mẫu)
        var syncTask = Task.Run(async () =>
        {
            try
            {
                await firestore.SyncInitialDataAsync(store);
                Console.WriteLine("[Firestore] Đồng bộ dữ liệu thành công!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Firestore] Lỗi đồng bộ: {ex.Message}");
            }
            finally
            {
                // Chỉ mở Realtime Listener sau khi đồng bộ ban đầu xong để không tranh chấp băng thông gRPC lúc khởi động
                firestore.StartRealtimeSync(store);
            }
        });

        if (!syncTask.Wait(TimeSpan.FromSeconds(18)))
        {
            Console.WriteLine("[Firestore] Đồng bộ ban đầu vượt quá 18 giây, tiếp tục hoàn tất ở nền...");
        }
    }
}

