export const viOverrides: Record<string, string> = {
  // Actions
  'ra.action.add_filter': 'Thêm bộ lọc',
  'ra.action.add': 'Thêm',
  'ra.action.back': 'Quay lại',
  'ra.action.bulk_actions': '%{smart_count} mục đã chọn',
  'ra.action.cancel': 'Hủy',
  'ra.action.clear_array_input': 'Xóa danh sách',
  'ra.action.clear_input_value': 'Xóa giá trị',
  'ra.action.clone': 'Nhân bản',
  'ra.action.close': 'Đóng',
  'ra.action.close_menu': 'Thu gọn menu',
  'ra.action.confirm': 'Xác nhận',
  'ra.action.create': 'Tạo mới',
  'ra.action.create_item': 'Tạo %{item}',
  'ra.action.delete': 'Xóa',
  'ra.action.edit': 'Chỉnh sửa',
  'ra.action.expand': 'Mở rộng',
  'ra.action.export': 'Xuất CSV',
  'ra.action.list': 'Danh sách',
  'ra.action.open_menu': 'Mở menu',
  'ra.action.refresh': 'Làm mới dữ liệu',
  'ra.action.remove': 'Gỡ bỏ',
  'ra.action.remove_all_filters': 'Xóa bộ lọc',
  'ra.action.remove_filter': 'Gỡ bộ lọc này',
  'ra.action.save': 'Lưu',
  'ra.action.search': 'Tìm kiếm',
  'ra.action.select_all': 'Chọn tất cả',
  'ra.action.select_row': 'Chọn dòng này',
  'ra.action.show': 'Xem chi tiết',
  'ra.action.sort': 'Sắp xếp',
  'ra.action.undo': 'Hoàn tác',
  'ra.action.unselect': 'Bỏ chọn',
  'ra.action.toggle_theme': 'Đổi giao diện sáng/tối',
  'ra.action.select_columns': 'Chọn cột',

  // Auth
  'ra.auth.auth_check_error': 'Vui lòng đăng nhập để tiếp tục',
  'ra.auth.user_menu': 'Tài khoản quản trị',
  'ra.auth.username': 'Tên đăng nhập',
  'ra.auth.password': 'Mật khẩu',
  'ra.auth.sign_in': 'Đăng nhập',
  'ra.auth.sign_in_error': 'Đăng nhập thất bại, vui lòng thử lại',
  'ra.auth.logout': 'Đăng xuất',

  // Boolean
  'ra.boolean.true': 'Có',
  'ra.boolean.false': 'Không',
  'ra.boolean.null': '—',

  // Pages
  'ra.page.create': 'Tạo %{name}',
  'ra.page.dashboard': 'Tổng quan',
  'ra.page.edit': '%{name} #%{id}',
  'ra.page.error': 'Đã xảy ra sự cố',
  'ra.page.list': '%{name}',
  'ra.page.loading': 'Đang tải...',
  'ra.page.not_found': 'Không tìm thấy trang',
  'ra.page.show': 'Chi tiết %{name}',
  'ra.page.empty': 'Chưa có dữ liệu %{name}.',
  'ra.page.invite': 'Bạn có muốn tạo mới không?',
  'ra.page.access_denied': 'Không có quyền truy cập',

  // Navigation & Pagination
  'ra.navigation.no_results': 'Không tìm thấy kết quả phù hợp',
  'ra.navigation.no_filtered_results': 'Không có kết quả nào khớp với bộ lọc hiện tại.',
  'ra.navigation.clear_filters': 'Xóa tất cả bộ lọc',
  'ra.navigation.no_more_results': 'Trang %{page} vượt quá phạm vi dữ liệu.',
  'ra.navigation.page_out_of_boundaries': 'Trang %{page} không hợp lệ',
  'ra.navigation.page_out_from_end': 'Không thể đi tiếp sau trang cuối',
  'ra.navigation.page_out_from_begin': 'Không thể quay trước trang 1',
  'ra.navigation.page_range_info': '%{offsetBegin}–%{offsetEnd} / %{total}',
  'ra.navigation.partial_page_range_info': '%{offsetBegin}–%{offsetEnd} / hơn %{offsetEnd}',
  'ra.navigation.current_page': 'Trang %{page}',
  'ra.navigation.page': 'Đến trang %{page}',
  'ra.navigation.first': 'Trang đầu',
  'ra.navigation.last': 'Trang cuối',
  'ra.navigation.next': 'Trang sau',
  'ra.navigation.previous': 'Trang trước',
  'ra.navigation.page_rows_per_page': 'Số dòng mỗi trang:',
  'ra.navigation.skip_nav': 'Đi tới nội dung chính',

  // Sorting
  'ra.sort.sort_by': 'Sắp xếp theo %{field} %{order}',
  'ra.sort.ASC': 'tăng dần',
  'ra.sort.DESC': 'giảm dần',

  // Messages
  'ra.message.yes': 'Có',
  'ra.message.no': 'Không',
  'ra.message.are_you_sure': 'Bạn có chắc chắn muốn thực hiện?',
  'ra.message.about': 'Thông tin',
  'ra.message.not_found': 'Đường dẫn không tồn tại hoặc dữ liệu đã bị xóa.',
  'ra.message.loading': 'Đang tải dữ liệu, vui lòng chờ trong giây lát...',
  'ra.message.invalid_form': 'Dữ liệu nhập chưa hợp lệ. Vui lòng kiểm tra lại.',
  'ra.message.delete_title': 'Xóa %{name} #%{id}',
  'ra.message.delete_content': 'Bạn có chắc muốn xóa mục này?',
  'ra.message.error': 'Đã xảy ra lỗi khi hiển thị trang. Vui lòng thử tải lại.',
  'ra.message.details': 'Chi tiết',

  // Notifications
  'ra.notification.updated': 'Đã cập nhật thành công',
  'ra.notification.created': 'Đã tạo thành công',
  'ra.notification.deleted': 'Đã xóa thành công',
  'ra.notification.bad_item': 'Dữ liệu không hợp lệ',
  'ra.notification.item_doesnt_exist': 'Bản ghi không tồn tại',
  'ra.notification.http_error': 'Lỗi kết nối đến máy chủ',
  'ra.notification.data_provider_error': 'Lỗi tải dữ liệu từ máy chủ',
  'ra.notification.canceled': 'Đã hủy thao tác',
  'ra.notification.logged_out': 'Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.',
  'ra.notification.not_authorized': 'Bạn không có quyền truy cập tài nguyên này.',
};

export function translateViOverride(
  key: string,
  options?: Record<string, unknown>
): string | null {
  const template = viOverrides[key];
  if (!template) return null;
  if (!options) return template;
  return template.replace(/%\{([^}]+)\}/g, (_, placeholder: string) => {
    const val = options[placeholder];
    return val !== undefined && val !== null ? String(val) : '';
  });
}
