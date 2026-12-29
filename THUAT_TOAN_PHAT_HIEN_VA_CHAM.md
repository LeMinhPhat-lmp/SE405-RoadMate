# RoadMate · Phát hiện va chạm và ngã xe máy

**Vì sao cùng một cú xóc 4,2 g, có lúc RoadMate chỉ hỏi “Bạn có ổn không?”, có lúc lại đếm ngược để báo người thân?** Ứng dụng xét cả chuyển động trước cú xóc, cách điện thoại xoay, tốc độ giảm và tư thế sau khi xe ổn định. Hai tình huống có thể cùng đạt 75 điểm nhưng dẫn đến hai quyết định khác nhau.

Tài liệu này mô tả mã trên nhánh `hotfix/mounted-crash-detection`, tương ứng mục 2.4.1, Bảng 2.29, Hình 2.22 và mục 5.2 của báo cáo. Các ví dụ là dữ liệu mô phỏng đã phát lại qua bộ phát hiện. Độ chính xác trên đường thực tế chưa được xác định.

## 1. Khi nào RoadMate báo người thân?

| Kết quả | Người lái nhận được gì? | Nếu không phản hồi trong 30 giây |
|---|---|---|
| Tiếp tục theo dõi | Không hiện câu hỏi về va chạm | Không tạo cảnh báo va chạm |
| Kiểm tra an toàn (`check`) | Rung ngắn, thông báo và câu hỏi | Tự đóng, không gửi yêu cầu hỗ trợ |
| Khẩn cấp (`emergency`) | Ứng dụng yêu cầu phát còi, rung, hiện thông báo và đếm ngược | Đưa yêu cầu loại `crash` vào hàng đợi gửi cảnh báo |

Ở cả hai mức có câu hỏi, **Tôi ổn** hủy sự kiện và **Cần giúp ngay** yêu cầu hỗ trợ ngay. Khi bật hướng dẫn bằng giọng nói, ứng dụng cũng đọc lời nhắc. Âm thanh, rung và thông báo phụ thuộc vào thiết bị và quyền đã cấp.

Bộ đếm 30 giây bắt đầu **sau khi có quyết định**. Chẳng hạn, nếu bộ phát hiện mất 5 giây để nhận diện va chạm, yêu cầu tự động có thể vào hàng đợi sau khoảng 35 giây kể từ cú xóc. Thời điểm người thân nhận tin còn phụ thuộc vào tọa độ, kết nối mạng và dịch vụ gửi tin. Ứng dụng không tự gọi số cấp cứu.

## 2. Các tình huống điển hình

Các ví dụ dùng độ nhạy **Trung bình (3,5 g)**, điện thoại gắn chắc trên xe, gia tốc kế và con quay hồi chuyển lấy mẫu mô phỏng mỗi 20 ms. Nếu có GPS, các mẫu tốc độ cách nhau 1 giây. Các mốc thời gian bên dưới tính từ lúc mở lượt đánh giá.

### Có đếm ngược tự động

| Tình huống | Dữ liệu minh họa | Kết quả phát lại |
|---|---|---|
| Đâm trực diện | Từ 40 km/h về 0 trong 2 giây, hai mẫu 4,2 g liên tiếp, có hai mẫu xác nhận dừng | 75 điểm, sau 5 giây |
| Trượt ngã khi vào cua | Đang chạy 30 km/h, đỉnh 2,8 g, xoay 3 rad/s, lệch 85° rồi dừng | 100 điểm, sau 2,5 giây |
| Ngã ở tốc độ thấp | Từ 12 km/h về 0 trong 2 giây, đỉnh 2,8 g, xoay 3 rad/s, lệch 90° | 80 điểm, sau 2,5 giây |
| Ngã rồi trượt dài | Đang chạy 50 km/h, đỉnh 2,8 g, xoay 3 rad/s, lệch 85°, rung trong 7 giây rồi dừng | 85 điểm, sau 8,3 giây |
| Va chạm liên tiếp | Từ 40 km/h về 0 trong 2 giây, hai cú sốc 4,2 g cách nhau 0,5 giây | 85 điểm, sau 5 giây |
| Mất GPS ngay sau khi ngã | Trước đó chạy 30 km/h, đỉnh 2,8 g, xoay 3 rad/s, lệch 85°, máy ổn định | 70 điểm, sau 2,5 giây |

### Chỉ hỏi thăm

| Tình huống | Điểm khác biệt | Kết quả phát lại |
|---|---|---|
| Chỉ một mẫu tăng vọt | Giống ca đâm trực diện nhưng chỉ một mẫu đạt 4,2 g, không xoay nhanh, không có cú sốc thứ hai | 75 điểm, hỏi sau 5 giây |
| Cú xóc mạnh rồi mất GPS | Trước đó chạy 40 km/h, đỉnh 4,2 g, không có dấu hiệu ngã hoặc mẫu tốc độ sau cú xóc | 45 điểm, hỏi sau 15 giây |
| Cú xóc vừa kèm giảm tốc | Từ 40 km/h về 0 trong 2 giây, đỉnh 2,8 g, tư thế không đổi | 60 điểm, hỏi sau 5 giây |
| Thiếu tốc độ trước khi ngã | Có hướng tham chiếu, xoay 3 rad/s, lệch 90°, đỉnh 2,8 g, chỉ có GPS sau khi dừng | 80 điểm, hỏi sau 5 giây |

**Thời điểm mất GPS rất quan trọng.** Nếu mất GPS sau khi xe bắt đầu ngã, chuyển động xoay và góc lệch có thể đủ để đếm ngược. Nếu thiếu tốc độ tin cậy ngay từ trước sự kiện, cả hai nhánh tự động đều bị loại.

### Tiếp tục theo dõi

- **Ổ gà hoặc gờ giảm tốc.** Xe đi từ 40 xuống 38 km/h sau cú xóc 4,2 g, tư thế phục hồi. Tốc độ còn 95% mức ban đầu.
- **Phanh dừng bình thường.** Gia tốc đỉnh 1,4 g, không xoay nhanh. Bộ phát hiện chưa mở lượt đánh giá.
- **Vào cua.** Máy có thể xoay nhanh, nhưng xe trở lại tư thế ban đầu và tiếp tục chạy.
- **Rung động cơ, đỗ xe hoặc tháo máy sau khi dừng.** Nếu mẫu tốc độ tin cậy mới nhất trước cú xóc dưới 3 km/h, ứng dụng bỏ qua sự kiện. Nên bật chế độ nghỉ trước khi tháo máy.

## 3. Cách xử lý tín hiệu

### Điều kiện hoạt động

Người lái xác nhận **Gắn trên giá đỡ xe máy** trước khi khởi hành. Điện thoại phải gắn chắc, giữ nguyên góc lắp trong chuyến đi. Ứng dụng không tự xác minh được độ chắc của giá đỡ. Thuật toán này không được thiết kế cho điện thoại cầm tay, để trong túi hoặc trong ba lô.

`TripRuntime` bật phát hiện khi đang theo dõi chuyến, ngoài chế độ nghỉ, chưa có cảnh báo khẩn cấp hoạt động và chưa có sự kiện va chạm chờ xử lý. Khi tắt hoặc bật lại bộ phát hiện, hệ thống xóa lịch sử để tránh trộn dữ liệu giữa hai lượt.

| Nguồn | Dữ liệu sử dụng | Cách xử lý |
|---|---|---|
| Gia tốc kế | Ba thành phần gia tốc, gồm trọng lực | Tính độ lớn theo g, đếm cú sốc và kiểm tra độ ổn định |
| Con quay hồi chuyển | Ba thành phần vận tốc góc, đơn vị rad/s | Ước lượng chuyển động xoay và cập nhật hướng trọng lực |
| GPS | Tốc độ, thời điểm đo và sai số | Xác định xe có chạy trước đó, giảm tốc, dừng hoặc tiếp tục chạy |

Ứng dụng yêu cầu hai cảm biến chuyển động lấy mẫu mỗi 20 ms, tương đương 50 Hz. Tần suất thực tế có thể khác. Bộ phát hiện giữ lịch sử tối đa 10 giây và dùng thời điểm đo của từng mẫu. Dữ liệu trùng hoặc ngược thời gian trong cùng một luồng bị bỏ qua.

### Mở lượt đánh giá

Với ba thành phần gia tốc đo bằng m/s², độ lớn tính theo g là `√(ax² + ay² + az²) / 9,81`. Giá trị này gồm trọng lực nên điện thoại đứng yên thường đo gần 1 g.

| Độ nhạy | Ngưỡng cú sốc mạnh T | Ngưỡng bắt đầu xét 0,78 × T |
|---|---:|---:|
| Nhạy | 3,0 g | 2,34 g |
| Trung bình | 3,5 g | 2,73 g |
| Ít nhạy | 4,0 g | 3,12 g |

Một mẫu gia tốc đạt **0,78 × T** hoặc tốc độ xoay đạt **2,2 rad/s** có thể mở lượt đánh giá. Bộ phát hiện bỏ qua nếu tốc độ tin cậy gần nhất dưới 3 km/h hoặc nếu thiếu cả tốc độ trước sự kiện lẫn hướng tham chiếu. Mốc 15 km/h chỉ dùng để cộng điểm.

Bộ lọc bổ sung dùng con quay để cập nhật hướng trọng lực giữa các mẫu, rồi hiệu chỉnh bằng gia tốc kế khi độ lớn lệch dưới 0,18 g so với 1 g. Hướng tham chiếu lấy từ mẫu gần nhất cách thời điểm mở lượt ít nhất 700 ms. Góc lệch khi máy ổn định được tính so với hướng đó, nên có thể dùng giá đỡ đặt ngang hoặc dọc.

### Xác định xe đã ổn định và đã dừng

Hai điều kiện này phục vụ hai mục đích khác nhau. Điện thoại có thể rất ổn định khi xe vẫn chạy đều.

- **Ổn định.** Trong 1,5 giây gần nhất cần ít nhất 12 mẫu gia tốc trải trên tối thiểu 1,3 giây. Độ lớn của vectơ trung bình phải lệch dưới 0,15 g so với 1 g. Trung bình bình phương khoảng cách từ từng vectơ đến vectơ trung bình phải dưới 0,035 g². Tốc độ xoay ghi nhận phải dưới 0,65 rad/s ở mọi mẫu. Khoảng trống gia tốc trên 250 ms hủy lượt đánh giá đang dở.
- **Tốc độ tin cậy.** Mẫu không quá 4 giây, có tốc độ hữu hạn và không âm, không phải vị trí giả lập, sai số vị trí tối đa 40 m. Nếu có số liệu sai số tốc độ, giá trị phải từ 0 đến 2 m/s. Không thay dữ liệu thiếu bằng 0 km/h.
- **Ghi nhận dừng.** Mẫu tốc độ tin cậy mới nhất được đo sau khi mở lượt và dưới 3 km/h. Một mẫu như vậy đủ để cộng điểm dừng.
- **Xác nhận dừng.** Hai mẫu tốc độ hợp lệ cuối cùng sau sự kiện đều dưới 3 km/h, cách nhau ít nhất 300 ms và còn trong hạn 4 giây. Nhánh va chạm cần bằng chứng này để tự động đếm ngược.
- **Giảm tốc đột ngột.** So sánh tốc độ trước với từng mẫu hợp lệ sau sự kiện, cách mẫu trước từ 0,3 đến 4 giây. Lấy mức giảm lớn nhất theo công thức `(v_trước − v_sau) / (3,6 × Δt)`, với tốc độ tính bằng km/h và thời gian tính bằng giây. Ngưỡng là 3 m/s².

## 4. Từ bằng chứng đến quyết định

### Bảng điểm

| Dấu hiệu | Điểm |
|---|---:|
| Đỉnh gia tốc đạt T | 30 |
| Đỉnh từ 0,78 × T đến dưới T | 15 |
| Tốc độ xoay cực đại từ 2,2 rad/s | 15 |
| Hướng trọng lực lệch từ 55° | 25 |
| Có ít nhất hai cú sốc riêng biệt | 10 |
| Ghi nhận dừng | 15 |
| Giảm tốc từ 3 m/s² | 15 |
| Tốc độ trước sự kiện trên 15 km/h | 5 |
| Máy ổn định | 10 |

Chỉ tính một trong hai dòng gia tốc. Hai mẫu lớn liền nhau có thể thuộc cùng một cú sốc. Để tính hai cú riêng biệt, gia tốc phải xuống dưới 0,78 × T rồi vượt ngưỡng trở lại, với hai lần vượt ngưỡng cách nhau ít nhất 160 ms. Điểm có thể vượt 100 và không biểu thị phần trăm xác suất tai nạn.

### Điều kiện mở đếm ngược

Bộ phát hiện bắt đầu đánh giá từ giây thứ 2,5 và có thể chờ tới mốc 15 giây. Khi máy chưa ổn định, hệ thống tiếp tục chờ. Từ giây thứ 5, nếu không có dấu hiệu ngã và tốc độ vẫn từ 3 km/h, đồng thời bằng ít nhất 85% tốc độ ban đầu, hệ thống loại sự kiện.

Để mở đếm ngược khẩn cấp, máy phải ổn định, tổng điểm từ 70, có tốc độ tin cậy trước sự kiện và thỏa ít nhất một trong hai nhánh sau. Nếu tốc độ tin cậy mới nhất sau sự kiện vẫn từ 3 km/h, hệ thống chưa cho phép đếm ngược tự động.

| Nhánh | Điều kiện bắt buộc | Bằng chứng bổ sung cần có |
|---|---|---|
| Ngã xe | Xoay từ 2,2 rad/s **và** lệch từ 55° | Đỉnh đạt 0,78 × T **hoặc** xác nhận dừng bằng hai mẫu |
| Va chạm | Đỉnh đạt T **và** xác nhận dừng bằng hai mẫu | Nhiều cú sốc, **hoặc** xoay nhanh, **hoặc** giảm tốc đột ngột kèm ít nhất hai mẫu gia tốc đạt 0,78 × T |

Nếu có dấu hiệu ngã, đếm ngược có thể bắt đầu từ giây thứ 2,5. Nếu chỉ có va chạm, mốc sớm nhất là giây thứ 5.

### Khi nào chỉ hỏi thăm?

Nếu chưa đủ điều kiện khẩn cấp và sự kiện chưa bị loại, bộ phát hiện chỉ hỏi khi có ít nhất một tổ hợp sau.

1. Có tốc độ trước sự kiện và cú sốc mạnh, kèm dấu hiệu dừng, thiếu tốc độ sau sự kiện hoặc giảm tốc đột ngột.
2. Gia tốc đạt ít nhất 0,78 × T, đã ghi nhận dừng và có giảm tốc đột ngột hoặc góc lệch từ 55°.
3. Xoay từ 2,2 rad/s và góc lệch từ 55°.
4. Cú sốc mạnh đi kèm xoay nhanh và nhiều cú sốc riêng biệt.

Câu hỏi có thể xuất hiện từ giây thứ 5 nếu đã ghi nhận dừng. Nếu chưa ghi nhận dừng, bộ phát hiện đợi tới mốc 15 giây. Nếu vẫn không đủ dấu hiệu hoặc chưa ổn định khi kết thúc lượt, ứng dụng tiếp tục theo dõi mà không hỏi.

### Hai ví dụ tính điểm

**Cùng 75 điểm, hai quyết định.** Xe giảm từ 40 km/h về 0 trong 2 giây, mức giảm tốc là 5,56 m/s². Cú sốc 4,2 g được 30 điểm, giảm tốc 15, dừng 15, ổn định 10 và tốc độ ban đầu 5. Nếu có hai mẫu gia tốc lớn và hai mẫu xác nhận dừng, nhánh va chạm đủ điều kiện. Nếu chỉ có một mẫu gia tốc lớn, không xoay nhanh và không có cú sốc thứ hai, ứng dụng chỉ hỏi.

**Ngã khi chạy 12 km/h.** Đỉnh 2,8 g được 15 điểm, xoay 3 rad/s được 15, lệch 90° được 25, dừng 15 và ổn định 10. Tổng là **80 điểm**. Với tốc độ trước sự kiện hợp lệ, nhánh ngã đủ điều kiện dù xe chạy chậm và đỉnh gia tốc dưới 3,5 g.

## 5. Từ lúc đếm ngược đến khi gửi yêu cầu

`CrashIncident` lưu thời hạn theo chuyến trên thiết bị. Nếu ứng dụng khởi động lại, hệ thống đối chiếu chuyến và thời hạn cũ. Hệ điều hành có thể trì hoãn xử lý khi ứng dụng bị tạm dừng. Việc khôi phục không bảo đảm gửi đúng giây thứ 30 khi tiến trình không chạy.

Khi phải gửi, `SafetyAlertController` lưu yêu cầu và dùng cùng mã `clientId` cho các lần thử lại. Lúc mở câu hỏi, ứng dụng có thể giữ vị trí dự phòng không quá 60 giây với sai số tối đa 40 m. Nếu chưa có tọa độ hoặc mạng, yêu cầu có thể phải chờ. Người lái có thể mở trình soạn SMS dự phòng và tự xác nhận gửi.

Với chuyến đi nhóm, tùy chọn **Báo va chạm trong nhóm** là riêng biệt. Ứng dụng chỉ thử gửi tin nhắn khi người dùng đã đồng ý và chuyến vẫn đang hoạt động, gắn với đúng nhóm đó. Tin nhắn nhóm vẫn còn sau khi đóng cảnh báo.

## 6. Các trường hợp có thể bỏ sót hoặc báo nhầm

| Tình huống | Giới hạn của thuật toán |
|---|---|
| Bị đâm từ phía sau khi đang chờ đèn đỏ | Tốc độ tin cậy trước sự kiện dưới 3 km/h khiến bộ phát hiện bỏ qua ngay từ đầu. |
| Xe tiếp tục chạy sau va chạm | Có thể bị loại theo quy tắc 85% hoặc không đủ bằng chứng dừng. |
| Người lái văng khỏi xe nhưng xe vẫn thẳng | Điện thoại chỉ phản ánh chuyển động của giá đỡ. |
| Ngã nhẹ, xoay chậm | Cả gia tốc và vận tốc góc có thể thấp hơn ngưỡng mở lượt. |
| Xe còn rung hoặc trượt sau 15 giây | Không đủ khoảng ổn định để kết luận. |
| Giá đỡ gãy hoặc điện thoại văng ra | Máy xoay, va đập rồi nằm yên có thể giống ngã xe, dẫn tới hỏi thăm hoặc đếm ngược nhầm. |
| Máy hỏng, thiếu mẫu hoặc mất con quay | Mất dữ liệu có thể hủy lượt hoặc làm mất bằng chứng xoay. |

## 7. Kiểm tra và phát lại

1. Dùng tài khoản thử nghiệm và người nhận đã đồng ý. Chuyến đi thật vẫn có thể phát cảnh báo thật khi đang ghi mẫu.
2. Khi đã đỗ an toàn, mở **Tôi → Debug Simulator → Ghi thử cảm biến trên giá đỡ**. Tắt tốc độ giả lập trước khi thu dữ liệu thật.
3. Bộ ghi giữ tối đa 25 giây gần nhất hoặc 8.000 mẫu trong bộ nhớ. Khi phát hiện sự kiện, ứng dụng giữ lại đoạn ghi. Dừng ghi, gắn nhãn đúng với tình huống quan sát được rồi chọn **Phát lại · Không gửi SOS** hoặc **Xuất JSON** trước khi kết thúc chuyến.
4. Tệp xuất dùng thời gian tương đối, không chứa tọa độ hay mã người dùng. Lưu từng đoạn với tên riêng. Kiểm tra các tình huống nguy hiểm bằng dữ liệu phát lại, không chủ động tạo va chạm.

Từ thư mục gốc của dự án, chạy các lệnh sau. Thay đường dẫn tệp JSON bằng đường dẫn bản ghi đã xuất.

```bash
cd frontend/roadmate
flutter test --no-pub test/mounted_crash_test.dart
dart tool/replay_crashes.dart /duong-dan/ban-ghi.json
```

Công cụ trả về danh sách `events` cùng kết quả theo ba độ nhạy trong `sensitivity`. Danh sách rỗng nghĩa là bộ phát hiện không đưa ra câu hỏi cho đoạn ghi đó. `elapsedMs` là thời gian từ lúc mở lượt đến quyết định, không phải thời gian gửi tin. Mô phỏng va chạm và phát lại không gửi SOS. Các chức năng khác trong Debug Simulator có thể dùng dịch vụ thật.

Mô hình Random Forest chỉ phục vụ so sánh ngoại tuyến. Quyết định trên điện thoại dùng các quy tắc trên. Để đánh giá thực địa, cần ghi riêng số giờ lái, số lần báo nhầm trên 100 giờ, số sự cố đã xác minh bị bỏ sót, độ trễ và tình trạng giao tin khi khóa màn hình.

## 8. Mã nguồn đối chiếu

- [Thuật toán, ngưỡng và cách cộng điểm](frontend/roadmate/lib/services/crash_detection_service.dart)
- [Thu nhận cảm biến và kiểm tra chất lượng GPS](frontend/roadmate/lib/services/trip_runtime.dart)
- [Đếm ngược và khôi phục sự kiện](frontend/roadmate/lib/services/crash_incident.dart)
- [Hàng đợi, tin nhắn nhóm và xác nhận giao tin](frontend/roadmate/lib/services/sos_service.dart)
- [Ghi và phát lại dữ liệu](frontend/roadmate/lib/services/crash_trace.dart)
- [Các ca kiểm thử cảm biến và cảnh báo](frontend/roadmate/test/mounted_crash_test.dart)
- [Công cụ phát lại](frontend/roadmate/tool/replay_crashes.dart) và [đánh giá mô hình ngoại tuyến](frontend/roadmate/tool/evaluate_crashes.py)
