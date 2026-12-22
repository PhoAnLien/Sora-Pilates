namespace PilatesStudio.Application.DTOs;

public sealed class CreateFaceIdDeviceRequest
{
    public string BranchId { get; set; } = "br-hcm-01";
    public string DeviceName { get; set; } = "";
    public string VendorType { get; set; } = "ZKTeco BioTime / ADMS";
    public string DeviceCode { get; set; } = "";
    public string ConnectionMode { get; set; } = "PullAndPush";
    public string DeviceApiUrl { get; set; } = "";
    public string DeviceAuthToken { get; set; } = "";
    public string LocationNote { get; set; } = "Cổng lễ tân Studio";
    public double MinConfidencePercent { get; set; } = 80.0;
    public int CooldownMinutes { get; set; } = 15;
}

public sealed class UpdateFaceIdDeviceApiRequest
{
    public string DeviceId { get; set; } = "";
    public string ConnectionMode { get; set; } = "PullAndPush";
    public string DeviceApiUrl { get; set; } = "";
    public string DeviceAuthToken { get; set; } = "";
    public double MinConfidencePercent { get; set; } = 80.0;
    public int CooldownMinutes { get; set; } = 15;
}

public sealed class EnrollMemberFaceRequest
{
    public string MemberId { get; set; } = "";
    public string ExternalFaceUserId { get; set; } = "";
    public string DeviceSyncNote { get; set; } = "";
    public bool ConsentSigned { get; set; } = true;
}

public sealed class FaceIdCheckInWebhookRequest
{
    public string DeviceCode { get; set; } = "";
    public string ExternalFaceUserId { get; set; } = "";
    public double ConfidencePercent { get; set; } = 95.0;
    public string? DeviceApiKey { get; set; }
    public DateTimeOffset? CapturedAtUtc { get; set; }
}

public sealed class FaceIdBatchWebhookRequest
{
    public string DeviceCode { get; set; } = "";
    public string? DeviceApiKey { get; set; }
    public List<FaceIdCheckInEventItem> Events { get; set; } = new();
}

public sealed class FaceIdCheckInEventItem
{
    public string ExternalFaceUserId { get; set; } = "";
    public double ConfidencePercent { get; set; } = 95.0;
    public DateTimeOffset? CapturedAtUtc { get; set; }
}

public sealed record FaceIdCheckInResultDto(
    string LogId,
    string ResultStatus,
    string Message,
    string? MemberId,
    string? MemberName,
    string? SessionId,
    string? SessionTitle,
    string? BookingId,
    double ConfidencePercent,
    DateTimeOffset CheckedInAtUtc);
