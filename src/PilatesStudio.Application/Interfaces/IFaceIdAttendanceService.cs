using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;

namespace PilatesStudio.Application.Interfaces;

public interface IFaceIdAttendanceService
{
    IReadOnlyList<FaceIdDevice> GetDevices(string branchId);
    IReadOnlyList<MemberFaceProfile> GetFaceProfiles(string branchId);
    IReadOnlyList<FaceIdCheckInLog> GetCheckInLogs(string branchId, int take = 60);

    ServiceResult<FaceIdDevice> CreateDevice(CreateFaceIdDeviceRequest req);
    ServiceResult<bool> UpdateDeviceApiConfig(UpdateFaceIdDeviceApiRequest req);
    ServiceResult<bool> ToggleDeviceStatus(string deviceId);
    ServiceResult<string> RegenerateDeviceApiKey(string deviceId);
    ServiceResult<bool> DeleteDevice(string deviceId);
    ServiceResult<bool> RecordDeviceHeartbeat(string deviceCode, string apiKey);

    ServiceResult<MemberFaceProfile> EnrollMemberFace(EnrollMemberFaceRequest req);
    ServiceResult<bool> RemoveMemberFace(string memberId);

    /// <summary>
    /// Chủ động gọi REST API của thiết bị / Cloud hãng (GET DeviceApiUrl) để kéo danh sách lượt nhận diện mới về điểm danh.
    /// </summary>
    Task<ServiceResult<int>> PullAttendanceFromDeviceApiAsync(string deviceId, CancellationToken ct = default);

    /// <summary>
    /// Kiểm tra kết nối HTTP tới API của thiết bị phần cứng / Cloud gateway.
    /// </summary>
    Task<ServiceResult<string>> TestDeviceApiConnectionAsync(string deviceId, CancellationToken ct = default);

    /// <summary>
    /// Giả lập nhận 1 bản tin API từ thiết bị để kiểm thử ánh xạ mã người dùng & tự động điểm danh lớp trước khi gắn máy thật.
    /// </summary>
    ServiceResult<FaceIdCheckInResultDto> SimulateDeviceApiEvent(
        string deviceId,
        string externalFaceUserId,
        double confidencePercent = 96.5);

    /// <summary>
    /// Nhận bản tin điểm danh đơn lẻ thiết bị bắn về qua Webhook POST /api/face-id/device-checkin.
    /// </summary>
    ServiceResult<FaceIdCheckInResultDto> ProcessDeviceWebhookCheckIn(
        FaceIdCheckInWebhookRequest req,
        string? headerApiKey);

    /// <summary>
    /// Nhận danh sách nhiều bản tin điểm danh thiết bị bắn về qua Webhook POST /api/face-id/device-checkin/batch.
    /// </summary>
    ServiceResult<IReadOnlyList<FaceIdCheckInResultDto>> ProcessDeviceBatchWebhookCheckIn(
        FaceIdBatchWebhookRequest req,
        string? headerApiKey);
}
