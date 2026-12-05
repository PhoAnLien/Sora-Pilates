namespace PilatesStudio.Application.DTOs;

public sealed class CreateOrUpdateNewsRequest
{
    public string? ExistingNewsId { get; set; }
    public string BranchId { get; set; } = "br-hcm-01";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "Thông báo Studio";
    public string Summary { get; set; } = "";
    public string Content { get; set; } = "";
    public string CoverBadgeText { get; set; } = "SORA JOURNAL";
    public bool IsPublished { get; set; } = true;
    public bool IsPinned { get; set; }
}

