using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PilatesStudio.Application.Interfaces;

namespace PilatesStudio.Web.Endpoints;

/// <summary>
/// Endpoint nhận Webhook biến động số dư ngân hàng (tương thích SePay, Casso, PayOS hoặc cổng tùy chỉnh).
/// Khi khách chuyển khoản đúng mã phiên & đủ số tiền, hệ thống tự động kích hoạt gói tập.
/// </summary>
public static class PaymentWebhookEndpoints
{
    public static WebApplication MapStudioPaymentWebhookEndpoints(this WebApplication app)
    {
        app.MapPost("/api/payments/webhook", async (HttpContext ctx, IConfiguration config, IStudioOperationsService ops) =>
        {
            var configuredKey = (config["BankTransfer:WebhookApiKey"]
                ?? Environment.GetEnvironmentVariable("BANK_WEBHOOK_API_KEY")
                ?? "").Trim();

            if (string.IsNullOrWhiteSpace(configuredKey))
            {
                return Results.Json(new
                {
                    success = false,
                    message = "Chưa cấu hình BankTransfer:WebhookApiKey trong appsettings.json hoặc biến môi trường."
                }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            if (!IsWebhookAuthorized(ctx, configuredKey))
            {
                return Results.Unauthorized();
            }

            using var doc = await JsonDocument.ParseAsync(ctx.Request.Body, cancellationToken: ctx.RequestAborted);
            var root = doc.RootElement;

            // Bỏ qua giao dịch tiền ra (SePay gửi transferType = "out")
            var transferType = ReadString(root, "transferType");
            if (string.Equals(transferType, "out", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Ok(new { success = true, ignored = true, message = "Bỏ qua giao dịch tiền ra." });
            }

            // Đọc nội dung chuyển khoản (hỗ trợ SePay: content, Casso/PayOS: description)
            var content = ReadString(root, "content")
                ?? ReadString(root, "description")
                ?? ReadString(root, "memo")
                ?? "";

            // Đọc số tiền (hỗ trợ SePay: transferAmount, chung: amount)
            var amount = ReadLong(root, "transferAmount") ?? ReadLong(root, "amount") ?? 0;

            // Đọc mã giao dịch để chống xử lý trùng (idempotency)
            var extTxId = ReadString(root, "id")
                ?? ReadString(root, "referenceCode")
                ?? ReadString(root, "transactionId");

            var result = ops.ConfirmBankTransferByWebhook(content, amount, extTxId);
            return Results.Ok(new
            {
                success = result.Success,
                orderId = result.Data,
                message = result.Message
            });
        }).AllowAnonymous();

        return app;
    }

    private static bool IsWebhookAuthorized(HttpContext ctx, string expectedKey)
    {
        // Hỗ trợ cả chuẩn SePay ("Authorization: Apikey <key>"), Bearer ("Authorization: Bearer <key>") và header "X-Webhook-Key"
        var authHeader = ctx.Request.Headers.Authorization.FirstOrDefault()?.Trim() ?? "";
        string? provided = null;

        if (authHeader.StartsWith("Apikey ", StringComparison.OrdinalIgnoreCase))
            provided = authHeader["Apikey ".Length..].Trim();
        else if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            provided = authHeader["Bearer ".Length..].Trim();
        else if (!string.IsNullOrWhiteSpace(ctx.Request.Headers["X-Webhook-Key"].FirstOrDefault()))
            provided = ctx.Request.Headers["X-Webhook-Key"].FirstOrDefault()?.Trim();

        if (string.IsNullOrWhiteSpace(provided) || provided.Length != expectedKey.Length)
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(provided),
            Encoding.UTF8.GetBytes(expectedKey));
    }

    private static string? ReadString(JsonElement root, string prop)
    {
        if (!root.TryGetProperty(prop, out var el)) return null;
        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.GetRawText(),
            _ => null
        };
    }

    private static long? ReadLong(JsonElement root, string prop)
    {
        if (!root.TryGetProperty(prop, out var el)) return null;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out var n)) return n;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d)) return (long)Math.Round(d);
        if (el.ValueKind == JsonValueKind.String && long.TryParse(el.GetString(), out var parsed)) return parsed;
        return null;
    }
}

