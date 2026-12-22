using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Infrastructure.Persistence;
using PilatesStudio.Infrastructure.Services;

namespace PilatesStudio.Web.Endpoints;

public static class FaceIdEndpoints
{
    public static WebApplication MapStudioFaceIdEndpoints(this WebApplication app)
    {
        // Health check & chẩn đoán kết nối Firestore khi deploy lên Render
        app.MapGet("/api/health", (FirestoreSyncService firestore, InMemoryStudioStore store) =>
        {
            var vnNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
            int users, members, sessions, packages, vouchers, faceDevices, faceProfiles;
            lock (store.SyncLock)
            {
                users = store.UserAccounts.Count;
                members = store.Members.Count;
                sessions = store.Sessions.Count;
                packages = store.PackageDefinitions.Count;
                vouchers = store.Vouchers.Count;
                faceDevices = store.FaceIdDevices.Count;
                faceProfiles = store.MemberFaceProfiles.Count;
            }

            return Results.Ok(new
            {
                status = "ok",
                environment = app.Environment.EnvironmentName,
                serverTimeVn = vnNow.ToString("yyyy-MM-dd HH:mm:ss zzz"),
                firestoreConnected = firestore.IsConnected,
                firestoreSyncCompleted = firestore.IsInitialSyncCompleted,
                realtimeListeners = firestore.ActiveListenerCount,
                lastSyncUtc = firestore.LastInitialSyncUtc,
                lastSyncError = firestore.LastSyncError,
                counts = new { users, members, sessions, packages, vouchers, faceDevices, faceProfiles }
            });
        }).AllowAnonymous();

        // Cho phép gọi làm mới ngay dữ liệu từ Firestore khi cần kiểm tra nhanh
        app.MapPost("/api/health/resync", async (FirestoreSyncService firestore, InMemoryStudioStore store) =>
        {
            if (!firestore.IsConnected)
                return Results.Ok(new { success = false, message = "Chưa kết nối Firestore (kiểm tra GOOGLE_APPLICATION_CREDENTIALS hoặc /etc/secrets/firebase-adminsdk.json)." });

            await firestore.SyncInitialDataAsync(store);
            return Results.Ok(new
            {
                success = true,
                lastSyncUtc = firestore.LastInitialSyncUtc,
                packageCount = store.PackageDefinitions.Count
            });
        }).AllowAnonymous();

        // Webhook nhận bản tin điểm danh đơn lẻ từ thiết bị Face ID (ZKTeco ADMS, Hikvision ISAPI, Hanet, Suprema/Dahua)
        app.MapPost("/api/face-id/device-checkin", (
            FaceIdCheckInWebhookRequest req,
            HttpContext ctx,
            IFaceIdAttendanceService faceService) =>
        {
            var headerKey = ctx.Request.Headers["X-Device-Key"].FirstOrDefault();
            var result = faceService.ProcessDeviceWebhookCheckIn(req, headerKey);

            if (!result.Success)
            {
                if (result.Message.StartsWith("UNAUTHORIZED", StringComparison.OrdinalIgnoreCase))
                    return Results.Unauthorized();
                return Results.BadRequest(new { success = false, message = result.Message });
            }

            return Results.Ok(new
            {
                success = true,
                message = result.Message,
                data = result.Data
            });
        }).AllowAnonymous();

        // Webhook nhận lô nhiều bản tin điểm danh cùng lúc từ thiết bị / Cloud gateway
        app.MapPost("/api/face-id/device-checkin/batch", (
            FaceIdBatchWebhookRequest req,
            HttpContext ctx,
            IFaceIdAttendanceService faceService) =>
        {
            var headerKey = ctx.Request.Headers["X-Device-Key"].FirstOrDefault();
            var result = faceService.ProcessDeviceBatchWebhookCheckIn(req, headerKey);

            if (!result.Success)
            {
                if (result.Message.StartsWith("UNAUTHORIZED", StringComparison.OrdinalIgnoreCase))
                    return Results.Unauthorized();
                return Results.BadRequest(new { success = false, message = result.Message });
            }

            return Results.Ok(new
            {
                success = true,
                message = result.Message,
                data = result.Data
            });
        }).AllowAnonymous();

        // Heartbeat để thiết bị phần cứng hoặc gateway báo trạng thái online
        app.MapPost("/api/face-id/device-heartbeat", (
            FaceIdHeartbeatRequest req,
            HttpContext ctx,
            IFaceIdAttendanceService faceService) =>
        {
            var apiKey = ctx.Request.Headers["X-Device-Key"].FirstOrDefault() ?? req.DeviceApiKey ?? "";
            var result = faceService.RecordDeviceHeartbeat(req.DeviceCode, apiKey);
            return result.Success
                ? Results.Ok(new { success = true, message = result.Message, serverTimeUtc = DateTimeOffset.UtcNow })
                : Results.Unauthorized();
        }).AllowAnonymous();

        return app;
    }

    public sealed record FaceIdHeartbeatRequest(string DeviceCode, string? DeviceApiKey = null);
}
