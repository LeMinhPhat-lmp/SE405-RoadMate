using RoadMate.Domain.Common;

namespace RoadMate.Domain.Inventory;

public static class InventoryErrors
{
  public static readonly Error NotFound = Error.NotFound("INVENTORY_ITEM_NOT_FOUND", "Không tìm thấy vật dụng trong danh sách.");
  public static readonly Error LimitReached = Error.Conflict("INVENTORY_LIMIT_REACHED", "Đã đạt giới hạn tối đa 150 vật dụng.");
  public static readonly Error AssigneeNotInGroup = Error.Validation("ASSIGNEE_NOT_IN_GROUP", "Người được phân công không phải là thành viên đang hoạt động của nhóm.");
  public static readonly Error Forbidden = Error.Forbidden("INVENTORY_FORBIDDEN", "Bạn không có quyền thao tác vật dụng này.");
  public static readonly Error TemplateNotFound = Error.NotFound("TEMPLATE_NOT_FOUND", "Không tìm thấy mẫu danh sách vật dụng.");
  public static readonly Error AlreadyAssigned = Error.Conflict("INVENTORY_ITEM_ALREADY_ASSIGNED", "Vật dụng này đã có người nhận mang theo.");

  public static readonly Error InvalidScope = Error.Validation("INVALID_INVENTORY_SCOPE", "scope phải là: personal, shared.");
  public static readonly Error InvalidCategory = Error.Validation("INVALID_INVENTORY_CATEGORY", "category không hợp lệ.");
  public static readonly Error InvalidStatus = Error.Validation("INVALID_INVENTORY_STATUS", "status phải là: needed, packed, used, missing.");
  public static readonly Error InvalidName = Error.Validation("INVALID_INVENTORY_ITEM_NAME", "Tên vật dụng bắt buộc và tối đa 120 ký tự.");
  public static readonly Error InvalidQuantity = Error.Validation("INVALID_INVENTORY_QUANTITY", "Số lượng phải từ 1 đến 999.");
  public static readonly Error UnitTooLong = Error.Validation("INVENTORY_UNIT_TOO_LONG", "Đơn vị tối đa 30 ký tự.");
  public static readonly Error NotesTooLong = Error.Validation("INVENTORY_NOTES_TOO_LONG", "Ghi chú tối đa 500 ký tự.");
  public static readonly Error SuggestionRuleKeyTooLong = Error.Validation("SUGGESTION_RULE_KEY_TOO_LONG", "Mã gợi ý tối đa 64 ký tự.");
  public static readonly Error TripNotAttachedToGroup = Error.Conflict("TRIP_NOT_IN_GROUP", "Chuyến đi chưa gắn với nhóm nào để thao tác đồ dùng chung.");
  public static readonly Error CannotAssignPersonalItem = Error.Validation("CANNOT_ASSIGN_PERSONAL_ITEM", "Không thể phân công vật dụng cá nhân.");
  public static readonly Error InvalidBatch = Error.Validation("INVALID_INVENTORY_BATCH", "Danh sách vật dụng thêm hàng loạt không hợp lệ.");
}
