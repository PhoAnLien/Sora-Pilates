using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Phân hệ điểm danh Face ID thuần qua API thiết bị ngoài:
/// 1) Pull API: Web gọi sang REST API của thiết bị / Cloud hãng (ZKTeco BioTime, Hikvision ISAPI, Hanet Cloud, Suprema/Dahua) để lấy log nhận diện.
/// 2) Push Webhook: Thiết bị chủ động gửi HTTP POST kèm X-Device-Key về Web SORA.
/// Hoàn toàn không chạy mô hình AI hay mở camera trên máy chủ / trình duyệt của Web.
/// </summary>
public sealed class FaceIdAttendanceService : IFaceIdAttendanceService
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly InMemoryStudioStore _store;
    private readonly ICurrentUserContext _user;

    public FaceIdAttendanceService(InMemoryStudioStore store, ICurrentUserContext user)
    {
        _store = store;
        _user = user;
    }

    public IReadOnlyList<FaceIdDevice> GetDevices(string branchId)
    {
        lock (_store.SyncLock)
        {
            return _store.FaceIdDevices
                .Where(d => string.IsNullOrWhiteSpace(branchId) || d.BranchId == branchId)
                .OrderByDescending(d => d.IsActive)
                .ThenBy(d => d.DeviceName)
                .ToList();
        }
    }

    public IReadOnlyList<MemberFaceProfile> GetFaceProfiles(string branchId)
    {
        lock (_store.SyncLock)
        {
            return _store.MemberFaceProfiles
                .Where(p => string.IsNullOrWhiteSpace(branchId) || p.BranchId == branchId)
                .OrderByDescending(p => p.EnrolledAtUtc)
                .ToList();
        }
    }

    public IReadOnlyList<FaceIdCheckInLog> GetCheckInLogs(string branchId, int take = 60)
    {
        lock (_store.SyncLock)
        {
            return _store.FaceIdCheckInLogs
                .Where(l => string.IsNullOrWhiteSpace(branchId) || l.BranchId == branchId)
                .OrderByDescending(l => l.CheckedInAtUtc)
                .Take(Math.Clamp(take, 1, 200))
                .ToList();
        }
    }

    public ServiceResult<FaceIdDevice> CreateDevice(CreateFaceIdDeviceRequest req)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<FaceIdDevice>.Fail("Chỉ Quản lý hoặc Nhân viên lễ tân mới được thêm cấu hình API thiết bị Face ID.");

        var name = Sanitize(req.DeviceName);
        var code = Sanitize(req.DeviceCode).ToUpperInvariant().Replace(" ", "-");
        if (string.IsNullOrWhiteSpace(name))
            return ServiceResult<FaceIdDevice>.Fail("Vui lòng nhập tên thiết bị Face ID.");
        if (string.IsNullOrWhiteSpace(code))
            code = $"DEV-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        var apiUrl = (req.DeviceApiUrl ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(apiUrl))
        {
            if (_user.CurrentRole != UserRole.Manager)
                return ServiceResult<FaceIdDevice>.Fail("Chỉ Quản lý mới được cấu hình URL API gọi ra thiết bị Face ID.");
            if (!IsSafePublicHttpUrl(apiUrl, out var urlError))
                return ServiceResult<FaceIdDevice>.Fail(urlError);
        }

        lock (_store.SyncLock)
        {
            if (_store.FaceIdDevices.Any(d => d.DeviceCode.Equals(code, StringComparison.OrdinalIgnoreCase)))
                return ServiceResult<FaceIdDevice>.Fail($"Mã thiết bị '{code}' đã tồn tại. Vui lòng chọn mã khác.");

            var device = new FaceIdDevice
            {
                Id = $"dev-{Guid.NewGuid().ToString("N")[..7]}",
                BranchId = string.IsNullOrWhiteSpace(req.BranchId) ? _user.CurrentBranchId : req.BranchId,
                DeviceName = name,
                VendorType = string.IsNullOrWhiteSpace(req.VendorType) ? "ZKTeco BioTime / ADMS" : Sanitize(req.VendorType),
                DeviceCode = code,
                ConnectionMode = string.IsNullOrWhiteSpace(req.ConnectionMode) ? "PullAndPush" : Sanitize(req.ConnectionMode),
                DeviceApiUrl = apiUrl,
                DeviceAuthToken = (req.DeviceAuthToken ?? "").Trim(),
                ApiKey = GenerateApiKey(),
                LocationNote = Sanitize(req.LocationNote),
                MinConfidencePercent = Math.Clamp(req.MinConfidencePercent, 50.0, 99.5),
                CooldownMinutes = Math.Clamp(req.CooldownMinutes, 1, 120),
                IsActive = true,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };

            _store.FaceIdDevices.Insert(0, device);
            RecordAudit("CREATE_FACE_DEVICE", "FaceIdDevice", device.Id, $"Thêm kết nối API thiết bị Face ID {device.DeviceName}", "None", $"{device.DeviceCode} ({device.VendorType})");
            _store.MarkChanged("faceIdDevices", "auditLogs");

            return ServiceResult<FaceIdDevice>.Ok(device, $"Đã thêm cấu hình thiết bị '{device.DeviceName}' (Mã: {device.DeviceCode}).");
        }
    }

    public ServiceResult<bool> UpdateDeviceApiConfig(UpdateFaceIdDeviceApiRequest req)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<bool>.Fail("Chỉ Quản lý hoặc Nhân viên được phép cập nhật thông số API thiết bị.");

        var apiUrl = (req.DeviceApiUrl ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(apiUrl))
        {
            if (_user.CurrentRole != UserRole.Manager)
                return ServiceResult<bool>.Fail("Chỉ Quản lý mới được cấu hình hoặc thay đổi URL API thiết bị Face ID.");
            if (!IsSafePublicHttpUrl(apiUrl, out var urlError))
                return ServiceResult<bool>.Fail(urlError);
        }

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == req.DeviceId);
            if (device is null) return ServiceResult<bool>.Fail("Không tìm thấy thiết bị Face ID.");

            var before = $"{device.ConnectionMode} | {device.DeviceApiUrl}";
            device.ConnectionMode = string.IsNullOrWhiteSpace(req.ConnectionMode) ? "PullAndPush" : Sanitize(req.ConnectionMode);
            device.DeviceApiUrl = apiUrl;
            device.DeviceAuthToken = (req.DeviceAuthToken ?? "").Trim();
            device.MinConfidencePercent = Math.Clamp(req.MinConfidencePercent, 50.0, 99.5);
            device.CooldownMinutes = Math.Clamp(req.CooldownMinutes, 1, 120);

            RecordAudit("UPDATE_FACE_DEVICE_API", "FaceIdDevice", device.Id, $"Cập nhật API thiết bị {device.DeviceCode}", before, $"{device.ConnectionMode} | {device.DeviceApiUrl}");
            _store.MarkChanged("faceIdDevices", "auditLogs");
            return ServiceResult<bool>.Ok(true, $"Đã lưu cấu hình API cho thiết bị '{device.DeviceName}'.");
        }
    }

    public ServiceResult<bool> ToggleDeviceStatus(string deviceId)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<bool>.Fail("Không đủ quyền thay đổi trạng thái thiết bị.");

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == deviceId);
            if (device is null) return ServiceResult<bool>.Fail("Không tìm thấy thiết bị Face ID.");

            var before = device.IsActive ? "Hoạt động" : "Tạm ngưng";
            device.IsActive = !device.IsActive;
            var after = device.IsActive ? "Hoạt động" : "Tạm ngưng";

            RecordAudit("TOGGLE_FACE_DEVICE", "FaceIdDevice", device.Id, $"Đổi trạng thái thiết bị {device.DeviceCode}", before, after);
            _store.MarkChanged("faceIdDevices", "auditLogs");
            return ServiceResult<bool>.Ok(true, $"Thiết bị '{device.DeviceName}' đã chuyển sang trạng thái: {after}.");
        }
    }

    public ServiceResult<string> RegenerateDeviceApiKey(string deviceId)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
            return ServiceResult<string>.Fail("Chỉ Quản lý mới được cấp lại khóa bí mật (X-Device-Key) cho thiết bị.");

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == deviceId);
            if (device is null) return ServiceResult<string>.Fail("Không tìm thấy thiết bị Face ID.");

            device.ApiKey = GenerateApiKey();
            RecordAudit("REGENERATE_FACE_API_KEY", "FaceIdDevice", device.Id, $"Cấp lại X-Device-Key cho thiết bị {device.DeviceCode}", "OldKey", "NewKeyIssued");
            _store.MarkChanged("faceIdDevices", "auditLogs");
            return ServiceResult<string>.Ok(device.ApiKey, $"Đã cấp lại X-Device-Key mới cho '{device.DeviceName}'.");
        }
    }

    public ServiceResult<bool> DeleteDevice(string deviceId)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
            return ServiceResult<bool>.Fail("Chỉ Quản lý mới được xóa cấu hình thiết bị Face ID.");

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == deviceId);
            if (device is null) return ServiceResult<bool>.Fail("Không tìm thấy thiết bị.");

            _store.FaceIdDevices.Remove(device);
            RecordAudit("DELETE_FACE_DEVICE", "FaceIdDevice", device.Id, $"Xóa thiết bị {device.DeviceName}", device.DeviceCode, "Deleted");
            _store.MarkDeleted("faceIdDevices", device.Id);
            _store.MarkChanged("auditLogs");
            return ServiceResult<bool>.Ok(true, $"Đã xóa thiết bị '{device.DeviceName}'.");
        }
    }

    public ServiceResult<bool> RecordDeviceHeartbeat(string deviceCode, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(deviceCode) || string.IsNullOrWhiteSpace(apiKey))
            return ServiceResult<bool>.Fail("Thiếu mã thiết bị hoặc khóa xác thực X-Device-Key.");

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.DeviceCode.Equals(deviceCode.Trim(), StringComparison.OrdinalIgnoreCase));
            if (device is null || !ConstantTimeEquals(device.ApiKey, apiKey.Trim()))
                return ServiceResult<bool>.Fail("Thiết bị không hợp lệ hoặc sai API Key.");

            device.LastHeartbeatUtc = DateTimeOffset.UtcNow;
            _store.MarkChanged("faceIdDevices");
            return ServiceResult<bool>.Ok(true, $"Heartbeat OK từ {device.DeviceName}.");
        }
    }

    public ServiceResult<MemberFaceProfile> EnrollMemberFace(EnrollMemberFaceRequest req)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<MemberFaceProfile>.Fail("Chỉ Quản lý hoặc Nhân viên lễ tân được liên kết mã Face ID trên thiết bị cho học viên.");

        if (!req.ConsentSigned)
            return ServiceResult<MemberFaceProfile>.Fail("Cần xác nhận học viên đồng ý liên kết mã điểm danh Face ID từ thiết bị.");

        var externalId = Sanitize(req.ExternalFaceUserId).ToUpperInvariant().Replace(" ", "");
        if (string.IsNullOrWhiteSpace(externalId))
            return ServiceResult<MemberFaceProfile>.Fail("Vui lòng nhập Mã người dùng đã đăng ký trên thiết bị Face ID (VD: 1001, PIN-01, FACE-001).");

        lock (_store.SyncLock)
        {
            var member = _store.Members.FirstOrDefault(m => m.Id == req.MemberId);
            if (member is null)
                return ServiceResult<MemberFaceProfile>.Fail("Không tìm thấy hồ sơ học viên.");

            var conflict = _store.MemberFaceProfiles.FirstOrDefault(p =>
                p.ExternalFaceUserId.Equals(externalId, StringComparison.OrdinalIgnoreCase) &&
                p.MemberId != member.Id);
            if (conflict is not null)
                return ServiceResult<MemberFaceProfile>.Fail($"Mã thiết bị '{externalId}' đã được ánh xạ cho học viên '{conflict.MemberName}'.");

            var existing = _store.MemberFaceProfiles.FirstOrDefault(p => p.MemberId == member.Id);
            if (existing is null)
            {
                existing = new MemberFaceProfile
                {
                    Id = $"fp-{member.Id}",
                    BranchId = member.BranchId,
                    MemberId = member.Id,
                    MemberName = member.FullName,
                    ExternalFaceUserId = externalId,
                    DeviceSyncNote = Sanitize(req.DeviceSyncNote),
                    ConsentSigned = req.ConsentSigned,
                    IsActive = true,
                    EnrolledBy = _user.CurrentActorName,
                    EnrolledAtUtc = DateTimeOffset.UtcNow
                };
                _store.MemberFaceProfiles.Insert(0, existing);
            }
            else
            {
                existing.MemberName = member.FullName;
                existing.ExternalFaceUserId = externalId;
                existing.DeviceSyncNote = Sanitize(req.DeviceSyncNote);
                existing.ConsentSigned = req.ConsentSigned;
                existing.IsActive = true;
                existing.EnrolledBy = _user.CurrentActorName;
                existing.EnrolledAtUtc = DateTimeOffset.UtcNow;
            }

            RecordAudit("MAP_DEVICE_FACE_ID", "MemberFaceProfile", existing.Id, $"Ánh xạ mã Face ID thiết bị cho {member.FullName}", "None", externalId);
            _store.MarkChanged("faceIdProfiles", "auditLogs");
            return ServiceResult<MemberFaceProfile>.Ok(existing, $"Đã ánh xạ mã '{externalId}' trên thiết bị Face ID với học viên {member.FullName}.");
        }
    }

    public ServiceResult<bool> RemoveMemberFace(string memberId)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<bool>.Fail("Chỉ Quản lý hoặc Nhân viên lễ tân được gỡ liên kết mã Face ID.");

        lock (_store.SyncLock)
        {
            var existing = _store.MemberFaceProfiles.FirstOrDefault(p => p.MemberId == memberId);
            if (existing is null)
                return ServiceResult<bool>.Fail("Học viên chưa có mã ánh xạ Face ID.");

            _store.MemberFaceProfiles.Remove(existing);
            RecordAudit("REMOVE_FACE_PROFILE", "MemberFaceProfile", existing.Id, $"Xóa ánh xạ Face ID của {existing.MemberName}", existing.ExternalFaceUserId, "Removed");
            _store.MarkDeleted("faceIdProfiles", existing.Id);
            _store.MarkChanged("auditLogs");
            return ServiceResult<bool>.Ok(true, $"Đã gỡ liên kết mã Face ID của {existing.MemberName}.");
        }
    }

    public async Task<ServiceResult<string>> TestDeviceApiConnectionAsync(string deviceId, CancellationToken ct = default)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole == UserRole.Member)
            return ServiceResult<string>.Fail("Không đủ quyền kiểm tra kết nối thiết bị.");

        string apiUrl;
        string authToken;
        string deviceName;
        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == deviceId);
            if (device is null) return ServiceResult<string>.Fail("Không tìm thấy thiết bị.");
            if (string.IsNullOrWhiteSpace(device.DeviceApiUrl))
                return ServiceResult<string>.Fail($"Thiết bị '{device.DeviceName}' chưa cấu hình URL API (chỉ đang mở cổng nhận Webhook đẩy về). Hãy điền URL API ở tab Cấu hình nếu muốn Web chủ động gọi sang thiết bị.");

            apiUrl = device.DeviceApiUrl;
            authToken = device.DeviceAuthToken;
            deviceName = device.DeviceName;
        }

        if (!IsSafePublicHttpUrl(apiUrl, out var urlErr))
            return ServiceResult<string>.Fail(urlErr);

        try
        {
            using var http = BuildDeviceHttpClient(authToken);
            using var resp = await http.GetAsync(apiUrl, ct);
            if (!resp.IsSuccessStatusCode)
                return ServiceResult<string>.Fail($"Kết nối tới API thiết bị '{deviceName}' trả về mã lỗi HTTP {(int)resp.StatusCode}.");

            lock (_store.SyncLock)
            {
                var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == deviceId);
                if (device is not null)
                {
                    device.LastHeartbeatUtc = DateTimeOffset.UtcNow;
                    _store.MarkChanged("faceIdDevices");
                }
            }

            return ServiceResult<string>.Ok("OK", $"Kết nối thành công tới API thiết bị '{deviceName}' (HTTP {(int)resp.StatusCode}).");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FaceID] Lỗi kiểm tra kết nối '{deviceName}': {ex.Message}");
            return ServiceResult<string>.Fail($"Không thể kết nối tới API thiết bị '{deviceName}'. Vui lòng kiểm tra lại địa chỉ URL hoặc trạng thái mạng của thiết bị.");
        }
    }

    public async Task<ServiceResult<int>> PullAttendanceFromDeviceApiAsync(string deviceId, CancellationToken ct = default)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole == UserRole.Member)
            return ServiceResult<int>.Fail("Chỉ Quản lý, Lễ tân hoặc Giảng viên được phép đồng bộ dữ liệu từ API thiết bị.");

        string apiUrl;
        string authToken;
        string deviceName;
        DateTimeOffset? lastSync;
        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == deviceId);
            if (device is null) return ServiceResult<int>.Fail("Không tìm thấy thiết bị Face ID.");
            if (!device.IsActive) return ServiceResult<int>.Fail($"Thiết bị '{device.DeviceName}' đang tạm ngưng.");
            if (string.IsNullOrWhiteSpace(device.DeviceApiUrl))
                return ServiceResult<int>.Fail($"Thiết bị '{device.DeviceName}' chưa điền URL API thiết bị để lấy dữ liệu. Vui lòng nhập URL API ở tab Thiết bị & API hoặc dùng chế độ thiết bị đẩy Webhook về.");

            apiUrl = device.DeviceApiUrl;
            authToken = device.DeviceAuthToken;
            deviceName = device.DeviceName;
            lastSync = device.LastSyncedAtUtc;
        }

        if (!IsSafePublicHttpUrl(apiUrl, out var urlErr))
            return ServiceResult<int>.Fail(urlErr);

        string rawJson;
        try
        {
            var separator = apiUrl.Contains('?') ? "&" : "?";
            var requestUrl = lastSync.HasValue
                ? $"{apiUrl}{separator}since={Uri.EscapeDataString(lastSync.Value.ToString("O"))}"
                : apiUrl;

            using var http = BuildDeviceHttpClient(authToken);
            using var resp = await http.GetAsync(requestUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode)
                return ServiceResult<int>.Fail($"API thiết bị '{deviceName}' trả về HTTP {(int)resp.StatusCode}.");

            if (resp.Content.Headers.ContentLength > 2 * 1024 * 1024)
                return ServiceResult<int>.Fail($"Phản hồi từ API thiết bị '{deviceName}' vượt quá giới hạn 2 MB.");

            rawJson = await resp.Content.ReadAsStringAsync(ct);
            if (rawJson.Length > 2 * 1024 * 1024)
                return ServiceResult<int>.Fail($"Phản hồi từ API thiết bị '{deviceName}' vượt quá giới hạn 2 MB.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FaceID] Lỗi đồng bộ API '{deviceName}': {ex.Message}");
            return ServiceResult<int>.Fail($"Không thể đồng bộ dữ liệu từ API thiết bị '{deviceName}'. Vui lòng kiểm tra kết nối mạng thiết bị.");
        }

        var parsedEvents = ParseDeviceJsonEvents(rawJson);
        var checkedInCount = 0;

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == deviceId);
            if (device is null) return ServiceResult<int>.Fail("Không tìm thấy thiết bị.");

            device.LastHeartbeatUtc = DateTimeOffset.UtcNow;
            device.LastSyncedAtUtc = DateTimeOffset.UtcNow;

            foreach (var ev in parsedEvents)
            {
                var res = ProcessEventOnDeviceLocked(device, ev.ExternalFaceUserId, ev.ConfidencePercent, ev.CapturedAtUtc, "DevicePullApi");
                if (res.Data?.ResultStatus == "CheckedIn")
                    checkedInCount++;
            }

            _store.MarkChanged("faceIdDevices");
        }

        return ServiceResult<int>.Ok(
            checkedInCount,
            $"Đã đọc {parsedEvents.Count} bản tin từ API thiết bị '{deviceName}', tự động điểm danh thành công {checkedInCount} lượt học viên.");
    }

    public ServiceResult<FaceIdCheckInResultDto> SimulateDeviceApiEvent(
        string deviceId,
        string externalFaceUserId,
        double confidencePercent = 96.5)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole == UserRole.Member)
            return ServiceResult<FaceIdCheckInResultDto>.Fail("Chỉ Quản lý, Nhân viên lễ tân hoặc Giảng viên được kiểm thử bản tin API thiết bị.");

        var cleanExtId = (externalFaceUserId ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanExtId))
            return ServiceResult<FaceIdCheckInResultDto>.Fail("Vui lòng chọn hoặc nhập Mã người dùng từ thiết bị để kiểm thử.");

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d => d.Id == deviceId)
                ?? _store.FaceIdDevices.FirstOrDefault(d => d.IsActive);
            if (device is null)
                return ServiceResult<FaceIdCheckInResultDto>.Fail("Chưa có thiết bị Face ID nào đang hoạt động. Vui lòng tạo thiết bị ở tab Thiết bị & API.");

            return ProcessEventOnDeviceLocked(device, cleanExtId, confidencePercent, _user.SimulatedNow, "ApiSimulation");
        }
    }

    public ServiceResult<FaceIdCheckInResultDto> ProcessDeviceWebhookCheckIn(
        FaceIdCheckInWebhookRequest req,
        string? headerApiKey)
    {
        var apiKey = !string.IsNullOrWhiteSpace(headerApiKey) ? headerApiKey.Trim() : (req.DeviceApiKey ?? "").Trim();
        if (string.IsNullOrWhiteSpace(req.DeviceCode) || string.IsNullOrWhiteSpace(apiKey))
            return ServiceResult<FaceIdCheckInResultDto>.Fail("Thiếu DeviceCode hoặc header xác thực X-Device-Key.");

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d =>
                d.DeviceCode.Equals(req.DeviceCode.Trim(), StringComparison.OrdinalIgnoreCase));

            if (device is null || !ConstantTimeEquals(device.ApiKey, apiKey))
                return ServiceResult<FaceIdCheckInResultDto>.Fail("UNAUTHORIZED: Sai mã thiết bị hoặc X-Device-Key không khớp.");

            device.LastHeartbeatUtc = DateTimeOffset.UtcNow;
            device.LastSyncedAtUtc = DateTimeOffset.UtcNow;
            _store.MarkChanged("faceIdDevices");

            if (!device.IsActive)
                return ServiceResult<FaceIdCheckInResultDto>.Fail($"Thiết bị '{device.DeviceName}' đang bị tạm ngưng.");

            return ProcessEventOnDeviceLocked(device, req.ExternalFaceUserId, req.ConfidencePercent, req.CapturedAtUtc, "DeviceWebhook");
        }
    }

    public ServiceResult<IReadOnlyList<FaceIdCheckInResultDto>> ProcessDeviceBatchWebhookCheckIn(
        FaceIdBatchWebhookRequest req,
        string? headerApiKey)
    {
        var apiKey = !string.IsNullOrWhiteSpace(headerApiKey) ? headerApiKey.Trim() : (req.DeviceApiKey ?? "").Trim();
        if (string.IsNullOrWhiteSpace(req.DeviceCode) || string.IsNullOrWhiteSpace(apiKey))
            return ServiceResult<IReadOnlyList<FaceIdCheckInResultDto>>.Fail("Thiếu DeviceCode hoặc header xác thực X-Device-Key.");

        lock (_store.SyncLock)
        {
            var device = _store.FaceIdDevices.FirstOrDefault(d =>
                d.DeviceCode.Equals(req.DeviceCode.Trim(), StringComparison.OrdinalIgnoreCase));

            if (device is null || !ConstantTimeEquals(device.ApiKey, apiKey))
                return ServiceResult<IReadOnlyList<FaceIdCheckInResultDto>>.Fail("UNAUTHORIZED: Sai mã thiết bị hoặc X-Device-Key không khớp.");

            device.LastHeartbeatUtc = DateTimeOffset.UtcNow;
            device.LastSyncedAtUtc = DateTimeOffset.UtcNow;
            _store.MarkChanged("faceIdDevices");

            if (!device.IsActive)
                return ServiceResult<IReadOnlyList<FaceIdCheckInResultDto>>.Fail($"Thiết bị '{device.DeviceName}' đang bị tạm ngưng.");

            var results = new List<FaceIdCheckInResultDto>();
            foreach (var ev in req.Events ?? Enumerable.Empty<FaceIdCheckInEventItem>())
            {
                var r = ProcessEventOnDeviceLocked(device, ev.ExternalFaceUserId, ev.ConfidencePercent, ev.CapturedAtUtc, "DeviceWebhook");
                if (r.Data is not null) results.Add(r.Data);
            }

            var okCount = results.Count(x => x.ResultStatus == "CheckedIn");
            return ServiceResult<IReadOnlyList<FaceIdCheckInResultDto>>.Ok(
                results,
                $"Đã xử lý {results.Count} bản tin từ thiết bị '{device.DeviceName}' (Điểm danh thành công {okCount} lượt).");
        }
    }

    private ServiceResult<FaceIdCheckInResultDto> ProcessEventOnDeviceLocked(
        FaceIdDevice device,
        string? rawExternalId,
        double confidencePercent,
        DateTimeOffset? capturedAtUtc,
        string source)
    {
        var extId = (rawExternalId ?? "").Trim();
        var profile = _store.MemberFaceProfiles.FirstOrDefault(p =>
            p.IsActive && p.ExternalFaceUserId.Equals(extId, StringComparison.OrdinalIgnoreCase));

        var member = profile is not null
            ? _store.Members.FirstOrDefault(m => m.Id == profile.MemberId)
            : _store.Members.FirstOrDefault(m => m.Id.Equals(extId, StringComparison.OrdinalIgnoreCase));

        var nowVn = (capturedAtUtc ?? DateTimeOffset.UtcNow).ToOffset(VietnamOffset);

        if (member is null)
        {
            var unrecLog = new FaceIdCheckInLog
            {
                BranchId = device.BranchId,
                DeviceId = device.Id,
                DeviceName = device.DeviceName,
                MemberId = null,
                MemberName = "Chưa ánh xạ học viên",
                ExternalFaceUserId = extId,
                SessionTitle = "—",
                ConfidencePercent = Math.Round(confidencePercent, 1),
                Source = source,
                ResultStatus = "Unrecognized",
                ResultMessage = $"Thiết bị gửi mã '{extId}' nhưng chưa được ánh xạ với học viên nào trên SORA.",
                CheckedInAtUtc = nowVn.ToUniversalTime()
            };
            _store.FaceIdCheckInLogs.Insert(0, unrecLog);
            _store.MarkChanged("faceIdLogs");
            return ServiceResult<FaceIdCheckInResultDto>.Ok(ToDto(unrecLog), unrecLog.ResultMessage);
        }

        return ExecuteCheckInInternal(device, member, extId, confidencePercent, source, nowVn);
    }

    private ServiceResult<FaceIdCheckInResultDto> ExecuteCheckInInternal(
        FaceIdDevice device,
        Member member,
        string externalFaceUserId,
        double confidencePercent,
        string source,
        DateTimeOffset nowVn)
    {
        var confidence = Math.Round(Math.Clamp(confidencePercent, 0, 100), 1);
        var nowUtc = nowVn.ToUniversalTime();

        if (confidence < device.MinConfidencePercent)
        {
            var lowLog = new FaceIdCheckInLog
            {
                BranchId = device.BranchId,
                DeviceId = device.Id,
                DeviceName = device.DeviceName,
                MemberId = member.Id,
                MemberName = member.FullName,
                ExternalFaceUserId = externalFaceUserId,
                SessionTitle = "—",
                ConfidencePercent = confidence,
                Source = source,
                ResultStatus = "LowConfidence",
                ResultMessage = $"Độ khớp từ thiết bị ({confidence:F1}%) thấp hơn ngưỡng yêu cầu ({device.MinConfidencePercent:F1}%).",
                CheckedInAtUtc = nowUtc
            };
            _store.FaceIdCheckInLogs.Insert(0, lowLog);
            _store.MarkChanged("faceIdLogs");
            return ServiceResult<FaceIdCheckInResultDto>.Ok(ToDto(lowLog), lowLog.ResultMessage);
        }

        var recentSuccess = _store.FaceIdCheckInLogs.FirstOrDefault(l =>
            l.MemberId == member.Id &&
            l.ResultStatus == "CheckedIn" &&
            (nowUtc - l.CheckedInAtUtc).TotalMinutes >= 0 &&
            (nowUtc - l.CheckedInAtUtc).TotalMinutes < device.CooldownMinutes);

        if (recentSuccess is not null)
        {
            var dupLog = new FaceIdCheckInLog
            {
                BranchId = device.BranchId,
                DeviceId = device.Id,
                DeviceName = device.DeviceName,
                MemberId = member.Id,
                MemberName = member.FullName,
                ExternalFaceUserId = externalFaceUserId,
                SessionId = recentSuccess.SessionId,
                SessionTitle = recentSuccess.SessionTitle,
                BookingId = recentSuccess.BookingId,
                ConfidencePercent = confidence,
                Source = source,
                ResultStatus = "DuplicateCooldown",
                ResultMessage = $"{member.FullName} vừa được thiết bị điểm danh lớp '{recentSuccess.SessionTitle}' cách đây chưa đến {device.CooldownMinutes} phút.",
                CheckedInAtUtc = nowUtc
            };
            _store.FaceIdCheckInLogs.Insert(0, dupLog);
            _store.MarkChanged("faceIdLogs");
            return ServiceResult<FaceIdCheckInResultDto>.Ok(ToDto(dupLog), dupLog.ResultMessage);
        }

        var todayVn = DateOnly.FromDateTime(nowVn.DateTime);
        var confirmedBookings = _store.Bookings
            .Where(b => b.MemberId == member.Id && b.Status == BookingStatus.Confirmed)
            .Select(b => (Booking: b, Session: _store.Sessions.FirstOrDefault(s => s.Id == b.SessionId && !s.IsCancelled)))
            .Where(x => x.Session is not null)
            .Select(x => (x.Booking, Session: x.Session!))
            .ToList();

        var match = confirmedBookings
            .Where(x =>
            {
                var startVn = x.Session.StartTime.ToOffset(VietnamOffset);
                var endVn = startVn.AddMinutes(x.Session.DurationMinutes + 30);
                return nowVn >= startVn.AddMinutes(-90) && nowVn <= endVn;
            })
            .OrderBy(x => Math.Abs((x.Session.StartTime.ToOffset(VietnamOffset) - nowVn).TotalMinutes))
            .FirstOrDefault();

        if (match.Booking is null)
        {
            match = confirmedBookings
                .Where(x => DateOnly.FromDateTime(x.Session.StartTime.ToOffset(VietnamOffset).DateTime) == todayVn)
                .OrderBy(x => Math.Abs((x.Session.StartTime.ToOffset(VietnamOffset) - nowVn).TotalMinutes))
                .FirstOrDefault();
        }

        if (match.Booking is null)
        {
            var noBookingLog = new FaceIdCheckInLog
            {
                BranchId = device.BranchId,
                DeviceId = device.Id,
                DeviceName = device.DeviceName,
                MemberId = member.Id,
                MemberName = member.FullName,
                ExternalFaceUserId = externalFaceUserId,
                SessionTitle = "Không có lịch đặt hôm nay",
                ConfidencePercent = confidence,
                Source = source,
                ResultStatus = "NoUpcomingBooking",
                ResultMessage = $"Thiết bị xác thực {member.FullName} ({confidence:F1}%), nhưng học viên không có lớp đặt (Confirmed) nào hôm nay.",
                CheckedInAtUtc = nowUtc
            };
            _store.FaceIdCheckInLogs.Insert(0, noBookingLog);
            _store.MarkChanged("faceIdLogs");
            return ServiceResult<FaceIdCheckInResultDto>.Ok(ToDto(noBookingLog), noBookingLog.ResultMessage);
        }

        match.Booking.Status = BookingStatus.Attended;
        match.Booking.CheckedInAtUtc = nowUtc;

        var room = _store.Rooms.FirstOrDefault(r => r.Id == match.Session.RoomId);
        var ins = _store.Instructors.FirstOrDefault(i => i.Id == match.Session.InstructorId);
        var sessionStartVn = match.Session.StartTime.ToOffset(VietnamOffset);

        _store.NotificationLogs.Insert(0, new NotificationLog
        {
            BranchId = match.Session.BranchId,
            EventType = NotificationEventType.ClassRatingInvite,
            Channel = NotificationChannel.InAppPush,
            RecipientName = member.FullName,
            RecipientContact = member.Phone,
            Content = $"Điểm danh Face ID thành công qua thiết bị {device.DeviceName}! Chào mừng {member.FullName} đến lớp '{match.Session.TitleVi}' ({sessionStartVn:HH:mm}) tại {room?.Name ?? "Studio"} cùng {ins?.FullName ?? "Giảng viên"}.",
            DeliveryStatus = "Delivered",
            CostVnd = 0,
            SentAtUtc = nowUtc
        });

        var okLog = new FaceIdCheckInLog
        {
            BranchId = device.BranchId,
            DeviceId = device.Id,
            DeviceName = device.DeviceName,
            MemberId = member.Id,
            MemberName = member.FullName,
            ExternalFaceUserId = externalFaceUserId,
            SessionId = match.Session.Id,
            SessionTitle = $"{match.Session.TitleVi} ({sessionStartVn:HH:mm})",
            BookingId = match.Booking.Id,
            ConfidencePercent = confidence,
            Source = source,
            ResultStatus = "CheckedIn",
            ResultMessage = $"Đã điểm danh Có mặt cho {member.FullName} vào lớp '{match.Session.TitleVi}' lúc {sessionStartVn:HH:mm} qua API thiết bị ({confidence:F1}%).",
            CheckedInAtUtc = nowUtc
        };
        _store.FaceIdCheckInLogs.Insert(0, okLog);

        RecordAudit(
            "FACE_ID_API_CHECKIN",
            "Booking",
            match.Booking.Id,
            $"Điểm danh qua API thiết bị {device.DeviceName} ({source})",
            "Confirmed",
            $"Attended ({confidence:F1}%)");

        _store.MarkChanged("faceIdLogs", "bookings", "notificationLogs", "auditLogs");
        return ServiceResult<FaceIdCheckInResultDto>.Ok(ToDto(okLog), okLog.ResultMessage);
    }

    private static HttpClient BuildDeviceHttpClient(string? authToken)
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (!string.IsNullOrWhiteSpace(authToken))
        {
            var clean = authToken.Trim();
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", clean);
            http.DefaultRequestHeaders.TryAddWithoutValidation("X-API-Key", clean);
        }
        return http;
    }

    /// <summary>
    /// Hỗ trợ đọc JSON đa định dạng từ các dòng máy phổ biến (ZKTeco BioTime `data`, Hikvision ISAPI `AcsEvent.InfoList`, Hanet `records`/`events`, hoặc mảng JSON chuẩn).
    /// </summary>
    private static List<FaceIdCheckInEventItem> ParseDeviceJsonEvents(string rawJson)
    {
        var list = new List<FaceIdCheckInEventItem>();
        if (string.IsNullOrWhiteSpace(rawJson)) return list;

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            JsonElement arrayEl = default;
            var hasArray = false;

            if (root.ValueKind == JsonValueKind.Array)
            {
                arrayEl = root;
                hasArray = true;
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (var propName in new[] { "events", "records", "data", "results", "items" })
                {
                    if (TryGetPropertyIgnoreCase(root, propName, out var candidate) && candidate.ValueKind == JsonValueKind.Array)
                    {
                        arrayEl = candidate;
                        hasArray = true;
                        break;
                    }
                }

                // Hikvision MinMoe ISAPI: { "AcsEvent": { "InfoList": [ ... ] } }
                if (!hasArray && TryGetPropertyIgnoreCase(root, "AcsEvent", out var acs)
                    && acs.ValueKind == JsonValueKind.Object
                    && TryGetPropertyIgnoreCase(acs, "InfoList", out var infoList)
                    && infoList.ValueKind == JsonValueKind.Array)
                {
                    arrayEl = infoList;
                    hasArray = true;
                }

                // Trường hợp API trả về 1 object sự kiện đơn lẻ
                if (!hasArray)
                {
                    var single = ExtractSingleEvent(root);
                    if (single is not null) list.Add(single);
                    return list;
                }
            }

            if (hasArray)
            {
                foreach (var item in arrayEl.EnumerateArray())
                {
                    var ev = ExtractSingleEvent(item);
                    if (ev is not null) list.Add(ev);
                }
            }
        }
        catch
        {
            // Bỏ qua nếu response không phải JSON hợp lệ
        }

        return list;
    }

    private static FaceIdCheckInEventItem? ExtractSingleEvent(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;

        string? userId = null;
        foreach (var key in new[] { "externalFaceUserId", "userId", "user_id", "emp_code", "employeeNoString", "personId", "pin" })
        {
            if (TryGetPropertyIgnoreCase(el, key, out var val))
            {
                userId = val.ValueKind == JsonValueKind.Number ? val.GetRawText() : val.GetString();
                if (!string.IsNullOrWhiteSpace(userId)) break;
            }
        }

        if (string.IsNullOrWhiteSpace(userId)) return null;

        double confidence = 95.0;
        foreach (var key in new[] { "confidencePercent", "confidence", "similarity", "score" })
        {
            if (TryGetPropertyIgnoreCase(el, key, out var val))
            {
                if (val.ValueKind == JsonValueKind.Number && val.TryGetDouble(out var d))
                {
                    confidence = d <= 1.0 ? d * 100.0 : d;
                    break;
                }
                if (val.ValueKind == JsonValueKind.String && double.TryParse(val.GetString(), out var ds))
                {
                    confidence = ds <= 1.0 ? ds * 100.0 : ds;
                    break;
                }
            }
        }

        DateTimeOffset? capturedAt = null;
        foreach (var key in new[] { "capturedAtUtc", "punch_time", "time", "timestamp", "dateTime" })
        {
            if (TryGetPropertyIgnoreCase(el, key, out var val) && val.ValueKind == JsonValueKind.String)
            {
                if (DateTimeOffset.TryParse(val.GetString(), out var dto))
                {
                    capturedAt = dto;
                    break;
                }
            }
        }

        return new FaceIdCheckInEventItem
        {
            ExternalFaceUserId = userId.Trim(),
            ConfidencePercent = confidence,
            CapturedAtUtc = capturedAt
        };
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private void RecordAudit(string action, string entityType, string entityId, string reason, string before, string after)
    {
        _store.AppendAuditLog(new AuditLogEntry
        {
            BranchId = _user.IsAuthenticated ? _user.CurrentBranchId : "br-hcm-01",
            ActorName = _user.IsAuthenticated ? _user.CurrentActorName : "FaceID-DeviceAPI",
            ActorRole = _user.IsAuthenticated ? _user.CurrentRole : UserRole.Staff,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Reason = Sanitize(reason),
            BeforeValue = before,
            AfterValue = after,
            TimestampUtc = DateTimeOffset.UtcNow
        });
    }

    private static FaceIdCheckInResultDto ToDto(FaceIdCheckInLog log) => new(
        log.Id,
        log.ResultStatus,
        log.ResultMessage,
        log.MemberId,
        log.MemberName,
        log.SessionId,
        log.SessionTitle,
        log.BookingId,
        log.ConfidencePercent,
        log.CheckedInAtUtc);

    /// <summary>
    /// Chống SSRF (SEC-001): chỉ cho phép URL công khai hợp lệ, chặn toàn bộ IP loopback/private/metadata.
    /// </summary>
    private static bool IsSafePublicHttpUrl(string url, out string error)
    {
        error = "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "URL API thiết bị phải bắt đầu bằng http:// hoặc https://.";
            return false;
        }

        var host = uri.Host;
        if (string.IsNullOrWhiteSpace(host)
            || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
        {
            error = "Bảo mật (SSRF): Không được trỏ URL API thiết bị về địa chỉ nội bộ (localhost / .local / .internal). Nếu máy chấm công nằm trong mạng LAN tiệm, vui lòng dùng chế độ Push Webhook.";
            return false;
        }

        try
        {
            IPAddress[] addresses = IPAddress.TryParse(host, out var parsedIp)
                ? new[] { parsedIp }
                : Dns.GetHostAddresses(host);

            if (addresses.Length == 0)
            {
                error = "Không thể phân giải địa chỉ máy chủ của URL API thiết bị.";
                return false;
            }

            foreach (var ip in addresses)
            {
                if (IsPrivateOrReservedIp(ip))
                {
                    error = "Bảo mật (SSRF): Địa chỉ IP thuộc mạng nội bộ hoặc vùng dành riêng không được phép gọi từ máy chủ. Với máy chấm công nội bộ LAN, vui lòng dùng chế độ thiết bị đẩy Webhook về Web.";
                    return false;
                }
            }
        }
        catch
        {
            error = "Không thể xác minh địa chỉ máy chủ của URL API thiết bị.";
            return false;
        }

        return true;
    }

    private static bool IsPrivateOrReservedIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip) || IPAddress.Any.Equals(ip) || IPAddress.IPv6Any.Equals(ip))
            return true;

        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork && bytes.Length == 4)
        {
            return bytes[0] == 0
                || bytes[0] == 10
                || bytes[0] == 127
                || (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
                || (bytes[0] == 169 && bytes[1] == 254)
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168);
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6 && bytes.Length == 16)
        {
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (bytes[0] & 0xFE) == 0xFC;
        }

        return false;
    }

    private static string GenerateApiKey()
        => "sora_face_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    private static bool ConstantTimeEquals(string a, string b)
    {
        var bytesA = Encoding.UTF8.GetBytes(a);
        var bytesB = Encoding.UTF8.GetBytes(b);
        return bytesA.Length == bytesB.Length && CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }

    private static string Sanitize(string? input)
        => string.IsNullOrWhiteSpace(input) ? "" : input.Trim().Replace("<", "").Replace(">", "");
}
