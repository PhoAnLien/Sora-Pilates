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


---
---

# Kế hoạch Tối ưu Trải nghiệm Đa thiết bị (Web + Mobile) & Đánh giá Hiệu quả theo 4 Vai trò (2027-01-02)

> **Nguồn tham khảo:** Phân tích UX thực tế từ video ứng dụng mẫu (Gymo Lite) kết hợp rà soát toàn bộ 16 chức năng hiện có trong `SoraNavigationCatalog.cs` và 4 vai trò người dùng thật của **SORA Pilates & Yoga**.  
> **Nguyên tắc cốt lõi:**
> 1. **Giữ trọn bản sắc SORA Atelier:** Nền kem ngà `#FAF6EE`, xanh olive `#343B22`, vàng champagne `#BC9250`, font serif thanh lịch, màu phân biệt bộ môn (**1-1 Đỏ rượu · 1-2 Xanh lam · 1-4 Nâu đồng · Yoga Xanh lá sage**).
> 2. **Tối ưu thật cho cả Web Desktop lẫn Mobile:** Desktop giữ độ rộng quản trị (lưới lịch 7 cột, bảng dữ liệu rõ ràng); Mobile tinh gọn như ứng dụng gốc (chạm 1 tay, không cuộn ngang cưỡng ép).
> 3. **Chống phình tính năng:** Mọi thành phần chỉ được thêm vào nếu thực sự giảm số bước thao tác hàng ngày; kiên quyết gộp hoặc loại bỏ những thứ thừa/trùng lặp.

---

## Phần A — Phân tích Nhu cầu Thực tế dưới góc nhìn 4 Vai trò Người dùng

### 1. Học viên / Khách hàng (`Member`) — ~90% dùng Điện thoại, mở app 15–30 giây
- **Họ cần sự thuận tiện gì nhất?**
  1. Mở lên thấy ngay **hôm nay / tuần này có lớp nào còn chỗ (đúng gói Pilates hoặc Yoga đang có)** → bấm **1 chạm Đặt chỗ / Hủy chỗ**.
  2. Liếc 1 giây biết ngay **còn mấy buổi, hạn ngày nào** và **có đang nợ tiền không** (nếu nợ, bấm xem QR chuyển khoản luôn).
  3. Xem ngay **buổi sắp tập tiếp theo** (còn mấy tiếng nữa vào lớp, phòng tập số mấy, HLV nào).
- **Điểm đang gây rối / thừa hiện tại:**
  - Menu trên đầu có tới **6 mục** (`Trang chủ`, `Bàn làm việc`, `Lịch lớp & Điểm danh`, `Lịch tập & Gói của tôi`, `Mua gói tập`, `Đánh giá lớp`) cộng thêm nút `Tìm chức năng Ctrl K` (vô nghĩa với khách hàng trên điện thoại).
  - Bấm `Trang chủ` lại ra trang quảng cáo giới thiệu dù họ đã là hội viên đang đăng nhập; `Bàn làm việc` trùng lặp với `Lịch tập & Gói của tôi`.
  - Lịch tuần dạng bảng 7 cột bị hẹp trên màn hình điện thoại, phải lướt ngang mỏi tay.
- **Trải nghiệm đích cho Học viên:**
  - **Bottom Bar 4 nút trên Mobile:** `Lịch lớp` (mặc định khi đăng nhập) · `Gói & Nợ` · `Lịch sử` · `Cá nhân`.
  - Màn `Lịch lớp` trên Mobile là **dải 7 ngày tròn nằm ngang (Day Strip) + danh sách dọc 1 chạm Đặt/Hủy**.
  - Màn `Gói & Nợ` dùng **Thẻ Hội viên quẹt ngang** theo màu bộ môn + **1 dòng cảnh báo công nợ** (nếu có) + **Segmented Tabs** (`Gói của tôi | Thanh toán & Nợ | Mua gói`).

### 2. Huấn luyện viên (`Instructor`) — ~85% dùng Điện thoại giữa các ca dạy (chỉ có 2–5 phút)
- **Họ cần sự thuận tiện gì nhất?**
  1. Mở lên thấy ngay **Lịch dạy của chính mình hôm nay** (giờ nào, phòng mấy, mấy học viên).
  2. Bấm vào buổi dạy → **Điểm danh 1 chạm (`Có mặt` / `Vắng`)** và thấy ngay **Cờ cảnh báo sức khỏe** (bầu, thoát vị, cổ vai gáy) của từng học viên trong lớp đó.
  3. Xem lịch dạy cả tuần để chủ động thời gian cá nhân.
- **Điểm đang gây rối / thừa hiện tại:**
  - HLV không cần `Trang chủ` marketing, không cần `Bàn làm việc`, không cần `Máy điểm danh Face ID` (cấu hình thiết bị), không cần `Học viên & HLV` (`/people` toàn phòng tập) và không cần `Ctrl+K`.
  - Khi mở `Schedule.razor`, nếu không tự lọc sẵn theo tên mình sẽ nhìn lẫn lớp của các HLV khác.
- **Trải nghiệm đích cho HLV:**
  - Mở lên vào thẳng **Lịch dạy của tôi** (mặc định lọc theo `CurrentInstructorId`; trên Mobile là Day Strip 7 ngày).
  - Menu/Bottom Bar tối giản còn đúng **3 mục:** `Lịch dạy` · `Đánh giá` (đọc nhận xét ẩn danh) · `Cá nhân`.

### 3. Nhân viên Lễ tân (`Staff`) — ~70% Máy tính tại quầy, ~30% Điện thoại khi ra sảnh
- **Họ cần sự thuận tiện gì nhất?**
  1. **Lịch tuần 7 cột trên PC (Day Strip trên Mobile):** Bấm vào lớp là xếp khách hộ hoặc điểm danh ngay trong Popup, không nhảy trang.
  2. **Thu tiền & Ghi nợ / Thu nợ trong 30 giây:** Chọn khách → chọn gói → nhập tiền thực nhận (phân biệt Tiền mặt / Chuyển khoản QR) → xong.
  3. **Hồ sơ khách 360° tại 1 chỗ:** Khi khách hỏi *"em còn mấy buổi, bảo lưu/hoàn buổi giúp em, còn nợ bao nhiêu?"* → mở 1 màn `MemberDetail` xử lý trọn gói (không nhảy 3 trang `People` → `MemberPackages` → `Payments`).
- **Điểm đang gây rối / thừa hiện tại:**
  - `Bàn làm việc` (`/workspace`) trùng hầu hết nút với thanh điều hướng chính.
  - Quản lý gói (`MemberPackages`) tách khỏi `People` khiến thao tác chăm sóc khách bị đứt quãng.
- **Trải nghiệm đích cho Lễ tân:**
  - Tập trung 3 cột trụ trên thanh điều hướng: **`Lịch lớp`** · **`Thu tiền & Nợ`** · **`Khách hàng`** (kèm 1 menu phụ nhỏ cho `Bảo lưu/Hoàn gói`, `Face ID`, `Tin tức`).

### 4. Quản lý / Admin (`Manager`) — ~60% Máy tính (quản trị) + ~40% Điện thoại (giám sát từ xa)
- **Họ cần sự thuận tiện gì nhất?**
  1. **Trên PC:** Xếp lịch nhanh (`Schedule` 7 cột + `ClassForm`), kiểm soát tài chính theo tháng (`Payments` + `ReportsHub` theo từng gói), quản lý giá gói / sự kiện giảm giá / nhân sự.
  2. **Trên Điện thoại (khi không ở tiệm):** Mở 10 giây biết ngay 4 con số sống còn: *Hôm nay mấy lớp · Thực thu tháng (TM/CK) · Công nợ đang mở · Có CK lệch cần khớp không*.
- **Điểm đang gây rối / thừa hiện tại:**
  - **16 mục chức năng trong `SoraNavigationCatalog.cs`** gây cảm giác nhiều nhưng bị phân mảnh: `ClassList` trùng với chế độ *Danh sách* của `Schedule`; `LongTermMembers` chỉ là 1 tab lọc của `People`; `Workspace` có quá nhiều khối ghim trùng với Navbar & `Ctrl+K`.
- **Trải nghiệm đích cho Quản lý:**
  - **Desktop:** Thanh Navbar 5 mục gọn (`Lịch lớp`, `Thu tiền & Nợ`, `Khách & Nhân sự`, `Thống kê`, `Cấu hình ▾` gom Bảng giá · Voucher/Sự kiện · Face ID · Tin tức · Nhật ký) + `Ctrl+K`.
  - **Mobile:** Bottom Bar 4 mục (`Lịch tuần`, `Thu tiền`, `Thống kê`, `Quản trị`) + nút tròn giữa `+ Mở lớp`.

---

## Phần B — Bảng Đánh giá Mức độ Hiệu quả (Làm gì / Gộp gì / Bỏ gì)

| Hạng mục / Ý tưởng | Mức hiệu quả | Quyết định | Lý do thực tế tại SORA |
|---|---|---|---|
| **Bottom Navigation Bar trên Mobile (tùy biến theo 4 Role)** + ẩn `top-utility-bar` khi đã đăng nhập trên màn nhỏ | **Rất cao** | **LÀM NGAY** | 85–90% Khách & HLV dùng điện thoại; giảm thao tác mở menu hamburger từ 3 chạm xuống 1 chạm bằng ngón cái. |
| **Lịch lớp Mobile: Day Strip 7 ngày tròn + Timeline dọc 1 chạm** (Desktop vẫn giữ lưới 7 cột) | **Rất cao** | **LÀM NGAY** | Chấm dứt cảnh ép/kéo ngang 7 cột trên điện thoại; khách bấm Đặt/Hủy, HLV bấm Điểm danh cực thoáng. |
| **Thẻ Hội viên quẹt ngang (SORA Atelier Card)** + **Banner Công nợ 1 dòng** + **Đếm ngược giờ vào lớp** | **Cao** | **LÀM NGAY** | Khách nhìn 1 giây biết ngay số buổi Pilates/Yoga còn lại, hạn gói và số nợ; giữ trọn vẻ sang trọng của SORA. |
| **Segmented Tabs 2–3 ngăn (`Gói của tôi \| Thanh toán & Nợ \| Lịch sử`)** cho Học viên | **Cao** | **LÀM NGAY** | Gom gọn trải nghiệm Học viên về ít trang nhất, cắt giảm số mục trên menu. |
| **Mặc định lọc "Lịch dạy của tôi"** cho HLV khi vào `Schedule.razor` | **Cao** | **LÀM NGAY** | Giảm bước chọn filter thủ công mỗi lần HLV mở máy giữa giờ dạy. |
| **Ẩn `Ctrl+K` & `Trang chủ` marketing khỏi menu chính của Khách & HLV** | **Cao** | **GỘP / DỌN** | `Ctrl+K` chỉ hữu ích cho Quản lý/Lễ tân trên PC; với Khách/HLV chỉ gây nhiễu giao diện. |
| **Thu gọn Menu Desktop của Quản lý bằng dropdown `Cấu hình ▾`** (gom Gói giá, Sự kiện giảm giá, Face ID, Tin tức, Nhật ký) | **Trung bình – Cao** | **GỘP / DỌN** | Giảm tải trực quan trên Header, không còn hiện quá nhiều mục dài dễ rớt dòng. |
| ❌ **Nút "Quét mã QR điểm danh" cho khách (như trong video)** | **Thấp / Thừa** | **KHÔNG LÀM** | SORA đã có máy Face ID + điểm danh 1 chạm trên lịch; tự quét QR dễ quên/gian lận và tốn công in mã đổi mới tại quầy. |
| ❌ **Tách riêng 2 màn "Đặt lịch PT" và "Lớp học" (như trong video)** | **Thấp / Gây rườm rà** | **KHÔNG LÀM** | SORA đã có 1 hàng chip lọc màu gọn (`1-1 / 1-2 / 1-4 / Yoga`) ngay trên cùng 1 màn Lịch; tách đôi bắt khách nhảy qua lại vô ích. |
| ❌ **Cụm 4 nút Quick Action Dock trên Desktop cho Admin/Lễ tân** | **Thấp** | **KHÔNG LÀM (chỉ dùng cho Mobile/Khách nếu cần)** | Trên PC đã có Top Navbar + `Ctrl+K`; thêm 4 nút lặp lại ở giữa màn hình chỉ chiếm chiều cao vô nghĩa. |
| ❌ **Màu tím đậm kiểu gym & pop-up quảng cáo trong video** | **Phản tác dụng** | **KHÔNG LÀM** | Phá vỡ bản sắc boutique Ivory – Olive – Gold của SORA Pilates & Yoga. |

---

## Phần C — Lộ trình Triển khai Tối ưu UX (3 Bước Gọn, Không Gián Đoạn)

1. **Bước 1 — Khung điều hướng thông minh Web + Mobile (`MainLayout.razor`, `layout.css`):**
   - Ẩn `top-utility-bar` khi đã đăng nhập trên màn Mobile (`≤ 768px`) để mở rộng vùng thao tác.
   - Bổ sung **Mobile Bottom Navigation Bar** phong cách SORA (kem ngà + nút tròn nổi olive viền gold ở giữa), hiển thị đúng 3–5 mục thiết yếu theo từng Role (`Member`, `Instructor`, `Staff`, `Manager`).
   - Ẩn `Ctrl+K` với `Member` và `Instructor`; rút gọn Top Navbar Desktop cho thoáng và sạch.
2. **Bước 2 — Tối ưu Màn hình Lịch tập (`Schedule.razor`, `components.css`):**
   - Giữ nguyên lưới tuần 7 cột trên Desktop; trên Mobile (`≤ 768px`) tự động hiển thị **Day Strip 7 ngày chọn nhanh + Timeline dọc** với đúng 1 nút thao tác chính (`Đặt chỗ` / `Hủy chỗ` / `Điểm danh`).
   - Mặc định lọc sẵn **Lịch dạy của tôi** khi đăng nhập bằng tài khoản `Instructor`.
3. **Bước 3 — Tối ưu trải nghiệm Học viên (`MyBookings.razor`, `components.css`):**
   - Hiển thị **Banner công nợ 1 dòng** (chỉ xuất hiện khi `TotalDebtVnd > 0`, bấm xem chi tiết nợ ngay).
   - Hiển thị **Thẻ Hội viên SORA Atelier** quẹt ngang theo màu bộ môn (**Pilates 1-1 / 1-2 / 1-4 / Yoga**) với tiến độ số buổi và hạn dùng rõ ràng.
   - Áp dụng **Segmented Pill Tabs** (`Gói của tôi | Thanh toán & Nợ | Lịch sử tập`) và **đếm ngược thời gian vào lớp** (`Bắt đầu sau X giờ Y phút`) cho buổi tập sắp tới.


---

## Phần D — Đã rà soát & Loại bỏ các ô tick / tùy chọn dư thừa (2027-01-02)

- [x] `ClassForm.razor`: Bỏ 2 ô tick thừa (`Lưu ở trạng thái Nháp` vì đã có nút riêng; `Hiển thị số chỗ còn lại` luôn mặc định bật).
- [x] `PackageRegistration.razor`: Bỏ toàn bộ panel thừa (`Kích hoạt sau`, `Tự động nối tiếp hạn gói cũ`, `Xuất hóa đơn điện tử` / MST).
- [x] `MemberDetail.razor`: Bỏ ô tick `Đồng ý nhận thông báo ưu đãi`, bỏ mục `Ký xác nhận Giấy cam kết / Miễn trừ điện tử (Waiver)` (đổi tên tab gọn thành **Hồ sơ Sức khỏe**), bỏ `Chế độ kích hoạt` & `Tự động nối tiếp hạn` trong phần tặng gói 0đ.
- [x] `FaceIdAttendance.razor`: Bỏ ô tick xác nhận thừa khi gán mã Face ID (mặc định xác nhận khi nhân viên bấm Gán mã).
- [x] `ClassRatings.razor`: Bỏ ô tick `Ẩn danh với Giảng viên` (luôn mặc định ẩn danh với HLV).
- [x] `PackageCatalog.razor`: Bỏ 2 ô thừa `Phân loại gói` & `Giới hạn lớp / ngày` trong panel nâng cao.
- [x] `PeopleManagement.razor`: Bỏ chọn `Kênh gửi mật khẩu tạm` (đã thống nhất dùng Email).
- **Giữ lại các ô tick thực sự cần thiết:** Chọn thứ lặp trong tuần (`ClassForm`), Lớp phụ trách & Ngày nghỉ HLV (`PeopleManagement`), Cờ cảnh báo sức khỏe (`MemberDetail`), Lọc lớp đúng gói đang có (`Schedule` / `MemberSearchPicker`), Tùy chọn cộng dồn/thông báo sự kiện giảm giá (`VoucherManagement`), Xuất bản/Ghim tin tức (`NewsList`), Lọc đánh giá thấp ≤ 2★ (`ClassRatings`).


---

## Phần E — Rà soát Toàn bộ 26 Màn hình & Kế hoạch Đơn giản hóa Đồng bộ Web + Mobile (2027-01-02)

> **Nguyên tắc đồng bộ:** Đơn giản hóa ngay từ **luồng thao tác gốc**, để cả **Web Desktop** lẫn **Mobile** đều dùng đúng 1 quy trình 1–2 chạm giống nhau — Desktop chỉ hiển thị rộng hơn (nhiều cột hơn), tuyệt đối không dài dòng hơn Mobile.

### 1. Số liệu kiểm đếm độ nặng các màn hình hiện tại
| Màn hình | Nút bấm | Ô nhập liệu | Bảng `<table>` | Điểm nghẽn chung cho cả Web & Mobile |
|---|---:|---:|---:|---|
| `PeopleManagement.razor` | 37 | 26 | 2 | Nhiều nút trên mỗi dòng, bảng 6–7 cột kéo ngang trên Mobile |
| `VoucherManagement.razor` | 35 | 29 | 3 | Tab 4 đặt nguyên Form tạo sự kiện chiếm 50% trang cạnh danh sách |
| `PackageRegistration.razor` | 34 | 11 | 5 | 5 bảng ngang (Công nợ, Chờ QR, CK lệch, Lịch sử GD, Phiếu đăng ký) |
| `MemberDetail.razor` | 34 | 25 | 4 | 5 tab lồng + 4 bảng rộng + form sửa inline dài |
| `Schedule.razor` | 34 | 4 | 1 | **5 tầng chiếm chỗ phía trên lịch** (Header + Khối gói + Khối lịch đã chọn + 2 hàng lọc + dòng chú thích màu trùng lặp) |
| `MemberPackages.razor` | 18 | 11 | 1 | **2 form to (Điều chỉnh buổi + Chuyển nhượng)** chắn ngay nửa trên trang danh sách |
| `ReportsHub.razor` | 15 | 0 | 4 | 4 bảng 6–7 cột (gồm bảng Doanh thu theo gói) bị ép ngang trên Mobile |
| `ClassRatings.razor` | 11 | 6 | 3 | 3 bảng rộng + form đánh giá đặt cùng trang |

### 2. Bốn quy tắc thống nhất Web & Mobile (Áp dụng toàn bộ SORA)
1. **Form tạo mới nằm trong Modal — Trang danh sách chỉ hiện Dữ liệu:** Bỏ các form đặt cố định trên đầu trang (`MemberPackages.razor`, `VoucherManagement.razor` Tab 4); bấm 1 nút **`+ Tạo mới`** / **`Chuyển nhượng`** mới mở popup.
2. **Mỗi dòng tối đa 1 nút hành động chính + menu `⋯`:** Dọn sạch các hàng 3–4 nút đứng sát nhau trên bảng (`PeopleManagement`, `MemberPackages`, `PackageRegistration`), tránh rối mắt trên PC và tránh bấm nhầm trên Mobile.
3. **Mở Lịch lên là thấy ngay Lịch (`Schedule.razor`):** Bỏ khối *Lịch đã chọn* trùng lặp (đã có trong *Gói & Nợ*), bỏ dòng *Chú thích màu* thừa (đã có trên chip lọc), rút gọn dải gói của khách còn 1 dòng thanh mảnh, gom bộ lọc phụ (`Tìm`, `HLV`, `Phòng`) vào nút `Lọc ▾`.
4. **Không kéo ngang bảng trên Mobile (Responsive Card-Table):** Bổ sung cơ chế chuyển `table.data-table` sang **thẻ dọc gọn có nhãn cột (`data-label`)** trên màn hình `≤ 768px` cho các màn hình cốt lõi (`Công nợ`, `Lịch sử giao dịch`, `Khách hàng`, `Gói tập`, `Doanh thu theo gói`) — thao tác trên Web và Mobile đồng nhất 100%.

### 3. Thứ tự triển khai đề xuất (3 đợt gọn)
- **Đợt 1 (Tác động lớn nhất — dùng mỗi ngày):**
  1. Dọn tầng thừa trên đầu `Schedule.razor` (mở lên thấy lịch ngay cả PC lẫn Mobile).
  2. Đưa 2 form *Điều chỉnh buổi* & *Chuyển nhượng* trên `MemberPackages.razor` vào Modal (bấm nút mới mở); gom thao tác dòng gọn lại.
  3. Đưa Form *Tạo sự kiện giảm giá* (Tab 4 `VoucherManagement.razor`) vào Modal giống Tab 1, để danh sách sự kiện chiếm toàn chiều rộng đẹp mắt trên cả PC & Mobile.
- **Đợt 2 (Tối ưu bảng & nút cho cả Web lẫn Mobile):**
  4. Áp dụng CSS Responsive Card-Table (không cuộn ngang trên Mobile) + gom nút phụ vào `⋯` cho `PackageRegistration.razor`, `PeopleManagement.razor`, `MemberDetail.razor`, `ReportsHub.razor`.
- **Đợt 3 (Tinh gọn các màn phụ):**
  5. Rút gọn `Dashboard/Index.razor` (bỏ khối 16 nút trùng Navbar, giữ đúng Tổng quan hôm nay) và dọn gọn `ClassRatings.razor`, `Profile.razor`.

- **Đã triển khai Đợt 1 + Đợt 2 (2027-01-02):**
  - [x] Tinh gọn đầu trang `Schedule.razor` (bỏ khối trùng lặp & dòng chú thích màu thừa, rút gọn dải gói khách còn 1 dòng, gom lọc phụ vào nút `Lọc ▾`).
  - [x] Đưa form *Điều chỉnh buổi* & *Chuyển nhượng* trên `MemberPackages.razor` vào Modal + gom nút hành động dòng thành 1 nút chính + `⋯`.
  - [x] Đưa form *Tạo sự kiện giảm giá* (Tab 4 `VoucherManagement.razor`) vào Modal + lưới thẻ sự kiện toàn chiều rộng.
  - [x] Xây dựng CSS `.sora-card-table` (bảng chuẩn trên Desktop → thẻ dọc dễ đọc không cuộn ngang trên Mobile) và áp dụng cho `PackageRegistration.razor`, `MemberPackages.razor`, `PeopleManagement.razor`, `ReportsHub.razor`.


---

## Phần F — Tái cấu trúc Hiển thị Gói tập theo Hệ lớp & Tối ưu Bố cục Tinh gọn Toàn ứng dụng (2027-01-02)

### 1. Chẩn đoán chuyên sâu nguyên nhân gây cảm giác "hiển thị quá nhiều, thao tác lằng nhằng"
1. **Đổ tràn danh sách gói tập dạng thẻ cao lặp tên (`Gói kèm 1-1`, `Gói kèm 1-2`...):**
   - Dữ liệu thật có nhiều mức buổi trong cùng một hệ lớp (`8 / 20 / 35 / 50 / 70 buổi` cho `1-1`, `1 / 8 / 20 buổi` cho `1-2`, kèm `1-4` và `Yoga`).
   - Cách hiển thị cũ dùng thẻ lớn lặp lại 3–4 dòng mô tả giống hệt nhau và 3 nút trên từng thẻ (`PackageCatalog.razor`), hoặc trải 8–15 ô card lẫn lộn trên màn bán gói (`PackageRegistration.razor`), khiến người dùng trên điện thoại phải kéo dài hoặc lướt ngang nhiều lần và khó so sánh đơn giá/buổi.
2. **Khung giao diện chung (`MainLayout`) còn mang nặng chất trang giới thiệu ngay cả khi đã đăng nhập tác nghiệp:**
   - `<StudioFooter />` (3 cột giới thiệu dài) vẫn xuất hiện dưới chân mọi màn hình nội bộ (`Lịch lớp`, `Thu tiền`, `Điểm danh`, `Học viên`).
   - Thanh `top-utility-bar` chiếm chiều cao trên PC nhưng khi ẩn trên Mobile lại làm khuất luôn nút **Hộp thư thông báo** và **Tìm nhanh**.
3. **Các màn hình tác nghiệp hàng ngày bị đẩy nội dung chính xuống sâu:**
   - `Dashboard/Index.razor` (`/workspace`): Nửa dưới trang lặp lại cả hai khối *Hay dùng (ghim sao ★)* và *Tất cả chức năng (16 thẻ mô tả dài)*.
   - `SessionDetail.razor`: 3 thẻ `stat-card` lớn + form thêm học viên mở sẵn + 2 khung điều hành mở sẵn đẩy bảng Điểm danh học viên xuống cuối trang.
   - `PeopleManagement.razor` & `MemberDetail.razor`: Bảng 6 cột dàn trải, nhiều nút phụ nằm ngang hàng với nút chính, khung gán Face ID 15 dòng mở sẵn trong tab Tổng quan.

### 2. Các hạng mục đã tối ưu đồng bộ Web & Mobile (Giữ nguyên bản sắc SORA Atelier)
- [x] **Bảng giá gói tập phân tầng theo Hệ lớp (`PackageCatalog.razor`):**
  - Gom gói tập thành từng khung hệ lớp có màu nhận diện riêng (**Hệ Lớp 1-1 Ruby · Hệ Lớp 1-2 Cobalt · Hệ Lớp 1-4 Bronze · Hệ Lớp Yoga Sage · Tập thử Gold**).
  - Bên trong mỗi hệ lớp hiển thị dạng **Bảng so sánh mức buổi tăng dần** (`1 → 8 → 20 → 35 → 50 → 70 buổi`), tự động tính **Đơn giá / buổi**, hiển thị rõ **Thời hạn**, **Giá gốc gạch ngang & Giá sau giảm**, cùng đúng **1 nút hành động theo vai trò** (`Tư vấn` cho khách vãng lai, `Mua gói` cho Học viên, `Bán gói` cho Lễ tân/Quản lý — truyền thẳng `?pkgId=...` sang màn thanh toán).
- [x] **Bộ chọn gói 2 bước siêu gọn trên màn Bán gói & Mua gói (`PackageRegistration.razor`):**
  - Bước 1: Chọn tab hệ lớp (`Lớp 1-1` | `Lớp 1-2` | `Lớp 1-4` | `Yoga`).
  - Bước 2: Chọn dòng mức buổi cao ~48px (hiển thị ngay `Số buổi · Hạn ngày · Đơn giá/buổi · Giá thanh toán`), nhìn trọn trong 1 khung màn hình không cần cuộn dài.
  - Chuyển chọn Phương thức thu sang **2 nút bấm trực tiếp 1 chạm** (`Tiền mặt` | `Chuyển khoản QR`), thu gọn 3 thẻ KPI đầu trang thành thanh chỉ số mảnh (`sora-kpi-ribbon`) và đồng bộ thanh `.sora-segmented-tabs`.
- [x] **Tinh gọn Khung ứng dụng (`MainLayout.razor`, `layout.css`):**
  - Chỉ hiển thị `<StudioFooter />` và `top-utility-bar` ở trang công khai cho khách chưa đăng nhập.
  - Khi đã đăng nhập, tích hợp gọn cụm **Tìm nhanh (`🔍`) + Chuông Hộp thư (`🔔`) + Hồ sơ + Đăng xuất** ngay trên thanh Header cho cả Desktop và Mobile; thu gọn cỡ chữ `.page-header` vừa vặn chuẩn ứng dụng quản trị.
- [x] **Tinh gọn Bàn làm việc, Điểm danh lớp & Hồ sơ khách (`Dashboard/Index.razor`, `SessionDetail.razor`, `PeopleManagement.razor`, `MemberDetail.razor`):**
  - Bỏ hệ thống ghim sao `★/☆` và 3 cột danh mục dài trên `/workspace`, thay bằng lưới chip công cụ gọn; thu gọn form đặt lịch riêng `1-1` thành nút bấm mở khi cần.
  - Thay 3 thẻ `stat-card` trên `SessionDetail.razor` bằng 1 dải thông tin 1 dòng; đóng mặc định khung thêm học viên & điều hành lớp; chuyển bảng điểm danh sang `.sora-card-table` bấm 1 chạm trên Mobile không cần kéo ngang.
  - Rút gọn bảng `PeopleManagement.razor` từ 6 cột xuống 4 cột súc tích (có nút `Bán gói` trực tiếp), gom `Xuất Excel` & `Khách lâu năm` vào `Tiện ích ▾`; thu gọn khung gán Face ID trên `MemberDetail.razor` thành 1 dòng bật/tắt.
