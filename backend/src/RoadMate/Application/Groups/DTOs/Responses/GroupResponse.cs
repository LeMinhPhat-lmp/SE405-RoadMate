namespace RoadMate.Application.Groups.DTOs.Responses;

/// <param name="Code">Mã mời 6 ký tự (chỉ thành viên thấy).</param>
public record GroupResponse(
  Guid Id,
  string Name,
  string Code,
  string Status,
  Guid LeaderId,
  MeetingPointResponse? Meeting,
  DateTime? DepartAt,
  int MaxMembers,
  List<GroupMemberResponse> Members,
  string Visibility = "private",
  string? Description = null,
  string? CoverMediaPath = null,
  string? OriginName = null,
  double? OriginLat = null,
  double? OriginLng = null,
  string? DestName = null,
  double? DestLat = null,
  double? DestLng = null,
  Guid? PlannedTripId = null,
  string Pace = "moderate",
  int? MinBikeCc = null,
  bool RequiresApproval = true,
  IReadOnlyList<string>? Tags = null);
