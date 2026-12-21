namespace RoadMate.Application.Admin.DTOs.Responses;

public sealed record AdminPageQuery(int Page = 1, int PerPage = 25, string? SortBy = null, string? SortOrder = "DESC")
{
  public const int MaxPerPage = 100;
  public int SafePage => Math.Max(1, Page);
  public int SafePerPage => Math.Clamp(PerPage, 1, MaxPerPage);
  public bool IsAscending => string.Equals(SortOrder, "ASC", StringComparison.OrdinalIgnoreCase);
}

public sealed record AdminUserFilter(
  AdminPageQuery Page,
  string? Search = null,
  string? Role = null,
  bool? IsBanned = null,
  bool IncludeDeleted = false);

public sealed record AdminTripFilter(
  AdminPageQuery Page,
  string? Search = null,
  string? Status = null,
  string? Visibility = null,
  Guid? OwnerId = null,
  bool IncludeDeleted = false);

public sealed record AdminGroupFilter(
  AdminPageQuery Page,
  string? Search = null,
  string? Status = null,
  string? Visibility = null,
  bool IncludeDeleted = false);

public sealed record AdminAlertFilter(
  AdminPageQuery Page,
  string? Search = null,
  string? Status = null,
  string? Type = null,
  bool? OpenOnly = null);

public sealed record AdminCommentFilter(
  AdminPageQuery Page,
  string? Search = null,
  Guid? TripId = null,
  Guid? AuthorId = null,
  bool IncludeDeleted = false);

public sealed record AdminAuditLogFilter(
  AdminPageQuery Page,
  string? Search = null,
  string? Action = null,
  string? TargetType = null,
  Guid? ActorUserId = null);
