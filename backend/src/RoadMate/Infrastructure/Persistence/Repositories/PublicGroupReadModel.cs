using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class PublicGroupReadModel(AppDbContext dbContext, IMediaStorage mediaStorage) : IPublicGroupReadModel
{
  public async Task<CursorPage<PublicGroupSummaryDto>> BrowsePublicAsync(
    PublicGroupQuery query,
    CancellationToken cancellationToken = default)
  {
    var limit = Math.Clamp(query.Limit, 1, 50);
    var baseQuery = BuildBaseQuery(query);

    if (!query.NearLatitude.HasValue || !query.NearLongitude.HasValue || !query.RadiusKilometers.HasValue)
    {
      var pagedGroups = await ApplyKeyset(baseQuery, query.Cursor)
        .OrderByDescending(group => group.CreatedAt)
        .ThenByDescending(group => group.Id)
        .Take(limit + 1)
        .Select(group => new { Group = group, Leader = group.Leader, MemberCount = group.Members.Count })
        .ToListAsync(cancellationToken);

      var groupPage = CursorPagination.ToPage(pagedGroups, limit, entry => new CursorPosition(entry.Group.CreatedAt, entry.Group.Id));
      return new CursorPage<PublicGroupSummaryDto>(
        groupPage.Items.Select(entry => entry.Group.ToPublicSummaryDto(ResolveSignedUrl(entry.Group.Id, entry.Group.CoverMediaPath), entry.MemberCount, entry.Leader)).ToList(),
        groupPage.NextCursor,
        groupPage.HasMore);
    }

    const int maxScanIterations = 10;
    var scanIterations = 0;
    var matchedGroups = new List<(Group Group, RoadMate.Domain.Users.User? Leader, int MemberCount)>(limit + 1);
    var currentCursor = query.Cursor;
    var radiusMeters = query.RadiusKilometers.Value * 1000.0;
    var batchSize = Math.Max(limit + 1, 25);

    while (matchedGroups.Count <= limit && scanIterations++ < maxScanIterations)
    {
      var candidateBatch = await ApplyKeyset(baseQuery, currentCursor)
        .OrderByDescending(group => group.CreatedAt)
        .ThenByDescending(group => group.Id)
        .Take(batchSize)
        .Select(group => new { Group = group, Leader = group.Leader, MemberCount = group.Members.Count })
        .ToListAsync(cancellationToken);

      if (candidateBatch.Count == 0) break;

      foreach (var candidate in candidateBatch)
      {
        if (IsWithinRadius(candidate.Group, query.NearLatitude.Value, query.NearLongitude.Value, radiusMeters))
        {
          matchedGroups.Add((candidate.Group, candidate.Leader, candidate.MemberCount));
          if (matchedGroups.Count > limit) break;
        }
      }

      if (candidateBatch.Count < batchSize) break;
      var lastCandidate = candidateBatch[^1].Group;
      currentCursor = new CursorPosition(lastCandidate.CreatedAt, lastCandidate.Id);
    }

    var radiusPage = CursorPagination.ToPage(matchedGroups, limit, entry => new CursorPosition(entry.Group.CreatedAt, entry.Group.Id));
    return new CursorPage<PublicGroupSummaryDto>(
      radiusPage.Items.Select(entry => entry.Group.ToPublicSummaryDto(ResolveSignedUrl(entry.Group.Id, entry.Group.CoverMediaPath), entry.MemberCount, entry.Leader)).ToList(),
      radiusPage.NextCursor,
      radiusPage.HasMore);
  }

  public async Task<PublicGroupDetailDto?> GetPublicDetailAsync(
    Guid groupId,
    Guid viewerUserId,
    CancellationToken cancellationToken = default)
  {
    var group = await dbContext.Groups.AsNoTracking()
      .Include(candidate => candidate.Leader)
      .Include(candidate => candidate.Members)
      .AsSplitQuery()
      .FirstOrDefaultAsync(candidate => candidate.Id == groupId && candidate.Visibility == GroupVisibility.Public, cancellationToken);

    if (group is null) return null;

    Trip? plannedTrip = null;
    if (group.PlannedTripId is { } plannedTripId)
    {
      plannedTrip = await dbContext.Trips.AsNoTracking()
        .FirstOrDefaultAsync(trip => trip.Id == plannedTripId, cancellationToken);
    }

    string callerJoinStatus;
    Guid? callerPendingRequestId = null;
    if (group.IsMember(viewerUserId))
    {
      callerJoinStatus = "member";
    }
    else
    {
      callerPendingRequestId = await dbContext.GroupJoinRequests.AsNoTracking()
        .Where(joinRequest => joinRequest.GroupId == groupId &&
          joinRequest.ApplicantId == viewerUserId &&
          joinRequest.Status == JoinRequestStatus.Pending)
        .Select(joinRequest => (Guid?)joinRequest.Id)
        .FirstOrDefaultAsync(cancellationToken);
      callerJoinStatus = callerPendingRequestId.HasValue ? "pending" : "none";
    }

    return group.ToPublicDetailDto(plannedTrip, ResolveSignedUrl(group.Id, group.CoverMediaPath), callerJoinStatus, callerPendingRequestId);
  }

  private IQueryable<Group> BuildBaseQuery(PublicGroupQuery query)
  {
    IQueryable<Group> groupQuery = dbContext.Groups.AsNoTracking()
      .Include(group => group.Leader)
      .Where(group => group.Visibility == GroupVisibility.Public && group.Status == GroupStatus.Open);

    if (!string.IsNullOrWhiteSpace(query.SearchText))
    {
      var escapedSearch = query.SearchText
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal);
      var searchPattern = $"%{escapedSearch}%";
      groupQuery = groupQuery.Where(group =>
        EF.Functions.ILike(group.Name, searchPattern, "\\") ||
        (group.Description != null && EF.Functions.ILike(group.Description, searchPattern, "\\")) ||
        (group.OriginName != null && EF.Functions.ILike(group.OriginName, searchPattern, "\\")) ||
        (group.DestName != null && EF.Functions.ILike(group.DestName, searchPattern, "\\")) ||
        (group.TagsCsv != null && EF.Functions.ILike(group.TagsCsv, searchPattern, "\\")));
    }

    if (query.Pace is { } requiredPace)
    {
      groupQuery = groupQuery.Where(group => group.Pace == requiredPace);
    }

    if (query.MinBikeCc is { } minBikeCc)
    {
      groupQuery = groupQuery.Where(group => group.MinBikeCc != null && group.MinBikeCc >= minBikeCc);
    }

    if (query.MaxBikeCc is { } maxBikeCc)
    {
      groupQuery = groupQuery.Where(group => group.MinBikeCc == null || group.MinBikeCc <= maxBikeCc);
    }

    if (query.DepartFrom is { } departFrom)
    {
      groupQuery = groupQuery.Where(group => group.DepartAt != null && group.DepartAt >= departFrom);
    }

    if (query.DepartTo is { } departTo)
    {
      groupQuery = groupQuery.Where(group => group.DepartAt != null && group.DepartAt <= departTo);
    }

    if (!string.IsNullOrWhiteSpace(query.Tag))
    {
      var tokenPattern = $",{query.Tag},";
      groupQuery = groupQuery.Where(group => group.TagsCsv != null && ("," + group.TagsCsv + ",").Contains(tokenPattern));
    }

    if (query.HasSlotsOnly)
    {
      groupQuery = groupQuery.Where(group => group.Members.Count < group.MaxMembers);
    }

    if (query.NearLatitude is { } nearLatitude && query.NearLongitude is { } nearLongitude && query.RadiusKilometers is { } radiusKilometers)
    {
      var latitudeDelta = radiusKilometers / 111.0;
      var cosineLatitude = Math.Max(Math.Cos(double.DegreesToRadians(nearLatitude)), 0.001);
      var longitudeDelta = radiusKilometers / (111.0 * cosineLatitude);

      var minLatitude = nearLatitude - latitudeDelta;
      var maxLatitude = nearLatitude + latitudeDelta;
      var minLongitude = nearLongitude - longitudeDelta;
      var maxLongitude = nearLongitude + longitudeDelta;

      groupQuery = groupQuery.Where(group =>
        (group.OriginLat != null && group.OriginLng != null &&
          group.OriginLat >= minLatitude && group.OriginLat <= maxLatitude &&
          group.OriginLng >= minLongitude && group.OriginLng <= maxLongitude) ||
        (group.OriginLat == null && group.MeetingLat != null && group.MeetingLng != null &&
          group.MeetingLat >= minLatitude && group.MeetingLat <= maxLatitude &&
          group.MeetingLng >= minLongitude && group.MeetingLng <= maxLongitude));
    }

    return groupQuery;
  }

  private static IQueryable<Group> ApplyKeyset(IQueryable<Group> groupQuery, CursorPosition? cursorPosition)
  {
    if (cursorPosition is null) return groupQuery;
    var cursorSortAt = cursorPosition.SortAt;
    var cursorId = cursorPosition.Id;
    return groupQuery.Where(group =>
      group.CreatedAt < cursorSortAt || (group.CreatedAt == cursorSortAt && group.Id.CompareTo(cursorId) < 0));
  }

  private static bool IsWithinRadius(Group group, double nearLatitude, double nearLongitude, double radiusMeters)
  {
    var anchorLatitude = group.OriginLat ?? group.MeetingLat;
    var anchorLongitude = group.OriginLng ?? group.MeetingLng;
    if (!anchorLatitude.HasValue || !anchorLongitude.HasValue) return false;
    return Geo.HaversineMeters(nearLatitude, nearLongitude, anchorLatitude.Value, anchorLongitude.Value) <= radiusMeters;
  }

  private string? ResolveSignedUrl(Guid groupId, string? mediaPath)
  {
    if (!GroupMediaPaths.IsValidCoverPath(groupId, mediaPath)) return null;
    var signedUrlResult = mediaStorage.CreateDownloadUrl(mediaPath!);
    return signedUrlResult.IsSuccess ? signedUrlResult.Value.Url : null;
  }
}
