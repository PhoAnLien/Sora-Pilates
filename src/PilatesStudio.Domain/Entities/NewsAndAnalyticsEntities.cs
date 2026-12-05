using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Entities;

/// <summary>
/// Bài viết Tin tức & Thông báo Studio (Spec v1.3 mục 3.9 - NW-01..NW-04).
/// </summary>
[Table("newsArticles")]
public class NewsArticle : AuditableEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "br-hcm-01";

    [Required, MaxLength(180)]
    public string Title { get; set; } = "";

    [Required, MaxLength(180)]
    public string Slug { get; set; } = "";

    [Required, MaxLength(60)]
    public string Category { get; set; } = "Thông báo Studio"; // Thông báo Studio | Kiến thức Pilates | Ưu đãi & Sự kiện | Câu chuyện Học viên

    [Required, MaxLength(400)]
    public string Summary { get; set; } = "";

    [Required, MaxLength(8000)]
    public string Content { get; set; } = "";

    [MaxLength(60)]
    public string CoverBadgeText { get; set; } = "SORA JOURNAL";

    [Required, MaxLength(100)]
    public string AuthorName { get; set; } = "";

    public UserRole AuthorRole { get; set; }

    public bool IsPublished { get; set; } = true;

    public bool IsPinned { get; set; }

    public int ViewCount { get; set; }

    public DateTimeOffset PublishedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Số liệu khách hàng tổng hợp theo Tháng / Quý phục vụ báo cáo so sánh MoM & QoQ (Spec v1.3 mục 3.7).
/// </summary>
[Table("customerCohorts")]
public class MonthlyCustomerCohort : BaseEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "br-hcm-01";

    public int Year { get; set; } = 2026;

    public int Month { get; set; } // 1..12

    public int Quarter => (Month - 1) / 3 + 1;

    [MaxLength(15)]
    public string PeriodLabel { get; set; } = ""; // VD: T11/2026

    public int NewLeadsCount { get; set; }

    public int NewMembersCount { get; set; }

    public int ActiveMembersCount { get; set; }

    public int TrialConversionPercent { get; set; }

    public int RetentionRatePercent { get; set; }

    public int DormantOrChurnPercent { get; set; }
}

