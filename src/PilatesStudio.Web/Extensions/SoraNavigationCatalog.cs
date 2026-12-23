using System.Globalization;
using System.Text;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Web.Extensions;

public sealed record SoraFeatureLink(
    string Id,
    string Title,
    string Subtitle,
    string Href,
    string GroupKey,
    string GroupLabel,
    string Keywords,
    UserRole[] AllowedRoles);

/// <summary>
/// Danh mục chức năng thống nhất toàn hệ thống SORA Pilates:
/// - Tên gọi rành mạch, thân thiện với người vận hành (tránh các tên na ná gây nhầm lẫn).
/// - Dùng chung cho Thanh menu, Hộp tìm nhanh (Ctrl+K) và Bàn làm việc (/workspace).
/// </summary>
public static class SoraNavigationCatalog
{
    public const string GroupSchedule = "schedule-attendance";
    public const string GroupMembersPackages = "members-packages";
    public const string GroupStudioSystem = "studio-system";

    public static readonly IReadOnlyList<(string Key, string Label)> Groups = new[]
    {
        (GroupSchedule, "Lịch lớp & Điểm danh"),
        (GroupMembersPackages, "Khách hàng, Gói tập & Doanh thu"),
        (GroupStudioSystem, "Nhân sự, Tin tức & Hệ thống")
    };

    public static readonly IReadOnlyList<SoraFeatureLink> AllFeatures = new[]
    {
        // 1. LỊCH LỚP & ĐIỂM DANH
        new SoraFeatureLink(
            "schedule", "Lịch lớp & Điểm danh", "Xem lịch tuần, xếp học viên vào lớp và điểm danh buổi học",
            "booking/schedule", GroupSchedule, "Lịch lớp & Điểm danh",
            "lich tap tuan dat lop diem danh xep lich buoi hoc",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor, UserRole.Member }),

        new SoraFeatureLink(
            "create-class", "Tạo buổi học mới", "Mở lớp 1-1, 1-2, 1-4 theo ngày giờ, phòng tập và giảng viên",
            "booking/create", GroupSchedule, "Lịch lớp & Điểm danh",
            "mo lop moi tao buoi hoc xep lich",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "class-list", "Tìm kiếm buổi học", "Lọc toàn bộ buổi học theo khoảng ngày, Loại lớp, HLV và trạng thái",
            "booking/classes", GroupSchedule, "Lịch lớp & Điểm danh",
            "tra cuu tim kiem danh sach buoi hoc lop",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "face-id", "Máy điểm danh", "Kết nối máy chấm công khuôn mặt, xem lượt quét và gán mã cho khách",
            "face-id", GroupSchedule, "Lịch lớp & Điểm danh",
            "face id diem danh may cham cong api gan ma khuon mat",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor }),

        new SoraFeatureLink(
            "ratings", "Đánh giá từ học viên", "Đọc nhận xét sau buổi học và liên hệ chăm sóc phản hồi chưa hài lòng",
            "ratings", GroupSchedule, "Lịch lớp & Điểm danh",
            "danh gia phan hoi nhan xet sao cham soc",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor, UserRole.Member }),

        new SoraFeatureLink(
            "my-bookings", "Lịch tập & Gói của tôi", "Xem các buổi đã đặt, lịch sử đi tập và số buổi còn lại",
            "booking/my-bookings", GroupSchedule, "Lịch lớp & Điểm danh",
            "goi cua toi lich cua toi so buoi con lai",
            new[] { UserRole.Member }),

        // 2. KHÁCH HÀNG, GÓI TẬP & DOANH THU
        new SoraFeatureLink(
            "members", "Hồ sơ khách hàng", "Xem thông tin liên hệ, lịch sử tập và lưu ý sức khỏe của từng khách",
            "members", GroupMembersPackages, "Khách hàng, Gói tập & Doanh thu",
            "khach hang hoc vien ho so suc khoe cham soc",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor }),

        new SoraFeatureLink(
            "sell-package", "Đăng ký gói & Thu học phí", "Bán gói tập mới cho khách, áp mã ưu đãi và thu công nợ còn thiếu",
            "payments/register", GroupMembersPackages, "Khách hàng, Gói tập & Doanh thu",
            "ban goi thu phi dang ky thanh toan hoc phi cong no",
            new[] { UserRole.Manager, UserRole.Staff }),

        new SoraFeatureLink(
            "buy-package", "Mua gói tập mới", "Chọn và đăng ký gói tập 1-1, 1-2 hoặc 1-4 trực tuyến",
            "payments/register", GroupMembersPackages, "Khách hàng, Gói tập & Doanh thu",
            "mua goi tap gia han dang ky goi",
            new[] { UserRole.Member }),

        new SoraFeatureLink(
            "member-packages", "Quản lý gói khách đang dùng", "Theo dõi số buổi còn, bảo lưu ngày nghỉ, cộng/trừ buổi hoặc chuyển gói",
            "packages/member-packages", GroupMembersPackages, "Khách hàng, Gói tập & Doanh thu",
            "theo doi bao luu chuyen nhuong goi tap khach hang",
            new[] { UserRole.Manager, UserRole.Staff }),

        new SoraFeatureLink(
            "package-catalog", "Thiết lập gói tập & Giá bán", "Thêm gói tập mới, chỉnh số buổi, thời hạn sử dụng hoặc giá niêm yết",
            "packages/catalog", GroupMembersPackages, "Khách hàng, Gói tập & Doanh thu",
            "bang gia danh muc goi tap sua gia xoa goi",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "vouchers", "Phát hành & Cấp mã Voucher", "Tạo chương trình ưu đãi, lấy mã theo phiên gửi khách và xuất Excel",
            "vouchers", GroupMembersPackages, "Khách hàng, Gói tập & Doanh thu",
            "voucher ma uu dai giam gia xuat excel",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "reports", "Thống kê Doanh thu & Lớp học", "Xem tiền thực thu theo kỳ, tỷ lệ lấp đầy lớp và hiệu suất giảng viên",
            "reports", GroupMembersPackages, "Khách hàng, Gói tập & Doanh thu",
            "bao cao doanh thu thong ke hieu suat ty le",
            new[] { UserRole.Manager }),

        // 3. NHÂN SỰ, TIN TỨC & HỆ THỐNG
        new SoraFeatureLink(
            "instructors", "Hồ sơ Giảng viên", "Danh sách giảng viên, chứng chỉ chuyên môn và lịch đứng lớp",
            "instructors/directory", GroupStudioSystem, "Nhân sự, Tin tức & Hệ thống",
            "giang vien huan luyen vien hlv ho so",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor }),

        new SoraFeatureLink(
            "accounts", "Quản lý Tài khoản đăng nhập", "Cấp tài khoản mới cho khách/nhân viên, cấp lại mật khẩu hoặc khóa tài khoản",
            "accounts", GroupStudioSystem, "Nhân sự, Tin tức & Hệ thống",
            "tai khoan nhan su cap mat khau khoa tai khoan",
            new[] { UserRole.Manager, UserRole.Staff }),

        new SoraFeatureLink(
            "notifications-admin", "Gửi thông báo", "Soạn thông báo nhắc lịch, đổi giờ hoặc ưu đãi gửi tới 1 hay nhiều khách",
            "admin/notifications", GroupStudioSystem, "Nhân sự, Tin tức & Hệ thống",
            "gui thong bao tin nhan hop thu nhac lich",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "news", "Tin tức", "Viết bài giới thiệu, sự kiện workshop hoặc ưu đãi hiển thị ngoài Trang chủ",
            "news", GroupStudioSystem, "Nhân sự, Tin tức & Hệ thống",
            "tin tuc bai viet khuyen mai trang chu",
            new[] { UserRole.Manager, UserRole.Staff }),

        new SoraFeatureLink(
            "audit", "Duyệt xóa hồ sơ & Nhật ký hệ thống", "Phê duyệt xóa vĩnh viễn hồ sơ khách và tra cứu lịch sử thao tác quản trị",
            "audit", GroupStudioSystem, "Nhân sự, Tin tức & Hệ thống",
            "duyet xoa nhat ky he thong audit lich su",
            new[] { UserRole.Manager })
    };

    public static IReadOnlyList<SoraFeatureLink> GetForRole(UserRole role)
        => AllFeatures.Where(f => f.AllowedRoles.Contains(role)).ToList();

    public static IReadOnlyList<string> GetDefaultPinnedIds(UserRole role) => role switch
    {
        UserRole.Manager => new[] { "schedule", "sell-package", "members", "vouchers", "reports", "create-class" },
        UserRole.Staff => new[] { "schedule", "sell-package", "members", "accounts", "member-packages", "face-id" },
        UserRole.Instructor => new[] { "schedule", "face-id", "members", "instructors", "ratings" },
        UserRole.Member => new[] { "schedule", "my-bookings", "buy-package", "ratings" },
        _ => Array.Empty<string>()
    };

    public static IReadOnlyList<SoraFeatureLink> SearchForRole(UserRole role, string? query)
    {
        var items = GetForRole(role);
        if (string.IsNullOrWhiteSpace(query)) return items;

        var needle = RemoveDiacritics(query.Trim().ToLowerInvariant());
        return items
            .Where(f =>
                RemoveDiacritics(f.Title.ToLowerInvariant()).Contains(needle, StringComparison.Ordinal) ||
                RemoveDiacritics(f.Subtitle.ToLowerInvariant()).Contains(needle, StringComparison.Ordinal) ||
                RemoveDiacritics(f.GroupLabel.ToLowerInvariant()).Contains(needle, StringComparison.Ordinal) ||
                f.Keywords.Contains(needle, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public static string RemoveDiacritics(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var normalized = text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}

