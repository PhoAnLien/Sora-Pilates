using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.Security;

/// <summary>
/// Chuẩn hóa nhãn hiển thị tiếng Việt thân thiện cho người dùng và khách hàng trên toàn giao diện.
/// </summary>
public static class StudioDisplayText
{
    public static string GetNotificationEventNameVi(NotificationEventType eventType) => eventType switch
    {
        NotificationEventType.AccountCredentialsIssued => "Cấp tài khoản & Mật khẩu tạm",
        NotificationEventType.ClassReminder => "Nhắc lịch tập & Phòng tập",
        NotificationEventType.BookingConfirmation => "Xác nhận đặt lịch học",
        NotificationEventType.ClassCancelledOrChanged => "Thay đổi hoặc hủy lịch lớp",
        NotificationEventType.WaitlistSlotOffered => "Mở lại chỗ trống lớp học",
        NotificationEventType.PackageExpiringSoon => "Nhắc gói tập sắp hết hạn / hết buổi",
        NotificationEventType.PaymentReceipt => "Biên lai xác nhận học phí",
        NotificationEventType.BirthdayOrWinBack => "Chăm sóc sinh nhật & Mời tập lại",
        NotificationEventType.InternalInstructorAlert => "Thông báo điều phối giảng viên",
        NotificationEventType.ClassRatingInvite => "Mời đánh giá chất lượng buổi tập",
        NotificationEventType.LowRatingAlert => "Phản hồi cần chăm sóc học viên",
        _ => "Thông báo từ Sora Studio"
    };

    public static string GetNotificationChannelVi(NotificationChannel channel) => channel switch
    {
        NotificationChannel.InAppPush => "Thông báo trên ứng dụng",
        NotificationChannel.Email => "Email",
        _ => "Thông báo trên ứng dụng"
    };

    public static string GetDeliveryStatusVi(string? deliveryStatus)
    {
        if (string.IsNullOrWhiteSpace(deliveryStatus))
            return "Đã gửi";

        if (deliveryStatus.StartsWith("Queued", StringComparison.OrdinalIgnoreCase))
            return "Chờ gửi lúc 07:00 sáng (ngoài giờ nghỉ)";

        if (deliveryStatus.Equals("Delivered", StringComparison.OrdinalIgnoreCase))
            return "Đã gửi";

        return deliveryStatus;
    }

    public static string GetMemberStatusVi(MemberStatus status) => status switch
    {
        MemberStatus.Lead => "Khách quan tâm",
        MemberStatus.Trial => "Đang tập thử",
        MemberStatus.Active => "Đang hoạt động",
        MemberStatus.Expiring => "Sắp hết hạn",
        MemberStatus.Expired => "Đã hết hạn",
        MemberStatus.Frozen => "Đang bảo lưu",
        MemberStatus.Inactive => "Tạm ngưng",
        _ => "Đang hoạt động"
    };
}

