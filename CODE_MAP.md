# SORA PILATES & YOGA – BẢN ĐỒ CHỨC NĂNG & MÃ NGUỒN (`CODE_MAP.md`)

Tài liệu tra cứu nhanh toàn bộ **chức năng của website**, **đường dẫn URL**, **giao diện (`.razor`)**, **xử lý nghiệp vụ (`.cs`)**, **dữ liệu/CSDL** và **giao diện CSS/ảnh**.  
Khi cần sửa một tính năng cụ thể, chỉ cần tra mục tương ứng bên dưới để mở đúng file, không cần rà lại cả dự án.

---

## 1. Kiến trúc tổng thể 4 lớp + Kiểm thử

| Thành phần | Thư mục / File chính | Vai trò |
| :--- | :--- | :--- |
| **Solution** | `PilatesStudio.slnx` | Gom toàn bộ 4 project mã nguồn và 1 project unit test |
| **Domain** | `src/PilatesStudio.Domain/` | Thực thể dữ liệu (`Entities/`), hằng số/trạng thái (`Enums/DomainEnums.cs`), quy tắc nghiệp vụ thuần (`Rules/`) |
| **Application** | `src/PilatesStudio.Application/` | Interface dịch vụ (`Interfaces/`), DTO truyền dữ liệu (`DTOs/`), ma trận phân quyền (`Security/PermissionMatrix.cs`), Việt hóa hiển thị (`Security/StudioDisplayText.cs`) |
| **Infrastructure** | `src/PilatesStudio.Infrastructure/` | Kho dữ liệu bộ nhớ & seed mẫu (`InMemoryStudioStore.cs`), cài đặt chi tiết toàn bộ Service (`Services/`), xuất Excel `.xlsx` (`OpenXmlExcelBuilder.cs`), đồng bộ Firebase Firestore (`Persistence/`) |
| **Web (Blazor Server)** | `src/PilatesStudio.Web/` | Giao diện trang Razor (`Components/Pages/`), layout dùng chung (`Components/Layout/`, `Components/Shared/`), CSS & ảnh (`wwwroot/`), API đăng nhập & cấu hình khởi động (`Program.cs`, `Extensions/`, `Endpoints/`) |
| **Tests (xUnit)** | `tests/PilatesStudio.Tests/` | Bộ 26 unit test kiểm tra bảo mật, đặt lịch, gói tập, voucher, hoàn tiền |

---

## 2. Bản đồ chi tiết từng chức năng & file code liên quan

### 2.1. Khởi động ứng dụng, Bảo mật Pipeline, JWT & Đồng bộ Firestore
- **Khởi động & Middleware**: `src/PilatesStudio.Web/Program.cs`
- **Đăng ký DI Services, Rate Limit, JWT & Policy quyền**: `src/PilatesStudio.Web/Extensions/ServiceCollectionExtensions.cs`
- **Security Headers (CSP, Frame, Nosniff) & Trigger đồng bộ Firestore lúc khởi động**: `src/PilatesStudio.Web/Extensions/ApplicationPipelineExtensions.cs`
- **Tạo & xác thực JWT Token**: `src/PilatesStudio.Web/Extensions/JwtTokenService.cs`
- **API cấp token `/api/auth/token`**: `src/PilatesStudio.Web/Endpoints/AuthEndpoints.cs`
- **Cấu hình môi trường**: `src/PilatesStudio.Web/appsettings.json`, `src/PilatesStudio.Web/appsettings.Development.json`, `src/PilatesStudio.Web/Properties/launchSettings.json`
- **Kho dữ liệu bộ nhớ (Seed mẫu + `MarkChanged`/`MarkDeleted`)**: `src/PilatesStudio.Infrastructure/Services/InMemoryStudioStore.cs`
- **Đồng bộ 2 chiều lên Firebase Firestore**: `src/PilatesStudio.Infrastructure/Persistence/FirestoreSyncService.cs`, key JSON tại gốc repo (`sora-pilates-1d050-firebase-adminsdk-fbsvc-c5284170cd.json`)
- **Mô tả Schema/Index dự phòng CSDL quan hệ**: `src/PilatesStudio.Infrastructure/Persistence/CodeFirstModelCatalog.cs`

---

### 2.2. Giao diện tổng thể, Menu, Footer, Font & Hệ thống Animation/CSS
- **Nạp Google Fonts, Favicon, Cache-busting CSS (`?v=...`), JS cuộn/hiện khối (`soraStudio.initMotion`) & tải file/copy**: `src/PilatesStudio.Web/Components/App.razor`
- **Định tuyến gốc & Nhập `@using` toàn cục**: `src/PilatesStudio.Web/Components/Routes.razor`, `src/PilatesStudio.Web/Components/_Imports.razor`
- **Thanh tiện ích trên cùng, Hộp thư thông báo nhỏ bật tại chỗ, Tên tài khoản căn giữa, Navbar phân quyền 4 vai trò, Cảnh báo NV/Quản lý, Đổi mật khẩu lần đầu, Sticky CTA mobile**: `src/PilatesStudio.Web/Components/Layout/MainLayout.razor`
- **Chân trang (Địa chỉ, Hotline, Giờ mở cửa, Liên kết nhanh)**: `src/PilatesStudio.Web/Components/Layout/StudioFooter.razor`
- **Component dùng chung**:
  - Huy hiệu hình thức lớp & trạng thái: `src/PilatesStudio.Web/Components/Shared/StatusBadge.razor`
  - Bộ chọn học viên có thanh tìm kiếm nhanh: `src/PilatesStudio.Web/Components/Shared/MemberSearchPicker.razor`
  - Phân trang bảng dữ liệu: `src/PilatesStudio.Web/Components/Shared/Pager.razor`
- **Hệ thống CSS (tại `src/PilatesStudio.Web/wwwroot/css/`)**:
  - Bảng màu `--sora-*`, font, bo góc, bóng đổ & hiệu ứng `[data-reveal]`: `tokens.css`
  - Thanh utility bar, Navbar kính mờ động `.is-scrolled`, Footer & `@keyframes`: `layout.css`
  - Nút bấm chuẩn chiều cao (`44px`/`36px`/`30px`), thẻ KPI, thẻ gói tập, thẻ lịch tuần `.session-card`, bảng, modal & responsive mobile: `components.css`
  - Trang chủ (Hero, Marquee, Bento 3 giá trị, 6 giá trị cốt lõi, Chuẩn mực giảng dạy, Bảng tin, `.workspace-hero-bar`) & trang Đăng nhập: `home.css`
- **Hình ảnh thương hiệu (`src/PilatesStudio.Web/wwwroot/images/`)**:
  - Logo chính thức: `sora-logo.jpg`
  - Ảnh Hero phòng tập: `sora-hero-studio.jpg`
  - Ảnh trung tâm 6 giá trị: `sora-reformer-pillar.jpg`
  - Ảnh editorial Chuẩn mực giảng dạy & Auth: `sora-editorial-studio.jpg`

---

### 2.3. Trang chủ (Khách chưa đăng nhập & Workspace 4 vai trò)
- **URL**: `/`
- **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Dashboard/Index.razor`
  - *Chưa đăng nhập*: Hero ánh nắng + con dấu logo xoay + dải Marquee + 3 thẻ Thân–Tâm–Trí + Sáu giá trị cốt lõi + Chuẩn mực giảng dạy + Bảng tin mới nhất.
  - *Đã đăng nhập*: Thanh thao tác nhanh (`.workspace-hero-bar`), thẻ KPI theo vai trò, Lịch lớp hôm nay / Chọn lớp nhanh cho Học viên (gồm cả đặt 1-1/1-2 linh hoạt), Việc cần làm hôm nay và Bảng tin.
- **Service liên quan**: `IStudioScheduleService`, `IStudioOperationsService`, `ICrmAndPackageService`, `IRatingService`, `INewsService`, `ICurrentUserContext`.

---

### 2.4. Tài khoản, Đăng nhập, Đăng ký tập thử, Quên mật khẩu & Phân quyền
- **Đăng nhập / Đăng ký tập thử / Quên mật khẩu**:
  - **URL**: `/login`, `/register`, `/forgot-password`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Accounts/AuthPortal.razor`
- **Trang cá nhân & Đổi mật khẩu**:
  - **URL**: `/profile`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Accounts/Profile.razor`
- **Quản lý Tài khoản hệ thống (Tạo TK Khách/NV/HLV, Cấp mật khẩu tạm, Khóa/Mở khóa – ẩn SĐT & mã hóa mật khẩu)**:
  - **URL**: `/accounts`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Accounts/AccountManagement.razor`
- **Logic, Quyền & Dữ liệu**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/IAccountService.cs`, `src/PilatesStudio.Application/Interfaces/ICurrentUserContext.cs`, `src/PilatesStudio.Application/DTOs/AccountDtos.cs`
  - Ma trận phân quyền 4 vai trò: `src/PilatesStudio.Application/Security/PermissionMatrix.cs`
  - Cài đặt PBKDF2-SHA256, xác thực & ngữ cảnh user: `src/PilatesStudio.Infrastructure/Services/AccountService.cs`, `src/PilatesStudio.Infrastructure/Services/CurrentUserContext.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/StudioAndAuthEntities.cs`

---

### 2.5. Lịch lớp, Đặt/Hủy lớp, Điểm danh & Quản lý Buổi học
- **Lịch lớp theo Tuần / Danh sách (ngắn gọn, xem chi tiết & đăng ký 1 chạm)**:
  - **URL**: `/booking/schedule`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Booking/Schedule.razor`
- **Tạo mới & Chỉnh sửa lớp học (1-4 cố định giờ / 1-1 & 1-2 theo tuần; Admin sửa lớp đã diễn ra)**:
  - **URL**: `/booking/create`, `/booking/edit/{SessionId}`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Booking/ClassForm.razor`
- **Danh sách toàn bộ lớp học**:
  - **URL**: `/booking/classes`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Booking/ClassList.razor`
- **Chi tiết 1 buổi học (Điểm danh, Đăng ký hộ HV qua `MemberSearchPicker`, Hủy lớp, Danh sách chờ)**:
  - **URL**: `/booking/session/{SessionId}`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Booking/SessionDetail.razor`
- **Lịch tập của tôi & Sổ giao dịch buổi tập (Member)**:
  - **URL**: `/booking/my-bookings`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Booking/MyBookings.razor`
- **Logic, Quy tắc & Dữ liệu**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/IStudioScheduleService.cs`, `src/PilatesStudio.Application/DTOs/BookingDtos.cs`
  - Service đặt/hủy lớp, chống trùng HLV/phòng, waitlist, điểm danh: `src/PilatesStudio.Infrastructure/Services/StudioScheduleService.cs`
  - Quy tắc giờ/ngày lễ/định dạng lớp: `src/PilatesStudio.Domain/Rules/ClassScheduleRules.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/BookingEntities.cs`

---

### 2.6. Quản lý Học viên (CRM) & Học viên gắn bó lâu dài
- **Danh sách Học viên & Tạo mới / Nút sửa nhanh cho Admin**:
  - **URL**: `/members`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Members/MemberList.razor`
- **Hồ sơ chi tiết Học viên (Chỉnh sửa thông tin bởi Admin, Sức khỏe & Cam kết, Ghi chú HLV, Gộp trùng, Xóa mềm)**:
  - **URL**: `/members/{MemberId}`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Members/MemberDetail.razor`
- **Danh sách Học viên gắn bó lâu dài (lọc theo thời gian đăng ký & số buổi đã tập)**:
  - **URL**: `/members/long-term`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Members/LongTermMembers.razor`
- **Logic & Dữ liệu**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/ICrmAndPackageService.cs`, `src/PilatesStudio.Application/DTOs/CrmAndPackageDtos.cs`
  - Service: `src/PilatesStudio.Infrastructure/Services/CrmAndPackageService.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/CrmEntities.cs`

---

### 2.7. Danh mục Gói tập & Quản lý Gói của Học viên
- **Danh mục Gói tập công khai (kèm modal Yêu cầu tư vấn & Quản lý thêm/sửa gói)**:
  - **URL**: `/packages/catalog`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Packages/PackageCatalog.razor`
- **Quản lý Gói của Học viên (Bảo lưu, Mở bảo lưu, Điều chỉnh buổi, Chuyển nhượng gói, Thu hồi buổi quá hạn 1 tháng)**:
  - **URL**: `/packages/member-packages`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Packages/MemberPackages.razor`
- **Logic & Dữ liệu**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/ICrmAndPackageService.cs`, `src/PilatesStudio.Application/DTOs/CrmAndPackageDtos.cs`
  - Service: `src/PilatesStudio.Infrastructure/Services/CrmAndPackageService.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/PackageEntities.cs`

---

### 2.8. Đăng ký Gói tập & Thanh toán
- **Đăng ký gói tập mới & Áp dụng Voucher**:
  - **URL**: `/payments/register`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Payments/PackageRegistration.razor`
- **Logic & Dữ liệu**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/IStudioOperationsService.cs`, `src/PilatesStudio.Application/DTOs/OperationsDtos.cs`
  - Service: `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/PaymentAndVoucherEntities.cs`

---

### 2.9. Quản lý Voucher (Tự sinh mã, Lấy mã giới hạn & Xuất Excel `.xlsx`)
- **URL**: `/vouchers`
- **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Vouchers/VoucherManagement.razor`
  - Bắt buộc đặt **Tên chương trình ưu đãi**; để trống ô Mã sẽ tự sinh mã duy nhất.
  - Bảng theo dõi chỉ hiện số mã **đã sử dụng**, **chưa sử dụng**, **khả dụng còn lại**.
  - Nút **Lấy mã** (giới hạn đúng số lượng mã chưa lấy/chưa dùng còn lại), copy nhanh & **Xuất Excel (`.xlsx`)** có cột *Đã sử dụng / Chưa sử dụng*.
- **Logic & Xuất Excel**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/IStudioOperationsService.cs`, `src/PilatesStudio.Application/DTOs/OperationsDtos.cs`
  - Service xử lý: `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs`
  - Bộ tạo file `.xlsx` thuần OpenXML: `src/PilatesStudio.Infrastructure/Services/OpenXmlExcelBuilder.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/PaymentAndVoucherEntities.cs`

---

### 2.10. Giảng viên, Lịch dạy, Lương & Dạy thay
- **Danh bạ Giảng viên (thông tin chuyên môn & chứng chỉ)**:
  - **URL**: `/instructors/directory`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Instructors/InstructorDirectory.razor`
- **Hồ sơ chi tiết & Lịch sử giảng dạy của 1 Giảng viên**:
  - **URL**: `/instructors/{InstructorId}`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Instructors/InstructorProfile.razor`
- **Trung tâm Bảng công, Lương, Phụ cấp & Yêu cầu Dạy thay**:
  - **URL**: `/instructors`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Instructors/InstructorHub.razor`
- **Logic & Dữ liệu**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/IStudioOperationsService.cs`, `src/PilatesStudio.Application/Interfaces/IStudioScheduleService.cs`, `src/PilatesStudio.Application/DTOs/InstructorDtos.cs`
  - Service: `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs`, `src/PilatesStudio.Infrastructure/Services/StudioScheduleService.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/InstructorAndPayrollEntities.cs`

---

### 2.11. Đánh giá Lớp học & Chăm sóc Phản hồi thấp
- **URL**: `/ratings`
- **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Ratings/ClassRatings.razor`
- **Logic, Quy tắc & Dữ liệu**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/IRatingService.cs`, `src/PilatesStudio.Application/DTOs/RatingDtos.cs`
  - Quy tắc ẩn danh & kiểm tra điều kiện chấm sao: `src/PilatesStudio.Domain/Rules/RatingRules.cs`
  - Service: `src/PilatesStudio.Infrastructure/Services/RatingService.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/NotificationRatingAndReportEntities.cs`

---

### 2.12. Tin tức & Bài viết Studio
- **Danh sách Tin tức (Công khai cho Khách & Quản trị đăng/ghim/sửa/xóa cho NV & Quản lý)**:
  - **URL**: `/news`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/News/NewsList.razor`
- **Xem chi tiết 1 bài viết**:
  - **URL**: `/news/{NewsId}`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/News/NewsDetail.razor`
- **Logic & Dữ liệu**:
  - Interface & DTO: `src/PilatesStudio.Application/Interfaces/INewsService.cs`, `src/PilatesStudio.Application/DTOs/NewsDtos.cs`
  - Service: `src/PilatesStudio.Infrastructure/Services/NewsService.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/NewsAndAnalyticsEntities.cs`

---

### 2.13. Thông báo, Nhắc lịch & Quản trị Mẫu thông báo
- **Hộp Thông báo của Học viên / Người dùng**:
  - **URL**: `/notifications`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Notifications/NotificationCenter.razor`
- **Quản trị Thông báo (Gửi chiến dịch, Sửa mẫu, Xóa thông báo đã diễn ra, Việt hóa loại sự kiện)**:
  - **URL**: `/admin/notifications`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Notifications/NotificationAdmin.razor`
- **Logic, Việt hóa & Dữ liệu**:
  - Helper Việt hóa sự kiện/kênh/trạng thái: `src/PilatesStudio.Application/Security/StudioDisplayText.cs`
  - Interface & Service: `src/PilatesStudio.Application/Interfaces/IStudioOperationsService.cs`, `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs`
  - Entity: `src/PilatesStudio.Domain/Entities/NotificationRatingAndReportEntities.cs`

---

### 2.14. Báo cáo Vận hành / Doanh thu & Nhật ký Hệ thống (Audit)
- **Báo cáo tổng hợp (Doanh thu thực nhận vs buổi đã tập, Tỷ lệ lấp đầy, Tăng trưởng MoM/QoQ, Xuất CSV)**:
  - **URL**: `/reports`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Reports/ReportsHub.razor`
- **Nhật ký kiểm toán (Audit Log) & Duyệt xóa cứng Học viên (Manager)**:
  - **URL**: `/audit`, `/security/audit-logs`
  - **Giao diện**: `src/PilatesStudio.Web/Components/Pages/Security/AuditAndRoadmap.razor`
- **Logic & Dữ liệu**:
  - DTO: `src/PilatesStudio.Application/DTOs/AnalyticsDtos.cs`
  - Service: `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs`, `src/PilatesStudio.Infrastructure/Services/CrmAndPackageService.cs`
  - Entity dùng chung & Audit: `src/PilatesStudio.Domain/Entities/BaseEntities.cs`, `src/PilatesStudio.Domain/Entities/DomainEntities.cs`, `src/PilatesStudio.Domain/Entities/NewsAndAnalyticsEntities.cs`

---

### 2.15. Bộ Kiểm thử tự động (Unit Tests)
- **Test Harness dùng chung**: `tests/PilatesStudio.Tests/TestStudioHarness.cs`
- **Bảo mật, phân quyền, PBKDF2, JWT**: `tests/PilatesStudio.Tests/AuthAndSecurityTests.cs`
- **Lịch lớp, đặt/hủy, chống trùng, sửa lớp đã diễn ra**: `tests/PilatesStudio.Tests/BookingAndScheduleTests.cs`
- **Gói tập 1 tháng, bảo lưu, voucher tự sinh/lấy mã/Excel, hoàn tiền, xóa thông báo cũ**: `tests/PilatesStudio.Tests/PackageVoucherFinanceTests.cs`

---

## 3. Tra cứu nhanh: "Muốn sửa X thì mở file nào?"

| Cần sửa gì? | Mở ngay các file sau |
| :--- | :--- |
| **Đổi màu sắc, font chữ, kích thước nút, bóng, bo góc** | `src/PilatesStudio.Web/wwwroot/css/tokens.css`, `components.css`, `layout.css` (sau khi sửa nhớ tăng `?v=...` trong `Components/App.razor`) |
| **Sửa giao diện Trang chủ, Hero, Marquee, Bảng tin** | `src/PilatesStudio.Web/Components/Pages/Dashboard/Index.razor` + `wwwroot/css/home.css` |
| **Sửa Menu điều hướng trên cùng hoặc Footer** | `src/PilatesStudio.Web/Components/Layout/MainLayout.razor`, `StudioFooter.razor` + `wwwroot/css/layout.css` |
| **Sửa giao diện Đăng nhập / Tập thử / Quên mật khẩu** | `src/PilatesStudio.Web/Components/Pages/Accounts/AuthPortal.razor` + `wwwroot/css/home.css` |
| **Sửa giao diện Lịch tuần / Danh sách lớp** | `src/PilatesStudio.Web/Components/Pages/Booking/Schedule.razor` + `wwwroot/css/components.css` |
| **Sửa quy tắc đặt lịch, hủy lịch, trùng HLV/phòng, lớp 1-4 vs 1-1/1-2** | `src/PilatesStudio.Infrastructure/Services/StudioScheduleService.cs` + `Domain/Rules/ClassScheduleRules.cs` |
| **Sửa phân quyền 4 vai trò (Ai được xem/sửa gì)** | `src/PilatesStudio.Application/Security/PermissionMatrix.cs` |
| **Sửa logic Voucher hoặc cột file Excel xuất ra** | `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs`, `OpenXmlExcelBuilder.cs` + `Pages/Vouchers/VoucherManagement.razor` |
| **Sửa nội dung & câu chữ Thông báo tiếng Việt** | `src/PilatesStudio.Application/Security/StudioDisplayText.cs`, `InMemoryStudioStore.cs`, `Pages/Notifications/NotificationAdmin.razor` |
| **Sửa dữ liệu mẫu mặc định ban đầu** | `src/PilatesStudio.Infrastructure/Services/InMemoryStudioStore.cs` |
| **Cấu hình JWT Production hoặc Firebase Firestore** | `src/PilatesStudio.Web/appsettings.json`, `Infrastructure/Persistence/FirestoreSyncService.cs` |
| **Sửa cổng chạy localhost khi debug** | `src/PilatesStudio.Web/Properties/launchSettings.json` |

