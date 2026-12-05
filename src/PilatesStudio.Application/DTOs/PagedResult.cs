namespace PilatesStudio.Application.DTOs;

/// <summary>
/// Kết quả phân trang dùng chung cho mọi danh sách lớn (Bước 10): chỉ lấy đúng 1 trang dữ liệu theo page size.
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FromItem => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int ToItem => Math.Min(TotalCount, Page * PageSize);
}

public static class PagingExtensions
{
    public const int MinPageSize = 5;
    public const int MaxPageSize = 100;
    public const int DefaultPageSize = 10;

    public static PagedResult<T> ToPaged<T>(this IEnumerable<T> source, int page, int pageSize)
    {
        var list = source as IReadOnlyList<T> ?? source.ToList();
        var size = Math.Clamp(pageSize, MinPageSize, MaxPageSize);
        var totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)size));
        var safePage = Math.Clamp(page, 1, totalPages);
        var items = list.Skip((safePage - 1) * size).Take(size).ToList();
        return new PagedResult<T>(items, safePage, size, list.Count);
    }
}

