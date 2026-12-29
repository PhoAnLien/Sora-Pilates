using System.Security.Cryptography;
using System.Text;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Infrastructure.Persistence;
using PilatesStudio.Infrastructure.Services;

namespace PilatesStudio.Web.Endpoints;

public static class FaceIdEndpoints
{
    private static readonly object ResyncThrottleLock = new();
    private static DateTimeOffset _lastManualResyncUtc = DateTimeOffset.MinValue;

    private static bool IsAuthorizedOpsRequest(HttpContext ctx, IHostEnvironment env, IConfiguration config)
    {
        if (env.IsDevelopment()) return true;
        var configuredKey = config["Ops:HealthKey"] ?? Environment.GetEnvironmentVariable("OPS_HEALTH_KEY");
        if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey.Length < 16) return false;
        var providedKey = ctx.Request.Headers["X-Ops-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(providedKey) || providedKey.Length != configuredKey.Length) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(providedKey), Encoding.UTF8.GetBytes(configuredKey));
    }

    public static WebApplication MapStudioFaceIdEndpoints(this WebApplication app)
    {
        // Health check: ở Production ẩn danh chỉ trả { status: "ok" } (AUTH-002); bản chi tiết cần Development hoặc header X-Ops-Key
        app.MapGet("/api/health", (HttpContext ctx, IConfiguration config, FirestoreSyncService firestore, InMemoryStudioStore store) =>
        {
            if (!IsAuthorizedOpsRequest(ctx, app.Environment, config))
            {
                return Results.Ok(new { status = "ok" });
            }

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

        // Làm mới dữ liệu Firestore: yêu cầu X-Ops-Key ở Production & giới hạn tối đa 1 lần / 60 giây (AUTH-002)
        app.MapPost("/api/health/resync", async (HttpContext ctx, IConfiguration config, FirestoreSyncService firestore, InMemoryStudioStore store) =>
        {
            if (!IsAuthorizedOpsRequest(ctx, app.Environment, config))
                return Results.Unauthorized();

            var nowUtc = DateTimeOffset.UtcNow;
            lock (ResyncThrottleLock)
            {
                if ((nowUtc - _lastManualResyncUtc).TotalSeconds < 60)
                    return Results.StatusCode(StatusCodes.Status429TooManyRequests);
                _lastManualResyncUtc = nowUtc;
            }

            if (!firestore.IsConnected)
                return Results.Ok(new { success = false, message = "Chưa kết nối Firestore." });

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

        // Heartbeat: chỉ chấp nhận khóa qua header X-Device-Key (AUTH-005)
        app.MapPost("/api/face-id/device-heartbeat", (
            FaceIdHeartbeatRequest req,
            HttpContext ctx,
            IFaceIdAttendanceService faceService) =>
        {
            var apiKey = ctx.Request.Headers["X-Device-Key"].FirstOrDefault() ?? "";
            var result = faceService.RecordDeviceHeartbeat(req.DeviceCode, apiKey);
            return result.Success
                ? Results.Ok(new { success = true, message = result.Message, serverTimeUtc = DateTimeOffset.UtcNow })
                : Results.Unauthorized();
        }).AllowAnonymous();

        return app;
    }

    public sealed record FaceIdHeartbeatRequest(string DeviceCode, string? DeviceApiKey = null);
}
