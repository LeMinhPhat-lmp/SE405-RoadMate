# RoadMate · Kịch bản quay video từ đầu đến cuối

**Thời lượng dự kiến 16–19 phút sau khi dựng.** Mở đầu khi cả hai tài khoản đã đăng nhập. Một người có thể quay từng máy, sau đó ghép hai góc nhìn ở các cảnh có trao đổi. Các câu trong dấu ngoặc kép là lời thuyết minh gợi ý.

**Câu chuyện** — Mai lập kế hoạch đi Thủ Đức, tìm bạn đồng hành, chia đồ chung và dẫn đoàn. Minh tham gia, nhận mang bộ vá xe rồi lưu lại cung đường sau chuyến đi. Người thân theo dõi bằng trình duyệt. Đoạn cuối cho thấy quản trị viên xử lý nội dung thử nghiệm.

| Vai | Thiết bị | Cần có trước khi quay |
|---|---|---|
| A · Mai | Điện thoại chính | Tài khoản trưởng đoàn, ảnh đại diện mẫu, ảnh bìa, một video ngắn, pin đủ dùng |
| B · Minh | Điện thoại hoặc máy ảo thứ hai | Tài khoản khác, cùng máy chủ với A, chưa ở trong đoàn |
| C · Người thân | Cửa sổ trình duyệt riêng tư | Không cần tài khoản. Ẩn thanh địa chỉ khi ghi hình |
| D · Quản trị viên | Trình duyệt khác | Đã mở RoadMate Admin trên môi trường thử nghiệm, có dữ liệu dùng một lần |

## Phiếu nhắc đặt cạnh máy quay

| Đã quay | Mốc dựng | Góc máy | Hình cần có trước khi chuyển cảnh |
|---|---|---|---|
| ☐ | 00:00–02:00 | A | Trang chủ → Tôi → thay ảnh → tải lại → liên hệ và ngưỡng an toàn |
| ☐ | 02:00–04:15 | A | Tuyến có điểm dừng, nháp đã lưu, thời tiết và tỷ lệ hành lý thay đổi |
| ☐ | 04:15–05:55 | A → B → A | Đoàn còn mở → Minh xin vào → Mai duyệt → phòng có hai người |
| ☐ | 05:55–07:10 | A + B | Minh nhận bộ vá xe, Mai thấy tên Minh, tin nhắn có trích dẫn |
| ☐ | 07:10–08:35 | A + B | Đoàn xuất phát → từng người bật chia sẻ và bắt đầu → hai vị trí |
| ☐ | 08:35–09:35 | A + C | Trình duyệt xem được vị trí rồi mất quyền khi Mai thu hồi |
| ☐ | 09:35–11:00 | A | Tiện ích, AI theo chuyến, nghỉ chân, ảnh, ghi chú, video |
| ☐ | 11:00–13:00 | A + C | Cảm biến, cảnh báo thử, xác nhận liên lạc trên trang riêng |
| ☐ | 13:00–14:15 | B → A | Kết thúc từng chuyến, tổng kết, bản đồ ảnh, đóng đoàn |
| ☐ | 14:15–15:55 | A → B | Đăng bài → bình luận → sao chép → chuyển về riêng tư |
| ☐ | 15:55–17:25 | D → B | Kiểm duyệt, nhật ký thao tác và bản nháp mới của Minh |

## Chuẩn bị ngoài khung hình

- [ ] Chạy API và ứng dụng cùng phiên bản. Kiểm tra địa chỉ API của hai máy, trang theo dõi và Admin. Nếu bỏ trống cấu hình Flutter, ứng dụng có thể gọi máy chủ đã triển khai thay vì máy chủ đang xem log.
- [ ] Dùng dữ liệu thử. Cả A và B **không có chuyến đang chạy**. Cho phép vị trí chính xác, camera, ảnh và thông báo. Tắt xem trước tin nhắn cá nhân trên màn hình. Chỉ thao tác khi đứng yên. Có thể phát lại một tuyến GPS trên máy ảo, ghi rõ “GPS mô phỏng”.
- [ ] Chọn hành trình ngắn gần vị trí GPS thử. Ví dụ **Hồ Đá → Nhà Văn hóa Sinh viên ĐHQG-HCM → Trường ĐH Công nghệ Thông tin**. Đặt tên bản nháp **Khảo sát Thủ Đức**, tên đoàn **Thủ Đức sáng thứ Bảy**, tên chuyến của A **Một vòng Thủ Đức**. Nếu tìm địa chỉ không chính xác, chọn điểm trên bản đồ.
- [ ] Thử tìm địa điểm, tính đường, thời tiết, cuộc trò chuyện AI, ảnh đại diện và một ảnh nhật ký. Hai luồng ảnh dùng cách tải khác nhau. Xem [kiểm tra ảnh đại diện](frontend/roadmate/README.md#profile-and-personal-phone).
- [ ] Dùng riêng một môi trường có SMS và thông báo đẩy chuyển vào bộ ghi thử. Xác nhận cả hai kênh trước khi tạo cảnh báo. Chỉ đưa số do nhóm kiểm soát vào danh bạ. Nếu chưa chắc, bỏ các thao tác gửi, dùng **Cảm biến trực tiếp** và trang xác nhận mô phỏng ở cảnh 10. Không gọi số khẩn cấp.
- [ ] Không quay mật khẩu, mã mời còn hiệu lực, liên kết theo dõi, liên kết xác nhận, số điện thoại, biển số thật hoặc vị trí nhà. Dùng ảnh phong cảnh và thông tin mẫu. Giữ mỗi kết quả trên màn hình hai giây trước khi chuyển cảnh.

**Thứ tự cần giữ** — Lưu nháp trước khi lập nhóm. Duyệt thành viên khi nhóm còn mở. Sau khi trưởng đoàn cho xuất phát, từng người bắt đầu chuyến riêng. Chụp ảnh và thử liên kết khi chuyến đang chạy. Kết thúc chuyến trước khi đăng lên cộng đồng. Chờ Minh sao chép xong mới chuyển bài về riêng tư.

## 01 · 00:00–00:40 · Mở đầu ở Trang chủ

> “Sáng nay Mai muốn đi một vòng Thủ Đức. Bạn ấy cần chuẩn bị hành lý, tìm người đi cùng và để gia đình biết mình đang ở đâu.”

1. **A** mở **Trang chủ**, lướt qua thẻ chuyến sắp tới, chuyến gần đây và bốn tiện ích nhanh. Chạm từng thẻ ở thanh dưới, mở rồi đóng bảng **Tạo**, sau đó dừng tại **Tôi** ngoài cùng bên phải.
2. Quay lại Trang chủ, chạm ảnh ở góc trên để mở lại hồ sơ. Nếu quay thêm bản màn hình rộng, giữ nguyên một mục khi đổi kích thước để thấy thanh điều hướng chuyển sang bên.

**Cắt cảnh khi** hồ sơ Mai hiện ra. Không cần quay đăng ký hoặc đăng nhập.

## 02 · 00:40–02:00 · Hồ sơ, ảnh và liên hệ

> “Mai cập nhật ảnh để các thành viên nhận ra mình. Thông tin y tế và người nhận cảnh báo được thiết lập riêng.”

1. **A → Tôi → chạm ảnh → Chọn ảnh từ thư viện**. Kéo, phóng to, bấm **Dùng ảnh này**. Chờ thông báo thành công, chạm lại → **Xem ảnh đại diện**, phóng to rồi quay lại. Mở **Chụp ảnh mới** rồi hủy để chứng minh ảnh cũ vẫn còn. Tải lại hồ sơ và mở **Hồ sơ công khai**.
2. **Thông tin cá nhân** → sửa tên hiển thị, nhập số thử → **Lưu thông tin**. Nói rõ số nhập ở đây được lưu trên thiết bị. Vào **Thông tin y tế & xe** → chọn nhóm máu mẫu, ghi chú dị ứng, loại xe và biển số giả → lưu.
3. **Liên hệ khẩn cấp** → thêm người thân thử, chọn mối quan hệ, thứ tự ưu tiên và kênh nhận. Sửa lại thứ tự, mở màn hình **Gửi thử cảnh báo**. Chỉ bấm **Gửi thử ngay** khi cả hai kênh đã được cô lập.
4. **Ngưỡng cảnh báo & cài đặt** → thay độ nhạy va chạm, thời gian dừng lâu, bật hướng dẫn giọng nói. Chuyển giao diện tối rồi về sáng. Cho thấy lựa chọn ngôn ngữ ưu tiên. Giao diện hiện vẫn dùng tiếng Việt.

**Cắt cảnh khi** hồ sơ đã hiện ảnh và có liên hệ. Nếu ảnh chưa đổi, xem phần xử lý sự cố ở cuối trước khi quay tiếp.

## 03 · 02:00–03:20 · Chọn đường và lưu nháp

> “Trước khi hẹn đoàn, Mai xem dự báo, tìm chỗ đổ xăng và thử sắp xếp các điểm dừng.”

1. **A → Trang chủ → Thời tiết** → tìm Thủ Đức, lướt dự báo theo giờ. Mở **Tiện ích** → cấp vị trí, đổi bán kính, chuyển từ **Trạm xăng** sang **Sửa xe**. Chạm một ghim, xem địa chỉ và nút **Mở Google Maps**. Thử **Lập chuyến đến đây** rồi quay lại.
2. **Lập chuyến đi mới** → chọn **Vị trí hiện tại** hoặc điểm đi mẫu. Tìm điểm đến bằng gợi ý, thử **Tìm theo địa chỉ chính xác** hoặc **Chọn trên bản đồ → Chọn điểm này**. Mở lại ô tìm để thấy địa điểm gần đây.
3. **Thêm điểm dừng** hai lần, kéo đổi thứ tự, xóa điểm phụ. Mở **Tuỳ chọn tuyến** → thử tránh cao tốc và trạm thu phí. Đợi đường vẽ lại, chỉ vào quãng đường và thời gian → **Tiếp tục**.
4. **An toàn cho chuyến** → đặt tên **Khảo sát Thủ Đức**, chọn người nhận, giờ về trong tương lai và các ngưỡng cảnh báo → **Lưu nháp**. Trong **Chuyến đi**, mở **Sửa chuyến**, điều chỉnh một điểm rồi lưu lại.
5. Trên bản nháp mở **Thời tiết trên tuyến**, chuyển giữa điểm đi, điểm dừng, điểm đến. Chỉ vào mưa, gió và cảnh báo thực tế trên màn hình.

**Giữ bản nháp ở trạng thái chưa đi.** Chuyến chạy thật sẽ được tạo từ phòng nhóm ở cảnh 7.

## 04 · 03:20–04:15 · Hành lý cá nhân

> “Danh sách mẫu giúp Mai chuẩn bị nhanh. Món thiết yếu còn thiếu sẽ được kiểm tra trước khi đi.”

1. **A → Tôi → Chuyến đi → Khảo sát Thủ Đức → Hành lý** → **Dùng mẫu**. Áp dụng lại cùng mẫu, quay kết quả bỏ qua món trùng.
2. **Thêm đồ** → “Áo mưa xanh”, chọn danh mục, số lượng, đơn vị, đánh dấu **Thiết yếu**, nhập ghi chú. **Thêm nhiều** → nhập “Nước suối” và “Khăn giấy” trên hai dòng.
3. Mở menu của một món → **Sửa / phân công**, đổi số lượng. Chọn **Còn thiếu**, thử bộ lọc danh mục và trạng thái, bỏ lọc. Tích **Đã xếp**, quay tỷ lệ sẵn sàng thay đổi. Thử **Đã dùng** rồi xóa một món phụ.

**Giữ rõ** tên bản nháp trên màn hình. Hành lý cá nhân của bản nháp thuộc chuyến đó. Chuẩn bị đồ dùng chung trong phòng ở cảnh 6.

## 05 · 04:15–05:55 · Lập đoàn và tìm bạn đồng hành

> “Mai mở đoàn cho người đi cùng tuyến. Minh tìm thấy đoàn và xin tham gia. Mai quyết định ai được vào phòng.”

1. **A → Nhóm → Tạo nhóm** → nhập **Thủ Đức sáng thứ Bảy**, đặt điểm tập trung, giờ xuất phát sắp tới, điểm đến và điểm dừng như cảnh 3. Xem đường dự kiến rồi **Tạo phòng**. Kiểm tra hai đầu tuyến trong phòng. Có thể chỉnh bằng các biểu tượng cạnh từng điểm.
2. **A → menu phòng → Cài đặt nhóm** → **Công khai**, bật **Cần duyệt khi tham gia**. Thêm mô tả, ảnh bìa, tốc độ **Vừa phải**, tối đa 5 người, thẻ `thuduc, cuoituan`. Chọn **Liên kết chuyến nháp → Khảo sát Thủ Đức**. Lưu, kiểm tra lại giờ và lộ trình.
3. **B → Khám phá → Tìm đoàn** → tìm “Thủ Đức”. Mở bộ lọc theo thẻ, tốc độ, dung tích xe, ngày đi, chỗ trống, vị trí và bán kính. Nếu không có kết quả, bỏ lọc. Mở đoàn, xem hồ sơ trưởng đoàn và ảnh vừa đổi, kiểm tra yêu cầu về xe.
4. **B → Xin tham gia** → điền “Mình có bộ vá xe”, thông tin xe → **Gửi yêu cầu**. Mở **Yêu cầu của tôi** để thấy **Đang chờ**. Thử **Rút yêu cầu** rồi gửi lại một lần.
5. **A → Yêu cầu tham gia → Duyệt**. **B** tải lại, kiểm tra **Đã duyệt**, vào phòng từ **Nhóm**. Ghép hai màn hình cùng hiện hai thành viên.

**Chưa bấm Cả đoàn xuất phát.** Quay các nhánh từ chối, tham gia ngay và nhập mã bằng phòng phụ ở phần bổ sung để tránh thay đổi đoàn chính.

## 06 · 05:55–07:10 · Phân công và trò chuyện

> “Thay vì chỉ nhắn ai mang gì, nhóm ghi rõ người phụ trách và trạng thái từng món.”

1. **A → menu phòng → Đồ chung của nhóm** → thêm “Bộ vá xe” vào nhóm **Dụng cụ xe**, chọn **Thiết yếu** và **Chưa phân công**. Thêm “Túi sơ cứu”, giao cho Mai.
2. **B** mở cùng danh sách → menu “Bộ vá xe” → **Nhận mang** → tích đã xếp. **A** kéo tải lại, quay tên Minh và tỷ lệ sẵn sàng. Dùng **Sửa / phân công** để đổi người phụ trách túi sơ cứu, thử lọc theo tên. Nếu quay tình huống hai người cùng nhận, dùng món phụ, tải lại cả hai máy sau khi thấy báo lỗi.
3. **A và B → Chat nhóm**. Đặt hai màn hình cạnh nhau. A gõ “Minh đã mang bộ vá xe chưa?” và dừng một nhịp để B thấy trạng thái đang nhập. B nhấn giữ tin → **Trả lời** → “Mình xếp rồi nhé”. Quay chỉ báo trực tuyến và câu trả lời trích dẫn.
4. Gửi nhanh **Dừng nghỉ**, một ảnh và vị trí thử. Chạm tin vị trí để mở bản đồ. Nhấn giữ một tin do chính mình gửi → **Xoá tin nhắn**, quay kết quả trên máy còn lại.

**Cắt cảnh khi** hai người đã có tên trong phòng, đồ chung đã phân công và điểm đến đã đặt.

## 07 · 07:10–08:35 · Xuất phát và dẫn đường

> “Mai phát lệnh xuất phát. Mỗi người tự quyết định chia sẻ vị trí với đoàn và với người thân.”

1. **A → Cả đoàn xuất phát → Đồng ý**. Đợi trạng thái nhóm đổi. **Cả A và B** mở lại phòng → **Bắt đầu chuyến đi cùng đoàn**. A đặt tên **Một vòng Thủ Đức**, B dùng **Thủ Đức cùng Mai**.
2. Trên mỗi máy bật **Chia sẻ vị trí với Thủ Đức sáng thứ Bảy**. Riêng A bật **Chia sẻ vị trí realtime** cho người thân. Kiểm tra người nhận, giờ về, phát hiện va chạm và dừng lâu. Từng máy bấm **Bắt đầu ngay**. Chờ có vị trí GPS đầu tiên.
3. **A** quay đường màu xanh, hướng rẽ tiếp theo, tốc độ, quãng đường và giờ đến. Đổi hướng Bắc/hướng di chuyển, chuyển 2D/3D, thu phóng, chọn **Toàn tuyến → Cả đoàn → Định tâm** khi có đủ vị trí. Bật/tắt giọng nói, vào **Thêm → Giao diện bản đồ → Đêm** rồi trở về **Tự động**.
4. **B → Thêm → Đi nhóm** → mở phòng, cho thấy khoảng cách, pin, thời điểm cập nhật. Tắt rồi bật **Chia sẻ vị trí chuyến đang đi**. Vị trí cũ có thể còn hiển thị tối đa năm phút. Chờ lượt cập nhật tiếp theo rồi quay lại bản đồ.
5. **A → Thêm → Hành lý** → chuyển **Cá nhân / Cả nhóm** nếu chuyến đã gắn đoàn. Kiểm tra Minh đang mang bộ vá xe. Mở **Đổi giờ về**, chọn giờ muộn hơn trong tương lai.

**Điểm kiểm tra** — Cả hai máy đều có chuyến đang chạy. Đóng màn hình dẫn đường bằng nút quay lại chỉ để chuyển tab. Chọn **Tôi → Chuyến đi → Mở dẫn đường** để trở lại. Chưa chọn **Kết thúc**.

## 08 · 08:35–09:35 · Người thân theo dõi và thu hồi quyền xem

> “Người thân mở liên kết trên trình duyệt mà không cần cài ứng dụng. Mai có thể thu hồi liên kết khi muốn.”

1. **A → Thêm → Chia sẻ link theo dõi** hoặc **Chia sẻ lại link theo dõi**. Sao chép vào kênh riêng. Cắt khỏi video đoạn chia sẻ có mã thật.
2. **C** mở liên kết trong cửa sổ riêng tư. Quay trạng thái, vị trí và thời điểm cập nhật. Kéo bản đồ, đổi mức phóng, bấm **Toàn tuyến → Về vị trí**. Đợi một lần làm mới. Có thể quay thêm **Trang chủ → Theo dõi → dán liên kết → Mở chuyến được chia sẻ** trên ứng dụng.
3. **A → Thêm → Thu hồi link theo dõi → Thu hồi**. **C** mở lại liên kết cũ ở cửa sổ mới, quay kết quả không thể tiếp tục theo dõi. Nếu cần cảnh đang theo dõi ở cuối chuyến, A chia sẻ lại và C mở **liên kết mới**.

**Lưu ý** — Liên kết xem chuyến không cấp quyền xác nhận đã liên lạc. Cảnh 10 dùng một đường dẫn riêng.

## 09 · 09:35–11:00 · Tiện ích dọc đường, trợ lý và nghỉ chân

> “Giữa đường, đoàn muốn tìm cây xăng và chọn nơi nghỉ. Mai kiểm tra thời tiết rồi lưu lại một kỷ niệm.”

1. **A → Thêm → Tên đường** → xem địa chỉ hiện tại, khoảng cách và thời gian đến từng điểm còn lại. Chọn **Thời tiết** để kiểm tra mưa và gió tại điểm dừng.
2. **Thêm → Tiện ích** → chọn **Trạm xăng** hoặc **Quán ăn**, mở ghim → **Thêm làm điểm dừng tiếp theo**. Quay hướng dẫn sau khi tính lại đường. Nếu muốn giữ hai tuyến giống nhau, quay thao tác này ở chuyến phụ.
3. **Thêm → RoadMate AI** → quay tên chuyến liên kết → chọn **Tóm tắt lộ trình của tôi**. Hỏi tiếp “Gợi ý một điểm nghỉ trước khi tới đích”, sao chép câu trả lời, mở **Lịch sử trò chuyện** và chọn lại đoạn chat. Tạo cuộc trò chuyện mới, gửi một câu ngắn rồi xóa cuộc thử trong lịch sử. Từ Trang chủ cũng có thể mở AI khi chưa chạy chuyến.
4. **Thêm → Nghỉ chân → 30 phút**. Cho thấy bộ đếm, dòng tạm tắt cảnh báo dừng lâu, gia hạn **+15 phút**. Chọn **Chụp ảnh lưu vào nhật ký** rồi **Ghi chú nhanh**, nhập “Đã kiểm tra lốp tại điểm nghỉ”, chọn cảm xúc, lưu và bấm **Tiếp tục hành trình**.
5. Từ bản đồ mở **Thêm → Ghi chú** để tạo một ghi chú phụ. Đóng bản đồ, mở **Tôi → Nhật ký → Nhật ký chuyến đang đi**, thêm video ngắn từ **Tuỳ chọn nhật ký → Thêm video**. Chỉ quay sau khi ảnh và ghi chú đã xuất hiện.

## 10 · 11:00–13:00 · An toàn và xác nhận liên lạc

> “RoadMate cho người lái thời gian xác nhận mình vẫn ổn. Khi cần hỗ trợ, người thân có thể xác nhận đã liên lạc được.”

**Cảnh độc lập, không cần gửi cảnh báo** — Quay trước khi xuất phát hoặc sau khi cả hai đã kết thúc rồi chèn vào đây. **Tôi → Cảm biến trực tiếp → Tại chỗ**. Cho thấy dữ liệu gia tốc, chọn **40 → 0 km/h → Bắt đầu thử**, nhấc máy nhẹ rồi giữ yên. So sánh với **40 → 40 km/h**. Có thể quay thêm **Đi bộ · GPS** ngoài trời. Dùng chức năng này để minh họa cảm biến, không thả hoặc va đập điện thoại.

**Đoạn có chuyến đang chạy, chỉ quay trên môi trường cô lập gửi tin** — Đặt chú thích “Tình huống mô phỏng”. Đóng bản đồ, vào **A → Tôi → Debug Simulator**. Hoàn thành và đóng từng tình huống trước khi sang tình huống tiếp theo.

| Thao tác | Khung hình cần giữ |
|---|---|
| Bật **Dùng tốc độ giả lập**, chỉnh thanh tốc độ rồi tắt | Tốc độ thay đổi. Muốn thấy vị trí di chuyển cần phát tuyến GPS riêng |
| **Giả lập mất sóng**, cho GPS phát thêm điểm → **Có mạng lại** | Số điểm chờ tăng rồi giảm sau khi đồng bộ. Đợi hết điểm chờ trước khi kết thúc chuyến |
| **Giả lập dừng lâu → Tôi ổn, đi tiếp** | Màn hình hỏi thăm, các lựa chọn nghỉ và trở lại chuyến |
| **Giả lập va chạm → Tôi ổn** trước khi hết giờ | Đồng hồ đếm ngược, thao tác hủy. Cắt âm báo lớn trong bản dựng |
| **Cảnh báo server** nếu backend bật trình mô phỏng | Kết quả chạy thử phía máy chủ và dòng nhật ký tương ứng |
| **Giả lập pin yếu** | Mức pin mô phỏng 12% và kết quả trong log. Thao tác này gửi yêu cầu tạo cảnh báo thật |
| **Màn SOS** hoặc **Tôi → SOS khẩn cấp** | Danh sách người nhận, nút giữ 3 giây, phím gọi nhanh. Không bấm gọi hoặc gửi SMS thủ công |

**Nếu có hệ thống nhận tin thử** — Giữ SOS 3 giây một lần. Quay tiến trình gửi, trạng thái từng kênh, thông tin y tế và vị trí. Thử **Thu nhỏ**, mở lại cảnh báo. C mở liên kết riêng `/ack/…` của liên hệ thử sau khi đã liên lạc với A → **Đã liên lạc được**. Tải lại để thấy **Đã xác nhận liên lạc**. Trên A quay trạng thái người nhận rồi chọn **Tôi đã an toàn – dừng cảnh báo**. Dùng **Báo nhầm** cho một lần thử riêng. Xác nhận của C chỉ dừng nhắc cho C.

**Nếu không có hệ thống nhận tin thử** — Dừng ở màn hình trước khi gửi. Trên máy tính chạy lệnh sau, quay trang mô phỏng trong một cảnh riêng và ghi rõ “Dữ liệu mẫu”. Trang này độc lập với hai điện thoại.

```bash
cd frontend/roadmate
bash tool/tracking.sh demo
```

- [Theo dõi chuyến mẫu](http://127.0.0.1:8080/track/00000000000000000000000000000000) · kéo bản đồ, quay về vị trí và chờ cập nhật.
- [Xác nhận mẫu](http://127.0.0.1:8080/ack/11111111111111111111111111111111) · bấm **Đã liên lạc được** rồi tải lại. Dừng bằng Ctrl+C, khởi động lại để quay lại từ đầu.

**Trước khi cắt** — Tắt tốc độ giả lập, khôi phục mạng, thoát nghỉ chân và đảm bảo không còn cảnh báo hoạt động. Nếu muốn minh họa mất tín hiệu kéo dài, về trễ hoặc lệch tuyến, mở một bản ghi thử đã chuẩn bị trong lịch sử hoặc Admin. Chỉ mô tả trạng thái quan sát được.

## 11 · 13:00–14:15 · Kết thúc và xem nhật ký

> “Sau chuyến đi, mỗi người có bản tổng kết và nhật ký của riêng mình.”

1. **B rồi A → Tôi → Chuyến đi → Mở dẫn đường → Kết thúc chuyến đi → Kết thúc**. Quay màn hình tổng kết của A với quãng đường, thời gian lái, điểm dừng, tốc độ, độ cao và cảnh báo. Bấm **Chia sẻ** để xem nội dung chia sẻ thông thường rồi đóng bảng hệ thống.
2. **A → Xem nhật ký**. Đổi ngày nếu có nhiều ngày, chuyển **Timeline → Bản đồ ảnh**, mở **Tất cả kỷ niệm**. Phát video. Chọn bút chì trên một ghi chú để sửa nội dung, địa điểm, cảm xúc và đánh giá. Nhấn giữ ghi chú phụ ở cảnh 9 để xóa.
3. Mở menu nhật ký → **Lịch sử cảnh báo**, chọn một bản ghi để xem thời gian, vị trí và trạng thái. Kiểm tra **Hành lý** rồi trở về nhật ký.
4. **A → Nhóm → phòng chính → Kết thúc nhóm** sau khi hai chuyến riêng đã dừng. Quay mục **Đã kết thúc**. Nếu cần cảnh người thân thấy chuyến kết thúc, dùng liên kết còn hiệu lực từ cảnh 8.

**Điểm kiểm tra** — Nhật ký của A có ảnh, ghi chú và video. Menu đã hiện **Chia sẻ lên cộng đồng**.

## 12 · 14:15–15:55 · Chia sẻ, khám phá và sao chép

> “Minh muốn đi lại cung đường này. Lưu giúp tìm lại bài đăng, còn sao chép tạo ra một bản kế hoạch Minh có thể tự sửa.”

1. **A → Tôi → Nhật ký → Một vòng Thủ Đức → Tuỳ chọn nhật ký → Chia sẻ lên cộng đồng**. Kiểm tra điểm dừng, tọa độ, nội dung và ảnh trước khi công khai. Chọn **Cộng đồng**, nhập “Một buổi sáng quanh làng đại học”, thêm thẻ `thuduc, cuoituan` và ảnh bìa, lưu. Mở lại từ **Tổng kết & chia sẻ** để thấy thiết lập đã lưu.
2. **B → Khám phá → Cung đường**. Tìm “Một vòng Thủ Đức”. Thử lọc theo thẻ, quãng đường, đổi **Mới nhất / Phổ biến**, bỏ lọc và tải thêm khi có nhiều bài. Chọn **Thích** và **Lưu** ngay trên thẻ. Sang **Đã lưu** để kiểm tra.
3. **B** mở chi tiết → xem tuyến, các điểm, kỷ niệm, hồ sơ Mai và danh sách chuyến công khai. Bình luận “Điểm nghỉ có chỗ đổ xăng không?”. **A** mở bình luận → **Trả lời**, nhập phản hồi và gửi. **B** tải lại, bấm **Xem phản hồi** để quay câu trả lời. Tạo một bình luận phụ và tự xóa.
4. **B → Sao chép thành chuyến nháp** → đặt tên “Thủ Đức lần hai” → **Tạo bản nháp**. Vào **Chuyến đi**, mở bản nháp, sửa một điểm, lưu. Quay lại **Đã lưu**, bỏ lưu và bỏ thích. Bản nháp vẫn ở **Chuyến đi**.
5. **A** đổi hoặc bỏ bìa, chọn **Chỉ mình tôi** rồi lưu. **B** tải lại danh sách công khai và kiểm tra bản nháp vẫn còn. Không giới thiệu tùy chọn người theo dõi như một tính năng đang hoạt động.

**Câu kết cho bản chỉ quay di động** — “Mai đã về an toàn. Minh có kế hoạch mới và có thể bắt đầu hành trình của riêng mình.”

## 13 · 15:55–17:25 · Cổng quản trị

> “Quản trị viên theo dõi sự cố và kiểm duyệt nội dung. Các quyết định được ghi lại để đối chiếu.”

Dùng **D** và các bản ghi thử riêng. Chuẩn bị sẵn một cảnh báo mở, một chuyến công khai, một nhóm đang mở và một bình luận thử. Không dùng phòng chính đã đóng hoặc chuyến vừa chuyển về riêng tư.

1. **Dashboard** → chỉ số người dùng, chuyến, nhóm, cảnh báo mở và khẩn cấp, biểu đồ bảy ngày, nhật ký gần đây.
2. **Cảnh báo** → lọc đang mở và SOS/va chạm, xem tọa độ, người gửi và trạng thái. Giải quyết hoặc hủy một bản ghi thử, kiểm tra bộ đếm.
3. **Người dùng** → tìm tài khoản mẫu, mở hồ sơ và thống kê. Mở hộp thoại khóa, nhập lý do rồi hủy. Minh họa cấp/thu quyền ở bước xác nhận. Nếu cần quay kết quả, dùng tài khoản phụ được phép quản trị và hoàn tác ngay.
4. **Chuyến đi / Nhóm / Bình luận** → xem chi tiết, mở thao tác ngừng công khai, đóng nhóm, xóa và khôi phục trên bản ghi dùng một lần. Với bình luận chỉ quay đến xác nhận xóa nếu cần giữ dữ liệu.
5. **Nhật ký quản trị** → tìm hành động vừa thực hiện, mở chi tiết, đối chiếu người thao tác, đối tượng và thời điểm. Kết bằng cảnh **B** mở lại “Thủ Đức lần hai”.

## Cảnh bổ sung để quay đủ các nhánh

| Quay riêng | Trình tự và kết quả |
|---|---|
| Nhóm riêng và mã mời | A tạo phòng phụ riêng tư, mở **Mời bạn bè** rồi **Đổi mã mời**. B nhập mã mới gồm 6 ký tự tại **Nhóm → Nhập mã → Tham gia**. Quay **Rời nhóm** → vào lại. A thử **Xoá khỏi nhóm**, B tải lại. Che mã khi dựng |
| Từ chối và vào ngay | Dùng đoàn phụ còn mở. B gửi yêu cầu, A chọn **Từ chối** kèm lý do. B kiểm tra **Yêu cầu của tôi**. A tắt điều kiện cần duyệt, B thử **Tham gia ngay** từ đoàn công khai còn chỗ |
| Chạy một mình | Sau cảnh 12, B bắt đầu từ bản nháp sao chép để thấy lựa chọn an toàn cá nhân. Giữ chế độ chia sẻ tắt, mở bản đồ rồi kết thúc. Nếu quay cảnh mở lại ứng dụng bên dưới, thực hiện trước khi kết thúc. Dùng một bản nháp phụ khác để quay **Xoá chuyến nháp** |
| Mở lại ứng dụng | Trong chuyến phụ, đợi có vị trí rồi chuyển sang ứng dụng khác và quay lại. Sau đó mở lại RoadMate từ đầu, kiểm tra thẻ chuyến đang chạy và **Mở dẫn đường**. Dừng chuyến khi xong |
| Lệch tuyến và tách đoàn | Trong môi trường thử, phát hai tuyến GPS có đoạn tách nhau rồi nhập lại. Quay thông báo khoảng cách trên bản đồ đoàn, chỉ dẫn tính lại đường và trạng thái khi hai máy trở về tuyến. Không di chuyển ngoài thực địa để tạo sự cố |
| Mất kết nối trò chuyện | Cả hai ở phòng phụ. Tạm ngắt mạng thật trên máy B trong lúc không chạy chuyến. A gửi một tin. Kết nối lại B, mở phòng và đối chiếu lịch sử. Nút giả lập mất sóng GPS không thay thế bước này |
| Xóa ảnh và liên hệ | Sau cảnh cộng đồng, A mở ảnh → **Xoá ảnh đại diện** → hủy một lần rồi xác nhận. Quay chữ viết tắt, tải lại. Mở liên hệ thử → sửa → xóa. Khôi phục ảnh nếu cần quay lại |
| Đóng bản quay | Chuyển dữ liệu mẫu về riêng tư, kiểm tra cả hai máy hết chuyến, khôi phục cấu hình cảnh báo và giao diện. Dừng trang mô phỏng. Xem lại video để che thông tin nhạy cảm |

## Nếu bị kẹt khi quay

| Hiện tượng | Kiểm tra nhanh |
|---|---|
| Chọn ảnh xong không thấy log | Phải bấm **Dùng ảnh này**. Bản mới gọi `PUT /api/v1/me/avatar`. Kiểm tra địa chỉ máy chủ, phiên đăng nhập và bản cài trên máy. Xóa ảnh dùng `PUT /api/v1/me` |
| API báo 404/405, 503 hoặc từ chối ghi ảnh | 404/405 thường do phiên bản API hoặc đường dẫn. Với `STORAGE_NOT_CONFIGURED` kiểm tra cấu hình backend. Với `AVATAR_STORAGE_DENIED` kiểm tra quyền ghi của tài khoản dịch vụ trên đúng bucket. Khi hết 25 giây hãy tải lại hồ sơ để biết ảnh đã lưu hay chưa |
| Không thấy đoàn | Nhóm phải còn mở, công khai, chưa xuất phát. Bỏ bộ lọc, kiểm tra chỗ còn trống, dùng B thay cho tài khoản trưởng đoàn |
| Không thấy bạn trên bản đồ | Kiểm tra từng người đã bắt đầu chuyến, bật chia sẻ với đoàn và gửi được GPS. Chờ cập nhật. Chia sẻ bằng liên kết là tùy chọn riêng |
| Không thấy nút đăng bài | Kiểm tra đúng nhật ký của chủ chuyến và chuyến đã kết thúc. Dừng phòng nhóm không thay cho thao tác kết thúc chuyến cá nhân |
| Muốn quay phiên bản ngắn | Giữ các cảnh 01–09, rút cảnh 10 còn cảm biến và xác nhận mẫu, kết ở cảnh 12. Đưa quản trị và các nhánh còn lại vào phụ lục |
