using RoadMate.Domain.Common;

namespace RoadMate.Domain.Admin;

public static class AdminErrors
{
  public const int MaxBanReasonLength = 500;
  public const int MaxAuditSummaryLength = 500;
  public const int MaxAuditMetadataLength = 4000;

  public static readonly Error AdminRequired = Error.Forbidden("ADMIN_REQUIRED", "Bạn cần quyền quản trị viên để thực hiện thao tác này.");
  public static readonly Error UserBanned = Error.Forbidden("USER_BANNED", "Tài khoản của bạn đã bị khóa bởi quản trị viên.");
  public static readonly Error InvalidRole = Error.Validation("INVALID_ROLE", "Vai trò không hợp lệ (chỉ chấp nhận user hoặc admin).");
  public static readonly Error BanReasonTooLong = Error.Validation("BAN_REASON_TOO_LONG", $"Lý do khóa tài khoản tối đa {MaxBanReasonLength} ký tự.");
  public static readonly Error CannotBanSelf = Error.Conflict("CANNOT_BAN_SELF", "Không thể tự khóa tài khoản của chính mình.");
  public static readonly Error CannotBanAdmin = Error.Conflict("CANNOT_BAN_ADMIN", "Không thể khóa tài khoản quản trị viên khác. Hãy hạ quyền trước.");
  public static readonly Error CannotDemoteSelf = Error.Conflict("CANNOT_DEMOTE_SELF", "Không thể tự hạ quyền quản trị viên của chính mình.");
  public static readonly Error CannotDemoteLastAdmin = Error.Conflict("CANNOT_DEMOTE_LAST_ADMIN", "Hệ thống phải còn ít nhất một quản trị viên đang hoạt động.");
  public static readonly Error UserNotBanned = Error.Conflict("USER_NOT_BANNED", "Tài khoản này hiện không bị khóa.");
  public static readonly Error UserAlreadyBanned = Error.Conflict("USER_ALREADY_BANNED", "Tài khoản này đã bị khóa trước đó.");
  public static readonly Error CommentNotFound = Error.NotFound("COMMENT_NOT_FOUND", "Không tìm thấy bình luận.");
  public static readonly Error AuditLogNotFound = Error.NotFound("AUDIT_LOG_NOT_FOUND", "Không tìm thấy nhật ký quản trị.");
  public static readonly Error NotDeleted = Error.Conflict("NOT_DELETED", "Bản ghi này chưa bị xóa.");
}
