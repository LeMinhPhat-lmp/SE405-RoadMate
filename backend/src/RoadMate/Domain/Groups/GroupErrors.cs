using RoadMate.Domain.Common;

namespace RoadMate.Domain.Groups;

public static class GroupErrors
{
  /// <summary>Also used when the caller is not a member, so the group's existence is not leaked.</summary>
  public static readonly Error NotFound = Error.NotFound("GROUP_NOT_FOUND", "Không tìm thấy nhóm.");
  public static readonly Error CodeNotFound = Error.NotFound("GROUP_CODE_NOT_FOUND", "Mã nhóm không tồn tại.");
  public static readonly Error InvalidCode = Error.Validation("INVALID_GROUP_CODE", "Mã nhóm gồm 6 ký tự chữ/số.");
  public static readonly Error NotLeader = Error.Forbidden("NOT_GROUP_LEADER", "Chỉ trưởng đoàn mới thực hiện được thao tác này.");
  public static readonly Error Closed = Error.Conflict("GROUP_CLOSED", "Nhóm đã kết thúc.");
  public static readonly Error MemberNotFound = Error.NotFound("MEMBER_NOT_FOUND", "Người này không ở trong nhóm.");
  public static readonly Error CannotRemoveSelf = Error.Validation("CANNOT_REMOVE_SELF", "Muốn rời nhóm hãy dùng chức năng rời nhóm.");
  public static readonly Error InvalidDepartTime = Error.Validation("INVALID_DEPART_TIME", "Giờ xuất phát phải ở tương lai.");
  public static Error Full(int maximumMembers) => Error.Conflict("GROUP_FULL", $"Nhóm đã đủ {maximumMembers} thành viên.");
  public static readonly Error NotPublic = Error.Forbidden("GROUP_NOT_PUBLIC", "Nhóm này không ở chế độ công khai.");
  public static readonly Error GroupNotOpen = Error.Conflict("GROUP_NOT_OPEN", "Nhóm hiện không mở nhận thành viên.");
  public static readonly Error AlreadyMember = Error.Conflict("ALREADY_GROUP_MEMBER", "Bạn đã là thành viên của nhóm này.");
  public static readonly Error JoinRequestAlreadyPending = Error.Conflict("JOIN_REQUEST_ALREADY_PENDING", "Bạn đã có yêu cầu tham gia đang chờ duyệt.");
  public static readonly Error JoinRequestNotPending = Error.Conflict("JOIN_REQUEST_NOT_PENDING", "Yêu cầu tham gia không còn ở trạng thái chờ duyệt.");
  public static readonly Error JoinRequestNotFound = Error.NotFound("JOIN_REQUEST_NOT_FOUND", "Không tìm thấy yêu cầu tham gia.");
  public static readonly Error JoinRequestForbidden = Error.Forbidden("JOIN_REQUEST_FORBIDDEN", "Bạn không có quyền thao tác yêu cầu tham gia này.");
  public static readonly Error InvalidMaxMembers = Error.Validation("INVALID_MAX_MEMBERS", "Số thành viên tối đa phải từ 2 đến 20 và không nhỏ hơn số thành viên hiện tại.");
  public static readonly Error InvalidVisibility = Error.Validation("INVALID_GROUP_VISIBILITY", "visibility phải là: private, public.");
  public static readonly Error InvalidRidePace = Error.Validation("INVALID_RIDE_PACE", "pace phải là: chill, moderate, fast.");
  public static readonly Error InvalidJoinRequestStatus = Error.Validation("INVALID_JOIN_REQUEST_STATUS", "status phải là: pending, approved, rejected, cancelled.");
  public static readonly Error InvalidMinBikeCc = Error.Validation("INVALID_MIN_BIKE_CC", "Dung tích xi-lanh tối thiểu không hợp lệ.");
  public static readonly Error InvalidRadius = Error.Validation("INVALID_RADIUS", "Bán kính tìm kiếm phải lớn hơn 0 và tối đa 500 km.");
  public static readonly Error DescriptionTooLong = Error.Validation("DESCRIPTION_TOO_LONG", "Mô tả nhóm tối đa 1000 ký tự.");
  public static readonly Error CoverMediaPathTooLong = Error.Validation("COVER_MEDIA_PATH_TOO_LONG", "Đường dẫn ảnh bìa tối đa 512 ký tự.");
  public static readonly Error InvalidCoverMediaPath = Error.Validation("INVALID_MEDIA_PATH", "Đường dẫn ảnh bìa không thuộc nhóm này.");
  public static readonly Error PlaceNameTooLong = Error.Validation("PLACE_NAME_TOO_LONG", "Tên địa điểm tối đa 200 ký tự.");
  public static readonly Error TagsTooLong = Error.Validation("TAGS_TOO_LONG", "Danh sách thẻ tối đa 300 ký tự.");
  public static readonly Error MessageTooLong = Error.Validation("JOIN_MESSAGE_TOO_LONG", "Lời nhắn tối đa 500 ký tự.");
  public static readonly Error BikeSnapshotTooLong = Error.Validation("BIKE_SNAPSHOT_TOO_LONG", "Thông tin xe tối đa 120 ký tự.");
  public static readonly Error RejectionReasonTooLong = Error.Validation("REJECTION_REASON_TOO_LONG", "Lý do từ chối tối đa 300 ký tự.");
  public static readonly Error InvalidMessagePayload = Error.Validation("INVALID_MESSAGE_PAYLOAD", "Nội dung tin nhắn không hợp lệ.");
  public static Error InvalidMessage(string message) => Error.Validation("INVALID_MESSAGE_PAYLOAD", message);
  public static readonly Error ReplyTargetNotFound = Error.NotFound("REPLY_TARGET_NOT_FOUND", "Không tìm thấy tin nhắn được trả lời trong nhóm.");
  public static readonly Error MessageNotFound = Error.NotFound("GROUP_MESSAGE_NOT_FOUND", "Không tìm thấy tin nhắn trong nhóm.");
  public static readonly Error ForbiddenMessageDelete = Error.Forbidden("FORBIDDEN_MESSAGE_DELETE", "Chỉ người gửi hoặc trưởng đoàn mới có thể xoá tin nhắn này.");
}
