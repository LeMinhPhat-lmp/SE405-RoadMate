using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Journal.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupSettingsService(
  IGroupRepository groupRepository,
  ITripRepository tripRepository,
  IUnitOfWork unitOfWork,
  IGroupReadModel groupReadModel,
  IMediaReferenceChecker mediaReferenceChecker,
  TimeProvider timeProvider,
  ILogger<GroupSettingsService> logger) : IGroupSettingsService
{
  public async Task<Result<GroupResponse>> UpdateSettingsAsync(
    Guid userId,
    Guid groupId,
    UpdateGroupSettingsRequest request,
    CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    if (group.LeaderId != userId) return GroupErrors.NotLeader;

    GroupVisibility? parsedVisibility = null;
    if (request.Visibility is not null)
    {
      if (!EnumWire.TryParse<GroupVisibility>(request.Visibility.Trim(), out var visibilityValue)) return GroupErrors.InvalidVisibility;
      parsedVisibility = visibilityValue;
    }

    RidePace? parsedPace = null;
    if (request.Pace is not null)
    {
      if (!EnumWire.TryParse<RidePace>(request.Pace.Trim(), out var paceValue)) return GroupErrors.InvalidRidePace;
      parsedPace = paceValue;
    }

    string? normalizedTagsCsv = null;
    var hasTagsUpdate = request.Tags is not null;
    if (hasTagsUpdate)
    {
      var normalizeTagsResult = GroupTags.Normalize(request.Tags);
      if (normalizeTagsResult.IsFailure) return normalizeTagsResult.Error;
      normalizedTagsCsv = normalizeTagsResult.Value;
    }

    if (request.PlannedTripId is { } plannedTripId)
    {
      var plannedTrip = await tripRepository.GetOwnedAsync(plannedTripId, userId, cancellationToken);
      if (plannedTrip is null) return Errors.TripNotFound;
      if (plannedTrip.Status == TripStatus.Finished) return Errors.TripFinished;
    }

    if (!string.IsNullOrWhiteSpace(request.CoverMediaPath))
    {
      var trimmedCoverPath = request.CoverMediaPath.Trim();
      if (trimmedCoverPath.Length > Group.MaxCoverMediaPathLength) return GroupErrors.CoverMediaPathTooLong;

      var coverVerification = await mediaReferenceChecker.CheckGroupCoverAsync(groupId, trimmedCoverPath, group.CoverMediaPath, cancellationToken);
      if (coverVerification.IsFailure) return coverVerification.Error;
    }

    var settingsUpdate = new GroupSettingsUpdate(
      parsedVisibility,
      request.Description,
      request.CoverMediaPath,
      request.OriginName,
      request.OriginLat,
      request.OriginLng,
      request.DestName,
      request.DestLat,
      request.DestLng,
      request.PlannedTripId,
      request.MaxMembers,
      parsedPace,
      request.MinBikeCc,
      request.RequiresApproval,
      normalizedTagsCsv,
      hasTagsUpdate);

    var updateResult = group.UpdateSettings(userId, settingsUpdate, timeProvider.GetUtcNow());
    if (updateResult.IsFailure) return updateResult.Error;

    await unitOfWork.SaveChangesAsync(cancellationToken);
    logger.LogInformation("Cập nhật cài đặt nhóm {GroupId} bởi trưởng đoàn {UserId}", groupId, userId);

    var updatedGroup = await groupReadModel.GetAsync(groupId, userId, cancellationToken);
    return updatedGroup is null ? GroupErrors.NotFound : updatedGroup;
  }
}
