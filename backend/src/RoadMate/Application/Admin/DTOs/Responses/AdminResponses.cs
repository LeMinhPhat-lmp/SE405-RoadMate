namespace RoadMate.Application.Admin.DTOs.Responses;

public sealed record PagedAdminResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PerPage);

public sealed record AdminOverviewCounts(
  int TotalUsers,
  int ActiveUsers,
  int BannedUsers,
  int AdminUsers,
  int TotalTrips,
  int ActiveTrips,
  int PublicTrips,
  int TotalGroups,
  int OpenGroups,
  int PublicGroups,
  int TotalAlerts,
  int OpenAlerts,
  int CriticalOpenAlerts,
  int TotalComments);

public sealed record AdminDailyActivityPoint(string Date, int NewUsers, int TripsCreated, int AlertsRaised);

public sealed record AdminDashboardResponse(
  AdminOverviewCounts Counts,
  IReadOnlyList<AdminDailyActivityPoint> Last7Days,
  IReadOnlyList<AdminAlertSummary> OpenAlerts,
  IReadOnlyList<AdminAuditLogSummary> RecentAuditLogs);

public sealed record AdminUserSummary(
  Guid Id,
  string FirebaseUid,
  string Name,
  string? Email,
  string? Phone,
  string Role,
  bool IsBanned,
  DateTimeOffset? BannedAt,
  string? BanReason,
  bool IsDeleted,
  DateTimeOffset CreatedAt,
  DateTimeOffset? UpdatedAt);

public sealed record AdminUserDetail(
  Guid Id,
  string FirebaseUid,
  string Name,
  string? Email,
  string? Phone,
  string? AvatarUrl,
  string? VehicleType,
  string? PlateNumber,
  string Role,
  bool IsBanned,
  DateTimeOffset? BannedAt,
  string? BanReason,
  Guid? BannedBy,
  bool IsDeleted,
  int TripCount,
  int GroupCount,
  int AlertCount,
  int CommentCount,
  DateTimeOffset CreatedAt,
  DateTimeOffset? UpdatedAt);

public sealed record AdminTripSummary(
  Guid Id,
  Guid OwnerId,
  string OwnerName,
  string? OwnerEmail,
  string Title,
  string Status,
  string Visibility,
  string OriginName,
  string DestName,
  double DistanceKm,
  int LikeCount,
  int CommentCount,
  bool IsDeleted,
  DateTimeOffset? StartTime,
  DateTimeOffset? EndTime,
  DateTimeOffset CreatedAt);

public sealed record AdminGroupSummary(
  Guid Id,
  Guid LeaderId,
  string LeaderName,
  string Name,
  string Code,
  string Status,
  string Visibility,
  int MemberCount,
  int MaxMembers,
  string? OriginName,
  string? DestName,
  bool IsDeleted,
  DateTimeOffset? DepartAt,
  DateTimeOffset CreatedAt);

public sealed record AdminAlertSummary(
  Guid Id,
  Guid TripId,
  string TripTitle,
  Guid UserId,
  string UserName,
  string? UserPhone,
  string Type,
  string Status,
  double Lat,
  double Lng,
  int? Battery,
  int RepeatCount,
  string? ResolvedBy,
  DateTimeOffset? ResolvedAt,
  string? Simulation,
  DateTimeOffset CreatedAt);

public sealed record AdminCommentSummary(
  Guid Id,
  Guid TripId,
  string TripTitle,
  Guid AuthorId,
  string AuthorName,
  Guid? ParentCommentId,
  string Content,
  bool IsDeleted,
  DateTimeOffset CreatedAt);

public sealed record AdminAuditLogSummary(
  Guid Id,
  Guid ActorUserId,
  string? ActorName,
  string? ActorEmail,
  string Action,
  string TargetType,
  string? TargetId,
  string Summary,
  string? MetadataJson,
  DateTimeOffset CreatedAt);
