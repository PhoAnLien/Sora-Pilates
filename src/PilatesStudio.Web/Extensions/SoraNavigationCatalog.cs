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
    public const string GroupClassMember = "class-member";
    public const string GroupSalesRevenue = "sales-revenue";
    public const string GroupOpsContent = "ops-content";

    public static readonly IReadOnlyList<(string Key, string Label)> Groups = new[]
    {
        (GroupClassMember, "Lớp học & Khách hàng"),
        (GroupSalesRevenue, "Bán gói & Doanh thu"),
        (GroupOpsContent, "Vận hành & Nội dung")
    };

    public static readonly IReadOnlyList<SoraFeatureLink> AllFeatures = new[]
    {
        // 1. LỚP HỌC & KHÁCH HÀNG
        new SoraFeatureLink(
            "schedule", "Lịch tập tuần", "Xem lịch, xếp chỗ & điểm danh",
            "booking/schedule", GroupClassMember, "Lớp học & Khách hàng",
            "lich tap tuan dat lop diem danh xep lich",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor, UserRole.Member }),

        new SoraFeatureLink(
            "create-class", "Mở lớp mới", "Xếp buổi 1-1, 1-2, 1-4",
            "booking/create", GroupClassMember, "Lớp học & Khách hàng",
            "mo lop moi tao lop xep lich buoi hoc",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "class-list", "Tra cứu buổi học", "Lọc lớp theo phòng, HLV, ngày",
            "booking/classes", GroupClassMember, "Lớp học & Khách hàng",
            "tra cuu danh sach buoi hoc lop",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "face-id", "Điểm danh Face ID", "Đồng bộ máy chấm công & gán mã",
            "face-id", GroupClassMember, "Lớp học & Khách hàng",
            "face id diem danh may cham cong api gan ma khuon mat",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor }),

        new SoraFeatureLink(
            "members", "Khách hàng", "Hồ sơ, ghi chú & sức khỏe",
            "members", GroupClassMember, "Lớp học & Khách hàng",
            "khach hang hoc vien ho so suc khoe cham soc",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor }),

        new SoraFeatureLink(
            "member-packages", "Theo dõi & Bảo lưu gói", "Số buổi còn, gia hạn, chuyển gói",
            "packages/member-packages", GroupClassMember, "Lớp học & Khách hàng",
            "theo doi bao luu chuyen nhuong goi tap khach hang",
            new[] { UserRole.Manager, UserRole.Staff }),

        new SoraFeatureLink(
            "my-bookings", "Gói & Lịch của tôi", "Buổi đã đặt & số buổi còn lại",
            "booking/my-bookings", GroupClassMember, "Lớp học & Khách hàng",
            "goi cua toi lich cua toi so buoi con lai",
            new[] { UserRole.Member }),

        // 2. BÁN GÓI & DOANH THU
        new SoraFeatureLink(
            "sell-package", "Bán gói & Thu phí", "Lập phiếu đăng ký & áp mã ưu đãi",
            "payments/register", GroupSalesRevenue, "Bán gói & Doanh thu",
            "ban goi thu phi dang ky thanh toan hoc phi",
            new[] { UserRole.Manager, UserRole.Staff }),

        new SoraFeatureLink(
            "buy-package", "Mua gói tập", "Đăng ký gói 1-1, 1-2, 1-4 mới",
            "payments/register", GroupSalesRevenue, "Bán gói & Doanh thu",
            "mua goi tap gia han dang ky goi",
            new[] { UserRole.Member }),

        new SoraFeatureLink(
            "package-catalog", "Bảng giá gói tập", "Thêm, sửa giá hoặc xóa gói",
            "packages/catalog", GroupSalesRevenue, "Bán gói & Doanh thu",
            "bang gia danh muc goi tap sua gia xoa goi",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "vouchers", "Mã ưu đãi (Voucher)", "Lấy mã theo phiên & xuất Excel",
            "vouchers", GroupSalesRevenue, "Bán gói & Doanh thu",
            "voucher ma uu dai giam gia xuat excel",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "reports", "Báo cáo doanh thu", "Doanh thu, lấp đầy & hiệu suất",
            "reports", GroupSalesRevenue, "Bán gói & Doanh thu",
            "bao cao doanh thu thong ke hieu suat ty le",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "ratings", "Phản hồi học viên", "Đánh giá lớp & chăm sóc khách",
            "ratings", GroupSalesRevenue, "Bán gói & Doanh thu",
            "danh gia phan hoi nhan xet sao",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor, UserRole.Member }),

        // 3. VẬN HÀNH & NỘI DUNG
        new SoraFeatureLink(
            "instructors", "Đội ngũ Giảng viên", "Hồ sơ, chứng chỉ & lịch dạy",
            "instructors/directory", GroupOpsContent, "Vận hành & Nội dung",
            "giang vien huan luyen vien hlv ho so",
            new[] { UserRole.Manager, UserRole.Staff, UserRole.Instructor }),

        new SoraFeatureLink(
            "accounts", "Cấp tài khoản & Nhân sự", "Tạo tài khoản khách, lễ tân, HLV",
            "accounts", GroupOpsContent, "Vận hành & Nội dung",
            "tai khoan nhan su cap mat khau khoa tai khoan",
            new[] { UserRole.Manager, UserRole.Staff }),

        new SoraFeatureLink(
            "news", "Bài viết & Ưu đãi", "Đăng tin mới lên Trang chủ",
            "news", GroupOpsContent, "Vận hành & Nội dung",
            "tin tuc bai viet khuyen mai trang chu",
            new[] { UserRole.Manager, UserRole.Staff }),

        new SoraFeatureLink(
            "notifications-admin", "Gửi thông báo cho khách", "Soạn & gửi tin tới học viên",
            "admin/notifications", GroupOpsContent, "Vận hành & Nội dung",
            "gui thong bao tin nhan hop thu nhac lich",
            new[] { UserRole.Manager }),

        new SoraFeatureLink(
            "audit", "Duyệt xóa & Nhật ký", "Duyệt xóa hồ sơ & lịch sử thao tác",
            "audit", GroupOpsContent, "Vận hành & Nội dung",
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

