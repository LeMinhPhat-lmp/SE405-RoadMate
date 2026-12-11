using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Groups.Implements;

public sealed class PublicGroupService(
  IGroupRepository groupRepository,
  IPublicGroupReadModel publicGroupReadModel,
  IGroupSettingsService groupSettingsService) : IPublicGroupService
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
      if (!double.IsFinite(requestedRadius) || requestedRadius <= 0 || requestedRadius > 500) return GroupErrors.InvalidRadius;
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
    if (group is null || group.Visibility != GroupVisibility.Public) return GroupErrors.NotFound;

    var detail = await publicGroupReadModel.GetPublicDetailAsync(groupId, viewerUserId, cancellationToken);
    return detail is null ? GroupErrors.NotFound : detail;
  }

  public Task<Result<GroupResponse>> UpdateSettingsAsync(
    Guid userId,
    Guid groupId,
    UpdateGroupSettingsRequest request,
    CancellationToken cancellationToken) =>
    groupSettingsService.UpdateSettingsAsync(userId, groupId, request, cancellationToken);
}
