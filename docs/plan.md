# Kế Hoạch Nâng Cấp & Tối Ưu Vận Hành SORA Pilates & Yoga (Theo Rà Soát QA)

> **Mục tiêu:** Giải quyết triệt để các điểm nghẽn thao tác hằng ngày của Quản lý & Lễ tân phòng tập SORA Pilates, thống nhất luồng dữ liệu tài chính – gói tập, hoàn thiện điểm danh nhanh, đồng bộ tên gọi và tối ưu trải nghiệm trên điện thoại.
> **Nguyên tắc giữ vững:** 100% dữ liệu từ Firestore Database (không dùng dữ liệu mẫu giả), giữ thiết kế SORA Atelier (không gradient), không chỉnh sửa bộ Unit Test hiện có (`tests/`).

---

## Giai đoạn 1 — Xử lý 4 điểm nghẽn mức **CAO** (Tác động trực tiếp việc hằng ngày)

### 1.1. Điểm danh học viên trực tiếp ngay trong Popup Lịch tập tuần (`Schedule.razor`)
- **Vấn đề:** Bấm vào lớp trên Lịch tuần mở Popup tóm tắt nhưng không có danh sách học viên để điểm danh ngay, phải bấm chuyển sang trang Chi tiết buổi học.
- **Thay đổi thực hiện:**
  - Hiển thị danh sách học viên đã đặt của buổi học ngay bên trong Popup của `Schedule.razor`.
  - Cho phép Quản lý / Lễ tân / HLV phụ trách bấm **`✓ Có mặt`**, **`Vắng mặt`** cho từng học viên hoặc bấm **`✓ Điểm danh tất cả`** ngay tại Popup mà không mất vị trí tuần đang xem.

### 1.2. Cho phép sửa lại trạng thái Điểm danh khi bấm nhầm & Xác nhận trước khi đánh Vắng mặt (`SessionDetail.razor` & `Schedule.razor`)
- **Vấn đề:** Khi lỡ bấm nhầm `Có mặt` hoặc `No-show`, các nút thao tác biến mất hoàn toàn không sửa lại được; nút `No-show` dùng tiếng Anh và chưa hỏi xác nhận.
- **Thay đổi thực hiện:**
  - Đổi nhãn `No-show` thành **`Vắng mặt`** và hỏi xác nhận qua `SoraDialogService.ConfirmAsync` trước khi đánh vắng.
  - Đối với học viên đã được chấm `Có mặt` (`Attended`) hoặc `Vắng mặt` (`NoShow`), hiển thị nút **`Đổi lại`** cho phép chuyển đổi trạng thái (`Có mặt` / `Vắng mặt` / `Chờ điểm danh`).

### 1.3. Thống nhất 1 luồng Bán gói có thu phí — Tránh cấp gói 0đ gây lệch doanh thu (`MemberDetail.razor` & `PackageRegistration.razor`)
- **Vấn đề:** `MemberDetail.razor` có form cấp thẳng gói tập không qua phiếu thu tiền, dễ làm nhân sự dùng nhầm thay cho trang *Bán gói & Thu phí* khiến lệch doanh thu thực nhận.
- **Thay đổi thực hiện:**
  - Hỗ trợ tham số `?memberId=...` trên `PackageRegistration.razor` (`/payments/register`) để tự chọn sẵn đúng khách hàng.
  - Trong `MemberDetail.razor` (tab *Gói tập & Sổ buổi tập*), thay form cấp gói mặc định bằng thẻ điều hướng rõ ràng **`Bán / Gia hạn gói tập cho khách này →`** dẫn sang `/payments/register?memberId={id}`, đồng thời gom chức năng cấp buổi không thu tiền vào mục thu gọn riêng cho Quản lý: **`Tặng gói 0đ / Học bổng (Không tính doanh thu)`** có xác nhận Popup rõ ràng.

### 1.4. Bổ sung chức năng "Thu nốt công nợ" trên màn hình Bán gói & Thu phí (`PackageRegistration.razor`)
- **Vấn đề:** Hệ thống cho phép đóng học phí theo đợt (50%), backend đã có `OpsService.CollectDebtPayment(...)` nhưng giao diện chưa có nút thu phần nợ còn lại.
- **Thay đổi thực hiện:**
  - Thêm bộ lọc nhanh **`Tất cả phiếu`** / **`Phiếu còn nợ`** tại bảng lịch sử phiếu đăng ký trên `PackageRegistration.razor`.
  - Với mọi phiếu có `DebtAmountVnd > 0`, hiển thị nút **`Thu nốt nợ`** mở Popup chọn số tiền thu & phương thức thanh toán, gọi `OpsService.CollectDebtPayment` và đồng bộ ngay xuống Firestore.

---

## Giai đoạn 2 — Xử lý nhóm **TRUNG BÌNH** (Liên mạch luồng quầy lễ tân & quản trị)

### 2.1. Nối liền mạch Tạo tài khoản khách mới → Bán gói / Gán Face ID (`AccountManagement.razor`)
- Sau khi tạo tài khoản học viên mới thành công, hiển thị ngay 2 nút hành động tiếp theo trên thẻ thông tin tài khoản vừa cấp: **`→ Bán gói tập cho khách này`** (`/payments/register?memberId=...`) và **`→ Hồ sơ & Gán Face ID`** (`/members/...`).

### 2.2. Popup Bảo lưu gói tập linh hoạt số ngày & lý do (`MemberPackages.razor` & `MemberDetail.razor`)
- Thay nút bảo lưu cố định cứng `14 ngày` bằng Popup cho phép chọn nhanh `7 / 14 / 30 ngày` (hoặc nhập số ngày tùy chỉnh theo hạn mức gói) và nhập lý do thực tế của học viên.

### 2.3. Hỗ trợ nhấn phím `Enter` tại trang Đăng nhập / Đăng ký / Quên mật khẩu (`AuthPortal.razor`)
- Bọc 3 biểu mẫu trong `<form @onsubmit="..." @onsubmit:preventDefault>` để nhấn phím `Enter` thực hiện ngay.

### 2.4. Tự động cập nhật bảng Nhật ký Face ID khi máy chấm công bắn API về (`FaceIdAttendance.razor`)
- Bổ sung bộ đếm làm mới nhẹ mỗi 5 giây (có kiểm tra `_disposed` an toàn cho SignalR circuit) khi đang mở tab *Đồng bộ API & Nhật ký* để lượt quét mới từ thiết bị hiển thị tức thời không cần F5.

### 2.5. Mở lớp mới xong chuyển mượt hoặc có lối tắt mở ngay tuần vừa tạo (`ClassForm.razor`)
- Khi xuất bản lớp mới thành công, hiển thị thanh hành động nổi bật **`Xem lớp vừa tạo trên Lịch tập tuần →`** (truyền `?date=...` tới `Schedule.razor` để mở đúng tuần vừa xếp lớp) và reset sạch trạng thái tránh bấm xuất bản trùng 2 lần.

### 2.6. Gõ tìm nhanh khách hàng tại trang Gửi thông báo & Lọc kỳ thời gian trên trang Báo cáo (`NotificationAdmin.razor` & `ReportsHub.razor`)
- Thay thẻ `<select>` đơn thuần trên `NotificationAdmin.razor` bằng `<MemberSearchPicker>` để gõ tìm tên hoặc SĐT tức thì.
- Bổ sung thanh lọc kỳ báo cáo (**`Tất cả`**, **`Tháng này`**, **`Tháng trước`**, **`30 ngày qua`**) cho bảng đối soát doanh thu/lớp học trên `ReportsHub.razor`, đồng thời bỏ khung `<pre>` in chữ CSV thô khi đã tải tệp `.csv` về máy.

---

## Giai đoạn 3 — Xử lý nhóm **THẤP** & Tối ưu Điện thoại (Đồng bộ tên gọi & thao tác chạm)

### 3.1. Đồng bộ 100% tiêu đề `<h1>` bên trong các trang với tên chuẩn trên Menu & `Ctrl+K`
- Chuẩn hóa tiêu đề tại:
  - `MemberList.razor` → **Khách hàng**
  - `PackageRegistration.razor` → **Bán gói & Thu phí** (Hội viên: **Mua gói tập**)
  - `PackageCatalog.razor` → **Bảng giá gói tập**
  - `MemberPackages.razor` → **Theo dõi & Bảo lưu gói**
  - `Schedule.razor` → **Lịch tập tuần**
  - `ClassForm.razor` → **Mở lớp mới**
  - `ClassList.razor` → **Tra cứu buổi học** (ẩn cột mã kỹ thuật `ses-xx`, thêm bộ lọc *Từ ngày – Đến ngày* và *Hình thức 1-1 / 1-2 / 1-4*)
  - `AccountManagement.razor` → **Cấp tài khoản & Nhân sự**
  - `VoucherManagement.razor` → **Mã ưu đãi (Voucher)** (gom gọn hàng nút thao tác trên bảng để không bị rớt nhiều dòng trên màn hình nhỏ)
  - `AuditAndRoadmap.razor` → **Duyệt xóa & Nhật ký**
  - `Dashboard/Index.razor` → Bổ sung cảnh báo *Lớp sắp diễn ra chưa đủ học viên tối thiểu* vào cột **Cần xử lý hôm nay**.

### 3.2. Tối ưu thao tác chạm & bảng cuộn ngang trên Điện thoại (`layout.css` & `components.css`)
- Tăng vùng chạm các nút trên thanh tiện ích mobile (`.utility-bell-link`) lên chuẩn dễ bấm (`min-height: 34px`, khoảng cách thoáng hơn để không chạm nhầm *Đăng xuất*).
- Ghim nhẹ cột đầu tiên (Tên khách / Thời gian) hoặc tối ưu độ rộng nút trong bảng trên màn hình nhỏ để kéo ngang vẫn dễ đối chiếu đúng dòng học viên.

---

## Tiêu chí hoàn thành (Definition of Done)
- [x] Toàn bộ các mục Giai đoạn 1, 2, 3 được cập nhật đồng bộ trong mã nguồn.
- [x] Không còn xung đột tên gọi giữa Thanh Menu, `Ctrl+K`, Bàn làm việc và Tiêu đề từng trang.
- [x] Mọi thao tác quan trọng (thu nợ, tặng gói 0đ, bảo lưu, đánh vắng mặt, hủy lớp, xóa) đều có Popup xác nhận & Toast thông báo nổi SORA.
- [x] Rà soát cân bằng cú pháp Razor/C#, giữ nguyên 100% thư mục `tests/`.



---
---

# Kế hoạch cải thiện theo Báo cáo kiểm định kỹ thuật (2026-12-29)

> **Nguồn:** `docs/audit-report.md` và mục phiên 2026-12-29 trong `QA_LOG.md`.
> **Mục tiêu:** Đóng các lỗ hổng mức **Cao** trước, sau đó giảm rủi ro bảo mật, tăng độ bền dữ liệu và khả năng bảo trì. Mỗi việc ghi rõ mã phát hiện, file cần sửa và tiêu chí hoàn thành để dễ kiểm tra lại.
> **Nguyên tắc giữ vững:** 100% dữ liệu từ Firestore (không dùng dữ liệu mẫu), giữ thiết kế SORA Atelier (không gradient), không đổi hành vi nghiệp vụ người dùng đang dùng nếu không ghi rõ.

---

## Giai đoạn 1 — Đóng lỗ hổng mức CAO (ưu tiên làm ngay, ước tính 1–2 ngày)

### 1.1. Khóa API xuất lịch cá nhân học viên — `AUTH-001`
- **File:** `src/PilatesStudio.Web/Endpoints/CalendarEndpoints.cs`, `src/PilatesStudio.Web/Components/Pages/Booking/MyBookings.razor`
- **Việc làm:**
  - Bỏ `.AllowAnonymous()` ở `/api/calendar/member/{memberId}.ics`.
  - Thay `memberId` trên URL bằng **token lịch riêng** (chuỗi ngẫu nhiên ≥ 32 ký tự, lưu trên hồ sơ học viên, có nút "Tạo lại liên kết lịch" để thu hồi). Ứng dụng lịch ngoài (Google/Apple) vẫn đăng ký được qua link có token.
  - `/api/calendar/session/{sessionId}.ics` giữ công khai nhưng chỉ trả thông tin lớp (không có tên học viên) — đã đúng, chỉ cần xác nhận lại.
- **Tiêu chí hoàn thành:** Gọi URL cũ dạng `/api/calendar/member/mem-01.ics` trả `404`; link có token đúng tải được lịch; token sai trả `404`.

### 1.2. Khóa cổng chẩn đoán hệ thống — `AUTH-002`
- **File:** `src/PilatesStudio.Web/Endpoints/FaceIdEndpoints.cs`
- **Việc làm:**
  - `/api/health` ở Production chỉ trả `{ "status": "ok" }`; bản chi tiết (`counts`, `lastSyncError`, `firestoreConnected`) chỉ trả khi Development **hoặc** khi gửi kèm header khóa nội bộ `X-Ops-Key` (cấu hình bằng biến môi trường `Ops__HealthKey` trên Render).
  - `/api/health/resync` bắt buộc `X-Ops-Key` hợp lệ và giới hạn tối đa 1 lần / 60 giây.
- **Tiêu chí hoàn thành:** Gọi ẩn danh `/api/health/resync` trả `401`; `/api/health` ẩn danh không còn lộ `lastSyncError`.
- **Lưu ý:** `QA-002` đang dùng `/api/health` để chẩn đoán — sau khi sửa, cần gửi kèm `X-Ops-Key` khi kiểm tra.

### 1.3. Chặn SSRF ở cấu hình URL thiết bị Face ID — `SEC-001`
- **File:** `src/PilatesStudio.Infrastructure/Services/FaceIdAttendanceService.cs`
- **Việc làm:**
  - Thêm hàm kiểm tra URL dùng chung: phân giải DNS, từ chối địa chỉ loopback, link-local (`169.254.0.0/16`, gồm địa chỉ metadata cloud), dải nội bộ RFC1918, `0.0.0.0`, IPv6 nội bộ.
  - Kiểm tra lại ngay trước mỗi lần gọi (`TestDeviceApiConnectionAsync`, `PullAttendanceFromDeviceApiAsync`) để tránh đổi DNS sau khi lưu.
  - Tắt tự động theo chuyển hướng (`AllowAutoRedirect = false`), đặt timeout ≤ 10 giây, giới hạn kích thước phản hồi.
  - Chỉ **Quản lý** được sửa `DeviceApiUrl` (Nhân viên chỉ xem).
  - Không trả `ex.Message` ra giao diện (gộp luôn `SEC-006`).
- **Tiêu chí hoàn thành:** Nhập `http://127.0.0.1`, `http://169.254.169.254`, `http://192.168.1.10` đều bị từ chối với thông báo rõ ràng.
- **Cần xác nhận:** Nếu máy chấm công thật nằm trong mạng LAN của tiệm (IP `192.168.x.x`) thì máy chủ Render **không gọi tới được** dù có chặn hay không → khi đó chế độ đúng là **thiết bị đẩy Webhook về** (Push). Cần bạn xác nhận loại máy sẽ dùng.

### 1.4. Giảm nguy cơ mất / lệch dữ liệu khi ghi Firestore — `DATA-001`
- **File:** `src/PilatesStudio.Infrastructure/Persistence/FirestoreSyncService.cs`, `InMemoryStudioStore.cs`, các service gọi `MarkChanged`
- **Việc làm (bước tối thiểu, không đổi cơ sở dữ liệu):**
  - Hiện mỗi lần `MarkChanged("members")` sẽ ghi lại **toàn bộ** collection → đổi sang **chỉ ghi các bản ghi vừa thay đổi** (đánh dấu theo `Id`).
  - Với các thao tác tiền và buổi tập (bán gói, hoàn tiền, đặt/hủy lớp, điểm danh, trừ voucher): gom các document liên quan vào **một `WriteBatch`** và chờ ghi xong mới báo thành công; nếu lỗi thì báo người dùng và hoàn tác trong bộ nhớ.
  - Thêm **thử lại có giãn cách** (3 lần) cho hàng đợi ghi nền; ghi lỗi cuối cùng vào log và hiển thị cảnh báo trên Bàn làm việc của Quản lý.
  - Khi tắt ứng dụng (Render deploy lại), chờ hàng đợi ghi xong tối đa 20 giây trước khi thoát.
- **Tiêu chí hoàn thành:** Bán 1 gói → trên Firestore xuất hiện đồng thời phiếu thu, gói học viên và dòng sổ buổi; không còn trường hợp chỉ có một phần.
- **Cần xác nhận (quyết định lớn):** Hướng lâu dài là **giữ Firestore và tối ưu** như trên, hay **chuyển sang PostgreSQL** (có giao dịch thực sự, truy vấn có chỉ mục, chạy được nhiều máy chủ). Kế hoạch này mặc định **giữ Firestore**.

---

## Giai đoạn 2 — Bảo mật mức TRUNG BÌNH (ước tính 2–3 ngày)

### 2.1. Phiên đăng nhập an toàn hơn — `AUTH-003`
- **File:** `ICurrentUserContext`/`CurrentUserContext.cs`, `MainLayout.razor`, `AuthPortal.razor`, `AccountService.cs`
- **Việc làm:**
  - Lưu `CurrentAccountId` trong `CurrentUserContext`; timer làm mới token tìm tài khoản theo **Id**, không theo họ tên (tránh cấp nhầm khi trùng tên).
  - Khi làm mới, nếu tài khoản đã bị **khóa** thì đăng xuất ngay.
  - Bước sau (cần xác nhận): chuyển token sang cookie `HttpOnly; Secure; SameSite=Lax` thay vì `localStorage`.
- **Tiêu chí hoàn thành:** Khóa tài khoản đang đăng nhập → người đó bị đăng xuất trong ≤ 1 phút.

### 2.2. Chống dò mật khẩu và dò mã voucher — `SEC-002`
- **File:** `AccountService.cs`, `UserAccount` (thêm `FailedLoginCount`, `LockoutEndUtc`), `ServiceCollectionExtensions.cs`, `StudioOperationsService.ValidateVoucher`
- **Việc làm:**
  - Sai mật khẩu 5 lần liên tiếp → khóa tạm 15 phút, thông báo rõ thời gian mở lại.
  - Rate limit riêng cho `/api/auth/token`: 10 lần/phút/IP.
  - Nhập sai mã voucher quá 10 lần trong một phiên → tạm chặn nhập 10 phút.
- **Tiêu chí hoàn thành:** Thử sai 5 lần thì lần thứ 6 bị từ chối kể cả khi nhập đúng mật khẩu.

### 2.3. Chống chèn công thức khi xuất CSV — `SEC-003`
- **File:** tạo helper dùng chung (ví dụ `Application/Common/CsvSafe.cs`); áp dụng tại `PackageRegistration.razor`, `MemberList.razor`, `ReportsHub.razor`/`StudioOperationsService.ExportReportCsv`
- **Việc làm:** Giá trị bắt đầu bằng `=`, `+`, `-`, `@`, Tab, xuống dòng → thêm dấu `'` phía trước, rồi mới bọc ngoặc kép. Kiểm tra cả `OpenXmlExcelBuilder` (xuất voucher `.xlsx`).
- **Tiêu chí hoàn thành:** Khách tên `=HYPERLINK(...)` xuất ra Excel hiển thị đúng dạng chữ, không chạy công thức.

### 2.4. Bỏ `'unsafe-inline'` trong CSP — `SEC-004`
- **File:** `App.razor` (chuyển script `window.soraStudio` ra `wwwroot/js/sora-studio.js`), `ApplicationPipelineExtensions.cs`
- **Tiêu chí hoàn thành:** CSP `script-src` không còn `'unsafe-inline'`; tải file, sao chép, `Ctrl+K`, tải `.csv` vẫn hoạt động.

### 2.5. Khóa thiết bị Face ID không seed cố định — `AUTH-005`
- **File:** `InMemoryStudioStore.cs`, `FaceIdEndpoints.cs`, `FaceIdAttendanceService.cs`
- **Việc làm:** Bỏ `ApiKey` cố định của thiết bị mẫu; chỉ nhận khóa qua header `X-Device-Key`; so sánh khóa bằng hàm thời gian cố định. Quản lý cấp lại khóa cho thiết bị đang có trên Firestore.
- **Tiêu chí hoàn thành:** Gửi webhook với khóa cũ `sora_face_dev_01_...` trả `401`.

### 2.6. Ràng buộc chi nhánh khi thao tác theo mã — `AUTH-004`
- **File:** `CrmAndPackageService.cs`, `StudioOperationsService.cs`, `StudioScheduleService.cs`
- **Việc làm:** Mọi thao tác đọc/ghi theo `Id` (gói, phiếu thu, buổi học, hồ sơ) kiểm tra thêm `BranchId == chi nhánh của người đang đăng nhập` đối với Nhân viên và Giảng viên.
- **Ghi chú:** Hiện chỉ có 1 chi nhánh nên chưa khai thác được; làm trước để an toàn khi mở chi nhánh thứ 2.

### 2.7. Đưa `Firebase:WebApiKey` ra biến môi trường — `SEC-005`
- **Việc làm:** Xóa giá trị trong `appsettings.json`, cấu hình `Firebase__WebApiKey` trên Render và file `appsettings.Development.json` (đã bị `.gitignore`); bật giới hạn API key trên Google Cloud Console (chỉ cho Identity Toolkit).

---

## Giai đoạn 3 — Dữ liệu, hiệu năng & kiến trúc (ước tính 3–5 ngày, làm dần)

### 3.1. Giảm tải đồng bộ Firestore — `DATA-002`
- Bỏ vòng đồng bộ toàn phần 45 giây cho 12 collection đã có lắng nghe realtime; chỉ giữ cho các collection còn lại và tăng chu kỳ lên 5 phút.
- Không tải toàn bộ `auditLogs`, `notificationLogs`, `faceIdLogs` khi khởi động — chỉ tải 30–60 ngày gần nhất.

### 3.2. Chỉ mục tra cứu trong bộ nhớ, bỏ truy vấn lặp — `DATA-003`
- Thêm bảng tra nhanh theo `SessionId → bookings`, `MemberId → gói`, `ngày → buổi học` trong `InMemoryStudioStore`.
- Sửa `Dashboard/Index.razor` và `ReportsHub.razor` dùng truy vấn gộp thay vì gọi `GetSessionBookings` trong vòng lặp.

### 3.3. Tính số liệu một lần, không tính lại mỗi lần vẽ — `ARCH-004`
- `ReportsHub.razor`, `Dashboard/Index.razor`: chuyển phần tính toán vào `BuildViewModel()`; chỉ tính lại khi mở trang, đổi kỳ hoặc dữ liệu thay đổi (không tính lại khi chỉ mở/đóng một nhóm thu gọn).

### 3.4. Tầng giao diện không gọi thẳng kho dữ liệu — `ARCH-001`
- Tạo interface ở `Application`: `IStaffAlertService`, `ICalendarExportService`, `ISystemHealthService`, `ISessionRestoreService`.
- `MainLayout.razor`, `Dashboard/Index.razor`, `CalendarEndpoints.cs`, `FaceIdEndpoints.cs` chỉ dùng interface, bỏ `@inject InMemoryStudioStore`.

### 3.5. Tách các lớp quá lớn — `ARCH-002`
- `StudioOperationsService` (≈2.000 dòng) tách thành: `VoucherAndPromotionService`, `PaymentAndOrderService`, `NotificationService`, `ReportService`.
- `VoucherManagement.razor` tách 4 tab và các popup thành component con.
- **Điều kiện:** chỉ làm sau khi có test ở Giai đoạn 4 để tránh làm hỏng nghiệp vụ.

### 3.6. Dọn mã không còn dùng — `ARCH-003`
- Lương, dạy thay, lớp 1-6: đánh dấu ngừng dùng, ngừng đồng bộ `timesheets`, `payrollPeriods`, `payrollLines`.
- **Cần xác nhận:** có muốn xóa hẳn khỏi mã nguồn không (một số test hiện có có thể đang dùng các phần này).

### 3.7. Nhật ký hệ thống lưu bền vững & sao lưu — `DATA-004`
- File `sora-audit-log.txt` hiện nằm trên ổ đĩa tạm của Render (mất khi deploy lại). Nút **Tải tệp nhật ký (.txt)** vẫn giữ, nhưng nội dung tải về luôn sinh từ collection `auditLogs` trên Firestore (đã như vậy) → file cục bộ chỉ còn là bản phụ.
- Bật **xuất sao lưu Firestore định kỳ** (hằng ngày) sang Google Cloud Storage và viết hướng dẫn khôi phục tại `docs/backup-restore.md`.

---

## Giai đoạn 4 — Kiểm thử & vận hành (ước tính 2–3 ngày, làm song song từ Giai đoạn 2)

### 4.1. Bổ sung kiểm thử — `TEST-001`
- Unit test mới cho: ưu đãi tự động `StudioPromotion` (giảm %, giảm tiền, cộng dồn voucher, hết hạn), Face ID (sai khóa, quét trùng trong thời gian chờ, mã chưa gán), chặn SSRF, khóa tạm khi sai mật khẩu, CSV an toàn, xuất `.txt`.
- Integration test bằng `WebApplicationFactory`: mọi API ẩn danh/không đủ quyền trả đúng `401/403`.
- **Cần xác nhận:** Trước đây bạn yêu cầu **không sửa file test**. Kế hoạch này chỉ **thêm file test mới**, không sửa file test hiện có — cần bạn đồng ý.

### 4.2. Ghi log có cấu trúc — `TEST-002`
- Thay `Console.WriteLine` bằng `ILogger<T>`; bỏ các khối `catch { }` rỗng ở luồng xác thực và đồng bộ (ít nhất ghi log cảnh báo); không ghi mật khẩu, token, số điện thoại vào log.

### 4.3. Kiểm tra thư viện phụ thuộc
- Chạy `dotnet list package --vulnerable --include-transitive` trên máy có mạng và cập nhật nếu có cảnh báo.

---

## Giai đoạn 5 — Giao diện (mức THẤP, làm khi rảnh)

### 5.1. Chống bấm đúp — `UI-001`
- Thêm trạng thái "Đang xử lý..." và khóa nút gửi ở: Bán gói & Thu phí, Cấp tài khoản, Tạo buổi học, Tạo voucher, Lưu ưu đãi tự động.

### 5.2. Popup dễ dùng bằng bàn phím — `UI-002`
- Tạo component `<SoraModal>` dùng chung: `role="dialog"`, `aria-modal="true"`, đóng bằng phím `Esc`, tự đưa con trỏ vào ô đầu tiên; thay dần các popup tự viết ở Lịch tuần, Hồ sơ khách, Theo dõi gói, Voucher.
- Gắn `for`/`id` cho nhãn và ô nhập ở các form chính.

---

## Các điểm cần bạn quyết định trước khi làm

| # | Câu hỏi | Ảnh hưởng | Mặc định nếu không có ý kiến |
|---|---|---|---|
| 1 | Máy chấm công Face ID sẽ **đẩy dữ liệu về web** hay **web gọi sang máy**? | Cách xử lý `SEC-001` | Ưu tiên thiết bị đẩy Webhook; chặn hoàn toàn IP nội bộ |
| 2 | Lâu dài **giữ Firestore** hay **chuyển PostgreSQL**? | Phạm vi `DATA-001`, `DATA-002`, `DATA-003` | Giữ Firestore, dùng `WriteBatch` + ghi theo bản ghi |
| 3 | Chuyển token đăng nhập sang **cookie HttpOnly**? | `AUTH-003`, cách đăng nhập/đăng xuất | Làm bước 1 (sửa theo Id) trước, cookie để sau |
| 4 | Được **thêm file test mới** trong `tests/` không? | `TEST-001` | Không làm cho tới khi bạn đồng ý |
| 5 | **Xóa hẳn** mã Lương / Dạy thay / Lớp 1-6? | `ARCH-003` | Chỉ ngừng dùng, chưa xóa |

---

## Thứ tự thực hiện đề xuất

```mermaid
flowchart LR
    A["GĐ1: AUTH-001, AUTH-002, SEC-001, DATA-001"] --> B["GĐ2: AUTH-003, SEC-002..005, AUTH-004/005"]
    B --> D["GĐ4: Test và log"]
    D --> C["GĐ3: Hiệu năng và tách kiến trúc"]
    C --> E["GĐ5: Giao diện"]
```

## Tiêu chí hoàn thành chung
- [ ] Toàn bộ mã mức **Cao** (`AUTH-001`, `AUTH-002`, `SEC-001`, `DATA-001`) chuyển sang `Đã xử lý` trong `QA_LOG.md` và được kiểm tra lại trên bản Deploy.
- [ ] Không còn API nhạy cảm nào gọi được khi chưa đăng nhập (trừ webhook thiết bị có khóa và lịch buổi học công khai).
- [ ] Dự án build sạch, toàn bộ test hiện có vẫn qua.
- [ ] Cập nhật lại `docs/audit-report.md` (trạng thái từng mã) sau mỗi giai đoạn.
