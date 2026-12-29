using System.Net;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Application.Security;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Triển khai Bước 12.4: Tin tức & Kiến thức Studio (NW-01..NW-04).
/// Quản lý và Nhân viên có quyền đăng/sửa bài; Học viên và HLV đọc tin đã xuất bản.
/// </summary>
public sealed class NewsService : INewsService
{
    private readonly InMemoryStudioStore _store;
    private readonly ICurrentUserContext _user;

    public NewsService(InMemoryStudioStore store, ICurrentUserContext user)
    {
        _store = store;
        _user = user;
    }

    public PagedResult<NewsArticle> GetArticlesPaged(
        string branchId,
        int page,
        int pageSize,
        string? categoryFilter = null,
        string? searchKeyword = null,
        bool includeDrafts = false)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.NewsManagement, "Tin tức Studio");

        var canSeeDrafts = includeDrafts && _user.IsAuthenticated && _user.CurrentRole is UserRole.Manager or UserRole.Staff;
        var query = _store.NewsArticles.Where(a => !a.IsDeleted && a.BranchId == branchId);
        if (!canSeeDrafts)
            query = query.Where(a => a.IsPublished);

        if (!string.IsNullOrWhiteSpace(categoryFilter) && categoryFilter != "All")
            query = query.Where(a => a.Category.Equals(categoryFilter, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(searchKeyword))
        {
            var kw = searchKeyword.Trim();
            query = query.Where(a => a.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)
                                  || a.Summary.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        return query
            .OrderByDescending(a => a.IsPinned)
            .ThenByDescending(a => a.PublishedAtUtc)
            .ToPaged(page, pageSize);
    }

    public IReadOnlyList<NewsArticle> GetLatestPublished(string branchId, int take = 3)
    {
        return _store.NewsArticles
            .Where(a => !a.IsDeleted && a.BranchId == branchId && a.IsPublished)
            .OrderByDescending(a => a.IsPinned)
            .ThenByDescending(a => a.PublishedAtUtc)
            .Take(take)
            .ToList();
    }

    public NewsArticle? GetArticleById(string id, bool incrementView = true)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.NewsManagement, "Chi tiết bài viết Tin tức");
        var article = _store.NewsArticles.FirstOrDefault(a => a.Id == id && !a.IsDeleted);
        if (article is null) return null;

        if (!article.IsPublished && (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff)))
            return null;

        if (incrementView && article.IsPublished)
        {
            lock (_store.SyncLock)
            {
                article.ViewCount++;
            }
            _store.MarkChanged("newsArticles");
        }

        return article;
    }

    public ServiceResult<string> CreateOrUpdateArticle(CreateOrUpdateNewsRequest req)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<string>.Fail("Vui lòng đăng nhập để đăng hoặc chỉnh sửa bài viết.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.NewsManagement, "Đăng / Chỉnh sửa bài viết Tin tức");

            if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Summary) || string.IsNullOrWhiteSpace(req.Content))
                return ServiceResult<string>.Fail("Tiêu đề, tóm tắt và nội dung bài viết là bắt buộc.");

            lock (_store.SyncLock)
            {
                var cleanTitle = Sanitize(req.Title);
                var cleanSummary = Sanitize(req.Summary);
                var cleanContent = Sanitize(req.Content);
                var cleanBadge = string.IsNullOrWhiteSpace(req.CoverBadgeText) ? "SORA JOURNAL" : Sanitize(req.CoverBadgeText).ToUpperInvariant();

                if (string.IsNullOrWhiteSpace(req.ExistingNewsId))
                {
                    var id = $"news-{Guid.NewGuid().ToString("N")[..6]}";
                    var article = new NewsArticle
                    {
                        Id = id,
                        BranchId = req.BranchId,
                        Title = cleanTitle,
                        Slug = $"{id}-{cleanTitle.ToLowerInvariant().Replace(' ', '-')}",
                        Category = Sanitize(req.Category),
                        Summary = cleanSummary,
                        Content = cleanContent,
                        CoverBadgeText = cleanBadge,
                        AuthorName = _user.CurrentActorName,
                        AuthorRole = _user.CurrentRole,
                        IsPublished = req.IsPublished,
                        IsPinned = _user.CurrentRole == UserRole.Manager && req.IsPinned,
                        PublishedAtUtc = _user.SimulatedNow.ToUniversalTime(),
                        CreatedBy = _user.CurrentActorName
                    };
                    _store.NewsArticles.Insert(0, article);
                    _store.MarkChanged("newsArticles");

                    return ServiceResult<string>.Ok(article.Id, $"Đã {(article.IsPublished ? "xuất bản" : "lưu nháp")} bài viết '{article.Title}'.");
                }
                else
                {
                    var existing = _store.NewsArticles.FirstOrDefault(a => a.Id == req.ExistingNewsId && !a.IsDeleted);
                    if (existing is null) return ServiceResult<string>.Fail("Không tìm thấy bài viết.");

                    existing.Title = cleanTitle;
                    existing.Category = Sanitize(req.Category);
                    existing.Summary = cleanSummary;
                    existing.Content = cleanContent;
                    existing.CoverBadgeText = cleanBadge;
                    existing.IsPublished = req.IsPublished;
                    if (_user.CurrentRole == UserRole.Manager)
                        existing.IsPinned = req.IsPinned;
                    existing.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();
                    existing.UpdatedBy = _user.CurrentActorName;
                    _store.MarkChanged("newsArticles");

                    return ServiceResult<string>.Ok(existing.Id, $"Đã cập nhật bài viết '{existing.Title}'.");
                }
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> TogglePinArticle(string id, bool pin)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
            return ServiceResult<bool>.Fail("Chỉ Quản lý đã đăng nhập mới có quyền ghim nổi bật bài viết.");

        lock (_store.SyncLock)
        {
            var article = _store.NewsArticles.FirstOrDefault(a => a.Id == id && !a.IsDeleted);
            if (article is null) return ServiceResult<bool>.Fail("Không tìm thấy bài viết.");
            article.IsPinned = pin;
            _store.MarkChanged("newsArticles");
            return ServiceResult<bool>.Ok(true, pin ? "Đã ghim bài viết lên đầu trang." : "Đã bỏ ghim bài viết.");
        }
    }

    public ServiceResult<bool> SoftDeleteArticle(string id, string reason)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<bool>.Fail("Chỉ Quản lý hoặc Nhân viên đã đăng nhập mới có quyền xóa bài viết.");

        lock (_store.SyncLock)
        {
            var article = _store.NewsArticles.FirstOrDefault(a => a.Id == id && !a.IsDeleted);
            if (article is null) return ServiceResult<bool>.Fail("Không tìm thấy bài viết.");
            article.IsDeleted = true;
            article.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();
            article.UpdatedBy = _user.CurrentActorName;
            _store.MarkChanged("newsArticles");
            return ServiceResult<bool>.Ok(true, $"Đã xóa bài viết '{article.Title}'.");
        }
    }

    private static string Sanitize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        return WebUtility.HtmlDecode(input.Trim()).Replace("<", "‹").Replace(">", "›");
    }
}

