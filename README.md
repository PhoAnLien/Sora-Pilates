# SORA Pilates & Yoga — Hệ thống Quản lý & Đặt lịch Studio (.NET 10 Blazor Server)

Ứng dụng web quản lý phòng tập **SORA Pilates & Yoga** xây dựng trên **.NET 10 (Blazor Interactive Server)** theo kiến trúc **Clean Architecture**, đồng bộ dữ liệu trực tiếp với **Firebase Firestore** và hỗ trợ deploy bằng **Docker** lên **Render.com**.

Tài liệu tham khảo nhanh: [`CODE_MAP.md`](CODE_MAP.md) · [`spec.md`](spec.md) · [`plan.md`](plan.md)

---

## 1. Kiến trúc dự án

```text
src/
  PilatesStudio.Domain/           # Entities, Enums, Rules (ClassScheduleRules, RatingRules, SessionLedger)
  PilatesStudio.Application/      # Interfaces, DTOs, PermissionMatrix (4 vai trò), StudioDisplayText
  PilatesStudio.Infrastructure/   # Services, InMemoryStudioStore, FirestoreSyncService, OpenXmlExcelBuilder
  PilatesStudio.Web/              # Blazor Web App (.NET 10), JWT Auth, UI SORA Atelier
tests/
  PilatesStudio.Tests/            # 26 unit tests (Auth, Booking/Schedule, Package/Voucher)
```

---

## 2. Tính năng nổi bật

- **Trang chủ (`/`, `/home`) & Bàn làm việc (`/workspace`) tách biệt:**
  - **Trang chủ (`/`)**: Hiển thị chung cho mọi đối tượng (khách & người dùng đã đăng nhập); bấm logo SORA luôn quay về Trang chủ.
  - **Bàn làm việc (`/workspace`)**: Giao diện **Action-First** theo từng vai trò (**Quản lý**, **Nhân viên**, **Giảng viên**, **Học viên**), tập trung vào bảng thao tác nhanh 1 chạm, lịch lớp hôm nay và danh sách việc cần xử lý ngay.
- **Xác thực bằng Email & Mật khẩu (`/login`, `/register`, `/forgot-password`):**
  - Hỗ trợ đăng nhập bằng Email + Mật khẩu (JWT), tự đăng ký tài khoản Hội viên mới và gửi email khôi phục mật khẩu qua **Firebase Authentication** (`Firebase:WebApiKey`).
  - Hộp thư popup **Thông báo** lọc riêng theo từng tài khoản đang đăng nhập.
- **Lịch lớp & Đặt chỗ linh hoạt (`/booking/schedule`, `/booking/create`):**
  - Phân loại màu trực quan theo hình thức lớp (`1-1` đỏ, `1-2` xanh dương, `1-4` nâu).
  - Tự do cấu hình giờ bắt đầu, thời lượng tập và chỉnh sửa giảng viên dạy thay trực tiếp trong thông tin lớp.
- **Gói tập & Hội viên (`/packages/catalog`, `/payments/register`, `/members`):**
  - Tạo, chỉnh sửa và xóa gói tập trong danh mục (Quản lý); chặn trùng SĐT khi tạo/cập nhật hồ sơ hội viên.
- **Quản lý Voucher theo phiên (`/vouchers`):**
  - Quy trình 3 tab (**Kho chương trình & Cấp mã** · **Phiên đã lấy mã** · **Lịch sử sử dụng**).
  - Lấy mã theo số lượng qua popup, lưu gọn theo từng phiên và hỗ trợ **Xuất Excel (`.xlsx`)**.

---

## 3. Chạy ứng dụng & Kiểm thử ở Local

Yêu cầu: **.NET SDK 10.0+**

```powershell
# Biên dịch & chạy toàn bộ 26 unit test
dotnet test PilatesStudio.slnx

# Chạy ứng dụng web
dotnet run --project src/PilatesStudio.Web/PilatesStudio.Web.csproj
```

---

## 4. Cấu hình & Deploy lên Render.com (Docker)

Dự án đã có sẵn [`Dockerfile`](Dockerfile) chuẩn `.NET 10`. Khi deploy lên **Render.com** (chọn Runtime: **Docker**), cần khai báo các biến môi trường sau trong phần **Environment Variables**:

| Biến môi trường | Bắt buộc | Mô tả |
|---|---|---|
| `Jwt__SecretKey` | Có (Production) | Chuỗi bí mật ký JWT (tối thiểu 32 ký tự) |
| `Firebase__WebApiKey` | Tùy chọn | Web API Key của Firebase Auth để gửi email khôi phục mật khẩu |
