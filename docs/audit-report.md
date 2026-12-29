# Báo Cáo Đánh Giá Kiến Trúc, Bảo Mật & Kiểm Thử — SORA Pilates & Yoga

- **Ngày thực hiện:** 2026-12-29 (UTC+7)
- **Phạm vi:** Toàn bộ mã nguồn (`src/PilatesStudio.Domain`, `Application`, `Infrastructure`, `Web`), cấu hình triển khai (`Dockerfile`, `appsettings.json`, `.gitignore`) và bộ kiểm thử (`tests/PilatesStudio.Tests`).
- **Trạng thái đối chiếu `QA_LOG.md`:** Đã kiểm tra `QA-001` và `QA-002` (đều vẫn ở trạng thái `Đang mở`, không báo cáo trùng).

---

## Tóm tắt tổng thể

### Điểm mạnh chính
1. **Phân lớp dự án rõ ràng theo 4 project** (`Domain` → `Application` → `Infrastructure` → `Web`), các quy tắc nghiệp vụ cốt lõi (trùng lịch, sức chứa, hạn dùng) được gom trong `Domain/Rules/ClassScheduleRules.cs` và có thể unit-test độc lập.
2. **Bảo mật mật khẩu & JWT tốt hơn mức cơ bản:** Dùng `PBKDF2-SHA256` 100.000 vòng kèm salt 16 byte + so sánh constant-time (`AccountService.cs:666-700`), chặn khởi động Production nếu thiếu `Jwt:SecretKey` đủ 32 ký tự (`JwtTokenService.cs:29-46`).
3. **Không dùng raw HTML (`MarkupString` / `innerHTML` / `eval`)**, giảm mạnh nguy cơ XSS truyền thống; `.gitignore` đã loại trừ đúng các tệp chứng thực nhạy cảm (`*firebase*adminsdk*.json`, `Taikhoan.md`, `appsettings.Development.json`).
4. **Chống overbooking nguyên tử trong bộ nhớ** nhờ `lock (_store.SyncLock)` và đã có 26 unit test bao phủ nhiều quy tắc nghiệp vụ quan trọng (booking, bảo lưu, voucher, hoàn tiền, phân quyền cơ bản).

### Rủi ro cao nhất cần ưu tiên xử lý
1. **IDOR công khai trên API lịch cá nhân (`/api/calendar/member/{memberId}.ics`)** (`AUTH-001`).
2. **Cổng `/api/health/resync` công khai ẩn danh** có thể bị kích hoạt đồng bộ Firestore liên tục (`AUTH-002`).
3. **Nguy cơ SSRF trên `DeviceApiUrl` của phân hệ Face ID** khi chỉ kiểm tra `http://` hoặc `https://` (`SEC-001`).
4. **Nguy cơ mất dữ liệu hoặc ghi dở dang giữa RAM và Firestore** do hàng đợi ghi bất đồng bộ trong bộ nhớ không có cơ chế retry bền vững/transaction (`DATA-001`).

### 5 việc nên làm trước (theo thứ tự ưu tiên)
1. **Khóa quyền truy cập cho `/api/calendar/member/{memberId}.ics` và `/api/health/resync`** (bỏ `.AllowAnonymous()`, yêu cầu JWT/signed token và quyền Quản lý cho `resync`).
2. **Chặn IP nội bộ / private network cho `DeviceApiUrl`** trong `FaceIdAttendanceService.cs` để triệt tiêu nguy cơ SSRF.
3. **Chuyển JWT từ `localStorage` sang Cookie `HttpOnly; Secure; SameSite=Lax`** (hoặc ASP.NET Core Cookie Authentication) và sửa timer refresh trong `MainLayout.razor` tra cứu theo `AccountId` thay vì `FullName`.
4. **Bổ sung chống CSV Formula Injection** (chặn tiền tố `=`, `+`, `-`, `@`) ở các hàm xuất `.csv` và áp Rate Limit chặt hơn (`5–10 req/phút`) riêng cho `/api/auth/token`, đăng nhập và xác thực voucher.
5. **Bổ sung bài test tích hợp/đơn vị** cho các module mới (`FaceIdAttendanceService`, `StudioPromotion`, `CalendarEndpoints`, `FirestoreSyncService`) và lưu `sora-audit-log.txt` ra bộ lưu trữ bền vững (Firestore/Object Storage) thay vì thư mục tạm của container.

---

## 1. Cấu trúc dự án và tổ chức mã

### `ARCH-001` `[Trung bình]` — Tầng Presentation phụ thuộc trực tiếp vào `Infrastructure`
- **Vị trí:**
  - `src/PilatesStudio.Web/Components/Layout/MainLayout.razor:2,9`
  - `src/PilatesStudio.Web/Components/Pages/Dashboard/Index.razor:3,10`
  - `src/PilatesStudio.Web/Endpoints/CalendarEndpoints.cs:20,40`
  - `src/PilatesStudio.Web/Endpoints/FaceIdEndpoints.cs:14,45`
- **Mô tả:** Giao diện Razor và Minimal API inject trực tiếp `InMemoryStudioStore` và `FirestoreSyncService` từ `PilatesStudio.Infrastructure` thay vì đi qua interface ở `PilatesStudio.Application`.
- **Tác động thực tế:** Phá vỡ ranh giới Clean Architecture; khi chuyển sang EF Core/PostgreSQL hoặc thay đổi cấu trúc lưu trữ sẽ phải sửa trực tiếp nhiều file UI/Endpoint.
- **Đề xuất sửa:** Tạo các interface truy vấn chuyên biệt ở `Application` (ví dụ `IStaffAlertService`, `ICalendarExportService`, `ISystemHealthService`) và chỉ inject interface vào tầng `Web`.

### `ARCH-002` `[Trung bình]` — Nhiều lớp dịch vụ & trang Razor phình to (God-class)
- **Vị trí:**
  - `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs` (2.066 dòng)
  - `src/PilatesStudio.Infrastructure/Services/StudioScheduleService.cs` (1.501 dòng)
  - `src/PilatesStudio.Infrastructure/Services/InMemoryStudioStore.cs` (1.247 dòng)
  - `src/PilatesStudio.Infrastructure/Services/CrmAndPackageService.cs` (1.194 dòng)
  - `src/PilatesStudio.Web/Components/Pages/Vouchers/VoucherManagement.razor` (1.170 dòng)
- **Mô tả:** `StudioOperationsService.cs` ôm đồm 6 nghiệp vụ khác nhau (Voucher, Ưu đãi tự động, Thanh toán/Hoàn tiền, Lương/Timesheet, Thông báo, Báo cáo).
- **Tác động thực tế:** Khó bảo trì, dễ gây xung đột khi nhiều người cùng sửa và tăng rủi ro ảnh hưởng dây chuyền khi chỉnh một tính năng nhỏ.
- **Đề xuất sửa:** Tách `StudioOperationsService` thành `VoucherAndPromotionService`, `PaymentAndOrderService`, `NotificationService`, `ReportService`; tách các modal lớn của `VoucherManagement.razor` thành sub-component riêng.

### `ARCH-003` `[Thấp]` — Tồn đọng mã nguồn nghiệp vụ cũ không còn hiển thị trên giao diện
- **Vị trí:**
  - `src/PilatesStudio.Application/Interfaces/IStudioOperationsService.cs:39-48` (Timesheet, Substitute, Payroll)
  - `src/PilatesStudio.Domain/Enums/DomainEnums.cs:17` (`ClassFormat.OneToSix`)
- **Mô tả:** Các hợp đồng và triển khai cho lương giảng viên, dạy thay, lớp 1-6 vẫn tồn tại trong codebase dù đã bị loại bỏ khỏi UI.
- **Tác động thực tế:** Tăng độ phức tạp khi đọc hiểu hệ thống và tiềm ẩn việc dữ liệu cũ vẫn được đồng bộ lên Firestore (`timesheets`, `payrollPeriods`, `payrollLines`).
- **Đề xuất sửa:** Đánh dấu `[Obsolete]` hoặc dọn dẹp theo lộ trình sau khi thống nhất giữ hay bỏ hẳn các test liên quan.

### `ARCH-004` `[Thấp]` — Tính toán dữ liệu báo cáo & Bàn làm việc lặp lại mỗi lần render
- **Vị trí:**
  - `src/PilatesStudio.Web/Components/Pages/Reports/ReportsHub.razor:22-160`
  - `src/PilatesStudio.Web/Components/Pages/Dashboard/Index.razor:21-90`
- **Mô tả:** Các phép lọc, gộp nhóm và tính KPI chạy trực tiếp trong khối markup Razor mỗi khi `StateHasChanged()` được gọi (kể cả khi chỉ bấm mở/đóng một accordion hoặc menu).
- **Tác động thực tế:** Tốn CPU không cần thiết trên Blazor Server khi nhiều người dùng cùng mở màn hình.
- **Đề xuất sửa:** Chuyển logic tổng hợp sang hàm `BuildViewModel()` và chỉ tính lại khi `OnInitialized`, đổi kỳ lọc hoặc khi `UserContext.OnContextChanged` kích hoạt.

---

## 2. Xác thực và phân quyền

### `AUTH-001` `[Cao]` — Lỗ hổng IDOR trên API xuất lịch cá nhân học viên
- **Vị trí:** `src/PilatesStudio.Web/Endpoints/CalendarEndpoints.cs:40-72`
- **Mô tả:** Endpoint `GET /api/calendar/member/{memberId}.ics` được gắn `.AllowAnonymous()` và không kiểm tra phiên đăng nhập hay chữ ký bí mật. Mã học viên có dạng ngắn dễ đoán (`mem-01`, `mem-02`...).
- **Tác động thực tế:** Bất kỳ người dùng ẩn danh nào đều có thể thu thập họ tên đầy đủ và lịch trình di chuyển/tập luyện sắp tới của toàn bộ học viên trong phòng tập.
- **Đề xuất sửa:** Bỏ `.AllowAnonymous()`, yêu cầu xác thực JWT/Cookie và kiểm tra `memberId == currentUser.LinkedMemberId` (hoặc vai trò `Manager`/`Staff`); nếu cần hỗ trợ subscribe lịch bằng ứng dụng ngoài, sử dụng token ngẫu nhiên dài (HMAC/UUID v4) gắn riêng cho từng học viên và cho phép thu hồi.

### `AUTH-002` `[Cao]` — Cổng `/api/health/resync` và `/api/health` mở công khai ẩn danh
- **Vị trí:** `src/PilatesStudio.Web/Endpoints/FaceIdEndpoints.cs:14-56`
- **Mô tả:** `POST /api/health/resync` gắn `.AllowAnonymous()`, cho phép bất kỳ ai gọi từ bên ngoài để kích hoạt đọc toàn bộ 32 collection từ Firestore; `GET /api/health` trả về tên môi trường, số lượng bản ghi từng bảng và `lastSyncError` chi tiết.
- **Tác động thực tế:** Có thể bị lạm dụng gây quá tải đồng bộ/cạn hạn mức đọc Firestore (DoS về chi phí & hiệu năng) và để lộ thông tin cấu hình nội bộ qua `lastSyncError`.
- **Đề xuất sửa:** Yêu cầu quyền `RequireManager` (hoặc khóa nội bộ riêng) cho `/api/health/resync`; giới hạn `/api/health` công khai chỉ trả về `{ status: "ok" }` khi chạy Production.

### `AUTH-003` `[Trung bình]` — Lưu JWT tại `localStorage` và làm mới phiên theo `FullName`
- **Vị trí:**
  - `src/PilatesStudio.Web/Components/Pages/Accounts/AuthPortal.razor:252`
  - `src/PilatesStudio.Web/Components/Layout/MainLayout.razor:339-384`
- **Mô tả:** JWT được lưu trong `localStorage` (`sora_jwt`) và được timer làm mới mỗi 1 phút bằng cách tìm tài khoản theo `a.FullName == UserContext.CurrentActorName && a.Role == UserContext.CurrentRole` (`MainLayout.razor:377-378`).
- **Tác động thực tế:**
  1. Nếu phát sinh XSS ở bất kỳ đâu, kẻ tấn công có thể đọc trực tiếp JWT từ `localStorage`.
  2. Nếu có 2 học viên/nhân viên trùng họ tên cùng vai trò, timer làm mới có thể cấp nhầm JWT của tài khoản đầu tiên trong danh sách.
  3. Khi Quản lý khóa tài khoản, JWT đã phát hành vẫn còn hiệu lực trên API trong tối đa 1 giờ vì không có danh sách thu hồi token.
- **Đề xuất sửa:** Lưu `CurrentAccountId` trong `ICurrentUserContext` để làm mới đúng tài khoản; ưu tiên chuyển sang Cookie `HttpOnly`, `Secure`, `SameSite=Lax` kết hợp kiểm tra cờ `IsLocked` khi xác thực.

### `AUTH-004` `[Trung bình]` — Chưa ràng buộc ranh giới chi nhánh (`BranchId`) ở một số thao tác theo ID *(Rủi ro tiềm ẩn)*
- **Vị trí:**
  - `src/PilatesStudio.Infrastructure/Services/CrmAndPackageService.cs` (`FreezeMemberPackage`, `ApproveHardDeleteMember`)
  - `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs:981-1010` (`CollectDebtPayment`)
- **Mô tả:** Các hàm tra cứu đối tượng bằng `Id` chỉ kiểm tra `PermissionMatrix` theo vai trò mà chưa đối chiếu `entity.BranchId == _user.CurrentBranchId`.
- **Tác động thực tế:** Hiện hệ thống chỉ có 1 chi nhánh (`br-hcm-01`) nên chưa phát sinh khai thác ngay, nhưng sẽ trở thành lỗ hổng truy cập chéo chi nhánh (Cross-Branch IDOR) khi mở rộng chi nhánh thứ 2.
- **Đề xuất sửa:** Bổ sung kiểm tra `BranchId` ở mọi lệnh đọc/ghi theo ID đối với vai trò `Staff` và `Instructor`.

### `AUTH-005` `[Trung bình]` — Khóa API Face ID mặc định nằm trong dữ liệu seed
- **Vị trí:** `src/PilatesStudio.Infrastructure/Services/InMemoryStudioStore.cs:1097`
- **Mô tả:** Thiết bị Face ID mẫu `dev-sora-01` được gán sẵn `ApiKey = "sora_face_dev_01_a8f9c2e4b7d14093"` trong mã nguồn. Ngoài ra `FaceIdEndpoints.cs:111` cho phép truyền `DeviceApiKey` qua JSON body thay vì chỉ qua header.
- **Tác động thực tế:** Nếu triển khai mà không xóa/đổi khóa thiết bị mẫu, bên thứ ba đọc mã nguồn có thể giả mạo bản tin điểm danh webhook cho `DEV-SORA-01`.
- **Đề xuất sửa:** Không seed `ApiKey` cố định trong mã nguồn (sinh ngẫu nhiên hoặc chỉ tạo khi Quản lý thêm thiết bị thật); bắt buộc truyền khóa qua header `X-Device-Key` và so sánh bằng `CryptographicOperations.FixedTimeEquals`.

---

## 3. Bảo mật (OWASP Top 10)

### `SEC-001` `[Cao]` — Nguy cơ SSRF khi gọi API ra thiết bị Face ID
- **Vị trí:** `src/PilatesStudio.Infrastructure/Services/FaceIdAttendanceService.cs:84-85, 134-135, 317, 360`
- **Mô tả:** `CreateDevice` và `UpdateDeviceApiConfig` chỉ kiểm tra URL bắt đầu bằng `http://` hoặc `https://`, sau đó `TestDeviceApiConnectionAsync` và `PullAttendanceFromDeviceApiAsync` dùng `HttpClient.GetAsync(apiUrl)` gọi trực tiếp từ server.
- **Tác động thực tế:** Nhân viên hoặc tài khoản bị chiếm quyền có thể nhập địa chỉ mạng nội bộ (như `http://127.0.0.1:...` hoặc địa chỉ metadata của hạ tầng cloud) để dò quét dịch vụ nội bộ từ máy chủ Render.
- **Đề xuất sửa:** Phân giải DNS và chặn toàn bộ dải IP loopback (`127.0.0.0/8`, `::1`), link-local (`169.254.0.0/16`), private RFC1918 (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`) trừ khi Quản lý cho phép rõ ràng qua cấu hình môi trường; giới hạn chỉ `Manager` mới được sửa `DeviceApiUrl`.

### `SEC-002` `[Trung bình]` — Thiếu Rate Limit chặt và cơ chế khóa tạm cho Đăng nhập & Voucher
- **Vị trí:**
  - `src/PilatesStudio.Web/Extensions/ServiceCollectionExtensions.cs:62-70`
  - `src/PilatesStudio.Web/Endpoints/AuthEndpoints.cs:10-25`
  - `src/PilatesStudio.Infrastructure/Services/AccountService.cs:338-368`
- **Mô tả:** Global rate limit hiện đặt `180 request/phút/IP`, còn luồng đăng nhập Blazor Server đi qua `/_blazor` vốn đang được miễn rate limit (`ServiceCollectionExtensions.cs:54`). Chưa có bộ đếm khóa tạm tài khoản sau N lần nhập sai mật khẩu hoặc giới hạn thử mã Voucher liên tiếp.
- **Tác động thực tế:** Tạo điều kiện thử mật khẩu (brute-force) hoặc dò mã Voucher ngắn.
- **Đề xuất sửa:** Áp policy rate limit riêng cho `/api/auth/token` (ví dụ `10 req/phút/IP`); bổ sung bộ đếm `FailedLoginAttempts` + `LockoutEndUtc` (khóa 5–15 phút sau 5 lần sai liên tiếp) trong `AccountService.Authenticate` và giới hạn số lần gọi `ValidateVoucher` thất bại theo phiên.

### `SEC-003` `[Trung bình]` — Nguy cơ CSV Formula Injection khi xuất tệp `.csv`
- **Vị trí:**
  - `src/PilatesStudio.Web/Components/Pages/Payments/PackageRegistration.razor:506-510`
  - `src/PilatesStudio.Web/Components/Pages/Members/MemberList.razor` (hàm xuất CSV)
  - `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs` (`ExportReportCsv`)
- **Mô tả:** Hàm `CsvEscape` chỉ bọc chuỗi trong `"..."` mà không xử lý ký tự đầu dòng thuộc nhóm kích hoạt công thức bảng tính (`=`, `+`, `-`, `@`, `\t`, `\r`).
- **Tác động thực tế:** Nếu học viên tự đăng ký nhập họ tên hoặc ghi chú bắt đầu bằng dấu `=`, khi Quản lý mở file `.csv` bằng Microsoft Excel có thể thực thi công thức ngoài ý muốn.
- **Đề xuất sửa:** Tạo một helper dùng chung: nếu chuỗi (sau khi trim) bắt đầu bằng `=`, `+`, `-`, `@`, `\t` hoặc `\r` thì thêm dấu nháy đơn `'` phía trước trước khi bọc ngoặc kép.

### `SEC-004` `[Trung bình]` — Chính sách CSP cho phép `'unsafe-inline'` cho `script-src`
- **Vị trí:** `src/PilatesStudio.Web/Extensions/ApplicationPipelineExtensions.cs:20-26`
- **Mô tả:** Header `Content-Security-Policy` đang đặt `script-src 'self' 'unsafe-inline' ...` để chạy thẻ `<script>` inline trong `App.razor`.
- **Tác động thực tế:** Làm suy yếu lớp phòng thủ cuối cùng chống XSS — rủi ro càng đáng kể khi JWT đang lưu trong `localStorage` (`AUTH-003`).
- **Đề xuất sửa:** Tách toàn bộ script inline trong `App.razor` ra file `wwwroot/js/sora-studio.js` và bỏ `'unsafe-inline'` khỏi `script-src`.

### `SEC-005` `[Thấp]` — `Firebase:WebApiKey` nằm trong `appsettings.json` được commit
- **Vị trí:** `src/PilatesStudio.Web/appsettings.json:14-16`
- **Mô tả:** `Firebase:WebApiKey` đang được lưu trực tiếp trong `appsettings.json` (có trong `git ls-files`).
- **Tác động thực tế:** Dù Web API Key của Firebase là khóa công khai cho client, nếu không giới hạn HTTP Referrer / API restrictions trên Google Cloud Console thì có thể bị bên ngoài gọi ké endpoint gửi email đặt lại mật khẩu (`RequestPasswordResetViaEmailAsync`).
- **Đề xuất sửa:** Đưa giá trị sang biến môi trường trên Render (`Firebase__WebApiKey`) và bật API key restrictions trên Google Cloud Console.

### `SEC-006` `[Thấp]` — Trả trực tiếp `ex.Message` ra giao diện khi lỗi kết nối thiết bị
- **Vị trí:** `src/PilatesStudio.Infrastructure/Services/FaceIdAttendanceService.cs:335, 368`
- **Mô tả:** Bắt `Exception ex` và đưa nguyên văn `ex.Message` vào `ServiceResult.Fail(...)`.
- **Tác động thực tế:** Có thể làm lộ thông tin mạng nội bộ/host trong thông báo lỗi trả về client.
- **Đề xuất sửa:** Ghi chi tiết `ex` qua `ILogger`, chỉ trả thông báo thân thiện chung ra giao diện.

---

## 4. Dữ liệu và hiệu năng

### `DATA-001` `[Cao]` — Không có giao dịch nguyên tử (Transaction) khi ghi xuống Firestore và nguy cơ mất dữ liệu hàng đợi RAM
- **Vị trí:**
  - `src/PilatesStudio.Infrastructure/Persistence/FirestoreSyncService.cs:256-340`
  - `src/PilatesStudio.Infrastructure/Services/InMemoryStudioStore.cs:23-38`
- **Mô tả:** Các thao tác tài chính/nghiệp vụ (thu phí, tạo đơn, cấp gói, ghi sổ buổi tập, trừ voucher) chỉ đồng bộ nguyên tử trong RAM qua `lock (_store.SyncLock)`. Việc đẩy xuống Firestore chạy bất đồng bộ qua `Channel` trong RAM, ghi tuần tự từng document (`SetAsync`) không nằm trong Firestore Transaction và không có hàng đợi retry bền vững khi lỗi.
- **Tác động thực tế:** Nếu container Render khởi động lại, cạn RAM hoặc mất mạng khi hàng đợi chưa ghi xong, các phiếu thu/lượt đặt lớp vừa thực hiện có thể bị mất hoặc chỉ lưu được một nửa bảng (ví dụ lưu `registrationOrders` nhưng mất `memberPackages`).
- **Đề xuất sửa:** Với các luồng tài chính & đặt chỗ trọng yếu, chuyển sang ghi đồng bộ bằng Firestore `WriteBatch` / `RunTransactionAsync` (hoặc chuyển sang CSDL quan hệ PostgreSQL/EF Core với transaction ACID thực sự) trước khi trả thành công cho người dùng.

### `DATA-002` `[Trung bình]` — Đồng bộ toàn phần 32 collection định kỳ 45 giây & không hỗ trợ chạy nhiều instance
- **Vị trí:** `src/PilatesStudio.Infrastructure/Persistence/FirestoreSyncService.cs:120-235`
- **Mô tả:** Toàn bộ dữ liệu được giữ trong `InMemoryStudioStore` (Singleton) và cứ 45 giây lại gọi `SyncInitialDataAsync` đọc lại toàn bộ 32 collection kết hợp 12 realtime listener.
- **Tác động thực tế:** Khi số lượng buổi học, booking, notification log và audit log tăng lên vài nghìn bản ghi, chi phí đọc Firestore (read quota) và tiêu thụ RAM sẽ tăng mạnh; đồng thời không thể mở rộng lên 2 server song song vì mỗi server giữ một bản RAM riêng.
- **Đề xuất sửa:** Bỏ đồng bộ toàn phần 45 giây cho các bảng đã có Realtime Listener; phân trang & truy vấn theo khoảng ngày trực tiếp trên database cho các bảng log lớn (`auditLogs`, `notificationLogs`, `faceIdLogs`, `bookings`).

### `DATA-003` `[Trung bình]` — Truy vấn lặp N+1 trong bộ nhớ & chưa có chỉ mục tra cứu
- **Vị trí:**
  - `src/PilatesStudio.Web/Components/Pages/Dashboard/Index.razor:76-82, 195-210`
  - `src/PilatesStudio.Web/Components/Pages/Reports/ReportsHub.razor:141-152`
  - `src/PilatesStudio.Infrastructure/Services/StudioScheduleService.cs` (`GetSessions`, `GetSessionBookings`)
- **Mô tả:** Toàn bộ bảng lưu trong `List<T>` phẳng không có `Dictionary` chỉ mục theo `SessionId`, `MemberId` hay `StartTime`; các trang Dashboard/Báo cáo gọi `GetSessionBookings(s.Session.Id)` lặp bên trong vòng lặp buổi học (`O(N×M)`).
- **Tác động thực tế:** Hiện quy mô nhỏ nên phản hồi nhanh, nhưng sẽ giảm rõ rệt khi vượt ~2.000 buổi học và ~10.000 lượt booking.
- **Đề xuất sửa:** Nếu tiếp tục dùng store trong bộ nhớ, duy trì `Dictionary` chỉ mục phụ; tốt nhất là chuyển sang truy vấn có index trên database (`(BranchId, StartTime)`, `(SessionId, Status)`, `(MemberId, ExpiryDate)`).

### `DATA-004` `[Thấp]` — Tệp `sora-audit-log.txt` lưu cục bộ trên container & chưa có quy trình Backup/DR
- **Vị trí:** `src/PilatesStudio.Infrastructure/Services/InMemoryStudioStore.cs:25` (`Path.Combine(AppContext.BaseDirectory, "logs", "sora-audit-log.txt")`)
- **Mô tả:** Tệp nhật ký `.txt` ghi vào ổ đĩa cục bộ của tiến trình web; trên Render (ephemeral filesystem), mỗi lần deploy mới hoặc restart container toàn bộ file `.txt` sẽ bị xóa sạch (chỉ còn phần tải từ collection `auditLogs` trên Firestore). Chưa có tài liệu quy trình sao lưu & khôi phục định kỳ cho Firestore `sorapilates`.
- **Đề xuất sửa:** Thiết lập lịch xuất backup tự động cho Firestore (Google Cloud Storage Scheduled Exports) và ghi tài liệu khôi phục trong `docs/`.

---

## 5. Kiểm thử và vận hành

### `TEST-001` `[Trung bình]` — Thiếu kiểm thử cho các module mới và thiếu Integration / E2E Test
- **Vị trí:** `tests/PilatesStudio.Tests/` (gồm 3 file, tổng 26 `[Fact]` unit test)
- **Mô tả:** Các luồng quan trọng sau hiện **chưa có bất kỳ bài kiểm thử tự động nào**:
  - Phân hệ Face ID (`FaceIdAttendanceService`, `FaceIdEndpoints`, xác thực `X-Device-Key`, cooldown, ánh xạ mã).
  - Ưu đãi tự động theo gói (`StudioPromotion`, cộng dồn với Voucher).
  - Xuất lịch `.ics` (`CalendarEndpoints`) và xuất nhật ký `.txt` (`ExportAuditLogTxt`).
  - Đồng bộ Firestore (`FirestoreSyncService` — deserialize, exact mirror deletion, realtime sync).
  - Giao diện Blazor & luồng HTTP thực tế (`WebApplicationFactory` integration tests / Playwright E2E).
- **Đề xuất sửa:** Bổ sung ngay unit test cho `StudioPromotion`, `FaceIdAttendanceService`, `ExportAuditLogTxt` và thêm tối thiểu 1 bộ `WebApplicationFactory` test xác minh mã HTTP `401/403` cho tất cả API endpoints.

### `TEST-002` `[Thấp]` — Ghi log lỗi rời rạc bằng `Console.WriteLine` và nuốt ngoại lệ (`catch { }`)
- **Vị trí:**
  - `src/PilatesStudio.Infrastructure/Persistence/FirestoreSyncService.cs:111, 189, 229, 329`
  - `src/PilatesStudio.Web/Components/Layout/MainLayout.razor:354, 362, 386`
- **Mô tả:** Hệ thống chưa dùng `ILogger<T>` có cấu trúc và có nhiều khối `catch { }` rỗng bỏ qua lỗi im lặng.
- **Tác động thực tế:** Khó điều tra nguyên nhân khi xảy ra sự cố kết nối Firestore hoặc mất phiên JWT trên môi trường Production.
- **Đề xuất sửa:** Inject `ILogger<T>` vào các service và ghi log có ngữ cảnh (loại trừ dữ liệu nhạy cảm như mật khẩu, token, PII).

---

## 6. Chất lượng giao diện (khía cạnh kỹ thuật)

### `UI-001` `[Thấp]` — Trạng thái tải (`loading`) chưa đồng bộ trên toàn bộ màn hình thao tác
- **Vị trí:** Các trang CRUD như `PackageRegistration.razor`, `VoucherManagement.razor`, `AccountManagement.razor`
- **Mô tả:** Một số nút gửi form chưa khóa (`disabled`) trong lúc đang xử lý bất đồng bộ, có thể gây bấm đúp trên mạng chậm (dù Popup xác nhận đã giảm phần lớn rủi ro này).
- **Đề xuất sửa:** Bổ sung cờ `IsSubmitting` chung cho các thao tác tạo phiếu/cấp tài khoản/tạo lớp để vô hiệu hóa nút trong khi xử lý.

### `UI-002` `[Thấp]` — Khả năng truy cập (Accessibility) và điều hướng bàn phím trên Modal
- **Vị trí:** Các modal tùy chỉnh (`sora-modal-backdrop`) tại `Schedule.razor`, `MemberDetail.razor`, `MemberPackages.razor`, `VoucherManagement.razor`
- **Mô tả:** Các `<label>` trong form đa phần chưa gắn `for="..."` trỏ tới `id` của `<input>`/`<select>`; các hộp thoại modal chưa có `role="dialog"`, `aria-modal="true"`, chưa bẫy tiêu điểm (focus trap) và chưa hỗ trợ đóng bằng phím `Escape` (chỉ có `SoraCommandPalette` hỗ trợ phím tắt tốt).
- **Đề xuất sửa:** Gom modal về một component `<SoraModal>` dùng chung có sẵn `role="dialog"`, `aria-modal="true"` và bắt phím `Escape`.

---

## Các phần chưa rà soát được & lý do

1. **Kiểm tra lỗ hổng CVE trực tiếp của NuGet (`dotnet list package --vulnerable`):** Môi trường sandbox không có kết nối mạng và chặn lệnh `dotnet` nên chưa chạy được quét CVE trực tuyến. Tuy nhiên các gói trong `.csproj` đều là phiên bản rất mới (`net10.0`, `Microsoft.AspNetCore.Authentication.JwtBearer 10.0.0`, `FirebaseAdmin 3.7.1`, `Google.Cloud.Firestore 4.7.0`) — **cần kiểm tra thêm** bằng lệnh `dotnet list package --vulnerable --include-transitive` trên máy có mạng.
2. **Cấu hình thực tế trên Render & Firebase Console:** Không có quyền truy cập bảng điều khiển Render (biến môi trường `Jwt__SecretKey`, Secret File, HTTPS redirect, auto-deploy) và Firebase Console (Firestore Security Rules, API key restrictions, backup schedule) — **cần kiểm tra thêm** trực tiếp bởi quản trị viên hạ tầng.
3. **Đo tải thực tế (Load testing / Memory profiling):** Chưa chạy thử nghiệm tải nhiều người dùng đồng thời trên môi trường staging để đo RAM của `InMemoryStudioStore` và độ trễ Blazor Server SignalR.

