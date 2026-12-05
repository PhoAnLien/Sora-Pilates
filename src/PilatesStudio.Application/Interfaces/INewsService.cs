using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;

namespace PilatesStudio.Application.Interfaces;

/// <summary>
/// Hợp đồng dịch vụ Tin tức & Thông báo Studio.
/// </summary>
public interface INewsService
{
    PagedResult<NewsArticle> GetArticlesPaged(string branchId, int page, int pageSize, string? categoryFilter = null, string? searchKeyword = null, bool includeDrafts = false);
    IReadOnlyList<NewsArticle> GetLatestPublished(string branchId, int take = 3);
    NewsArticle? GetArticleById(string id, bool incrementView = true);
    ServiceResult<string> CreateOrUpdateArticle(CreateOrUpdateNewsRequest request);
    ServiceResult<bool> TogglePinArticle(string id, bool pin);
    ServiceResult<bool> SoftDeleteArticle(string id, string reason);
}

