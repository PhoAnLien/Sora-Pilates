# QA_LOG — SORA Pilates & Yoga

Nhật ký rà soát chất lượng (QA) cho ứng dụng quản lý phòng tập **SORA Pilates & Yoga**.

---

## Phiên rà soát: 2026-12-22 21:17 (UTC+7)

### Các màn hình & luồng đã rà soát
- Đăng nhập / Đăng ký / Khôi phục mật khẩu (`AuthPortal.razor`, `AccountService.cs`)
- Đồng bộ dữ liệu tài khoản & khởi tạo Firestore (`FirestoreSyncService.cs`, `InMemoryStudioStore.cs`, `ApplicationPipelineExtensions.cs`)

### Các vấn đề mới ghi nhận
- **QA-001** `[Cao]` **Lệch dữ liệu tài khoản giữa Local (Firestore) và bản Deploy cũ / `Taikhoan.md`** (`AuthPortal.razor`, `FirestoreSyncService.cs`, `InMemoryStudioStore.cs`, `Taikhoan.md`):
  - **Mô tả:** Local tìm thấy file `sora-pilates-1d050-firebase-adminsdk-fbsvc-c5284170cd.json` nên đồng bộ trực tiếp collection `users` từ Firestore (`sora-pilates-1d050` / `sorapilates`) và ghi đè toàn bộ `UserAccounts` trong bộ nhớ. Trong khi đó, bản Deploy cũ không chờ đồng bộ xong lúc khởi động (hoặc deserialize `users` lỗi do thiếu `JsonStringEnumConverter`) nên vẫn giữ tài khoản mẫu trong `InMemoryStudioStore` (`admin@sorapilates.vn`, `sora1@sorapilates.vn`, `mem-01@gmail.com`). Ngoài ra `Taikhoan.md` đang ghi `admin@sora.vn` / `sora1@sora.vn` / `khach1@gmail.com` không khớp với seed.
  - **Trạng thái:** `Đang mở`
- **QA-002** `[Trung bình]` **Kiểm tra trạng thái `/api/health` khi đối chiếu Local và Deploy** (`FaceIdEndpoints.cs`):
  - **Mô tả:** Khi gặp lỗi "Tài khoản không tồn tại trong hệ thống", cần đối chiếu `firestoreConnected`, `firestoreSyncCompleted`, `lastSyncError` và `counts.users` tại `/api/health` để biết ứng dụng đang đọc từ Firestore hay dữ liệu mẫu In-Memory.
  - **Trạng thái:** `Đang mở`

### Việc cần kiểm tra lại ở lần sau
- Kiểm tra `/api/health` trên cả Local (`http://localhost:5000/api/health`) và Deploy (`https://sorapilates.onrender.com/api/health`) để xác nhận số lượng `users` và `firestoreConnected`.
- Đối chiếu danh sách email thực tế trong collection `users` trên Firestore với tài khoản đang dùng để đăng nhập.
- Sau khi đẩy code mới lên Deploy, kiểm tra lại đăng nhập bằng đúng email có trong Firestore trên cả Local và Deploy.

