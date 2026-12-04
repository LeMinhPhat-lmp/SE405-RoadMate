using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Groups.Implements;

public sealed class PublicGroupService(
  IGroupRepository groupRepository,
  ITripRepository tripRepository,
  IUnitOfWork unitOfWork,
  IPublicGroupReadModel publicGroupReadModel,
  IGroupReadModel groupReadModel,
  TimeProvider timeProvider,
  ILogger<PublicGroupService> logger) : IPublicGroupService
{
  public const int MaxBrowseLimit = 50;
  public const double DefaultSearchRadiusKilometers = 50;

  public async Task<Result<CursorPage<PublicGroupSummaryDto>>> BrowsePublicAsync(
    Guid viewerUserId,
    PublicGroupFilterRequest filterRequest,
    CancellationToken cancellationToken)
  {
    if (!CursorPosition.TryDecode(filterRequest.Cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;

    RidePace? parsedPace = null;
    if (!string.IsNullOrWhiteSpace(filterRequest.Pace))
    {
      if (!EnumWire.TryParse<RidePace>(filterRequest.Pace.Trim(), out var paceValue)) return GroupErrors.InvalidRidePace;
      parsedPace = paceValue;
    }

    if (filterRequest.NearLat.HasValue != filterRequest.NearLng.HasValue) return Errors.InvalidLocation;
    if (filterRequest.NearLat.HasValue && GeoPoint.Create(filterRequest.NearLat.Value, filterRequest.NearLng!.Value).IsFailure)
      return Errors.InvalidLocation;

    double? searchRadiusKilometers = null;
    if (filterRequest.RadiusKm is { } requestedRadius)
    {
      if (requestedRadius <= 0 || requestedRadius > 500) return GroupErrors.InvalidRadius;
      searchRadiusKilometers = requestedRadius;
    }
    else if (filterRequest.NearLat.HasValue)
    {
      searchRadiusKilometers = DefaultSearchRadiusKilometers;
    }

    var normalizedTag = string.IsNullOrWhiteSpace(filterRequest.Tag)
      ? null
      : filterRequest.Tag.Trim().Replace(",", string.Empty).ToLowerInvariant();
    var normalizedLimit = Math.Min(CursorPagination.NormalizeLimit(filterRequest.Limit), MaxBrowseLimit);

    var publicGroupQuery = new PublicGroupQuery(
      string.IsNullOrWhiteSpace(filterRequest.Q) ? null : filterRequest.Q.Trim(),
      parsedPace,
      filterRequest.MinBikeCc,
      filterRequest.MaxBikeCc,
      filterRequest.DepartFrom.ToUtcOffset(),
      filterRequest.DepartTo.ToUtcOffset(),
      filterRequest.NearLat,
      filterRequest.NearLng,
      searchRadiusKilometers,
      string.IsNullOrEmpty(normalizedTag) ? null : normalizedTag,
      filterRequest.HasSlotsOnly,
      cursorPosition,
      normalizedLimit);

    return await publicGroupReadModel.BrowsePublicAsync(publicGroupQuery, cancellationToken);
  }

  public async Task<Result<PublicGroupDetailDto>> GetPublicDetailAsync(Guid viewerUserId, Guid groupId, CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetByIdAsync(groupId, shouldTrackChanges: false, cancellationToken);
    if (group is null) return GroupErrors.NotFound;
    if (group.Visibility != GroupVisibility.Public) return GroupErrors.NotPublic;

    var detail = await publicGroupReadModel.GetPublicDetailAsync(groupId, viewerUserId, cancellationToken);
    return detail is null ? GroupErrors.NotFound : detail;
  }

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
