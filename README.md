# SORA Pilates & Yoga — Hệ thống Quản lý & Đặt lịch Studio (.NET 10 Blazor Server)

Ứng dụng web quản lý phòng tập **SORA Pilates & Yoga** xây dựng trên **.NET 10 (Blazor Interactive Server)** theo kiến trúc **Clean Architecture**, đồng bộ dữ liệu trực tiếp với **Firebase Firestore** và hỗ trợ deploy bằng **Docker** lên **Render.com**.

**Tài liệu dự án:**
- [Hướng dẫn sử dụng chi tiết (`docs/USER_GUIDE.md`)](docs/USER_GUIDE.md)
- [Bản đồ mã nguồn (`docs/CODE_MAP.md`)](docs/CODE_MAP.md) · [Đặc tả nghiệp vụ (`docs/spec.md`)](docs/spec.md) · [Kế hoạch phát triển (`docs/plan.md`)](docs/plan.md)
- [Báo cáo rà soát bảo mật & kiến trúc (`docs/audit-report.md`)](docs/audit-report.md) · [Sao lưu & khôi phục (`docs/backup-restore.md`)](docs/backup-restore.md)

---

## 1. Kiến trúc dự án

```text
src/
  PilatesStudio.Domain/           # Entities, Enums, Rules (ClassScheduleRules, RatingRules, SessionLedger)
  PilatesStudio.Application/      # Interfaces, DTOs, PermissionMatrix (4 vai trò), CsvSafe, StudioDisplayText
  PilatesStudio.Infrastructure/   # Services, InMemoryStudioStore, FirestoreSyncService, OpenXmlExcelBuilder
  PilatesStudio.Web/              # Blazor Web App (.NET 10), JWT Auth, UI SORA Atelier
docs/                             # Hướng dẫn sử dụng, đặc tả, kế hoạch, báo cáo audit & sao lưu
tests/
  PilatesStudio.Tests/            # Unit tests (Auth, Booking/Schedule, Package/Voucher)
```

---

## 2. Tính năng nổi bật

- **Trang chủ (`/`) & Bàn làm việc (`/workspace`) tách biệt:**
  - **Trang chủ (`/`)**: Hiển thị không gian SORA Pilates & Yoga, bảng gói tập và tin tức mới nhất; bấm logo luôn quay về Trang chủ.
  - **Bàn làm việc (`/workspace`)**: Giao diện **Action-First** theo 4 vai trò (**Quản lý**, **Nhân viên**, **Giảng viên**, **Học viên**), hiển thị danh sách việc cần xử lý hôm nay, lịch lớp trong ngày, lối tắt ghim (`★`) và tìm nhanh chức năng bằng **`Ctrl + K`**.
- **Quản lý Học viên, Giảng viên & Nhân sự tập trung (`/people`):**
  - Gom gọn 3 màn hình thành **1 màn hình chia 3 tab** (*Học viên* · *Giảng viên / HLV* · *Nhân viên & Quản trị* cho Quản lý), giữ tương thích toàn bộ đường dẫn cũ (`/members`, `/accounts`, `/instructors/directory`).
  - Hỗ trợ cấp tài khoản + mật khẩu tạm 1 lần bằng popup, cấp lại mật khẩu, khóa/mở khóa tài khoản tức thì, gán Face ID và xuất Excel (`.csv`).
- **Lịch lớp & Điểm danh (`/booking/schedule`, `/booking/create`, `/face-id`):**
  - Gán cố định 4 phòng tập (`Phòng 1` – `Phòng 4`), thời lượng mặc định **60 phút**, hỗ trợ 3 hình thức lớp (`1-1`, `1-2`, `1-4`) với kiểm tra trùng phòng & trùng lịch giảng viên/trợ giảng tự động.
  - Điểm danh trực tiếp ngay trên popup lịch lớp và tích hợp kết nối API máy chấm công **Face ID**.
- **Bán gói tập, QR chuyển khoản động & Ưu đãi (`/payments/register`, `/vouchers`, `/packages/catalog`):**
  - Tự động sinh **mã VietQR động theo từng phiên thanh toán** (tự điền đúng số tiền & nội dung đối soát, hỗ trợ phóng to QR tại quầy).
  - Quản lý **Voucher theo phiên** (xuất Excel `.xlsx`) và **Chương trình ưu đãi tự động** theo từng gói hoặc toàn bộ gói tập.
- **Báo cáo doanh thu & Vận hành (`/reports`) + Nhật ký tải về (`/audit`):**
  - Bố cục điều hành gồm 4 chỉ số cốt lõi (so sánh kỳ trước), 1 biểu đồ chính và 5 nhóm chi tiết thu gọn (Accordion), hỗ trợ xuất báo cáo Excel.
  - Nhật ký thao tác nhạy cảm ghi vào tệp `logs/sora-audit-log.txt` và chỉ tải về để xem.
- **Bảo mật & Đồng bộ Firestore:**
  - Khóa đăng nhập tạm thời sau 5 lần sai, giới hạn tần suất (rate limit), chống công thức độc hại khi xuất CSV, chống SSRF cho API Face ID, token ngẫu nhiên cho lịch `.ics`, đồng bộ Firestore theo lô (`WriteBatch`) có cơ chế retry.

---

## 3. Chạy ứng dụng & Kiểm thử ở Local

Yêu cầu: **.NET SDK 10.0+**

```powershell
# Biên dịch & chạy toàn bộ unit test
dotnet test PilatesStudio.slnx

# Chạy ứng dụng web
dotnet run --project src/PilatesStudio.Web/PilatesStudio.Web.csproj
```

> Cấu hình tài khoản ngân hàng nhận QR động nằm trong mục `BankTransfer` của `src/PilatesStudio.Web/appsettings.json`.

---

## 4. Cấu hình & Deploy lên Render.com (Docker)

Dự án đã có sẵn [`Dockerfile`](Dockerfile) chuẩn `.NET 10`. Khi deploy lên **Render.com** (Runtime: **Docker**), khai báo các biến môi trường sau trong **Environment Variables**:

| Biến môi trường | Bắt buộc | Mô tả |
|---|---|---|
| `Jwt__SecretKey` | Có (Production) | Chuỗi bí mật ký JWT (tối thiểu 32 ký tự) |
| `Firebase__WebApiKey` | Tùy chọn | Web API Key của Firebase Auth để gửi email khôi phục mật khẩu |
| `Firebase__ProjectId` | Có | Project ID của Firebase Firestore |
| `Firebase__CredentialPath` | Có | Đường dẫn tới tệp Secret File JSON của Firebase Admin SDK (VD: `/etc/secrets/firebase-key.json`) |
| `Operations__OpsApiKey` | Khuyến nghị | Khóa bảo vệ endpoint vận hành `/api/health/resync` |
