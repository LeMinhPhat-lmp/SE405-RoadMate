using RoadMate.Domain.Common;

namespace RoadMate.Application.Common;

/// <summary>Shared keyset pagination limits and page construction helpers.</summary>
public static class CursorPagination
{
  public const int DefaultLimit = 20;
  public const int MaxLimit = 100;

  public static readonly Error InvalidCursor = Error.Validation("INVALID_CURSOR", "Con trỏ phân trang không hợp lệ.");

  public static int NormalizeLimit(int? limit) => Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);

  public static CursorPage<T> ToPage<T>(IReadOnlyList<T> fetchedItems, int limit, Func<T, CursorPosition> cursorSelector)
  {
    var hasMore = fetchedItems.Count > limit;
    var pageItems = hasMore ? fetchedItems.Take(limit).ToList() : fetchedItems;
    var nextCursor = hasMore && pageItems.Count > 0 ? cursorSelector(pageItems[^1]).Encode() : null;
    return new CursorPage<T>(pageItems, nextCursor, hasMore);
  }
}
