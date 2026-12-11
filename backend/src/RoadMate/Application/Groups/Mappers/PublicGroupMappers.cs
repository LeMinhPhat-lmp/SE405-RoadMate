using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Groups.Mappers;

public static class PublicGroupMappers
{
  public static PublicLeaderCardDto ToPublicLeaderCard(this User? leader, Guid leaderId) => new(
    leaderId,
    leader?.Name ?? string.Empty,
    leader?.AvatarUrl,
    leader?.VehicleType);

  public static PublicGroupSummaryDto ToPublicSummaryDto(this Group group, string? coverMediaUrl, int? memberCountOverride = null, User? leaderOverride = null)
  {
    var memberCount = memberCountOverride ?? group.Members.Count;
    var slotsLeft = Math.Max(0, group.MaxMembers - memberCount);
    return new PublicGroupSummaryDto(
      group.Id,
      group.Name,
      group.Description,
      coverMediaUrl,
      group.OriginName,
      group.OriginLat,
      group.OriginLng,
      group.DestName,
      group.DestLat,
      group.DestLng,
      group.DepartAt.ToWire(),
      EnumWire.ToWire(group.Pace),
      group.MinBikeCc,
      group.RequiresApproval,
      memberCount,
      group.MaxMembers,
      slotsLeft,
      GroupTags.Parse(group.TagsCsv),
      (leaderOverride ?? group.Leader).ToPublicLeaderCard(group.LeaderId));
  }

  public static PublicGroupDetailDto ToPublicDetailDto(
    this Group group,
    Trip? plannedTrip,
    string? coverMediaUrl,
    string callerJoinStatus,
    Guid? callerPendingRequestId)
  {
    var memberCount = group.Members.Count;
    var slotsLeft = Math.Max(0, group.MaxMembers - memberCount);
    var routePreview = new PublicRoutePreviewDto(
      group.OriginName ?? plannedTrip?.OriginName,
      group.OriginLat ?? plannedTrip?.OriginLat,
      group.OriginLng ?? plannedTrip?.OriginLng,
      group.DestName ?? plannedTrip?.DestName,
      group.DestLat ?? plannedTrip?.DestLat,
      group.DestLng ?? plannedTrip?.DestLng,
      plannedTrip?.Id ?? group.PlannedTripId,
      plannedTrip?.PlannedPolyline,
      plannedTrip?.DistanceKm,
      plannedTrip?.EtaMinutes);

    return new PublicGroupDetailDto(
      group.Id,
      group.Name,
      EnumWire.ToWire(group.Status),
      group.Description,
      coverMediaUrl,
      group.DepartAt.ToWire(),
      EnumWire.ToWire(group.Pace),
      group.MinBikeCc,
      group.RequiresApproval,
      memberCount,
      group.MaxMembers,
      slotsLeft,
      GroupTags.Parse(group.TagsCsv),
      group.Leader.ToPublicLeaderCard(group.LeaderId),
      routePreview,
      callerJoinStatus,
      callerPendingRequestId);
  }

  public static GroupJoinRequestResponse ToResponse(this GroupJoinRequest joinRequest, User? applicant = null)
  {
    var resolvedApplicant = applicant ?? joinRequest.Applicant;
    return new GroupJoinRequestResponse(
      joinRequest.Id,
      joinRequest.GroupId,
      joinRequest.ApplicantId,
      resolvedApplicant?.Name ?? string.Empty,
      resolvedApplicant?.AvatarUrl,
      resolvedApplicant?.VehicleType,
      EnumWire.ToWire(joinRequest.Status),
      joinRequest.Message,
      joinRequest.BikeSnapshot,
      joinRequest.ReviewedByUserId,
      joinRequest.ReviewedAt,
      joinRequest.RejectionReason,
      joinRequest.CreatedAt);
  }

  public static MyJoinRequestResponse ToMyJoinRequestResponse(this GroupJoinRequest joinRequest) => new(
    joinRequest.Id,
    joinRequest.GroupId,
    joinRequest.Group?.Name ?? string.Empty,
    joinRequest.Group is not null ? EnumWire.ToWire(joinRequest.Group.Status) : string.Empty,
    joinRequest.Group?.DepartAt.ToWire(),
    joinRequest.Group?.DestName,
    EnumWire.ToWire(joinRequest.Status),
    joinRequest.Message,
    joinRequest.BikeSnapshot,
    joinRequest.ReviewedAt,
    joinRequest.RejectionReason,
    joinRequest.CreatedAt);
}
