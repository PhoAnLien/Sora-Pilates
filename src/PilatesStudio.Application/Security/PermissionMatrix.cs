using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.Security;

/// <summary>
/// Ma trận quyền theo chức năng cho 4 vai trò: Quản lý, Nhân viên, HLV, Học viên (Spec v1.2 mục 2).
/// Kiểm tra quyền bắt buộc ở tầng Application, không chỉ ẩn trên giao diện.
/// </summary>
public static class PermissionMatrix
{
    public static AccessRight GetAccess(UserRole role, AppFeature feature)
    {
        return (role, feature) switch
        {
            // 1. Quản lý (Manager) – Toàn quyền vận hành studio (thay thế cả Admin & Kế toán cũ)
            (UserRole.Manager, AppFeature.RevenueReports) => AccessRight.Read,
            (UserRole.Manager, AppFeature.OperationalReports) => AccessRight.Read,
            (UserRole.Manager, AppFeature.AuditLog) => AccessRight.Read,
            (UserRole.Manager, AppFeature.ClassRating) => AccessRight.Read | AccessRight.Write, // Xem đầy đủ & ẩn nhận xét vi phạm
            (UserRole.Manager, AppFeature.ManualSessionAdjustment) => AccessRight.Read | AccessRight.Write,
            (UserRole.Manager, _) => AccessRight.Read | AccessRight.Write | AccessRight.Approve,

            // 2. Nhân viên (Staff) – Quầy lễ tân & tư vấn
            (UserRole.Staff, AppFeature.ClassAndInstructorSchedule) => AccessRight.Read | AccessRight.Write, // Xếp lịch 1-1/1-2 tuần & chỉnh ngày/xóa lớp 1-4
            (UserRole.Staff, AppFeature.BookingManagement) => AccessRight.Read | AccessRight.Write, // Đặt hộ, check-in
            (UserRole.Staff, AppFeature.MemberAccountCreation) => AccessRight.Read | AccessRight.Write, // Tạo tài khoản cho khách
            (UserRole.Staff, AppFeature.MemberProfile) => AccessRight.Read | AccessRight.Write,
            (UserRole.Staff, AppFeature.HealthNotes) => AccessRight.Read, // Chỉ xem cờ cảnh báo chung, không sửa
            (UserRole.Staff, AppFeature.PackageConfiguration) => AccessRight.Read | AccessRight.Write, // Chuyển giao & bảo lưu gói tập tại quầy
            (UserRole.Staff, AppFeature.SalesAndPayment) => AccessRight.Read | AccessRight.Write, // Đăng ký gói, thu tiền, chốt ca
            (UserRole.Staff, AppFeature.VoucherManagement) => AccessRight.None, // Không tạo/sửa voucher, chỉ nhập mã khi đăng ký
            (UserRole.Staff, AppFeature.ClassRating) => AccessRight.Read, // Xem tổng hợp & đánh giá thấp để gọi chăm sóc
            (UserRole.Staff, AppFeature.RefundAndSpecialDiscount) => AccessRight.Read, // Chỉ lập đề xuất hoàn tiền
            (UserRole.Staff, AppFeature.OperationalReports) => AccessRight.Read,
            (UserRole.Staff, AppFeature.NotificationsAndTemplates) => AccessRight.Read,
            (UserRole.Staff, AppFeature.NewsManagement) => AccessRight.Read | AccessRight.Write, // Đăng & sửa bài viết tin tức
            (UserRole.Staff, _) => AccessRight.None, // Không xem lương, không xem báo cáo doanh thu, không xem audit log

            // 3. HLV (Instructor)
            (UserRole.Instructor, AppFeature.ClassAndInstructorSchedule) => AccessRight.Read | AccessRight.OwnOnly,
            (UserRole.Instructor, AppFeature.BookingManagement) => AccessRight.Read | AccessRight.Write | AccessRight.OwnOnly, // Điểm danh lớp mình
            (UserRole.Instructor, AppFeature.MemberProfile) => AccessRight.Read | AccessRight.OwnOnly,
            (UserRole.Instructor, AppFeature.HealthNotes) => AccessRight.Read | AccessRight.Write | AccessRight.OwnOnly,
            (UserRole.Instructor, AppFeature.ClassRating) => AccessRight.Read | AccessRight.OwnOnly, // Xem nhận xét ẩn danh của mình
            (UserRole.Instructor, AppFeature.InstructorPayroll) => AccessRight.Read | AccessRight.OwnOnly,
            (UserRole.Instructor, AppFeature.OperationalReports) => AccessRight.Read | AccessRight.OwnOnly,
            (UserRole.Instructor, AppFeature.NewsManagement) => AccessRight.Read, // Đọc tin tức đã xuất bản
            (UserRole.Instructor, _) => AccessRight.None,

            // 4. Học viên (Member)
            (UserRole.Member, AppFeature.ClassAndInstructorSchedule) => AccessRight.Read,
            (UserRole.Member, AppFeature.BookingManagement) => AccessRight.Read | AccessRight.Write | AccessRight.OwnOnly,
            (UserRole.Member, AppFeature.MemberProfile) => AccessRight.Read | AccessRight.Write | AccessRight.OwnOnly,
            (UserRole.Member, AppFeature.HealthNotes) => AccessRight.Read | AccessRight.Write | AccessRight.OwnOnly,
            (UserRole.Member, AppFeature.PackageConfiguration) => AccessRight.Read,
            (UserRole.Member, AppFeature.SalesAndPayment) => AccessRight.Read | AccessRight.Write | AccessRight.OwnOnly,
            (UserRole.Member, AppFeature.ClassRating) => AccessRight.Read | AccessRight.Write | AccessRight.OwnOnly, // Gửi đánh giá lớp đã học
            (UserRole.Member, AppFeature.NotificationsAndTemplates) => AccessRight.Read | AccessRight.OwnOnly,
            (UserRole.Member, AppFeature.NewsManagement) => AccessRight.Read, // Đọc tin tức đã xuất bản
            (UserRole.Member, _) => AccessRight.None,

            _ => AccessRight.None
        };
    }

    public static bool CanRead(UserRole role, AppFeature feature)
        => (GetAccess(role, feature) & AccessRight.Read) == AccessRight.Read;

    public static bool CanWrite(UserRole role, AppFeature feature)
        => (GetAccess(role, feature) & AccessRight.Write) == AccessRight.Write;

    public static bool CanApprove(UserRole role, AppFeature feature)
        => (GetAccess(role, feature) & AccessRight.Approve) == AccessRight.Approve;

    public static bool IsOwnOnly(UserRole role, AppFeature feature)
        => (GetAccess(role, feature) & AccessRight.OwnOnly) == AccessRight.OwnOnly;

    public static void EnforceWrite(UserRole role, AppFeature feature, string actionLabel)
    {
        if (!CanWrite(role, feature))
            throw new SecurityAccessDeniedException($"Bảo mật: Vai trò '{GetRoleNameVi(role)}' không có quyền thực hiện '{actionLabel}'.");
    }

    public static void EnforceRead(UserRole role, AppFeature feature, string actionLabel)
    {
        if (!CanRead(role, feature))
            throw new SecurityAccessDeniedException($"Bảo mật: Vai trò '{GetRoleNameVi(role)}' không có quyền xem '{actionLabel}'.");
    }

    /// <summary>
    /// Kiểm tra quyền xem thông tin sức khỏe nhạy cảm (Spec v1.2 mục 2 & Câu 13: Chỉ Quản lý, HLV của lớp hoặc chính Học viên)
    /// </summary>
    public static bool CanViewFullHealthDetail(UserRole role, string currentMemberId, string targetMemberId, bool isInstructorOfMemberClass = true)
    {
        return role switch
        {
            UserRole.Manager => true,
            UserRole.Instructor => isInstructorOfMemberClass,
            UserRole.Member => currentMemberId == targetMemberId,
            _ => false // Nhân viên chỉ xem cờ cảnh báo chung
        };
    }

    public static string GetRoleNameVi(UserRole role) => role switch
    {
        UserRole.Manager => "Quản lý (Manager)",
        UserRole.Staff => "Nhân viên (Staff)",
        UserRole.Instructor => "HLV (Instructor)",
        UserRole.Member => "Học viên (Member)",
        _ => role.ToString()
    };
}
