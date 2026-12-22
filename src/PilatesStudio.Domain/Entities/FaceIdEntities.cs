namespace PilatesStudio.Domain.Entities;

/// <summary>
/// Thiết bị phần cứng hoặc cổng Cloud API nhận diện khuôn mặt độc lập
/// (ZKTeco BioTime/ADMS, Hikvision MinMoe ISAPI, Hanet Cloud API, Suprema/Dahua REST API).
/// Hệ thống Web chỉ giao tiếp qua API (Pull từ API thiết bị hoặc nhận Webhook thiết bị đẩy về), không chạy nhận diện trên máy chủ Web.
/// </summary>
public sealed class FaceIdDevice
{
    public string Id { get; set; } = $"dev-{Guid.NewGuid().ToString("N")[..7]}";
    public string BranchId { get; set; } = "br-hcm-01";
    public string DeviceName { get; set; } = "";
    public string VendorType { get; set; } = "ZKTeco BioTime / ADMS";
    public string DeviceCode { get; set; } = "";
    /// <summary>
    /// Chế độ giao tiếp: PullAndPush | DevicePullApi | DevicePushWebhook
    /// </summary>
    public string ConnectionMode { get; set; } = "PullAndPush";
    /// <summary>
    /// Đường dẫn REST API của thiết bị hoặc Cloud hãng để Web chủ động gọi lấy log điểm danh (GET).
    /// </summary>
    public string DeviceApiUrl { get; set; } = "";
    /// <summary>
    /// Token / API Key dùng khi Web gọi sang API của thiết bị (Authorization Bearer / X-API-Key).
    /// </summary>
    public string DeviceAuthToken { get; set; } = "";
    /// <summary>
    /// Khóa bảo mật X-Device-Key để thiết bị xác thực khi bắn Webhook POST về Web SORA.
    /// </summary>
    public string ApiKey { get; set; } = "";
    public string LocationNote { get; set; } = "";
    public double MinConfidencePercent { get; set; } = 80.0;
    public int CooldownMinutes { get; set; } = 15;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset? LastHeartbeatUtc { get; set; }
    public DateTimeOffset? LastSyncedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Bảng ánh xạ giữa Học viên trên SORA và Mã người dùng (User PIN / Person ID / EmployeeNo) đã đăng ký trên máy Face ID.
/// </summary>
public sealed class MemberFaceProfile
{
    public string Id { get; set; } = $"fp-{Guid.NewGuid().ToString("N")[..7]}";
    public string BranchId { get; set; } = "br-hcm-01";
    public string MemberId { get; set; } = "";
    public string MemberName { get; set; } = "";
    public string ExternalFaceUserId { get; set; } = "";
    public string DeviceSyncNote { get; set; } = "";
    public bool ConsentSigned { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public string EnrolledBy { get; set; } = "";
    public DateTimeOffset EnrolledAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Nhật ký lượt điểm danh nhận qua API từ thiết bị Face ID.
/// </summary>
public sealed class FaceIdCheckInLog
{
    public string Id { get; set; } = $"flog-{Guid.NewGuid().ToString("N")[..7]}";
    public string BranchId { get; set; } = "br-hcm-01";
    public string DeviceId { get; set; } = "";
    public string DeviceName { get; set; } = "";
    public string? MemberId { get; set; }
    public string MemberName { get; set; } = "";
    public string ExternalFaceUserId { get; set; } = "";
    public string? SessionId { get; set; }
    public string SessionTitle { get; set; } = "";
    public string? BookingId { get; set; }
    public double ConfidencePercent { get; set; }
    public string Source { get; set; } = "DeviceWebhook"; // DevicePullApi | DeviceWebhook | ApiSimulation
    public string ResultStatus { get; set; } = "CheckedIn"; // CheckedIn | DuplicateCooldown | NoUpcomingBooking | LowConfidence | Unrecognized
    public string ResultMessage { get; set; } = "";
    public DateTimeOffset CheckedInAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
