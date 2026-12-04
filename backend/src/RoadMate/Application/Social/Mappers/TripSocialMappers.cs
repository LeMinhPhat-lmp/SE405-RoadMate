using RoadMate.Application.Common;
using RoadMate.Application.Shared;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Application.Trips.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Social.Mappers;

public static class TripSocialMappers
{
  public static PublicRiderSummaryDto ToPublicRiderSummary(this User? user, Guid userId) => new(
    userId,
    user?.Name ?? string.Empty,
    user?.AvatarUrl,
    user?.VehicleType);

  public static TripVisibilityResponse ToVisibilityResponse(this Trip trip, string? coverMediaUrl) => new(
    trip.Id,
    EnumWire.ToWire(trip.Visibility),
    trip.PublishedAt.ToWire(),
    trip.ShareCaption,
    trip.CoverMediaPath,
    coverMediaUrl,
    TripTags.Parse(trip.TagsCsv));

  public static PublicTripCardDto ToPublicTripCard(
    this Trip trip,
    string? coverMediaUrl,
    bool isLikedByMe,
    bool isBookmarkedByMe) => new(
    trip.Id,
    trip.Title,
    trip.ShareCaption,
    coverMediaUrl,
    trip.OriginName,
    trip.DestName,
    trip.DistanceKm,
    trip.EtaMinutes,
    trip.PublishedAt.ToWire(),
    trip.StartTime.ToWire(),
    trip.EndTime.ToWire(),
    TripTags.Parse(trip.TagsCsv),
    trip.Owner.ToPublicRiderSummary(trip.OwnerId),
    trip.LikeCount,
    trip.CommentCount,
    trip.BookmarkCount,
    trip.CloneCount,
    isLikedByMe,
    isBookmarkedByMe);

  public static PublicTripDetailDto ToPublicTripDetail(
    this Trip trip,
    string? coverMediaUrl,
    bool isLikedByMe,
    bool isBookmarkedByMe) => new(
    trip.Id,
    trip.Title,
    EnumWire.ToWire(trip.Visibility),
    trip.ShareCaption,
    coverMediaUrl,
    new LocationResponse(trip.OriginName, trip.OriginLat, trip.OriginLng),
    new LocationResponse(trip.DestName, trip.DestLat, trip.DestLng),
    trip.Waypoints.OrderBy(waypoint => waypoint.Seq).Select(waypoint => waypoint.ToDto()).ToList(),
    trip.PlannedPolyline,
    trip.DistanceKm,
    trip.EtaMinutes,
    trip.AvoidHighway,
    trip.AvoidToll,
    trip.StartTime.ToWire(),
    trip.EndTime.ToWire(),
    trip.PublishedAt.ToWire(),
    trip.Stats?.ToDto(),
    TripTags.Parse(trip.TagsCsv),
    trip.Owner.ToPublicRiderSummary(trip.OwnerId),
    trip.SourceTripId,
    trip.LikeCount,
    trip.CommentCount,
    trip.BookmarkCount,
    trip.CloneCount,
    isLikedByMe,
    isBookmarkedByMe);

  public static TripCommentDto ToDto(this TripComment comment) => new(
    comment.Id,
    comment.TripId,
    comment.ParentCommentId,
    comment.Author.ToPublicRiderSummary(comment.AuthorId),
    comment.Content,
    comment.CreatedAt.ToWire());
}
