namespace RoadMate.Application.Social.DTOs.Responses;

public sealed record TripLikeToggleResponse(bool Liked, int LikeCount);

public sealed record TripBookmarkToggleResponse(bool Bookmarked, int BookmarkCount);
