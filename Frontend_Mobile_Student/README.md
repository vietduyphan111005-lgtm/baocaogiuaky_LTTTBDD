# Readline Student (Flutter)

Ứng dụng Flutter riêng cho sinh viên MSSV `2380600375`. Ứng dụng mở thẳng vào danh sách đề, bỏ qua màn hình đăng nhập, không import giao diện Giảng viên và không có role switcher. Theme sáng theo Figma (nền xám nhạt, card trắng, tím Readline).

## Chạy lần đầu

Yêu cầu Flutter SDK và Android Studio/Xcode phù hợp nền tảng. Tại thư mục này:

```powershell
flutter create --platforms android,ios,web .
if (!(Test-Path .env)) { Copy-Item .env.example .env }
flutter pub get
flutter run
```

Với Android Emulator, `.env` mặc định dùng `https://10.0.2.2:44311` để trỏ về HTTPS backend trên máy host. Bản debug chấp nhận chứng chỉ dev không tin cậy chỉ cho host `10.0.2.2`; bản release vẫn xác minh TLS bình thường. Với iOS Simulator/desktop, thường đặt `API_BASE_URL=https://localhost:44311`; với thiết bị thật dùng IP LAN của máy chạy backend và cấu hình chứng chỉ HTTPS tin cậy. `API_BASE_URL` là URL gốc, không thêm `/api`.

## Build / phát hành riêng

```powershell
flutter build apk --release
flutter build appbundle --release
flutter build ios --release
flutter build web --release
```

APK riêng để cài hoặc nộp nằm ở `build/app/outputs/flutter-apk/app-release.apk`. App web có thể phát hành riêng từ `build/web`; không cần chia sẻ route với Web Giảng viên.

## API và dữ liệu

- Màn hình đăng nhập đã được bỏ theo yêu cầu. Token đã tồn tại trong `SharedPreferences` vẫn được gửi qua Bearer; nếu không có token và API yêu cầu xác thực, backend sẽ trả 401. Muốn mở endpoint sinh viên công khai trong môi trường demo hoặc bật lại đăng nhập thì cần cấu hình tương ứng ở backend/app.
- Lấy đề: `GET /api/exams?status=published`
- Nội dung đề: `GET /api/exams/{examId}/content`
- Bắt đầu lượt thi: `POST /api/exams/{examId}/attempts`
- Lưu/đổi/bỏ đáp án: `PUT /api/attempts/{attemptId}/answers/{questionNo}` với `{ "answerKey": "A" }` hoặc `null`
- Nộp bài: `POST /api/attempts/{attemptId}/submit` với `{ "autoSubmitted": false }`

Nội dung đề lúc thi không nên trả đáp án đúng. Response nộp bài cần có `correctAnswers` dạng `{ "101": "B" }` để app hiển thị review sau khi chấm mà không lộ đáp án trước khi nộp.

Không có mock đề/câu hỏi trong app. Backend hiện có endpoint xác thực ABP, nhưng chưa thấy các endpoint exams/attempts nêu trên trong source; cần triển khai chúng để danh sách, lưu tạm, tự nộp và kết quả hoạt động đầu cuối. Backend cũng cần kiểm tra tài khoản có StudentCode `2380600375` và quyền Student, không chỉ tin MSSV do client gửi.

Lỗi timeout, mất mạng, token hết hạn và endpoint 404 được hiển thị ngay trong app. Flutter native không bị giới hạn CORS của trình duyệt; `localhost:5174` đã được thêm cho Flutter Web/dev web. Nếu chạy Flutter Web từ một origin khác, thêm đúng origin vào `App:CorsOrigins` và restart backend.
