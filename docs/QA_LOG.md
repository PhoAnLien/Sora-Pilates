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

---

## Phiên rà soát kỹ thuật (Kiến trúc, Bảo mật & Kiểm thử): 2026-12-29 16:26 (UTC+7)

> Báo cáo chi tiết đầy đủ xem tại `docs/audit-report.md`. Các mã `QA-001`, `QA-002` vẫn giữ trạng thái `Đang mở` (không báo cáo trùng).

### Các khu vực đã rà soát
- Toàn bộ 4 project (`Domain`, `Application`, `Infrastructure`, `Web`), Minimal API endpoints (`AuthEndpoints`, `CalendarEndpoints`, `FaceIdEndpoints`), cấu hình (`appsettings.json`, `.gitignore`, `Dockerfile`) và 26 unit tests (`tests/PilatesStudio.Tests`).

### Các vấn đề mới ghi nhận
- **AUTH-001** `[Cao]` **IDOR công khai trên `GET /api/calendar/member/{memberId}.ics`** (`CalendarEndpoints.cs:40-72`): Gắn `.AllowAnonymous()` không kiểm tra chủ sở hữu, lộ tên và lịch tập cá nhân. Trạng thái: `Đang mở`.
- **AUTH-002** `[Cao]` **`POST /api/health/resync` và `GET /api/health` mở công khai ẩn danh** (`FaceIdEndpoints.cs:14-56`): Có thể bị kích hoạt đồng bộ lại 32 collection Firestore liên tục và lộ `lastSyncError`. Trạng thái: `Đang mở`.
- **SEC-001** `[Cao]` **Nguy cơ SSRF trên `DeviceApiUrl` của Face ID** (`FaceIdAttendanceService.cs:84-85, 317, 360`): Chỉ kiểm tra `http://`/`https://`, chưa chặn IP mạng nội bộ/metadata. Trạng thái: `Đang mở`.
- **DATA-001** `[Cao]` **Thiếu transaction khi ghi Firestore & hàng đợi ghi RAM không retry bền vững** (`FirestoreSyncService.cs:256-340`): Nguy cơ mất/lệch dữ liệu nếu server restart đột ngột. Trạng thái: `Đang mở`.
- **ARCH-001** `[Trung bình]` **Presentation inject trực tiếp `InMemoryStudioStore`/`FirestoreSyncService`** (`MainLayout.razor:9`, `Dashboard/Index.razor:10`, `CalendarEndpoints.cs:20`). Trạng thái: `Đang mở`.
- **ARCH-002** `[Trung bình]` **God-class quá lớn** (`StudioOperationsService.cs` 2.066 dòng, `StudioScheduleService.cs` 1.501 dòng, `VoucherManagement.razor` 1.170 dòng). Trạng thái: `Đang mở`.
- **AUTH-003** `[Trung bình]` **JWT lưu ở `localStorage` & timer refresh tra cứu theo `FullName`** (`AuthPortal.razor:252`, `MainLayout.razor:377-378`). Trạng thái: `Đang mở`.
- **AUTH-004** `[Trung bình]` **Thiếu kiểm tra ranh giới `BranchId` ở một số thao tác theo ID** (`CrmAndPackageService.cs`, `StudioOperationsService.cs:981`). *(Tiềm ẩn khi mở rộng đa chi nhánh)*. Trạng thái: `Đang mở`.
- **AUTH-005** `[Trung bình]` **Seed sẵn `ApiKey` Face ID cố định trong mã nguồn** (`InMemoryStudioStore.cs:1097`). Trạng thái: `Đang mở`.
- **SEC-002** `[Trung bình]` **Thiếu Rate Limit chặt & khóa tạm brute-force cho đăng nhập và mã Voucher** (`ServiceCollectionExtensions.cs:62-70`, `AccountService.cs:338`). Trạng thái: `Đang mở`.
- **SEC-003** `[Trung bình]` **Nguy cơ CSV Formula Injection ở các hàm xuất `.csv`** (`PackageRegistration.razor:506`, `MemberList.razor`, `StudioOperationsService.cs`). Trạng thái: `Đang mở`.
- **SEC-004** `[Trung bình]` **CSP cho phép `'unsafe-inline'` ở `script-src`** (`ApplicationPipelineExtensions.cs:24`). Trạng thái: `Đang mở`.
- **DATA-002** `[Trung bình]` **Đồng bộ toàn phần 32 collection mỗi 45s & Singleton RAM không scale ngang** (`FirestoreSyncService.cs:223-231`). Trạng thái: `Đang mở`.
- **DATA-003** `[Trung bình]` **Truy vấn lặp N+1 trong bộ nhớ thiếu chỉ mục phụ** (`Dashboard/Index.razor:76`, `ReportsHub.razor:141`). Trạng thái: `Đang mở`.
- **TEST-001** `[Trung bình]` **Thiếu unit/integration test cho Face ID, `StudioPromotion`, `CalendarEndpoints`, `FirestoreSyncService`**. Trạng thái: `Đang mở`.
- **ARCH-003 / ARCH-004 / SEC-005 / SEC-006 / DATA-004 / TEST-002 / UI-001 / UI-002** `[Thấp]` — Mã nguồn dư thừa (Payroll/OneToSix), tính lại trên render, `Firebase:WebApiKey` trong `appsettings.json`, lộ `ex.Message` thiết bị, `sora-audit-log.txt` lưu trên ổ đĩa tạm container, log `Console.WriteLine`, loading/a11y modal. Trạng thái: `Đang mở`.

### Việc cần kiểm tra lại ở lần sau
- Chạy `dotnet list package --vulnerable --include-transitive` trên máy có mạng để kiểm tra CVE thư viện phụ thuộc.
- Rà soát cấu hình trực tiếp trên Render (`Jwt__SecretKey`, Secret File) và Firebase Console (Firestore Rules, API key restrictions, lịch Backup).
- Xác minh lại các mã `[Cao]` (`AUTH-001`, `AUTH-002`, `SEC-001`, `DATA-001`) sau khi triển khai bản vá.



---

## Cập nhật khắc phục bảo mật & độ bền dữ liệu: 2026-12-29 16:40 (UTC+7)
- **Đã xử lý hoàn toàn (GĐ1 + GĐ2):** `AUTH-001`, `AUTH-002`, `AUTH-005`, `SEC-001`, `SEC-002`, `SEC-003`, `SEC-004`, `SEC-006`, `DATA-001`.
- **Đã xử lý một phần:** `AUTH-003` (đã sửa làm mới JWT theo `CurrentAccountId` và tự đăng xuất khi khóa tài khoản; phần chuyển sang cookie `HttpOnly` để bước sau).
- **Còn mở (GĐ3–GĐ5):** `ARCH-001`, `ARCH-002`, `ARCH-003`, `ARCH-004`, `AUTH-004`, `SEC-005`, `DATA-002`, `DATA-003`, `DATA-004`, `TEST-001`, `TEST-002`, `UI-001`, `UI-002`.

## Cập nhật tối ưu hiệu năng & sao lưu (GĐ3): 2026-12-29 16:43 (UTC+7)
- **Đã xử lý:** `DATA-002` (tách làm mới bảng phụ 5 phút/lần, giảm >90% lượt đọc Firestore), `DATA-003` (khử N+1 trên `Dashboard/Index.razor`), `AUTH-004` (ràng buộc `BranchId` khi bảo lưu gói/thu nợ), `DATA-004` (bổ sung hướng dẫn sao lưu & khôi phục tại `docs/backup-restore.md`).


---

## Phiên phân tích nghiệp vụ Tài chính, Thu tiền & Công nợ: 2026-12-31 22:44 (UTC+7)

> Báo cáo phân tích chi tiết và đề xuất thiết kế thống nhất xem tại `docs/payment-debt-analysis.md`. Phiên này chỉ phân tích và đề xuất, chưa sửa mã nguồn.

### Các khu vực đã rà soát
- Luồng thu tiền tại quầy & chuyển khoản QR (`PackageRegistration.razor`, `StudioOperationsService.cs`, `PaymentWebhookEndpoints.cs`)
- Thực thể tài chính & đồng bộ Firestore (`PaymentAndVoucherEntities.cs`, `InMemoryStudioStore.cs`, `FirestoreSyncService.cs`)
- Phân quyền & các màn hình liên quan (`PermissionMatrix.cs`, `MemberDetail.razor`, `ReportsHub.razor`)

### Các vấn đề mới ghi nhận
- **FIN-01** `[Nghiêm trọng]` **Hội viên (`Member`) có thể tự chọn `Thu tại quầy` và tự cấp buổi tập miễn phí** (`PackageRegistration.razor:201`, `PermissionMatrix.cs:54`, `StudioOperationsService.cs:1295-1335`): Giao diện không ẩn phương thức tiền mặt với `Member` và server không chặn `Member` gọi `RegisterPackageAndPay`. Trạng thái: `Đang mở`.
- **FIN-02** `[Nghiêm trọng]` **Xác nhận thủ công trên modal QR tạo đơn trùng với đơn `PendingTransfer`, nguy cơ cấp gói 2 lần khi Webhook về sau** (`PackageRegistration.razor:689-698`, `StudioOperationsService.cs:1165-1267`). Trạng thái: `Đang mở`.
- **FIN-03** `[Nghiêm trọng]` **Bảng `payments` (`PaymentTransaction`) không được tạo/lưu ở mọi luồng thu tiền & thu nợ** (`PaymentAndVoucherEntities.cs:225-259`, `StudioOperationsService.cs:1351, 1466`): Cộng dồn trực tiếp vào `order.PaidAmountVnd`, làm mất lịch sử và phương thức của từng đợt thanh toán. Trạng thái: `Đang mở`.
- **FIN-04** `[Nghiêm trọng]` **Mất vết các giao dịch chuyển khoản bất thường (sai mã nội dung, chuyển thiếu, chuyển dư, chuyển sau khi QR hết hạn 10 phút)** (`StudioOperationsService.cs:1174-1182, 1218`): Webhook chỉ trả lỗi hoặc bỏ qua phần dư, không lưu vào collection `bankTransactions`. Trạng thái: `Đang mở`.
- **FIN-05** `[Cao]` **Collection `refunds` và `cashierShiftClosures` có ghi nhưng không nạp khi khởi động server** (`FirestoreSyncService.cs:144-160` vs `445-446`): Mất dữ liệu hoàn tiền và chốt ca trong RAM sau khi restart. Trạng thái: `Đang mở`.
- **FIN-06** `[Cao]` **Thiếu Firestore Transaction liên bảng và `ProcessedIdempotencyKeys` chỉ lưu trong RAM** (`FirestoreSyncService.cs:370-385`, `InMemoryStudioStore.cs:179`). Trạng thái: `Đang mở`.
- **FIN-07** `[Cao]` **`CloseCashierShift` cộng dồn toàn bộ lịch sử đơn thay vì lọc theo ca, thiếu kiểm đếm tiền mặt và duyệt của Quản lý** (`StudioOperationsService.cs:1639-1673`). Trạng thái: `Đang mở`.
- **FIN-08** `[Trung bình]` **Sinh `orderId` theo `RegistrationOrders.Count + 1` có nguy cơ trùng ID và ghi đè document** (`StudioOperationsService.cs:1098, 1348`). Trạng thái: `Đang mở`.
- **FIN-09** `[Trung bình]` **Đơn `PendingTransfer` treo vĩnh viễn nếu khách đóng tab trước khi hết timer 10 phút** (`PackageRegistration.razor:608-643`). Trạng thái: `Đang mở`.
- **FIN-10** `[Cần kiểm tra thêm]` **Chưa có file `firestore.rules` trong repo** — cần kiểm tra trực tiếp trên Firebase Console (`sora-pilates-1d050`) để chắc chắn Security Rules đang chặn truy cập trực tiếp từ client. Trạng thái: `Đang mở`.

### Việc cần làm tiếp theo
- Đã chốt toàn bộ phạm vi nghiệp vụ (31/12/2026): **Tất cả gói đều được ghi nợ, không tỷ lệ tối thiểu, không hạn nợ, không luồng duyệt, không hoàn tiền, không đảo bút toán, không chốt ca (hiển thị & tổng hợp theo tháng), giữ 4 vai trò (không cần Kế toán)**.
- Sẵn sàng triển khai theo lộ trình tinh gọn 3 giai đoạn trong `docs/payment-debt-analysis.md` (bắt đầu từ Giai đoạn 1: vá `FIN-01`, `FIN-02`, `FIN-08`, gỡ giới hạn 50%/14 ngày, kiểm tra `FIN-10`).

## Cập nhật triển khai Thu tiền, Công nợ & Sổ lần thu (GĐ1–GĐ3): 2026-12-31 23:05 (UTC+7)
- **Đã xử lý:**
  - `FIN-01`: Chặn `Member` gọi `RegisterPackageAndPay` ở server và ẩn tùy chọn thu tại quầy trên giao diện.
  - `FIN-02`: Sửa nút xác nhận thủ công trên modal QR gọi `ConfirmPendingBankTransferManually` lên đúng đơn `PendingTransfer` hiện tại (không tạo đơn trùng).
  - `FIN-03`: Kích hoạt sổ cái `payments` (`PaymentTransaction`) bất biến có `MonthKey` và `Method` (phân biệt rõ **Tiền mặt** / **Chuyển khoản** cho từng đợt trả từng phần), đồng bộ `Member.TotalDebtVnd` và tự động backfill cho các phiếu cũ.
  - `FIN-04`: Lưu toàn bộ giao dịch Webhook vào `bankTransactions` (chống trùng bền vững, lưu đủ các giao dịch lệch tiền / sai nội dung / quá hạn QR) kèm chức năng khớp thủ công `MatchBankTransactionManually`.
  - `FIN-05` & `FIN-08`: Nạp đủ `payments`, `bankTransactions`, `refunds`, `cashierShiftClosures` khi khởi động; đổi sinh mã phiếu sang `RCV-{yyyyMMdd}-{4HEX}`.
  - Nâng cấp `PackageRegistration.razor` (`/payments`, `/payments/register`) thành **Trung tâm Thu tiền & Công nợ** (4 tab, bộ lọc theo tháng, thu một phần/0đ cho mọi gói, modal thu nợ phân biệt Tiền mặt/Chuyển khoản), thêm tab **Thanh toán & Công nợ** trên `MemberDetail.razor` và tính doanh thu theo thực thu `payments` trên `ReportsHub.razor`.
- **Còn cần kiểm tra ngoài mã nguồn:** `FIN-10` (kiểm tra Firestore Security Rules trực tiếp trên Firebase Console).
