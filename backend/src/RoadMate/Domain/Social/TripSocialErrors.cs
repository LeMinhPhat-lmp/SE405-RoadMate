using RoadMate.Domain.Common;

namespace RoadMate.Domain.Social;

public static class TripSocialErrors
{
  public static readonly Error TripNotVisible = Error.NotFound("TRIP_NOT_VISIBLE", "Chuyến đi không tồn tại hoặc không ở chế độ công khai.");
  public static readonly Error CannotPublishActive = Error.Conflict("TRIP_CANNOT_PUBLISH_ACTIVE", "Không thể chia sẻ công khai chuyến đi đang diễn ra.");
  public static readonly Error TripNotFinished = Error.Conflict("TRIP_NOT_FINISHED", "Chỉ có thể chia sẻ chuyến đi đã hoàn thành.");
  public static readonly Error CommentNestingTooDeep = Error.Validation("COMMENT_NESTING_TOO_DEEP", "Chỉ hỗ trợ trả lời bình luận tối đa 1 cấp.");
  public static readonly Error CommentNotFound = Error.NotFound("COMMENT_NOT_FOUND", "Không tìm thấy bình luận.");
  public static readonly Error ForbiddenCommentDelete = Error.Forbidden("FORBIDDEN_COMMENT_DELETE", "Bạn không có quyền xoá bình luận này.");
  public static readonly Error InvalidVisibility = Error.Validation("INVALID_TRIP_VISIBILITY", "visibility phải là: private, followers, public.");
  public static readonly Error InvalidSort = Error.Validation("INVALID_SORT", "sort phải là: recent hoặc popular.");
  public static readonly Error InvalidDistanceRange = Error.Validation("INVALID_DISTANCE_RANGE", "Khoảng cách lọc không hợp lệ.");
  public static readonly Error InvalidTitle = Error.Validation("INVALID_TITLE", "Tên chuyến tối đa 200 ký tự.");
  public static readonly Error ShareCaptionTooLong = Error.Validation("SHARE_CAPTION_TOO_LONG", "Mô tả chia sẻ tối đa 2000 ký tự.");
  public static readonly Error CoverMediaPathTooLong = Error.Validation("COVER_MEDIA_PATH_TOO_LONG", "Đường dẫn ảnh bìa tối đa 512 ký tự.");
  public static readonly Error InvalidCoverMediaPath = Error.Validation("INVALID_COVER_MEDIA_PATH", "coverMediaPath không thuộc chuyến đi của bạn.");
  public static readonly Error TagsTooLong = Error.Validation("TAGS_TOO_LONG", "Danh sách thẻ tối đa 300 ký tự.");
  public static readonly Error CommentContentRequired = Error.Validation("COMMENT_CONTENT_REQUIRED", "Nội dung bình luận không được để trống.");
  public static readonly Error CommentContentTooLong = Error.Validation("COMMENT_CONTENT_TOO_LONG", "Nội dung bình luận tối đa 1000 ký tự.");
}
