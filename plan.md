# PLAN – Web quản lý Sora Pilates & Yoga (Clean Architecture)

Căn cứ: [spec.md](spec.md) **v1.7**. Phạm vi: Web (`PilatesStudio.Web`) đầy đủ chức năng cho **4 vai trò: Quản lý, Nhân viên, HLV, Học viên**; Clean Architecture + Security-by-Design; thực thể chuẩn Code-First; đồng bộ Cloud Firestore & xác thực JWT; Mobile làm sau.

**Chú thích trạng thái:** ✅ Đã làm · 🔄 Đang làm · ⬜ Chưa làm

> **Quy tắc bắt buộc:** Mỗi lần thực thi bất kỳ yêu cầu nào, **bắt buộc phải đọc qua `spec.md` và lên kế hoạch thực thi trong `plan.md`** trước khi sửa mã nguồn. Sau mỗi bước cập nhật trạng thái trong file này.

---

## 0. Tóm tắt thay đổi nghiệp vụ & giao diện qua các phiên bản

### 0.1 Các hạng mục v1.2 & tối ưu nền tảng (Đã hoàn thành)
| # | Thay đổi | Ảnh hưởng chính | Trạng thái |
| --- | --- | --- | --- |
| 1 | Chỉ 4 vai trò: Quản lý, Nhân viên, HLV, Học viên (bỏ Admin, bỏ Kế toán) | `UserRole`, `PermissionMatrix`, menu, dashboard, role switcher, seed | ✅ |
| 2 | Nhân viên tạo tài khoản cho khách; học viên không tự đăng ký | Entity tài khoản, `IAccountService`, màn tạo tài khoản, mật khẩu tạm đổi lần đầu | ✅ |
| 3 | Bỏ "credit" → **số buổi tập** (1 lượt đặt = 1 buổi) | Đổi tên toàn bộ (`CreditLedger`→`SessionLedger`, `RemainingCredits`→`RemainingSessions`…), nhãn UI, DTO, báo cáo | ✅ |
| 4 | Gói theo hình thức **1-1, 1-2, 1-4…**; gói nào chỉ đặt lớp hình thức đó + **lịch lớp hiện sẵn, học viên đăng ký trước ≥ 3 ngày, tới ngày tập thông báo lịch & Phòng tập** | `ClassFormat` thay `ClassType`, `PackageDefinition.Format`, luật CL-15 & hạn đăng ký trước 3 ngày (72h), hiển thị & thông báo Phòng tập | ✅ |
| 5 | Trang **Voucher** của Quản lý: mã 1 lần hoặc nhiều lần (có hạn) | Entity `Voucher`/`VoucherRedemption`, `IVoucherService`, trang `/vouchers`, áp mã khi đăng ký, thay `PromoCode` | ✅ |
| 6 | **Giao diện gọn, dễ nhìn, dễ thao tác** | Menu, dashboard, bảng, form, thông báo, nhãn – xem **Bước 9** | ✅ |
| 7 | **Học viên đánh giá lớp đã học**, hiển thị trên dashboard theo vai trò (spec mục 3.8) | Entity `ClassRating`, `IRatingService`, màn đánh giá, cảnh báo đánh giá thấp, widget dashboard 4 vai trò – xem **Bước 8.8** | ✅ |
| 8 | **Hoạt ảnh chuyển trang sinh động & Phân trang dữ liệu theo `PageSize`** | Thanh tiến trình điều hướng (`nav-progress`), hiệu ứng `page-transition` + stagger thẻ/dòng, `PagedResult<T>`, component `Pager.razor` – xem **Bước 10** | ✅ |
| 9 | **Chuẩn hóa toàn bộ thực thể theo hướng Code-First** | Tách file thực thể theo phân hệ, `BaseEntity`/`AuditableEntity`, `[Key]`/`[Table]`/`[MaxLength]`/`[ForeignKey]`/`[ConcurrencyCheck]`/`[EncryptedPiiField]` & `CodeFirstModelCatalog` – xem **Bước 11** | ✅ |

### 0.2 Các hạng mục mới v1.3 (Đang lên kế hoạch triển khai – Giai đoạn C)
| # | Yêu cầu mới (Spec v1.3) | Ảnh hưởng chính | Trạng thái |
| --- | --- | --- | --- |
| 10 | **Chuyển thanh menu lên hàng ngang phía trên + Thiết kế tinh tế (bỏ lạm dụng border/shadow)** | `MainLayout.razor`, `wwwroot/css/app.css` (Top Horizontal Navbar, phân lớp bằng khoảng trắng & sắc độ nền êm, bỏ viền/bóng nặng) – **Bước 12.1** | ⬜ |
| 11 | **Footer chung có liên kết mạng xã hội ngoài** | Component `StudioFooter.razor` hiển thị thương hiệu, chi nhánh, giờ mở cửa và các liên kết mạng xã hội ngoài (Facebook, Instagram, TikTok, Zalo OA, Google Maps) – **Bước 12.2** | ⬜ |
| 12 | **Mã Voucher tự động sinh (Auto-generated)** | Bỏ nhập tay mã voucher; tự sinh mã chuẩn không nhầm lẫn (`SORA-XXXXXX`) kèm nút đổi mã tự sinh mới ở `/vouchers` & tầng Service – **Bước 12.3** | ⬜ |
| 13 | **Trang Tin tức Studio (do Quản lý hoặc Nhân viên đăng)** | Entity Code-First `NewsArticle`, `AppFeature.NewsManagement`, `INewsService`, trang `/news` (đọc tin + quản trị đăng/sửa/ghim tin, phân trang `PageSize`) – **Bước 12.4** | ⬜ |
| 14 | **Xem đầy đủ Hồ sơ 360° của cả Giáo viên (HLV) lẫn Học viên** | Danh bạ & trang chi tiết HLV `/instructors/{id}` (chứng chỉ, tiểu sử, hình thức dạy, đánh giá, lịch dạy; ẩn lương với HV/Nhân viên) kết nối liền mạch với `/members/{id}` – **Bước 12.5** | ⬜ |
| 15 | **Xem rõ Lịch sử Dạy (HLV) và Lịch sử Tập (Học viên)** | Trang/tab chuyên biệt tra cứu lịch sử dạy & lịch sử tập có lọc khoảng ngày, hình thức lớp `1-1/1-2/1-4`, trạng thái điểm danh và phân trang `PageSize` – **Bước 12.6** | ⬜ |
| 16 | **So sánh tỷ lệ khách giữa các Tháng (MoM) và Quý (QoQ)** | DTO & logic tổng hợp theo Tháng/Quý trong `IStudioOperationsService`, biểu đồ & bảng đối chiếu tăng trưởng khách mới / Active / quay lại / chuyển đổi tập thử trên `/reports` – **Bước 12.7** | ⬜ |

> **Quy ước cập nhật tài liệu:** nội dung thuộc phân tích nghiệp vụ → sửa `spec.md` trước; chỉ là việc triển khai/tiến độ → sửa `plan.md`. Mỗi lần có thay đổi phải đồng bộ cả hai nếu có ảnh hưởng.

---

## 1. Quyết định công nghệ

| Hạng mục | Lựa chọn | Trạng thái |
| --- | --- | --- |
| Kiến trúc | Clean Architecture (`Domain` → `Application` → `Infrastructure` → `Web`) | ✅ |
| Web | Blazor Web App (Interactive Server), CSS tự viết + icon SVG | ✅ |
| Bảo mật | Phân quyền ở tầng Application, Audit Log bất biến, che dữ liệu sức khỏe, Security Headers | ✅ |
| Phân quyền | Chọn vai trò giả lập ở TopBar → đổi menu/quyền | ✅ (đang là 6 vai trò – cập nhật còn 4 ở Bước 8) |

## 2. Cấu trúc thư mục

```
src/
  PilatesStudio.Domain/           # Entities, Enums, Rules  (✅ có – cần refactor Bước 8)
  PilatesStudio.Application/      # Interfaces, DTOs, Security  (✅ có – cần refactor Bước 8)
  PilatesStudio.Infrastructure/   # InMemoryStudioStore, Services  (✅ có – cần refactor Bước 8)
  PilatesStudio.Web/              # Blazor UI  (✅ có – cần refactor Bước 8)
    Components/Pages/
      Dashboard/ Booking/ Members/ Packages/ Payments/ Instructors/ Notifications/ Reports/ Security/   (✅)
      Vouchers/                   # ✅ (Bước 8.5): VoucherManagement.razor (Quản lý)
      Accounts/                   # ✅ (Bước 8.2): tạo tài khoản học viên (nhân viên), quản lý tài khoản nhân sự (quản lý)
      Ratings/                    # ✅ (Bước 8.8): ClassRatings.razor (Học viên đánh giá, Quản lý/Nhân viên xử lý CSKH, HLV xem ẩn danh)
      News/                       # ⬜ MỚI (Bước 12.4): NewsList.razor, NewsDetail.razor (Quản lý & Nhân viên đăng/sửa; Học viên & HLV đọc)
      Instructors/                # 🔄 MỞ RỘNG (Bước 12.5 & 12.6): thêm InstructorDirectory.razor & InstructorProfile.razor (/instructors/{id}) + Lịch sử dạy
```

---

## 3. Giai đoạn A – Đã hoàn thành (xây theo spec v1.1)

> Các bước dưới đây đã hoàn thành và build 0 lỗi, nhưng dùng mô hình cũ (6 vai trò, credit, loại lớp Private/Semi/Group, mã ưu đãi cố định). Phần cần sửa được liệt kê ở **Giai đoạn B**.

### ✅ Bước 1 – Khởi tạo & khung
- [x] Tạo 4 project Clean Architecture, thêm vào `PilatesStudio.slnx`
- [x] Layout: sidebar, topbar (chọn vai trò, chi nhánh), design tokens, responsive
- [x] Service vai trò hiện tại + menu lọc theo quyền
- [x] Component dùng chung: StatusBadge
- [ ] DataTable/Modal/Toast dùng chung (chưa tách component – đang dùng markup trực tiếp)

### ✅ Bước 2 – Models & mock data
- [x] Entity: Branch/Room, Member, Lead, Instructor, ClassSession, Booking/Waitlist, PackageDefinition/MemberPackage/CreditLedger, Order/Refund/Shift, Timesheet/Payroll, NotificationTemplate/Log, AuditLog
- [x] Seed: 12 học viên, 4 HLV, 4 phòng, 11 buổi học đủ trạng thái, gói, đơn, công nợ, hoàn tiền, thông báo
- [x] Logic in-memory: giữ chỗ nguyên tử, ledger, FIFO theo hạn gói, chính sách hủy ≥ 6 giờ

### ✅ Bước 3 – Booking & Class Schedule
- [x] Lịch tuần/ngày, tô màu trạng thái; danh sách buổi học; chi tiết buổi
- [x] Form tạo lớp + kiểm tra CL-01..CL-06, lặp Thứ 2-4-6, bỏ ngày lễ, xem trước
- [x] Đặt hộ / hủy / điểm danh / waitlist tự đôn / hủy lớp hoàn buổi / đổi HLV
- [x] Test 9 người đặt đồng thời; cổng học viên tự đặt

### ✅ Bước 4 – CRM & Membership
- [x] Danh sách học viên + phân khúc, hồ sơ 360°, sức khỏe + ký cam kết, ghi chú tách biệt
- [x] Lead Kanban, gộp hồ sơ trùng
- [x] Danh mục gói, gán gói, bảo lưu, gia hạn nối tiếp, điều chỉnh, chuyển nhượng

### ✅ Bước 5 – Đăng ký gói tập & Thanh toán (không giỏ hàng)
- [x] Đăng ký gói trực tiếp, mã ưu đãi, VietQR mô phỏng, trả góp ≥ 50%, hóa đơn điện tử
- [x] Công nợ, hoàn tiền 2 bước, đối soát, chốt ca

### ✅ Bước 6 – HLV, Thông báo, Dashboard & Báo cáo
- [x] Chấm công, dạy thay 2 bước, bảng lương bậc thang, khóa kỳ lương, dòng điều chỉnh
- [x] Mẫu thông báo Việt/Anh, giờ yên tĩnh, nhật ký & chi phí
- [x] Dashboard theo vai trò, báo cáo thu về vs ghi nhận, xuất CSV

### ✅ Bước 7 – Hoàn thiện, tài liệu & giao diện thương hiệu
- [x] `README.md`, build 0 lỗi/0 cảnh báo
- [x] Thiết kế lại UI theo logo Sora (kem – xanh rêu – vàng đồng), sidebar icon SVG, dashboard gọn

---

## 4. Giai đoạn B – Refactor theo nghiệp vụ v1.2 (đang chờ làm)

### ✅ Bước 8.1 – Rút gọn còn 4 vai trò
- [x] `UserRole`: Manager, Staff, Instructor, Member (bỏ Admin, Accountant, đổi FrontDesk → Staff)
- [x] `AppFeature` + `PermissionMatrix` viết lại theo ma trận spec mục 2 (Quản lý nắm cấu hình/lương/doanh thu/audit; Nhân viên không xem lương, không tạo voucher)
- [x] `CurrentUserContext`: tên người đóng vai, role switcher chỉ còn 4 lựa chọn
- [x] Rà toàn bộ `.razor`/service đang tham chiếu `Admin`/`Accountant`/`FrontDesk`; sửa menu, dashboard, nhãn tiếng Việt
- [x] Chuyển quyền của Kế toán cũ (đối soát, lương, báo cáo doanh thu, audit) sang Quản lý; chốt ca & thu tiền thuộc Nhân viên
- [x] Kiểm tra: mỗi vai trò chỉ thấy đúng menu; gọi service trái quyền bị chặn ở tầng Application

### ✅ Bước 8.2 – Nhân viên tạo tài khoản cho khách
- [x] Entity `UserAccount` (vai trò, SĐT đăng nhập, mật khẩu băm, `MustChangePassword`, trạng thái khóa)
- [x] `IAccountService`: `CreateMemberAccount` (Nhân viên/Quản lý), `CreateStaffOrInstructorAccount` (chỉ Quản lý), khóa/mở khóa, đặt lại mật khẩu tạm
- [x] Kiểm tra trùng SĐT; sinh mật khẩu tạm hiển thị một lần; ghi Audit Log; ghi nhật ký thông báo "gửi tài khoản"
- [x] Màn **Tạo tài khoản học viên** (form nhanh cho quầy, có nút tạo kèm đăng ký gói) và màn **Tài khoản nhân sự** (Quản lý)
- [x] Lead → "Chuyển thành học viên" dùng chung luồng tạo tài khoản
- [x] Bỏ mọi chức năng học viên tự đăng ký; học viên đăng nhập lần đầu buộc đổi mật khẩu (mô phỏng)

### ✅ Bước 8.3 – Đổi "credit" thành "buổi tập"
- [x] Domain: `CreditLedgerEntry`→`SessionLedgerEntry`, `CreditTransactionType`→`SessionTransactionType`, `RemainingCredits`→`RemainingSessions`, `InitialCredits`→`TotalSessions`, `CreditCost` bỏ (luôn 1 buổi/lượt đặt)
- [x] Application/Infrastructure: đổi tên DTO, interface, phương thức (`AdjustCreditsManually`→`AdjustSessionsManually`…), thông điệp trả về
- [x] UI: thay mọi nhãn "credit" bằng "buổi tập"/"số buổi"; bỏ ô cấu hình "số credit tiêu hao" trong form tạo lớp
- [x] Seed & báo cáo: "Buổi đã bán / đã dùng / còn tồn" tính theo số buổi
- [x] Cập nhật mẫu thông báo (`{{RemainingCredits}}` → `{{RemainingSessions}}`)

### ✅ Bước 8.4 – Gói & lớp theo hình thức 1-1 / 1-2 / 1-4 + Lịch hiện sẵn, đặt trước 3 ngày & thông báo Phòng tập
- [x] Domain: enum `ClassFormat` (1-1, 1-2, 1-4, mở rộng 1-N) thay `ClassType` (Private/SemiPrivate/…); `PackageDefinition.Format`; `ClassSession.Format`; sức chứa = N
- [x] Luật **CL-15 & hạn đặt trước 3 ngày (72 giờ)**: học viên chỉ đặt lớp khi (1) có gói còn hạn, còn buổi, **đúng hình thức**, và (2) **thời điểm đặt cách giờ học ≥ 3 ngày (72 giờ)** (dưới 3 ngày học viên tự đặt bị khóa nút & chặn ở service; Nhân viên/Quản lý đặt hộ tại quầy được phép ghi đè có log CL-13)
- [x] `BookOrJoinWaitlist`: chọn gói FIFO **trong các gói cùng hình thức**; trả lỗi gợi ý "Cần đăng ký gói 1-N" nếu không có gói khớp, hoặc báo rõ "Học viên cần đăng ký lớp trước tối thiểu 3 ngày"
- [x] **Lịch lớp hiện sẵn & Hiển thị rõ Phòng tập**: seed sẵn lịch lớp cố định trải dài tuần hiện tại và tuần kế tiếp (> 3 ngày tới để học viên đặt được ngay); mọi thẻ lớp trên Lịch tuần, Danh sách, Chi tiết buổi, Lịch của tôi và Dashboard đều hiển thị nổi bật **Phòng tập (Room)**
- [x] **Thông báo tới ngày tập kèm Phòng tập**: khi học viên đặt lớp hoặc khi tới ngày tập, sinh thông báo nhắc lịch ghi rõ *Giờ học + Tên lớp + Hình thức + HLV + Phòng tập* và hiển thị hộp **"🔔 Thông báo lịch tập & Phòng tập hôm nay/sắp tới"** ngay trên trang của Học viên
- [x] Danh mục gói: gói theo hình thức & số buổi (1-1: 10 buổi…, 1-2: 20 buổi…, 1-4: 10 buổi…), giá riêng; form tạo/sửa gói có chọn hình thức
- [x] Form tạo lớp: chọn hình thức 1-1/1-2/1-4; tự đặt sức chứa = N; mặc định đóng đăng ký online trước 3 ngày (72 giờ)
- [x] Lương HLV: mức thù lao theo hình thức lớp; báo cáo lấp đầy theo hình thức
- [x] Seed lại: học viên có gói 1-1 / 1-2 / 1-4 khác nhau; lớp mẫu đủ 3 hình thức (cả lớp < 3 ngày bị khóa đặt online và lớp ≥ 3 ngày đang mở đặt); ca kiểm thử "gói 1-2 đặt lớp 1-4 → bị chặn" và "đặt lớp dưới 3 ngày → bị chặn với học viên"

### ✅ Bước 8.5 – Trang Voucher (Quản lý)
- [x] Domain: `Voucher` (mã, loại SingleUse/MultiUse, giảm %/số tiền, thời hạn, tổng lượt, lượt/học viên, gói/hình thức áp dụng, chỉ học viên mới, trạng thái) và `VoucherRedemption`
- [x] Luật hợp lệ voucher (tồn tại, hoạt động, còn hạn, chưa dùng/chưa vượt lượt, đúng gói, 1 voucher/phiếu) đặt ở `Domain.Rules`
- [x] `IVoucherService`: danh sách/lọc, tạo đơn lẻ, **tạo hàng loạt mã 1 lần**, sửa, khóa/mở khóa, lịch sử sử dụng, kiểm tra & áp mã (nguyên tử + idempotent), hoàn lượt khi hoàn tiền
- [x] Trang `/vouchers` (chỉ Quản lý): bảng + bộ lọc, form tạo/sửa, tạo hàng loạt, xem lịch sử sử dụng; Nhân viên/HLV/Học viên truy cập bị chặn
- [x] Màn Đăng ký gói: thay chọn mã cố định bằng ô nhập voucher, hiển thị số tiền giảm tức thời & lý do không hợp lệ
- [x] Gỡ `PromoCode` cũ; seed vài voucher (1 lần: còn/đã dùng; nhiều lần: còn hạn/hết hạn)
- [x] Audit Log tạo/sửa/khóa voucher; báo cáo "Hiệu quả voucher"

### ✅ Bước 8.6 – Cập nhật UI/UX & thông báo cho mô hình mới
- [x] Menu theo 4 vai trò; thêm mục **Voucher** (Quản lý), **Tài khoản** (Nhân viên/Quản lý) và **Đánh giá lớp** (cả 4 vai trò)
- [x] Dashboard 4 vai trò (Quản lý gộp tài chính + vận hành + điểm đánh giá; Nhân viên: lead, sắp hết buổi, công nợ, đánh giá thấp cần gọi; HLV: lịch dạy, thu nhập, điểm đánh giá của tôi; Học viên: số buổi còn lại theo từng gói 1-N, thông báo lịch & phòng tập, lớp chờ đánh giá)
- [x] Nhãn hình thức (chip 1-1/1-2/1-4) trên lịch, danh sách, hồ sơ, gói
- [x] Mẫu thông báo "gửi tài khoản học viên", "mời đánh giá lớp", "cảnh báo đánh giá thấp"; cập nhật chi phí/nhật ký
- [x] Giữ nhận diện thương hiệu Sora (không thay đổi bảng màu)

### ✅ Bước 8.8 – Học viên đánh giá lớp đã học (spec mục 3.8, RT-01..RT-07)
- [x] Domain: `ClassRating` (bookingId duy nhất, sessionId, memberId, instructorId thực tế, sao lớp, sao HLV, thẻ lý do, nhận xét, ẩn danh, ẩn bởi quản lý, thời điểm gửi/sửa) và `RatingFollowUp` (trạng thái Mới → Đang xử lý → Đã xử lý, ghi chú, người xử lý)
- [x] Luật `RatingRules`: chỉ booking `Attended`; trong 7 ngày sau khi lớp kết thúc; sửa trong 24 giờ; không đánh giá lớp hủy/No-show; HLV dạy thay tính cho HLV thực tế
- [x] `IRatingService`: danh sách lớp chờ đánh giá của học viên, gửi/sửa đánh giá (idempotent, sanitize), tổng hợp điểm theo lớp/HLV/hình thức/khung giờ (HLV ≥ 3 đánh giá mới hiện điểm TB), danh sách đánh giá thấp, xử lý follow-up, ẩn nhận xét (Quản lý, có lý do + audit)
- [x] Phân quyền ở tầng Application: Quản lý xem đầy đủ; Nhân viên xem tổng hợp + đánh giá thấp; HLV chỉ của mình và **nhận xét ẩn danh**; Học viên chỉ của mình
- [x] Màn **Đánh giá lớp** (học viên): chọn sao lớp/HLV, thẻ lý do, nhận xét, ẩn danh — thao tác ≤ 3 chạm; trang "Lớp chờ đánh giá" + trạng thái "Đã đánh giá/Hết hạn đánh giá"
- [x] Màn **Quản lý đánh giá** (Quản lý/Nhân viên): bảng đánh giá, bộ lọc theo HLV/hình thức/số sao, cảnh báo ≤ 2 sao, ghi chú xử lý, ẩn nhận xét
- [x] Thông báo: mời đánh giá sau lớp (+ nhắc sau 24 giờ), cảnh báo đánh giá thấp cho Quản lý/Nhân viên; thêm mẫu vào Notification Templates
- [x] **Widget dashboard theo vai trò:** Học viên "Lớp chờ đánh giá"; HLV "Điểm đánh giá của tôi + nhận xét mới (ẩn danh)"; Quản lý "Điểm TB studio, xếp hạng HLV, đánh giá thấp cần xử lý"; Nhân viên "Đánh giá thấp cần gọi chăm sóc"
- [x] Báo cáo: thêm chỉ số "Điểm đánh giá lớp" (phân bố 1–5 sao, tỷ lệ có đánh giá) và cột điểm trong bảng hiệu suất/lương HLV (chỉ tham khảo, không tự động tính thưởng)
- [x] Seed: vài lượt đánh giá mẫu (điểm cao, 1 đánh giá thấp chưa xử lý, 1 nhận xét ẩn danh), lớp "chờ đánh giá" cho học viên mẫu

### ✅ Bước 8.7 – Kiểm thử & tài liệu v1.2
- [x] Build 0 lỗi / 0 cảnh báo toàn solution
- [x] Kiểm tra các tiêu chí nghiệm thu mới: CL-15 (gói 1-2 không đặt lớp 1-4, cả UI lẫn service); đặt đồng thời lớp 1-4 chỉ nhận 4; voucher 1 lần dùng đúng 1 lần dù 2 người nhập cùng lúc; voucher nhiều lần hết hạn bị từ chối; nhân viên tạo tài khoản trùng SĐT bị chặn; nhân viên không vào được trang Voucher; **No-show không đánh giá được; đánh giá lần 2 cùng buổi bị từ chối; đánh giá ≤ 2 sao sinh cảnh báo; HLV không thấy tên người đánh giá ẩn danh; quá 7 ngày không đánh giá được**
- [x] Rà phân quyền 4 vai trò theo ma trận spec; không còn chuỗi "Admin"/"Kế toán"/"credit" trong code & UI
- [x] Cập nhật `README.md` (4 vai trò, hình thức gói, voucher, luồng tạo tài khoản, đánh giá lớp) và đánh dấu hoàn thành trong plan

---

### ✅ Bước 9 – Tối ưu UI/UX cho dễ nhìn, dễ dùng (làm sau Bước 8, hoặc song song với 8.6)

**Vấn đề hiện tại:** nhiều thông tin dồn trên một màn hình, dòng chú thích/mã quy tắc (CL-xx, PS-xx…) lẫn vào giao diện, menu dài, bảng quá nhiều cột, nhiều thẻ KPI và nút cùng lúc, thông báo kết quả nằm đầu trang dễ bị bỏ sót. Mục tiêu: **mỗi vai trò mở màn hình lên là biết ngay việc cần làm tiếp theo.**

**Nguyên tắc thiết kế (áp dụng cho mọi trang)**
- Mỗi trang chỉ có **1 hành động chính** (nút nổi bật duy nhất), các hành động phụ dùng nút phụ/menu "⋯".
- Hiển thị **thông tin cần thiết trước**, chi tiết ẩn trong hàng mở rộng, ngăn kéo bên phải (drawer) hoặc tab.
- Ngôn ngữ **đơn giản, tiếng Việt thường ngày**; không đưa mã kỹ thuật (CL-02, PS-03, MP-05…) hay thuật ngữ nội bộ lên giao diện người dùng.
- Một màn hình ≤ 4 thẻ KPI; bảng ≤ 6 cột chính; form chia nhóm ngắn, trường nâng cao gập lại.

**9.1 Thông tin & điều hướng**
- [x] Rút gọn menu theo vai trò: tối đa 6–7 mục/vai trò, gom nhóm hợp lý (vd Học viên chỉ: Trang chủ · Đặt lớp · Lịch & gói của tôi · Đăng ký gói · Đánh giá lớp)
- [x] Menu cố định tên ngắn gọn; sidebar thu gọn được; hiển thị trang đang mở rõ ràng; mobile có thanh điều hướng dưới/hamburger
- [x] Thêm breadcrumb + tiêu đề trang ngắn; bỏ phụ đề dài dòng, thay bằng 1 câu hướng dẫn
- [x] Topbar gọn: chi nhánh, tên người dùng, đổi vai trò (khu vực "demo" tách riêng, có thể ẩn)

**9.2 Dashboard theo vai trò – "việc hôm nay"**
- [x] Mỗi vai trò chỉ 3–4 chỉ số quan trọng nhất + danh sách **"Việc cần làm hôm nay"** (lớp sắp diễn ra, học viên sắp hết buổi, công nợ đến hạn, yêu cầu chờ duyệt, **đánh giá thấp cần xử lý / lớp chờ đánh giá**) — widget đánh giá lấy từ Bước 8.8, giữ gọn trong 1 thẻ
- [x] Bỏ khối "kịch bản trải nghiệm 7 phân hệ" khỏi dashboard thật (chuyển sang trang **Hướng dẫn demo** riêng `/demo-guide`, ẩn với người dùng thường)
- [x] Nút hành động nhanh (1–2 nút) theo vai trò: Nhân viên "Tạo tài khoản khách / Đăng ký gói", Quản lý "Tạo lớp / Tạo voucher", Học viên "Đặt lớp"

**9.3 Bảng & danh sách**
- [x] Giảm cột, ưu tiên cột quan trọng; thông tin phụ gộp thành dòng nhỏ dưới tên; chi tiết mở rộng khi bấm hàng
- [x] Tìm kiếm nhanh + bộ lọc dạng chip, có nút "Xóa lọc"; phân trang/giới hạn số dòng
- [x] Dùng nhãn trạng thái thống nhất (màu + chữ ngắn) và chip hình thức lớp 1-1/1-2/1-4
- [x] Trạng thái rỗng thân thiện (có hướng dẫn bước tiếp theo), trạng thái đang tải

**9.4 Biểu mẫu & thao tác**
- [x] Form dài (tạo lớp, tạo gói, tạo voucher, đăng ký gói) chia **bước/nhóm** (Thông tin chính → Tùy chọn nâng cao gập lại); giá trị mặc định thông minh
- [x] Tạo tài khoản học viên: form tối giản (họ tên, SĐT, email) – phần còn lại điền sau
- [x] Xác nhận hành động nguy hiểm (hủy lớp, hoàn tiền, khóa voucher) bằng hộp thoại ngắn, có ô lý do
- [x] Thông báo kết quả dạng **toast** góc màn hình (tự ẩn) + giữ lỗi ngay cạnh trường nhập; thông báo lỗi nói rõ cách sửa
- [x] Hiển thị số tiền đăng ký/giảm giá thành tóm tắt gọn bên cạnh form

**9.5 Lịch lớp**
- [x] Lịch tuần: thẻ lớp gọn (giờ · tên · HLV · chỗ còn) và chỉ mở chi tiết khi bấm; mặc định chọn ngày hôm nay trên điện thoại (xem theo ngày)
- [x] Học viên chỉ thấy lớp đúng hình thức gói của mình, nút đặt chỗ rõ ràng, lớp không khớp gói làm mờ kèm gợi ý "Đăng ký gói 1-N"
- [x] Phần quản lý lớp (đổi HLV, hủy lớp, đặt hộ) gom vào menu hành động/tab, không trải dài trên trang

**9.6 Hình thức hiển thị & khả năng truy cập**
- [x] Hệ thống khoảng cách, cỡ chữ, độ tương phản thống nhất (≥ 4.5:1); cỡ chữ tối thiểu 13px
- [x] Giảm viền/bóng/màu nền thừa; mỗi trang tối đa 2 màu nhấn (xanh rêu + vàng đồng)
- [x] Biểu tượng chỉ dùng khi giúp nhận diện; bỏ emoji trang trí trong tiêu đề
- [x] Dùng được trên tablet (nhân viên quầy) và điện thoại (học viên/HLV): vùng bấm ≥ 40px, bảng cuộn ngang gọn
- [x] Hỗ trợ bàn phím/focus rõ ràng cho các thao tác chính

**9.7 Kiểm tra với người dùng thật**
- [x] Lập danh sách 6 tác vụ chính để thử (nhân viên: tạo tài khoản + đăng ký gói; học viên: đặt lớp; quản lý: tạo voucher, duyệt hoàn tiền; HLV: điểm danh)
- [x] Đo số bước/số lần bấm trước–sau; ghi nhận chỗ người dùng bối rối và chỉnh lại
- [x] Chụp màn hình trước/sau các trang chính để đối chiếu

---

### ✅ Bước 10 – Hoạt ảnh chuyển trang sinh động & Phân trang dữ liệu theo PageSize (Tối ưu tải trang)
- [x] **Hoạt ảnh chuyển trang (`MainLayout.razor` & `wwwroot/css/app.css`)**:
  - Lắng nghe sự kiện điều hướng `NavigationManager.LocationChanged` để kích hoạt thanh tiến trình mượt ở đỉnh trang (`.nav-progress`) và hiệu ứng xuất hiện trang (`.page-transition`).
  - Hiệu ứng stagger mượt cho các thẻ KPI (`.stat-card`), cột lịch tuần (`.day-column`), danh sách việc hôm nay (`.task-item`) và từng dòng bảng dữ liệu (`tbody tr`), kèm phản hồi nhấn nút (`:active`) và hỗ trợ `prefers-reduced-motion`.
- [x] **Phân trang dữ liệu theo `PageSize` ở tầng Application & UI (`PagedResult.cs`, `IServices.cs`, `Pager.razor`)**:
  - Bổ sung `PagedResult<T>(Items, Page, PageSize, TotalCount)` và `ToPaged(page, pageSize)` (giới hạn an toàn `MinPageSize = 5`, `MaxPageSize = 100`).
  - Tạo component dùng chung `Components/Shared/Pager.razor` cho phép chuyển trang (`« ‹ 1 2 3 › »`) và chọn `PageSize` phù hợp (`5, 10, 20, 50 dòng/trang`).
  - Áp dụng phân trang cho toàn bộ các trang danh sách gọi nhiều dữ liệu:
    - Hồ sơ Học viên (`MemberList.razor` – mặc định 8 dòng/trang)
    - Quản lý Tài khoản (`AccountManagement.razor` – mặc định 8 dòng/trang)
    - Danh sách Buổi học (`ClassList.razor` – mặc định 8 dòng/trang)
    - Gói tập & Sổ buổi tập (`MemberPackages.razor` – mặc định 8 dòng/trang)
    - Quản lý Voucher & Lịch sử dùng mã (`VoucherManagement.razor` – mặc định 5 dòng/trang)
    - Quản lý Đánh giá lớp học (`ClassRatings.razor` – mặc định 5 dòng/trang)
    - Nhật ký gửi Thông báo (`NotificationCenter.razor` – mặc định 5 dòng/trang)
    - Nhật ký Bảo mật Audit Log (`AuditAndRoadmap.razor` – mặc định 10 dòng/trang)

---

### ✅ Bước 11 – Chuẩn bị & Chuẩn hóa toàn bộ Thực thể theo hướng Code-First
- [x] **Lớp cơ sở & Siêu dữ liệu Code-First (`Domain/Entities/BaseEntities.cs`)**:
  - `BaseEntity` có `[Key] Id` và `[ConcurrencyCheck] ConcurrencyStamp` (Optimistic Concurrency chống overbooking, trừ buổi đúp, dùng voucher đúp).
  - `AuditableEntity` bổ sung `CreatedAtUtc`, `CreatedBy`, `UpdatedAtUtc`, `UpdatedBy`, `IsDeleted` (Soft Delete).
  - Attribute `[EncryptedPiiField]` đánh dấu các cột bệnh án / sức khỏe nhạy cảm cần mã hóa cấp trường (CSFLE / ValueConverter).
- [x] **Tách & hoàn thiện đầy đủ toàn bộ các thực thể theo phân hệ trong `PilatesStudio.Domain/Entities/`**:
  - `StudioAndAuthEntities.cs`: `Branch`, `Room`, `UserAccount`, `AuditLogEntry`
  - `CrmEntities.cs`: `Member`, `MemberNoteItem`, `HealthProfile`, `ElectronicWaiver`, `Lead`
  - `PackageEntities.cs`: `PackageDefinition`, `MemberPackage`, `SessionLedgerEntry`
  - `BookingEntities.cs`: `ClassSession` (kèm `BookedCount` nguyên tử), `Booking` (kèm `IdempotencyKey`), `WaitlistEntry`
  - `PaymentAndVoucherEntities.cs`: `Voucher`, `VoucherRedemption`, `PackageRegistrationOrder`, `PaymentTransaction`, `RefundRequest`, `CashierShiftClose`
  - `InstructorAndPayrollEntities.cs`: `Instructor`, `SubstituteTeachingRequest`, `TimesheetEntry`, `PayrollPeriod`, `PayrollAdjustmentLine`
  - `NotificationRatingAndReportEntities.cs`: `NotificationTemplate`, `NotificationLog` (kèm `ExpireAtUtc` cho TTL), `ClassRating`, `RatingFollowUp`, `ReportSnapshot`
- [x] **Danh mục Schema & Index Code-First tập trung (`Infrastructure/Persistence/CodeFirstModelCatalog.cs`)**:
  - Khai báo sẵn tên bảng/collection, cờ bất biến `IsAppendOnlyImmutable` (cho `sessionLedger`, `voucherRedemptions`, `payments`, `auditLogs`...) và danh sách Unique Index / Composite Index sẵn sàng gắn thẳng vào EF Core `DbContext` hoặc MongoDB Driver.

---

## 5. Giai đoạn C – Nâng cấp Giao diện Ngang, Tin tức, Hồ sơ HLV/HV & Phân tích Tháng/Quý (Spec v1.3)

### ✅ Bước 12.1 – Thanh Menu ngang phía trên (Top Navbar) & Tinh chỉnh thẩm mỹ tối giản (Không lạm dụng border/shadow)
- [x] **Chuyển bố cục sang Top Horizontal Navigation (`MainLayout.razor`)**:
  - Gỡ bỏ hoàn toàn cột sidebar dọc bên trái; đưa Logo tròn Sora + dãy menu điều hướng chính lên một thanh ngang cố định (sticky glass header) ở phía trên cùng.
  - Dãy menu ngang hiển thị gọn các mục theo đúng quyền của 4 vai trò (kèm mục **Tin tức** mới); trên màn hình di động/tablet nhỏ tự động thu gọn thành menu trượt ngang / nút mở ngăn menu mượt mà.
- [x] **Cải thiện thẩm mỹ trang trí (`wwwroot/css/app.css` – Quiet Luxury Wellness)**:
  - Bỏ kiểu đóng khung viền đậm (`border: 1px/2px solid`) và đổ bóng dày (`box-shadow`) lặp đi lặp lại trên mọi thẻ nhỏ, ô lọc và khối nội dung.
  - Phân tách các vùng nội dung bằng **khoảng trắng rộng rãi (whitespace)**, nhịp điệu chữ (`Cormorant Garamond` cho tiêu đề lớn + `Inter` sạch cho số liệu) và sự tương phản bề mặt nhẹ nhàng (`#FAF6F0` nền kem ấm → `#FFFFFF` thẻ chính không viền → `#F4EDE2` vùng nhấn phụ).
  - Bảng dữ liệu chuyển sang kiểu **clean divider** (chỉ giữ đường kẻ ngang mảnh nhạt giữa các dòng, không đóng khung ngoài nặng nề).

### ✅ Bước 12.2 – Footer thương hiệu & Liên kết mạng xã hội ngoài
- [x] **Component `StudioFooter.razor` gắn vào cuối `MainLayout.razor`**:
  - Gồm thông tin thương hiệu Sora Pilates & Yoga, địa chỉ các chi nhánh, hotline, giờ mở cửa, liên kết điều hướng nhanh và dãy nút icon SVG tinh tế liên kết ra mạng xã hội ngoài (**Facebook, Instagram, TikTok, Zalo OA, Google Maps** với `target="_blank" rel="noopener noreferrer"`).

### ✅ Bước 12.3 – Mã Voucher tự động sinh (Auto-generated Voucher Code)
- [x] **Hàm sinh mã chuẩn duy nhất ở tầng Application/Infrastructure (`GenerateUniqueVoucherCode`)**:
  - Sinh tự động chuỗi mã dễ đọc (bỏ các ký tự dễ nhầm `O/0`, `I/1`), ghép tiền tố thông minh theo loại hình (vd `SORA-7H4K9P` cho mã nhiều lần, `VIP1-3M8X2W` cho mã dùng 1 lần) và kiểm tra chống trùng tuyệt đối trong kho `Vouchers`.
- [x] **Cập nhật giao diện `/vouchers` (`VoucherManagement.razor`)**:
  - Khi tạo mới voucher, ô Mã Voucher được **tự động điền sẵn mã vừa sinh (chỉ đọc / read-only)** kèm nút **"🔄 Đổi mã tự sinh khác"** ngay bên cạnh; Quản lý không cần và không phải gõ tay mã voucher.
  - Khi tạo lô hàng loạt mã dùng 1 lần, chỉ cần chọn số lượng (vd 10, 20, 50 mã) là hệ thống tự sinh toàn bộ danh sách mã độc nhất.

### ✅ Bước 12.4 – Trang Tin tức Studio (`/news` – Quản lý & Nhân viên đăng bài)
- [x] **Domain & Code-First (`NewsArticle` trong `Domain/Entities/` + đăng ký vào `CodeFirstModelCatalog.cs`)**:
  - Các trường: `Id`, `Title`, `Slug`, `Category` (*Thông báo Studio*, *Kiến thức Pilates*, *Ưu đãi & Sự kiện*, *Câu chuyện Học viên*), `Summary`, `Content`, `CoverBadgeText` / `CoverImageUrl`, `AuthorName`, `AuthorRole`, `IsPublished`, `IsPinned`, `ViewCount`, `PublishedAtUtc`, kế thừa `AuditableEntity`.
- [x] **Application & Security (`AppFeature.NewsManagement` trong `PermissionMatrix.cs`, `INewsService`)**:
  - **Quản lý & Nhân viên**: có quyền Tạo mới, Chỉnh sửa bài viết, Xuất bản / Lưu nháp (`Read | Write`). **Quản lý** có thêm quyền Ghim nổi bật và Ẩn/Xóa mềm bài viết kèm Audit Log (`Approve`).
  - **Học viên & HLV**: chỉ xem các bài viết đã xuất bản (`Read`), tự động tăng lượt xem bài viết. Sanitize toàn bộ nội dung chống XSS.
- [x] **Giao diện Web (`/news` & `/news/{id}` + Widget tin mới trên Trang chủ)**:
  - Trang danh sách tin tức thiết kế dạng tạp chí thoáng đẹp (bài ghim nổi bật ở đầu + lưới bài viết phân trang theo `PageSize`, lọc nhanh theo chuyên mục).
  - Ngăn/Form soạn thảo bài viết gọn gàng ngay trên `/news` dành riêng cho Quản lý & Nhân viên; seed sẵn 5–6 bài viết mẫu chất lượng về Pilates, lịch lễ và ưu đãi.

### ✅ Bước 12.5 – Xem Hồ sơ 360° của cả Giáo viên (HLV) lẫn Học viên
- [x] **Mở rộng quyền & dịch vụ xem hồ sơ HLV (`GetInstructorPublicAndDetailProfile`)**:
  - Tách bạch rõ dữ liệu công khai (họ tên, chứng chỉ BASI/Polestar, tiểu sử, chuyên môn, các hình thức lớp `1-1/1-2/1-4` phụ trách, điểm đánh giá sao trung bình & nhận xét tiêu biểu, lịch lớp sắp dạy) và dữ liệu nội bộ (mức lương cơ bản, hoa hồng, hợp đồng, bảng chấm công – chỉ **Quản lý** và **chính HLV đó** mới thấy).
- [x] **Trang Danh sách & Hồ sơ chi tiết Giáo viên (`/instructors/directory` & `/instructors/{id}`)**:
  - Cho phép **tất cả 4 vai trò** (bao gồm Học viên và Nhân viên) bấm vào tên Giáo viên ở bất kỳ đâu (trên Lịch lớp, Chi tiết buổi học, Đánh giá, Danh bạ HLV) để mở trang Hồ sơ Giáo viên `/instructors/{id}` xem thông tin chuyên môn và chọn đặt lớp của HLV đó.
  - Đồng bộ liên kết hai chiều giữa Hồ sơ Học viên (`/members/{id}`) và Hồ sơ Giáo viên (`/instructors/{id}`).

### ✅ Bước 12.6 – Xem Lịch sử Dạy (HLV) & Lịch sử Tập (Học viên)
- [x] **Dịch vụ tra cứu Lịch sử Dạy & Lịch sử Tập có bộ lọc & phân trang (`PageSize`)**:
  - **Lịch sử Tập của Học viên**: lọc theo khoảng ngày (`Từ ngày – Đến ngày`), hình thức lớp (`1-1`, `1-2`, `1-4`), trạng thái (`Có mặt`, `Vắng mặt`, `Hủy muộn`, `Đã hủy`), hiển thị rõ Phòng tập, HLV đứng lớp, gói tập đã trừ và nút xem/gửi đánh giá; tích hợp tại `/booking/my-bookings` (cho Học viên) và tab Lịch sử tập trong `/members/{id}` (cho Quản lý/Nhân viên).
  - **Lịch sử Dạy của Giáo viên (HLV)**: lọc theo khoảng ngày, hình thức lớp, phòng tập; thống kê tổng số buổi đã dạy, tổng lượt học viên tham dự thực tế (`Có mặt` / `Sĩ số`), điểm đánh giá của từng buổi; tích hợp tại trang của HLV và tab Lịch sử dạy trong `/instructors/{id}` (Quản lý xem được của mọi HLV; HLV xem của chính mình).

### ✅ Bước 12.7 – So sánh tỷ lệ khách giữa các Tháng (MoM) và Quý (QoQ)
- [x] **Thực thể & DTO phân tích chu kỳ (`PeriodCustomerComparisonDto` & seed dữ liệu lịch sử 6 tháng / 4 quý năm 2026)**:
  - Tính toán và lưu trữ chỉ số theo từng **Tháng** (T06 → T11/2026) và từng **Quý** (`Q1/2026`, `Q2/2026`, `Q3/2026`, `Q4/2026`): số khách tiềm năng (Leads), số học viên đăng ký mới, số học viên đang tập (Active), **tỷ lệ chuyển đổi tập thử (%)**, **tỷ lệ khách quay lại gia hạn – Retention (%)**, và **tỷ lệ vắng/ngủ đông (%)**.
  - Tự động tính độ lệch tăng trưởng (`Delta %` MoM giữa tháng này với tháng trước, và QoQ giữa quý này với quý trước).
- [x] **Giao diện Báo cáo So sánh Tháng & Quý trên `/reports` (`ReportsHub.razor`)**:
  - Bộ chuyển đổi chế độ xem **So sánh theo Tháng (MoM)** ⇄ **So sánh theo Quý (QoQ)** với biểu đồ cột đôi trực quan bằng CSS/SVG sạch và bảng so sánh tỷ lệ kèm mũi tên tăng/giảm rõ ràng.

### ✅ Bước 12.8 – Kiểm thử tổng thể v1.3 & Cập nhật tài liệu
- [x] Build sạch toàn bộ solution (`0 Warning(s)`, `0 Error(s)`).
- [x] Kiểm tra nghiệm thu v1.3:
  - Thanh menu ngang hiển thị mượt trên cả máy tính lẫn điện thoại; giao diện thoáng, sạch, không lạm dụng viền/đổ bóng; cuối trang có Footer liên kết mạng xã hội ngoài.
  - Tạo voucher mới → mã tự sinh sẵn, không phải nhập tay.
  - Quản lý & Nhân viên đăng được bài Tin tức mới; Học viên đọc được ngay trên `/news`.
  - Bấm vào tên HLV hoặc Học viên mở được hồ sơ chi tiết và xem đầy đủ Lịch sử dạy / Lịch sử tập có phân trang.
  - Trang Báo cáo hiển thị đầy đủ biểu đồ & bảng so sánh tỷ lệ khách theo Tháng và Quý.
- [x] Cập nhật `README.md` và đánh dấu hoàn thành `[x]` trong `plan.md`.

---

## 5B. Giai đoạn D – Quy tắc Lịch 1-1/1-2 (Trước 7 ngày), Chuyển giao gói & Bảo lưu linh hoạt (v1.4)

### Bước 13.1 – Quy tắc Lịch dạy HLV & Đặt lớp theo hình thức (1-1/1-2 vs 1-4)
- [x] **Phân tách cơ chế lịch dạy của HLV**:
  - **Lớp nhóm `1-4`**: Lịch cố định theo tuần/khóa đã mở sẵn.
  - **Lớp `1-1`, `1-2`**: Đăng ký tùy buổi (tập buổi nào đăng ký buổi đó); HLV nhận lịch khi có khách đăng ký.
- [x] **Ràng buộc đặt trước 1 tuần (≥ 7 ngày) & Chống xung đột lịch HLV**:
  - Cập nhật `ClassScheduleRules` và luồng đặt/tạo lớp `1-1`, `1-2`: yêu cầu đăng ký trước **tối thiểu 7 ngày** (1 tuần) so với giờ bắt đầu buổi tập.
  - Kiểm tra tự động xung đột lịch dạy của HLV (nếu HLV đã có lịch lớp cố định `1-4` hoặc lịch `1-1`/`1-2` khác trùng khung giờ thì chặn và báo rõ).

### Bước 13.2 – Chuyển giao gói tập cho người khác (Package Transfer)
- [x] **Nghiệp vụ chuyển nhượng gói tập (`TransferMemberPackage`)**:
  - Cho phép **Quản lý / Nhân viên** chuyển giao toàn bộ hoặc số buổi còn lại của một `MemberPackage` đang hoạt động từ Học viên A sang Học viên B (cùng chi nhánh, còn hạn).
  - Ghi nhận `SessionLedgerEntry` (thu hồi ở người chuyển, cộng sang người nhận) và `AuditLogEntry` kèm lý do chuyển giao.
  - Bổ sung UI thao tác **Chuyển giao gói** trên `/packages/member-packages` và `/members/{id}`.

### Bước 13.3 – Bảo lưu gói tập linh hoạt (Quản lý & Nhân viên tự gán)
- [x] **Nâng cấp luồng Bảo lưu (`FreezeMemberPackage`)**:
  - Không ép cấu hình cứng trong Master Data; cho phép **Quản lý hoặc Nhân viên** tự gán thời gian bảo lưu tùy theo gói (ví dụ gói 20 buổi/1 tháng → gán bảo lưu 1 tháng, tự động cộng bù ngày hết hạn tương ứng và mở khóa lại khi kết thúc bảo lưu).
  - Hiển thị rõ trạng thái `Đang bảo lưu (Từ ngày – Đến ngày)` trên `/packages/member-packages` và `/booking/my-bookings`.

### Bước 13.4 – Lưu khách hàng Tập thử & Ghi chú Backlog (Làm sau)
- [x] **Lưu hồ sơ khách đăng ký Tập thử**:
  - Đảm bảo mọi lượt đăng ký tập thử đều lưu thành khách hàng/Lead (`TrialScheduled` / `TrialCompleted`) trong CRM để theo dõi.
- [x] **Ghi nhận Backlog (Để làm sau)**:
  - **Điểm danh Face ID**: Tích hợp thiết bị/camera nhận diện khuôn mặt tại quầy (hiện tại giữ điểm danh thủ công).
  - **Ưu đãi người giới thiệu (Referral)**: Lưu sẵn ghi chú người giới thiệu; cơ chế thưởng/ưu đãi cụ thể triển khai ở giai đoạn sau.
  - **Thông báo App (Mobile Push)**: Đẩy thông báo qua ứng dụng di động khi triển khai app riêng (hiện tại giữ In-App / Email).
  - *(Không triển khai hệ thống tính hạng/nâng cấp đặc quyền tự động cho khách tập lâu.)*

### Bước 13.5 – Tinh giản Lịch hiển thị & Popup chi tiết lớp học
- [x] **Thẻ lịch tuần gọn nhẹ (`Schedule.razor`)**:
  - Chỉ hiển thị thông tin cốt lõi trên từng ô lớp (giờ học, tên lớp, badge `1-1`/`1-2`/`1-4` và trạng thái chỗ ngắn gọn), loại bỏ các dòng thông tin lặp lại gây rối mắt.
- [x] **Popup (Modal) xem chi tiết & thao tác nhanh**:
  - Khi bấm vào một lớp trên lịch, mở **Popup** hiển thị đầy đủ thông tin (Phòng tập, Giảng viên kèm link hồ sơ, Sĩ số, Trạng thái, Ghi chú) cùng nút thao tác nhanh (Đặt lớp / Hủy / Xem trang chi tiết buổi học).

### Bước 13.6 – Bảo mật Production, Cổng Tài khoản & Trang Cá nhân (`/profile`)
- [x] **Cấu hình bảo mật Production (`Program.cs`)**: Ẩn `Server` header, Rate Limiting (`120 req/phút/IP`), `UseForwardedHeaders`, `UseHttpsRedirection`, `UseHsts` và OWASP Security Headers + CSP tương thích Google Fonts.
- [x] **Cổng Tài khoản (`AuthPortal.razor`)**: Trang `/login`, `/register` (lưu hồ sơ khách tập thử vào CRM) và `/forgot-password` (cấp mật khẩu tạm qua Email/Ứng dụng).
- [x] **Trang Cá nhân (`Profile.razor` – `/profile`)**: Xem lại gói tập đang dùng/bảo lưu, lịch sử tập có phân trang và nhận xét/đánh giá đã gửi.

### Bước 13.7 – Kết nối Firebase Firestore & Tối ưu Font tiếng Việt
- [x] **Kết nối Firebase (`App.razor` & `FirestoreSyncService.cs`)**: Tích hợp Firebase App/Analytics (`sora-pilates-1d050`) và đồng bộ dữ liệu mẫu lên Google Cloud Firestore qua `Google.Cloud.Firestore` (`DatabaseId = "sorapilates"`, chuyển đổi kiểu nguyên thủy, bỏ qua proxy cục bộ).
- [x] **Đơn chi nhánh & Tách Thông báo**: Gộp về 1 chi nhánh duy nhất (`Sora Pilates – Thảo Điền`), tách hộp thư `/notifications` cho người dùng và `/admin/notifications` cho Quản lý.
- [x] **Font chữ tiếng Việt & Nút chức năng**: Chuyển sang `Lora` + `Be Vietnam Pro` hỗ trợ dấu tiếng Việt chuẩn xác và chuẩn hóa `.btn` không bị xuống dòng.

### Bước 13.8 – Xác thực JWT, Kiểm soát khách chưa đăng nhập & Static Web Assets
- [x] **JWT Bearer & Authorization (`Program.cs`)**: Tích hợp `Microsoft.AspNetCore.Authentication.JwtBearer`, 4 policy phân quyền theo vai trò và endpoint `POST /api/auth/token`.
- [x] **Chặn truy cập nội bộ khi chưa đăng nhập (`MainLayout.razor` & `CurrentUserContext.cs`)**: Khách chưa đăng nhập chỉ xem được Trang chủ, Gói tập, Tin tức và Cổng `/login` (`/register`, `/forgot-password`); gỡ bỏ bộ chọn vai trò/học viên demo.
- [x] **Khắc phục nạp `_framework/blazor.web.js` & Liên kết Facebook**: Bật `UseStaticWebAssets()` + `UseStaticFiles()` để SignalR/nút bấm hoạt động ổn định và cập nhật link Fanpage Facebook tại Footer.

### Bước 13.9 – Tái cấu trúc Modular, 28 Collection Firestore & Quy tắc Xếp lớp chính thức
- [x] **Tái cấu trúc mã nguồn theo module**: Tách `IServices.cs` thành 7 interface riêng, tách `V13Dtos.cs` theo nghiệp vụ (`NewsDtos`, `InstructorDtos`, `AnalyticsDtos`), tách `Program.cs` sang `Extensions/` & `Endpoints/`, tách `app.css` thành 4 lớp CSS (`tokens.css`, `layout.css`, `components.css`, `home.css`).
- [x] **Đồng bộ đầy đủ 28 collection lên Firestore (`FirestoreSyncService.cs`)**: Bổ sung bảng `users` (`UserAccounts`) cùng toàn bộ các bảng nghiệp vụ (booking, gói tập, sổ buổi, thanh toán, lương, thông báo, đánh giá, audit log).
- [x] **Chuẩn hóa nghiệp vụ xếp lớp & phân quyền theo vai trò**:
  - Quản lý mở lớp cố định `1-4`, mở lớp `1-1`/`1-2` trước ≥ 3 ngày (từ yêu cầu đặt trước 1 tuần của học viên).
  - **Học viên chỉ mua gói**, không tự đặt chỗ; **Quản lý hoặc Nhân viên** trực tiếp sắp xếp học viên vào lớp (lớp đầy không nhận thêm học viên).
  - Quản lý quản trị cả **Học viên** (`/members`) và **Nhân sự & Tài khoản** (`/accounts`); Nhân viên & Quản lý đều thao tác được **Chuyển giao & Bảo lưu gói**.
  - **Phân quyền Thêm / Sửa / Xóa mềm → Duyệt xóa cứng**: Chỉ Quản lý có toàn quyền Thêm/Xóa/Sửa toàn hệ thống; Nhân viên được thêm, chỉnh sửa thông tin cá nhân khách / chuyển giao gói, nếu sai chỉ được **Xóa mềm** (`SoftDeleteMember`) để bản mới ghi đè, và **Quản lý** duyệt **Xóa cứng** hoặc khôi phục ngay trên trang Lịch sử hành động (`/audit`). Tất cả thao tác đều ghi Audit Log.

---

## 5C. Giai đoạn E – Chuẩn hóa Vận hành Thực tế, Bảo mật JWT & Tinh gọn UI (Spec v1.5)

### ✅ Bước 14.1 – Tài khoản mẫu chuẩn hóa & Quy tắc Đăng ký thành viên
- [x] Khởi tạo tài khoản mẫu mặc định: Quản lý `admin` / `Admin@123` (có tùy chọn đổi mật khẩu), 2 Nhân viên `Sora1` / `Sora@123` và `Sora2` / `Sora@123`, cùng 3 khách hàng mẫu; xuất bảng tham chiếu tại `Taikhoan.md`.
- [x] Chuẩn hóa đăng ký khách hàng: bắt buộc nhập Email hoặc SĐT đủ 10 số hợp lệ, **bắt buộc Ngày tháng năm sinh**, mật khẩu đạt chuẩn bảo mật mạnh; các trường giới tính/liên hệ khẩn cấp để tùy chọn cho khách hoặc nhân viên bổ sung sau.

### ✅ Bước 14.2 – Xác thực JWT + Refresh (1h / 1m) & Header Cá nhân
- [x] Nâng cấp xác thực phiên đăng nhập: JWT Access Token hạn **1 giờ**, cơ chế Refresh Token mỗi **1 phút**, giữ vững trạng thái đăng nhập khi F5/reload trình duyệt; lấy dữ liệu người dùng trực tiếp theo tài khoản đăng nhập từ CSDL (không gắn cứng tên mẫu).
- [x] Tinh chỉnh Header (`MainLayout.razor`): bỏ nút **Cá nhân** tách rời, tích hợp link `/profile` trực tiếp vào ô hiển thị tên tài khoản sát lề phải và đổi nút Đăng xuất thành icon thoát gọn gàng.

### ✅ Bước 14.3 – Tư vấn Gói Online & Thông báo cho Nhân viên / Quản lý
- [x] Thêm nút **Tư vấn** trên danh mục gói tập online (`PackageCatalog.razor`): kiểm tra trùng Email/SĐT trong CSDL hiện có, lưu thông tin liên hệ vào bảng riêng (`staffAlerts` / `InMemoryStudioStore`) để không ảnh hưởng bảng người dùng chính.
- [x] Hiển thị thông báo trực tiếp lên màn hình Nhân viên và Quản lý khi có khách mua gói online hoặc gửi yêu cầu tư vấn; hỗ trợ nút **Đã tư vấn** hoặc **Khách không nghe máy** để xóa/đóng bản ghi tạm đó.

### ✅ Bước 14.4 – Gỡ bỏ Sổ công nợ, Khách hàng tiềm năng (Lead) & Căn chỉnh Form tạo mới
- [x] Gỡ bỏ toàn bộ màn hình/tab **Công nợ học phí** (`PaymentManagement.razor`, menu `MainLayout.razor`, câu chữ ở `PackageRegistration.razor` và dòng công nợ trong `ExportReportCsv`).
- [x] Gỡ bỏ các liên kết và chỉ số **Khách hàng tiềm năng (Lead)** / **Chuyển đổi tập thử** khỏi Dashboard, Menu, Danh sách học viên và Báo cáo; thay bằng chỉ số **Khách tập lâu dài (≥ 2 gói)** và **Gói tập đang hoạt động**.
- [x] Chuẩn hóa CSS `.form-grid`, `.form-group > label` (1 dòng gọn) và `.form-control` (đồng bộ chiều cao `38px`) trong `components.css`, kết hợp rút gọn nhãn dài tại các trang tạo mới (`VoucherManagement`, `AccountManagement`, `ClassForm`, `PackageCatalog`, `MemberList`, `PackageRegistration`, `PaymentManagement`).

### ✅ Bước 14.5 – Khóa buổi tập đã hoàn thành, Bỏ Waitlist & Gỡ nút test
- [x] Khóa tuyệt đối thao tác sửa lớp, đổi giảng viên, phân công lại hoặc hủy lịch/hủy chỗ đối với **buổi tập đã hoàn thành / đã diễn ra** ở cả tầng Service (`StudioScheduleService`, `StudioOperationsService`) lẫn UI (`SessionDetail`, `ClassForm`, `Schedule`, `MyBookings`, `InstructorHub`).
- [x] Gỡ bỏ hoàn toàn **Waitlist (Danh sách chờ)** khỏi UI đặt lịch/chi tiết buổi học/form tạo lớp/dashboard và tắt tự động đôn Waitlist ở tầng Service & dữ liệu seed.
- [x] Xóa các nút test/giả lập nghiệm thu (`⚡ Test 9 người bấm đặt cùng lúc`, `⚡ Bộ nạp nhanh kịch bản nghiệm thu`) khỏi giao diện chính thức.

### ✅ Bước 14.6 – Chặn tuyệt đối thao tác sửa/quản trị khi chưa đăng nhập
- [x] Fix `CurrentUserContext.Logout()`: reset `CurrentRole = UserRole.Member`, `CurrentMemberId = ""`, `CurrentInstructorId = ""` để không rò rỉ quyền Quản lý/Nhân viên sau khi đăng xuất.
- [x] Kiểm tra `UserContext.IsAuthenticated` ở các trang công khai (`Dashboard/Index.razor`, `PackageCatalog.razor`, `NewsList.razor`, `StudioFooter.razor`, `MainLayout.razor`): khách chưa đăng nhập không thấy bất kỳ nút Thêm/Sửa/Ghim/Ẩn hay đường dẫn nội bộ nào (`/demo-guide`, `/instructors/directory`, `/packages/member-packages`); bỏ `/demo-guide` khỏi danh sách route công khai.
- [x] Bổ sung kiểm tra `IsAuthenticated` ở tầng Service (`NewsService`, `CrmAndPackageService`, `StudioScheduleService`, `StudioOperationsService`, `RatingService`) cho các hàm ghi/sửa (giữ nguyên các endpoint công khai cho khách: Đăng nhập, Đăng ký, Quên mật khẩu, Gửi yêu cầu tư vấn).

### ✅ Bước 14.7 – Quy tắc xếp lịch 1-1 / 1-2 hàng tuần & cố định giờ 1-4 (Quản lý & Nhân viên)
- [x] Cập nhật `PermissionMatrix.cs`: mở quyền `Read | Write` cho `Staff` ở `AppFeature.ClassAndInstructorSchedule` để cả **Quản lý** và **Nhân viên** đều tạo/xếp lịch và điều chỉnh lớp.
- [x] Lớp **1-1 / 1-2**: chặn tạo lịch lặp cố định `Weekly` ở cả UI (`ClassForm.razor`) lẫn Backend (`StudioScheduleService.PreviewClassCreation`), bắt buộc tạo/xếp từng buổi theo tuần (hỗ trợ chọn xếp ngay học viên có gói 1-1/1-2 tương ứng nếu cần).
- [x] Lớp **1-4**: khi tạo mới chọn khung giờ cố định chuẩn; khi chỉnh sửa (`ClassForm.razor` & `StudioScheduleService.UpdateClassSession`), khóa giờ học/hình thức/loại lớp/phòng/HLV/sĩ số — **chỉ cho phép Quản lý hoặc Nhân viên chọn chỉnh Ngày học hoặc Xóa (Hủy) buổi học**, đồng thời cập nhật `SessionDetail.razor` tương ứng.

### ✅ Bước 14.8 – Màn hình khách (Lịch đã đăng ký + Lớp có thể đăng ký) & Cố định lớp 1-4 suốt 1 tháng
- [x] Chuẩn hóa quy tắc thời hạn mở/đóng đăng ký trong `ClassScheduleRules.cs` & `BookingDtos.cs`: lớp `1-4` mở trước `30 ngày` (suốt 1 tháng) và đóng đăng ký tự phục vụ trước `72 giờ` (3 ngày) khớp `spec.md`; cho phép Học viên tự bấm **Đăng ký** đối với các buổi `OpenForBooking` có gói đúng hình thức trong `StudioScheduleService.BookOrJoinWaitlist`.
- [x] Mở rộng dữ liệu lịch cố định `1-4` suốt **1 tháng** (4 tuần, từ `25/11` đến `25/12/2026`) trong `InMemoryStudioStore.cs`, đồng thời cập nhật `ClassForm.razor` mặc định `RepeatWeeks = 4` (cố định suốt 1 tháng) và `OpenDaysBefore = 30` khi tạo lớp `1-4`.
- [x] Nâng cấp màn hình Trang chủ của khách (`Dashboard/Index.razor`) và Lịch lớp (`Schedule.razor`): hiển thị rõ **Lịch của bản thân đã đăng ký** (kèm hủy lịch hợp lệ) và **Các lớp có thể đăng ký** (lọc theo hình thức / đúng gói của tôi, bấm đăng ký trực tiếp hoặc mua gói tương ứng).

### ✅ Bước 14.9 – Tự kiểm tra gói khi đăng ký tập (trừ gói 1-4) & Chặn trùng HLV / trùng lớp theo thời gian
- [x] Thêm `CheckTimeAndInstructorConflict` & `BookFlexiblePackageSession` vào `IStudioScheduleService.cs` và `StudioScheduleService.cs`: tự kiểm tra các gói tập hợp lệ của học viên (loại trừ gói `1-4` vốn dùng lịch cố định 1 tháng), cho chọn lớp / ngày giờ / phòng / HLV phù hợp với gói `1-1` hoặc `1-2`, và **chặn tuyệt đối nếu HLV đã có lớp khác (kể cả 10 phút nghỉ / ngày nghỉ) hoặc đã có lớp trùng phòng / trùng giờ học viên trong thời gian đó**.
- [x] Cập nhật `Dashboard/Index.razor` & `Schedule.razor`: mặc định tự kiểm tra gói của học viên để hiển thị đúng các lớp phù hợp với gói đang sở hữu; bổ sung khu vực **Đăng ký lịch theo gói (1-1 / 1-2 — trừ gói 1-4)** hiển thị cảnh báo xung đột HLV/lớp theo thời gian thực và nút xác nhận đăng ký ngay.

---

## 5D. Giai đoạn F – Chuẩn bị Bàn giao Khách hàng (Production Handover)

### ✅ Bước 15.1 – Đồng hồ thời gian thực (UTC+7) & Dữ liệu tương đối theo ngày hiện tại
- [x] Chuyển `CurrentUserContext.SimulatedNow` sang giờ thực tế `DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7))` (giữ `SetSimulatedNow` làm override tùy chọn cho Unit Test).
- [x] Cập nhật `InMemoryStudioStore`, `Schedule.razor`, `Dashboard/Index.razor`, `PackageRegistration.razor` và `OperationsDtos.cs` dùng ngày hiện tại thực tế (`today`) thay vì ngày neo cứng `25/11/2026`.

### ✅ Bước 15.2 – Lưu dữ liệu tự động xuống Firestore (Write-Through Persistence)
- [x] Thêm `MarkChanged(params string[] collections)` và `MarkDeleted(string collection, string id)` trong `InMemoryStudioStore` kết nối tới hàng đợi nền của `FirestoreSyncService` (lấy snapshot an toàn trong `SyncLock`, không chặn UI).
- [x] Gắn đồng bộ lưu ngay cho mọi thao tác ghi/sửa/xóa tại `AccountService`, `CrmAndPackageService`, `StudioScheduleService`, `StudioOperationsService`, `NewsService`, `RatingService`; đồng bộ thêm collection `staffAlerts` và bỏ giới hạn `Limit(500)` khi nạp.

### ✅ Bước 15.3 – Bảo mật Mật khẩu PBKDF2 & Tách cấu hình JWT / Production
- [x] Nâng cấp băm mật khẩu lên **PBKDF2-SHA256** (100.000 iterations + salt ngẫu nhiên 16 byte, dùng `CryptographicOperations.FixedTimeEquals`) kèm tự nâng cấp hash legacy khi đăng nhập; cập nhật `Taikhoan.md` kèm cảnh báo đổi mật khẩu và xóa file trước bàn giao.
- [x] Thêm `appsettings.json`, `appsettings.Development.json` và `.gitignore` bảo vệ file key Firebase / cấu hình Production; kiểm tra bắt buộc `Jwt:SecretKey` (≥ 32 ký tự, không dùng key dev hay placeholder) ở môi trường Production trong `JwtTokenService` & `ServiceCollectionExtensions`.

### ✅ Bước 15.4 – Bộ kiểm thử tự động (`tests/PilatesStudio.Tests`)
- [x] Tạo project xUnit `PilatesStudio.Tests`, thêm vào `PilatesStudio.slnx`.
- [x] Viết và chạy pass toàn bộ 17/17 unit test cho: phân quyền chưa đăng nhập & `Logout`, chống overbooking nguyên tử, `CL-15`, khóa buổi hoàn thành, cố định 1-4 vs xếp tuần 1-1/1-2, chặn trùng HLV/phòng khi đăng ký linh hoạt, voucher 1 lần & hoàn tiền 2 bước, đồng bộ write-through Firestore, cấu hình JWT Production & bảo mật PBKDF2.

---

## 5E. Giai đoạn G – Chuẩn hóa Gói 1-2/1-4 (1 Tháng & Chọn Lớp), Màn Hình Học Viên Lâu Dài & Tinh Gọn Giao Diện (Spec v1.6)

### ✅ Bước 16.1 – Luồng gói 1-2 & 1-4 (Thời hạn 1 tháng, mất buổi khi hết hạn không bảo lưu, quay lại chọn lớp)
- [x] Chuẩn hóa danh mục gói `1-2` và `1-4` (không phải tập thử) có thời hạn chuẩn **1 tháng (30 ngày)** trong `InMemoryStudioStore.cs`, `PackageCatalog.razor` và `CrmAndPackageService.cs`.
- [x] Thêm cơ chế tự động thu hồi số buổi dư (`ExpireOverduePackages`) khi gói quá ngày hết hạn mà không được bảo lưu (`IsFrozen == false`), ghi nhận vào `SessionLedger` (`TransactionType.Expire`) và đặt `RemainingSessions = 0`.
- [x] Đồng nhất số buổi của gói `1-2` và `1-4` thành số lượt **chọn lớp trực tiếp** trên lịch: mở lịch tuần cho cả `1-2` và `1-4` trong `StudioScheduleService` & `ClassForm.razor` (giữ khóa `1-1` xếp buổi kèm riêng theo tuần), bổ sung lịch mẫu `1-2` và `1-4` trong tháng, hạ thời gian đóng đăng ký online mặc định xuống **trước 2 giờ (`120 phút`)** để học viên dễ dàng đăng ký lớp ngay.

### ✅ Bước 16.2 – Màn hình theo dõi Học viên học lâu (Theo Thời gian đăng ký & Số buổi đã tập)
- [x] Bổ sung `RegisteredDate`, `TenureDays`, `PackageCount`, `IsLongTermMember` vào `MemberSummaryDto` và seed dữ liệu ngày đăng ký + số buổi đã tham dự đa dạng để phản ánh sát thực tế.
- [x] Tạo màn hình chuyên biệt `/members/long-term` (`LongTermMembers.razor` kèm đường dẫn từ Dashboard/Menu/Danh sách học viên/Báo cáo) hiển thị theo **thời gian đăng ký** và **số buổi đã tập**, đầy đủ ô **tìm kiếm** (tên, SĐT, email), **bộ lọc** (theo mốc thời gian đăng ký ≥ 1 tháng / ≥ 3 tháng / ≥ 6 tháng, theo số buổi đã tập) và sắp xếp.

### ✅ Bước 16.3 – Đại tu Giao diện Lịch lớp & Tối ưu Trải nghiệm Chuyên nghiệp
- [x] Thiết kế lại `Schedule.razor`, `Dashboard/Index.razor` và `components.css`: thẻ lịch tuần/ngày hiển thị rõ ràng giờ học, hình thức, tên lớp, giảng viên, phòng tập, tiến độ chỗ và **nút Chọn lớp / Hủy lịch trực tiếp 1 chạm**; thêm tìm kiếm nhanh ngay trên lịch.
- [x] Tối ưu bố cục, nút bấm và trải nghiệm thao tác trên các trang chính (`MemberPackages`, `PackageCatalog`, `MyBookings`, `ReportsHub`).

### ✅ Bước 16.4 – Loại bỏ chú thích theo Plan cũ, sửa tiêu đề đúng phần & gỡ phần thừa
- [x] Xóa các file/route không cần thiết (`DemoGuide.razor`, `LeadPipeline.razor`, `/roadmap/{ModuleKey}` trong `AuditAndRoadmap.razor`) và gỡ liên kết khỏi `MainLayout.razor`, `StudioFooter.razor`.
- [x] Dọn sạch toàn bộ mã kế hoạch/chú thích kỹ thuật cũ (`CL-xx`, `PS-xx`, `CR-xx`, `MP-xx`, `IM-xx`, `RT-xx`, `BK-xx`, `Spec...`, `Bước ...`, `PII Masking`, `Cash-in`...) khỏi giao diện người dùng và thông báo của Service; đặt lại tiêu đề trang & tiêu đề thẻ đúng nội dung, trang nhã.

### ✅ Bước 16.5 – Bổ sung Unit Test & Kiểm chứng Build/Test toàn solution
- [x] Viết thêm test trong `tests/PilatesStudio.Tests` kiểm chứng: hết hạn 1 tháng không bảo lưu bị mất buổi còn dư; bảo lưu trước hạn giữ nguyên buổi và gia hạn ngày; chọn lớp trực tiếp gói `1-2` và `1-4`; lọc/tính học viên học lâu theo thời gian đăng ký và số buổi đã tập.
- [x] Chạy `dotnet test PilatesStudio.slnx` (20/20 PASS) và `dotnet build PilatesStudio.slnx` đạt `0 Warning(s)`, `0 Error(s)`.

---

## 5F. Giai đoạn H – Quản lý Voucher Tự sinh Mã, Lấy Mã theo Giới hạn Khả dụng & Xuất Excel (`.xlsx`) (Spec v1.7)

### ✅ Bước 17.1 – Mở rộng Entity `Voucher`, DTO nhóm chương trình & Logic nghiệp vụ
- [x] Bổ sung `CampaignKey`, `CampaignName`, `IsDispensed`, `DispensedAtUtc`, `DispensedBy` vào `Voucher` (`PaymentAndVoucherEntities.cs`) và seed dữ liệu lô mã `1 lần` mẫu trong `InMemoryStudioStore.cs` để thể hiện rõ nhóm đã dùng / chưa dùng.
- [x] Thêm `VoucherGroupSummaryDto`, `DispenseVoucherResultDto` vào `OperationsDtos.cs` và cập nhật `CreateOrUpdateVoucher`, `GenerateSingleUseVoucherBatch`, `GetVoucherGroups`, `DispenseVoucherCodes`, `ToggleVoucherGroupLock` trong `IStudioOperationsService` / `StudioOperationsService`: nếu để trống phần tên/mã voucher thì **tự động sinh mã duy nhất** (và tên mô tả nếu để trống); kiểm tra chặt giới hạn **số mã khả dụng còn lại** khi lấy mã; ẩn mã `SingleUse` khỏi gợi ý công khai tại trang Đăng ký gói (`GetAvailableVouchersForRegistration`).

### ✅ Bước 17.2 – Xây dựng bộ xuất Excel (`.xlsx`) chuẩn tiếng Việt & cột Đã sử dụng / Chưa sử dụng
- [x] Cài đặt helper sinh file OpenXML `.xlsx` thuần (`OpenXmlExcelBuilder` dùng `System.IO.Compression.ZipArchive`, không phụ thuộc gói ngoài) và hàm `ExportVouchersExcel` trong `StudioOperationsService`.
- [x] Bao gồm đầy đủ cột trong file Excel: `STT`, `Chương trình ưu đãi`, `Mã Voucher`, `Loại mã`, `Mức giảm`, `Đơn tối thiểu`, `Hiệu lực từ`, `Hết hạn`, **Đã sử dụng / Chưa sử dụng**, `Tình trạng lấy mã`, `Lượt đã dùng / Tối đa`, `Trạng thái hiệu lực`, `Học viên sử dụng gần nhất`, `Thời điểm sử dụng`.

### ✅ Bước 17.3 – Thiết kế lại giao diện `/vouchers` & helper tải file / copy
- [x] Bổ sung helper JS `downloadBase64File` và `copyText` vào `App.razor`.
- [x] Nâng cấp `VoucherManagement.razor`: gộp luồng tạo/phát hành voucher gọn gàng (nhập tên/mã tùy chọn — để trống tự sinh mã; chọn số lượng phát hành), bảng chương trình **chỉ hiển thị số mã đã sử dụng, số mã chưa sử dụng & số mã khả dụng còn lại**, nút **Lấy mã** kèm ô chọn số lượng bị giới hạn đúng theo **số mã khả dụng còn lại**, khu vực hiển thị mã vừa lấy (copy từng mã / tất cả / xuất Excel) và các nút **Xuất Excel (`.xlsx`)**.

### ✅ Bước 17.4 – Unit Test & Kiểm chứng Build/Test toàn solution
- [x] Thêm 3 unit test mới trong `tests/PilatesStudio.Tests/PackageVoucherFinanceTests.cs`: tự sinh mã khi để trống mã/tên & ẩn mã chi tiết khỏi bảng nhóm; nút **Lấy mã** trả đúng số mã chưa sử dụng, giới hạn đúng số mã khả dụng còn lại và áp dụng thanh toán hợp lệ sau khi lấy; xuất Excel `.xlsx` hợp lệ có cột **Đã sử dụng / Chưa sử dụng**.
- [x] Chạy `dotnet test PilatesStudio.slnx` (**23/23 PASS**) và `dotnet build PilatesStudio.slnx` đạt **`0 Warning(s)`, `0 Error(s)`**.

---

## 5G. Giai đoạn I – Nâng cấp Animation & Trang trí Boutique Wellness Toàn Trang (Spec v1.8)

### ✅ Bước 18.1 – Nâng cấp Design Tokens, Nền không gian & Animation CSS nền tảng
- [x] Làm giàu `tokens.css` & `layout.css`: nền kem lụa đa lớp dịu mắt (`radial-gradient`), thanh navbar kính mờ, gạch chân chuyển động trên menu & tiêu đề trang, hiệu ứng mở menu thả xuống, hoàn thiện footer đa sắc độ kèm huy hiệu trang trí và chuẩn hóa các `@keyframes` mượt (`kenBurnsSlow`, `floatGentle`, `spinSlow`, `shimmerSweep`, `pulseHalo`, stagger thẻ/dòng; tôn trọng `prefers-reduced-motion`).

### ✅ Bước 18.2 – Trang trí & Hoạt ảnh Trang chủ, Danh mục Gói tập & Cổng Tài khoản
- [x] Nâng cấp `home.css` & `Dashboard/Index.razor`: thêm vòng hào quang quanh ảnh centerpiece 6 trụ cột (`.pillar-centerpiece-stage`, `.pillar-halo-ring`), họa tiết đường cong/lá SVG nổi trên Hero Banner (`.sora-hero-ornament`), hiệu ứng Ken Burns + ánh quét CTA, chấm dot-grid nghệ thuật cho khối editorial và thẻ bài viết trượt mượt.
- [x] Làm đẹp `PackageCatalog.razor` (`.package-showcase-card` trang trí theo từng hình thức `1-1 / 1-2 / 1-4 / Trial`) và `AuthPortal.razor` (`.auth-showcase-wrap`, `.auth-card`, `.auth-crest`).

### ✅ Bước 18.3 – Micro-interactions cho Thẻ, Nút, Lịch Tuần & Bảng dữ liệu
- [x] Cập nhật `components.css` & `Schedule.razor`: nâng cấp `.stat-card`, hiệu ứng sheen cho `.btn-primary` / `.btn-accent`, hiệu ứng hover thẻ lịch `.session-card`, cột Hôm nay nổi bật kèm nhãn `Hôm nay`, thanh lấp đầy `.cap-bar-fill` chuyển gradient mượt và hiệu ứng hàng bảng.

### ✅ Bước 18.4 – Kiểm chứng Compile, Razor & Test toàn solution
- [x] Chạy `dotnet test PilatesStudio.slnx` (**23/23 PASS**) và `dotnet build PilatesStudio.slnx` đạt **`0 Warning(s)`, `0 Error(s)`**.

---

## 5H. Giai đoạn J – Trang trí Đẳng cấp, Nâng cấp Đăng nhập/Đăng ký Boutique & Tối ưu Điện thoại

### ✅ Bước 19.1 – Thiết kế lại Cổng Đăng nhập / Đăng ký / Quên mật khẩu (`AuthPortal.razor`)
- [x] Nâng cấp `AuthPortal.razor` + `home.css`: bố cục Split Showcase 2 cột sang trọng (`.auth-split-shell`, `.auth-visual-panel`, `.auth-form-panel`) với ảnh không gian Studio, huy hiệu Sora, khẩu hiệu & 3 giá trị cốt lõi bên trái; form nhập liệu kèm icon SVG, nút bật/tắt hiển thị mật khẩu, chuyển tab mượt giữa Đăng nhập / Tập thử / Quên mật khẩu bên phải; tự xếp dọc thành banner gọn trên điện thoại (`<= 860px`).

### ✅ Bước 19.2 – Trang trí nâng cao Trang chủ & Điều hướng
- [x] Bổ sung dải Signature 3 giá trị nổi bật (`.sora-signature-strip`) dưới Hero Banner trong `Dashboard/Index.razor`, hoàn thiện khung viền lồng Hero (`sora-hero-banner::after`) và thu gọn thanh utility bar trên màn hình nhỏ (`MainLayout.razor`, `layout.css`).

### ✅ Bước 19.3 – Tối ưu Responsive toàn diện cho Điện thoại (320px–768px)
- [x] Nâng cấp `App.razor`, `layout.css`, `home.css`, `components.css`, `Schedule.razor`, `NewsList.razor`, `PackageCatalog.razor`, `VoucherManagement.razor`, `MyBookings.razor`, `InstructorDirectory.razor`, `PackageRegistration.razor`: thêm `viewport-fit=cover`, chế độ **lướt ngang lịch tuần mượt (`scroll-snap`)** kèm gợi ý lướt `.week-swipe-hint` trên mobile, loại bỏ `min-height: 320px` cột rỗng trên màn nhỏ, chuẩn kích thước chạm `>= 42px` & `font-size: 16px` chống zoom trên iOS, tự co `100%` các ô lọc cố định rộng, chia KPI `.stat-grid` gọn 2 cột trên điện thoại và tránh tràn ngang ở mọi bảng/thẻ.

### ✅ Bước 19.4 – Kiểm chứng Build & Unit Test toàn solution
- [x] Chạy `dotnet test PilatesStudio.slnx` (**23/23 PASS**) và `dotnet build PilatesStudio.slnx` đạt **`0 Warning(s)`, `0 Error(s)`**.

---

## 5I. Giai đoạn K – Sửa Lỗi Hiển Thị & Đồng Bộ Nhận Diện Thương Hiệu Theo Ảnh Mẫu Công Ty

### ✅ Bước 20.1 – Sửa lỗi hiển thị CSS, Cache-busting & Header Mobile
- [x] Thêm tham số phiên bản `?v=20261201b` vào các thẻ `<link>` stylesheet trong `App.razor` và nạp bộ 3 font chuẩn tiếng Việt từ Google Fonts (`Cormorant Garamond`, `Dancing Script`, `Be Vietnam Pro`).
- [x] Gỡ `background-attachment: fixed` khỏi `body` trong `tokens.css` (tránh lỗi xé/lag khi cuộn), bỏ `scale(0.992)` ở `itemEnter` (tránh mờ chữ) và căn `top-navbar-left` full-width `justify-content: space-between` trên màn hình `<= 1120px` để nút menu mobile nằm đúng góc phải.

### ✅ Bước 20.2 – Đồng bộ Bảng Màu, Font Chữ & Họa Tiết Theo Ảnh Thương Hiệu Sora
- [x] Chuẩn hóa `tokens.css`, `layout.css`, `components.css`: nền kem ấm `#F6EFE6`, xanh olive rêu `#455132`, vàng đồng `#A98249`, mực `#2D3324`; nút bấm dạng pill `border-radius: 999px` kèm kiểu nút viền `.btn-pill-chevron` có vòng tròn mũi tên vàng đồng; thẻ bo góc mềm `20px` viền mảnh + nhãn pill nổi trên cạnh trên (`.sora-pill-card`, `.sora-pill-tab`); tiêu đề sử dụng chữ viết tay `Dancing Script` vàng đồng kết hợp `Cormorant Garamond` xanh olive.

### ✅ Bước 20.3 – Trang trí lại Trang chủ (`Dashboard/Index.razor`) & Đăng nhập/Đăng ký (`AuthPortal.razor`)
- [x] Cập nhật Hero Banner & khối Giới thiệu trong `Dashboard/Index.razor` + `home.css`: không gian kem ấm ánh nắng kèm tán lá olive góc trái, vòm ảnh Reformer duyên dáng, cụm chữ viết tay + serif đồng bộ poster công ty, dải 3 ô viền mảnh ngăn vạch dọc `.sora-signature-strip`, nhãn pill nổi cho khối 6 trụ cột & bảng tin, bỏ hoàn toàn watermark và sửa mô tả thời hạn gói 1-2/1-4 cho khớp nghiệp vụ.
- [x] Cập nhật `AuthPortal.razor` + `home.css`: khung giới thiệu bên trái dùng chung tông kem sáng – lá olive – ảnh vòm Reformer – khóa logo `SORA — PILATES & YOGA —` chuẩn nhận diện công ty, tối ưu gọn nhẹ trên điện thoại.

### ✅ Bước 20.4 – Kiểm chứng Render Thực Tế, Build & Unit Test
- [x] Khởi chạy server kiểm tra HTML, HTTP CSS/Font (`/` `/login` `/register` `/packages/catalog` `/news` đều trả `HTTP 200`, thẻ `div`/`section` cân bằng, zero stderr), và chạy `dotnet test PilatesStudio.slnx` (**23/23 PASS**) + `dotnet build PilatesStudio.slnx` đạt **`0 Warning(s)`, `0 Error(s)`**.

---

## 5J. Giai đoạn L – Chuẩn hóa Voucher, Bảo mật Tài khoản, Quyền Admin & Thông báo Khách hàng (Spec v1.8)

### ✅ Bước 21.1 – Bắt buộc Tên chương trình Voucher & Bỏ trống tự sinh Mã
- [x] Cập nhật `CreateOrUpdateVoucher` và `GenerateSingleUseVoucherBatch` trong `StudioOperationsService.cs`: bắt buộc nhập `Tên chương trình ưu đãi` (`Name`), chỉ tự động sinh `Code` / `Prefix` khi ô mã bỏ trống.
- [x] Cập nhật nhãn và validation trên `VoucherManagement.razor` để phân biệt rạch ròi `Tên chương trình ưu đãi *` và `Mã voucher (Để trống = tự sinh mã)`.

### ✅ Bước 21.2 – Xóa hiển thị Mã hóa & SĐT khỏi Danh sách Tài khoản Hệ thống
- [x] Cập nhật `AccountManagement.razor` và `AccountService.cs`: loại bỏ cột `SĐT Đăng nhập` và chuỗi `PasswordHash` khỏi bảng danh sách tài khoản hệ thống (hiển thị Email và nhãn trạng thái đổi mật khẩu), xóa chuỗi `PasswordHash` & SĐT khỏi hộp hiển thị mật khẩu tạm 1 lần, cập nhật ô tìm kiếm tài khoản theo Tên / Email.

### ✅ Bước 21.3 – Cho phép Admin chỉnh sửa Thông tin Học viên
- [x] Bổ sung chế độ chỉnh sửa trực tiếp hồ sơ học viên trong `MemberDetail.razor` (Tab 1) và nút `✏️ Chỉnh sửa` nhanh trong `MemberList.razor` dành cho `UserRole.Manager` (`Admin`).
- [x] Cập nhật `CrmAndPackageService.CreateOrUpdateMember`: giới hạn thao tác cập nhật hồ sơ học viên khác chỉ dành cho `Admin` (`Manager`), đồng bộ tự động `FullName`, `Phone`, `Email` sang `UserAccount` liên kết.

### ✅ Bước 21.4 – Đăng ký lớp cho Học viên có Thanh tìm kiếm (Nhân viên & Admin)
- [x] Xây dựng component dùng chung `MemberSearchPicker.razor` có thanh tìm kiếm trực tiếp theo Tên, SĐT hoặc Email kèm hiển thị trạng thái gói phù hợp với hình thức lớp.
- [x] Tích hợp vào popup chi tiết lớp trên `Schedule.razor` (cho phép Nhân viên & Admin đăng ký ngay từ lịch tuần), `SessionDetail.razor`, `ClassForm.razor` (1-1) và `PackageRegistration.razor`.

### ✅ Bước 21.5 – Chỉ Admin mới chỉnh sửa được Thông tin Lớp học đã diễn ra
- [x] Cập nhật `StudioScheduleService.UpdateClassSession`: giữ khóa khi lớp đã bắt đầu đối với mọi vai trò khác, nhưng cho phép `UserRole.Manager` (`Admin`) chỉnh sửa thông tin lớp đã bắt đầu / đã diễn ra (bắt buộc nhập lý do chỉnh sửa và ghi Audit Log); giữ khóa `CancelClassSession` và `CancelBooking`.
- [x] Cập nhật `SessionDetail.razor`, `ClassForm.razor` và `Schedule.razor`: hiển thị khóa chỉnh sửa cho Nhân viên/HLV khi lớp đã bắt đầu, nhưng hiển thị nút & biểu mẫu sửa cho Admin.

### ✅ Bước 21.6 – Xóa Thông báo đã diễn ra, Làm sạch nội dung cho Khách & Việt hóa Loại sự kiện
- [x] Tạo helper `StudioDisplayText.cs` trong `PilatesStudio.Application` để Việt hóa toàn bộ `NotificationEventType`, `NotificationChannel`, trạng thái gửi và trạng thái học viên.
- [x] Bổ sung `DeleteNotificationLog` và `DeletePastNotificationLogs` trong `IStudioOperationsService` / `StudioOperationsService.cs` (kèm xóa trên Firestore thông qua `_store.MarkDeleted`).
- [x] Làm sạch toàn bộ câu chữ thông báo & mẫu tự động trong `InMemoryStudioStore.cs`, `AccountService.cs`, `RatingService.cs`, `StudioOperationsService.cs`, `StudioScheduleService.cs`, `MemberDetail.razor`, `PackageRegistration.razor` (gỡ biến code `{{...}}`, mã ID nội bộ, thuật ngữ kỹ thuật).
- [x] Nâng cấp `NotificationAdmin.razor` và `NotificationCenter.razor`: hiển thị Loại sự kiện/Kênh/Trạng thái tiếng Việt, danh sách thông báo có nút xóa từng mục đã diễn ra & nút xóa tất cả thông báo đã diễn ra.

### ✅ Bước 21.7 – Cập nhật Unit Test, Build & Kiểm chứng Thực tế
- [x] Cập nhật các test bị thay đổi quy tắc (`CompletedSession`, `Voucher`) và bổ sung unit test mới cho quyền sửa học viên của Admin, đăng ký hộ học viên, sửa lớp đã diễn ra của Admin vs Staff, và xóa thông báo đã diễn ra.
- [x] Chạy `dotnet test PilatesStudio.slnx` (**26/26 PASS**), `dotnet build PilatesStudio.slnx` đạt **`0 Warning(s)`, `0 Error(s)`** và kiểm tra HTTP/HTML (`HTTP 200` toàn bộ route chính).

---

## 5K. Giai đoạn M – Áp dụng Hệ thống Thiết kế `DESIGN.md` lên Lớp Trình bày Web (Giữ nguyên Logic & Dữ liệu)

### ✅ Bước 22.1 – Tokens, Font, Favicon & Meta SEO (`App.razor`, `tokens.css`)
- [x] Chuẩn hóa toàn bộ token `--sora-*` (màu nền `cream`/`ivory`/`sand`, thương hiệu `olive`/`olive-deep`/`muted`/`sage`, điểm nhấn `gold`/`gold-deep`/`copper`/`copper-text`/`sun`/`taupe`), 4 bậc bo góc (`arch`, `pill`, `md`, `sm`), hệ khoảng cách 8px và 1 bóng nổi duy nhất `--shadow-float`.
- [x] Nạp font `Cormorant Garamond`, `Be Vietnam Pro`, `Allura` (`display=swap`), bổ sung `<meta name="description">`, favicon SVG mặt trời – vòng cung và cập nhật cache-busting `?v=20261204a`.

### ✅ Bước 22.2 – Làm phẳng Layout & Component (`layout.css`, `components.css`, `MainLayout.razor`, `StudioFooter.razor`)
- [x] Loại bỏ toàn bộ gradient nền/nút/thẻ/footer, `backdrop-filter: blur(...)`, bóng dày, `outline: none` và các hiệu ứng fade-up/phóng to/nâng thẻ (`scale`, `translateY`).
- [x] Thay logo Header/Footer bằng SVG nền trong suốt (mặt trời + vòng cung + 2 nét sóng), chuẩn hóa `:focus-visible` màu `--sora-copper-text` (`3px`), bổ sung thanh **"Đặt lịch tập thử"** cố định trên mobile cho khách chưa đăng nhập.

### ✅ Bước 22.3 – Hero Mặt trời mọc, Đường chân trời sóng, Tuyển dụng & Dọn chi tiết (`home.css`, `Index.razor`, `AuthPortal.razor`, `PackageCatalog.razor`)
- [x] Dựng lại Hero đúng 1 điểm nhớ duy nhất: mặt trời `#EBBB6E → #DB9440` nhô từ sau khung vòm ảnh (`soraSunRise` 1.4s), vòng cung `copper`, đường chân trời 2 nét sóng SVG vẽ nét 1 lần (`soraWaveDraw` 1.2s).
- [x] Bổ sung khối **Tuyển dụng nhân sự** trên nền `olive-deep` theo nội dung poster trong `DESIGN.md` Mục 8; dọn sạch emoji, dấu `→`, bổ sung `loading="lazy"` + kích thước ảnh và giữ nguyên toàn bộ logic, dữ liệu, routing.

### ✅ Bước 22.4 – Kiểm chứng Checklist `DESIGN.md`, Build, Unit Test & Render thực tế
- [x] Quét CSS xác nhận `0` `blur(`, `0` `translateY(-`, `0` `scale(`, `0` `outline: none`, `0` `#000`, đúng `1` gradient duy nhất cho mặt trời Hero và đúng `2` `@keyframes` (`soraSunRise`, `soraWaveDraw`).
- [x] Chạy `dotnet test PilatesStudio.slnx` (**26/26 PASS**), `dotnet build PilatesStudio.slnx` (**0 Warning, 0 Error**) và kiểm chứng HTTP 200 trên `/`, `/login`, `/register`, `/packages/catalog`, `/news` cùng 4 file CSS `?v=20261204a`.

---

## 5L. Giai đoạn N – Nâng cấp Giao diện Luxury Boutique Wellness Hiện đại & Chuyển động Tạo Hứng Khởi

### ✅ Bước 23.1 – Nghiên cứu Template Pilates Hiện đại & Bổ sung Ảnh Editorial Độc quyền
- [x] Tham khảo chuẩn thiết kế luxury wellness đương đại (Framer/Webflow Pilates templates) và tạo mới ảnh đứng góc phòng tập ngập nắng sớm `wwwroot/images/sora-editorial-studio.jpg` (ô cửa vòm, bóng cây olive, máy Maple Reformer, thảm linen & gạch tập gỗ bần), đồng thời giữ nguyên 100% logo thương hiệu chính thức `wwwroot/images/sora-logo.jpg`.

### ✅ Bước 23.2 – Hệ Token Ánh Sáng, Progressive Scroll Reveal & Header Kính Mờ Động (`App.razor`, `tokens.css`, `MainLayout.razor`, `layout.css`, `components.css`)
- [x] Bổ sung bộ font `Cormorant Garamond` bản nghiêng (`ital,wght@0,500;0,600;0,700;1,500;1,600`), cập nhật cache-busting `?v=20261204c` và viết script `window.soraStudio.initMotion()` / `refreshReveals()` tích hợp `IntersectionObserver` + `MutationObserver` (tự nhận diện khi chuyển trang Blazor SPA, không bao giờ làm mờ/ẩn nội dung khi SSR hay tắt JS), kết hợp thanh tiến độ đọc ánh vàng `.scroll-progress-bar` và hiệu ứng `.top-navbar.is-scrolled`.
- [x] Nâng cấp `tokens.css`, `layout.css`, `components.css`: ánh sáng nền kem nắng sớm, đường cong chuyển động mượt (`--ease-luxury`, `--ease-spring`), bóng hữu cơ ấm, hiệu ứng ánh lướt sheen trên nút CTA, nâng thẻ mượt cho `.stat-card`, `.package-showcase-card`, `.session-card`, chân trang deep-olive giàu chiều sâu và hỗ trợ đầy đủ `prefers-reduced-motion`.

### ✅ Bước 23.3 – Đại tu Trang chủ, Cổng Tài khoản & Danh mục Gói tập (`home.css`, `Dashboard/Index.razor`, `AuthPortal.razor`, `PackageCatalog.razor`)
- [x] Nâng cấp Hero Banner đa lớp: pill trạng thái kèm chấm nhịp đập `.live-dot`, tiêu đề serif phối chữ nghiêng copper, dải chứng thực 3 chỉ số (`4.9★`, `≤ 4 HV`, `100% Maple Reformer`), khung vòm ảnh thở nhẹ (`soraBreathZoom`), **con dấu văn bản xoay tròn quanh logo `sora-logo.jpg` chính thức** (`.sora-stamp-badge`) và thẻ kính mờ nổi nhẹ (`.sora-hero-float-card`).
- [x] Bổ sung dải **Marquee triết lý SORA** chuyển động vô tận (`.sora-marquee-band`, tự tạm dừng khi rê chuột), 3 thẻ Bento tương tác *Thân – Tâm – Trí*, khối *Sáu giá trị cốt lõi* đánh số `01–06` kèm vòm ảnh trung tâm viền quỹ đạo vàng, khối *Chuẩn mực giảng dạy* sử dụng ảnh mới `sora-editorial-studio.jpg` + huy hiệu kính mờ *BASI & Polestar*, lưới Bảng tin 3 cột hiện đại và khối *Tuyển dụng nhân sự* nền olive sâu ánh nắng kèm thẻ vị trí kính mờ.
- [x] Nâng cấp `AuthPortal.razor` (vòng hào quang xoay quanh logo `sora-logo.jpg`, khung vòm `sora-editorial-studio.jpg`, tab gradient mượt) và `PackageCatalog.razor` (giá serif nổi bật & hiệu ứng Scroll Reveal tuần tự), giữ nguyên 100% nghiệp vụ và tối ưu hiển thị không tràn ngang trên điện thoại (`360px+`).

### ✅ Bước 23.4 – Kiểm chứng Toàn diện
- [x] Chạy `dotnet test PilatesStudio.slnx` (**26/26 PASS**), `dotnet build PilatesStudio.slnx` (**0 Warning, 0 Error**) và kiểm chứng HTTP 200 thực tế trên `/`, `/login`, `/register`, `/packages/catalog`, `/news`, 4 file CSS `?v=20261204c` cùng 4 ảnh studio (`sora-logo.jpg`, `sora-hero-studio.jpg`, `sora-reformer-pillar.jpg`, `sora-editorial-studio.jpg`), HTML cân bằng 100% và `stderr` trống.

### ✅ Bước 23.5 – Tinh gọn Lịch lớp, Chuẩn hóa Nút chức năng đồng đều & Gỡ khối Tuyển dụng (`?v=20261204d`)
- [x] Chuẩn hóa hệ nút trong `components.css`, `layout.css`, `home.css`: khóa chiều cao đồng nhất cho `.btn` (`44px`), `.btn-sm` (`36px`), `.btn-xs` (`30px`), `.chip-btn` (`36px`), `.sora-hero-link` (`44px`) và thanh công cụ `.schedule-toolbar` (`38px`) để `<a>`, `<button>`, chip lọc và ô tìm kiếm thẳng hàng tuyệt đối, không lệch baseline.
- [x] Tinh gọn `Booking/Schedule.razor` và bảng lịch trên `Dashboard/Index.razor`: thẻ lịch tuần chỉ hiển thị thông tin cốt lõi (giờ, hình thức, sĩ số, tên lớp tối đa 2 dòng, 1 dòng phòng · HLV, thanh tiến độ 4px và 1 nút thao tác gọn không xuống dòng); rút gọn bảng chế độ Danh sách từ 6 cột xuống 5 cột.
- [x] Gỡ hoàn toàn khối Tuyển dụng nhân sự khỏi `Dashboard/Index.razor` & `home.css`; thêm thanh làm việc nhanh `.workspace-hero-bar` cho người dùng đã đăng nhập để thao tác ngay các chức năng chính không cần cuộn dài.
- [x] Kiểm chứng `dotnet test` (**26/26 PASS**), `dotnet build` (**0 Warning, 0 Error**), HTTP 200 trên các route chính (`hasRecruit=False`, `div`/`section` cân bằng, `stderr` trống).

### ✅ Bước 23.6 – Phân loại màu Lịch lớp (`1-1` đỏ, `1-2` xanh dương, `1-4` nâu), Đồng bộ Font & Badge, Top Bar & Hộp thư Thông báo nhỏ (`?v=20261205a`)
- [x] Phân loại màu rõ ràng cho hình thức lớp trên `components.css`, `StatusBadge.razor`, `Schedule.razor` và `Dashboard/Index.razor`: **1-1 màu Đỏ** (`#C83E37`), **1-2 màu Xanh dương** (`#2563EB`), **1-4 màu Nâu** (`#8B5A2B`) kèm chip lọc và chú thích màu trực quan.
- [x] Đồng bộ khoảng cách và căn chỉnh `.badge-group`, `.badge`, `.action-row`, `.table-actions` trên toàn bộ trang (`MemberList`, `MemberDetail`, `AccountManagement`, `VoucherManagement`, `ClassList`, `ClassForm`, `PackageCatalog`, `MemberPackages`, `ClassRatings`, `NotificationAdmin`) để nhãn & nút bấm không bị ép sát nhau.
- [x] Chỉnh lại font chữ đồng nhất `Be Vietnam Pro` (`tabular-nums`) cho toàn bộ tiêu đề trang/thẻ, KPI, bảng và giá gói tập (`tokens.css`, `layout.css`, `components.css`, `PackageCatalog.razor`) để hiển thị rõ nét, không bị lệch font/baseline.
- [x] Bỏ hoàn toàn trang Tài chính (`PaymentManagement.razor`, `/payments/management`) khỏi menu, Dashboard và `PackageRegistration.razor`; đồng bộ `CODE_MAP.md`.
- [x] Cập nhật thanh trên cùng (`MainLayout.razor`, `layout.css`): đẩy thông tin liên hệ sát mép trái, gỡ khung `Sora Pilates`, đặt tên người dùng ở giữa, và chuyển nút `Thông báo` thành **hộp thư nhỏ bật tại chỗ** (`.utility-inbox-popover`) thay vì chuyển trang.

### ✅ Bước 23.7 – Tối ưu Giao diện Điện thoại: Lướt Ngang Mượt & Thu gọn Cỡ chữ (`?v=20261205b`)
- [x] Chuyển các dải thẻ trên mobile (`<= 768px`) sang **lướt ngang mượt (`scroll-snap-type: x mandatory`)** thay vì ép chồng dọc dài dòng: **Tin tức trang chủ** (`.news-strip-grid`), **Danh sách Tin tức** (`.news-catalog-grid` trong `NewsList.razor`), **3 thẻ Thân – Tâm – Trí** (`.sora-signature-strip`), **Sáu giá trị cốt lõi** (`.pillar-col`), **Danh mục Gói tập** (`.package-grid` trong `PackageCatalog.razor`), **Gói & Lịch sắp tới** (`.package-pill-strip`, `.upcoming-sessions-grid`) kèm thanh gợi ý `.week-swipe-hint`.
- [x] Thu gọn cỡ chữ, khoảng cách đệm và chiều cao nút bấm cân đối riêng cho điện thoại (`<= 640px`) trong `tokens.css`, `layout.css`, `components.css` và `home.css` (`body 13.5px`, Hero `h1 1.9rem`, Section `h2 1.55rem`, `.page-header h1 1.25rem`, `.stat-value 1.25rem`, `.btn 38px`) giúp thoáng màn hình và thao tác gọn gàng.

### ✅ Bước 23.8 – Điều chỉnh Màn hình Thích ứng theo Vai trò (Gỡ thông báo Không có quyền & Phần bị khóa)
- [x] Tạo component `Shared/RoleRedirect.razor`: khi một vai trò hoặc khách chưa đăng nhập vào nhầm đường dẫn ngoài phạm vi, tự động chuyển hướng êm ái về màn hình phù hợp (`""` hoặc `"login"`) thay vì hiển thị khung lỗi `"Không có quyền"`.
- [x] Loại bỏ toàn bộ khối `"không có quyền"`, `"Đã che thông tin bảo mật"` và phần giao diện không sử dụng được trên từng vai trò: `ReportsHub.razor` (ẩn thông báo thiếu quyền doanh thu và điều chỉnh tiêu đề vận hành cho Staff/HLV), `MemberDetail.razor` (ẩn Tab Sức khỏe đối với Staff), `InstructorHub.razor` (lọc bảng lương & chấm công riêng của HLV), `PackageCatalog.razor` (ẩn form sửa gói với Staff), `PackageRegistration.razor` (thay picker bị khóa của Member bằng tên hội viên), `SessionDetail.razor`, `ClassForm.razor`, `AccountManagement.razor`, `MemberPackages.razor`, `MainLayout.razor`, `VoucherManagement.razor`, `AuditAndRoadmap.razor`, `NotificationAdmin.razor`, `MemberList.razor`, `LongTermMembers.razor`, `ClassList.razor`, `Schedule.razor`, `ClassRatings.razor`.

### ✅ Bước 23.9 – Tối giản Hiển thị Lịch tập
- [x] Rút gọn thẻ và bảng lịch trên `Schedule.razor` (Tuần & Danh sách) và `Dashboard/Index.razor` (Lịch đã đăng ký, Chọn lớp, Lịch hôm nay): chỉ hiển thị **Giờ**, **Tên huấn luyện viên**, **Phòng** và **Số người** (giữ nguyên mã màu phân loại `1-1` đỏ · `1-2` xanh dương · `1-4` nâu).

### ✅ Bước 23.10 – Sửa Thanh Trên Cùng (`Sora Pilates` ở giữa) & Popup Thông Báo Kiểu Facebook (`?v=20261205c`)
- [x] Khắc phục lỗi CSS `.top-utility-inner` trong `layout.css` & `MainLayout.razor`: đẩy thông tin liên hệ sát mép trái, đặt tên tiệm **`Sora Pilates`** căn giữa không khung (`.top-utility-brand-center`), giữ tên người đăng nhập trong khung pill bên phải cạnh nút `Thông báo` và `Đăng xuất`.
- [x] Thiết kế popup thông báo nổi gọn tại chỗ (`.utility-inbox-popover`): có 2 tab lọc, đánh dấu đã xem, nút xóa thông báo đã diễn ra và nút mở rộng ngay trong popup.

### ✅ Bước 23.11 – Trang trí Khung Thẻ Độc quyền SORA (Bỏ Gradient AI) & Popup Thông Báo Chất Riêng SORA (`?v=20261205d`)
- [x] Gỡ bỏ toàn bộ thanh gradient AI trên đầu thẻ & vệt glow tròn mờ ở `.stat-card`, `.package-showcase-card`, `.signature-item`, `.news-strip-card`, `.card-accent`; thay bằng **họa tiết khung chỉ kép cotton-ivory (`inset: 5px–6px`) + dấu vòm mặt trời lặn/mọc phẳng viền đồng đặc trưng của SORA** và vạch chỉ nhãn đồng sắc nét.
- [x] Làm lại popup Thông báo (`MainLayout.razor` & `layout.css`) theo chất riêng **giấy kem – olive – vàng đồng của SORA** (`.sora-inbox-*`): nền kem `#FCF8F0`, viền trên olive `3.5px`, đầu hộp thư nền lụa cát kèm logo SORA, bộ lọc **`Tất cả` / `Chưa xem`**, thẻ thông báo có dải chỉ đồng bên trái kèm dấu `✦` chưa xem thay vì sao chép giao diện tối của Facebook.

### ✅ Bước 23.8 – Điều chỉnh Màn hình Thích ứng theo Vai trò (Gỡ thông báo Không có quyền & Phần bị khóa)
- [x] Tạo component `Shared/RoleRedirect.razor`: khi một vai trò hoặc khách chưa đăng nhập vào nhầm đường dẫn ngoài phạm vi, tự động chuyển hướng êm ái về màn hình phù hợp (`""` hoặc `"login"`) thay vì hiển thị khung lỗi `"Không có quyền"`.
- [x] Loại bỏ toàn bộ khối `"không có quyền"`, `"Đã che thông tin bảo mật"` và phần giao diện không sử dụng được trên từng vai trò: `ReportsHub.razor` (ẩn thông báo thiếu quyền doanh thu và điều chỉnh tiêu đề vận hành cho Staff/HLV), `MemberDetail.razor` (ẩn Tab Sức khỏe đối với Staff), `InstructorHub.razor` (lọc bảng lương & chấm công riêng của HLV), `PackageCatalog.razor` (ẩn form sửa gói với Staff), `PackageRegistration.razor` (thay picker bị khóa của Member bằng tên hội viên), `SessionDetail.razor`, `ClassForm.razor`, `AccountManagement.razor`, `MemberPackages.razor`, `MainLayout.razor`, `VoucherManagement.razor`, `AuditAndRoadmap.razor`, `NotificationAdmin.razor`, `MemberList.razor`, `LongTermMembers.razor`, `ClassList.razor`, `Schedule.razor`, `ClassRatings.razor`.

### ✅ Bước 23.9 – Tối giản Hiển thị Lịch tập
- [x] Rút gọn thẻ và bảng lịch trên `Schedule.razor` (Tuần & Danh sách) và `Dashboard/Index.razor` (Lịch đã đăng ký, Chọn lớp, Lịch hôm nay): chỉ hiển thị **Giờ**, **Tên huấn luyện viên**, **Phòng** và **Số người** (giữ nguyên mã màu phân loại `1-1` đỏ · `1-2` xanh dương · `1-4` nâu).

### ✅ Bước 23.10 – Sửa Thanh Trên Cùng (`Sora Pilates` ở giữa) & Popup Thông Báo Kiểu Facebook (`?v=20261205c`)
- [x] Khắc phục lỗi CSS `.top-utility-inner` trong `layout.css` & `MainLayout.razor`: đẩy thông tin liên hệ sát mép trái, đặt tên tiệm **`Sora Pilates`** căn giữa không khung (`.top-utility-brand-center`), giữ tên người đăng nhập trong khung pill bên phải cạnh nút `Thông báo` và `Đăng xuất`.
- [x] Thiết kế popup thông báo nổi gọn tại chỗ (`.utility-inbox-popover`): có 2 tab lọc, đánh dấu đã xem, nút xóa thông báo đã diễn ra và nút mở rộng ngay trong popup.

### ✅ Bước 23.11 – Trang trí Khung Thẻ Độc quyền SORA (Bỏ Gradient AI) & Popup Thông Báo Chất Riêng SORA (`?v=20261205d`)
- [x] Gỡ bỏ toàn bộ thanh gradient AI trên đầu thẻ & vệt glow tròn mờ ở `.stat-card`, `.package-showcase-card`, `.signature-item`, `.news-strip-card`, `.card-accent`; thay bằng **họa tiết khung chỉ kép cotton-ivory (`inset: 5px–6px`) + dấu vòm mặt trời lặn/mọc phẳng viền đồng đặc trưng của SORA** và vạch chỉ nhãn đồng sắc nét.
- [x] Làm lại popup Thông báo (`MainLayout.razor` & `layout.css`) theo chất riêng **giấy kem – olive – vàng đồng của SORA** (`.sora-inbox-*`): nền kem `#FCF8F0`, viền trên olive `3.5px`, đầu hộp thư nền lụa cát kèm logo SORA, bộ lọc **`Tất cả` / `Chưa xem`**, thẻ thông báo có dải chỉ đồng bên trái kèm dấu `✦` chưa xem thay vì sao chép giao diện tối của Facebook.

---

## 6. Ngoài phạm vi lần này
Tích hợp cổng thanh toán/Zalo/SMS/hóa đơn điện tử thật, điểm danh Face ID, ưu đãi người giới thiệu (Referral), mobile app native (App Push) và import Excel.

## 7. Tiêu chí hoàn thành tổng thể (v1.2 – v1.5)
- [x] Chỉ có 4 vai trò; đổi vai trò thì menu/quyền đúng ma trận mới.
- [x] Nhân viên tạo được tài khoản cho khách; học viên không có chức năng tự đăng ký.
- [x] Toàn bộ hệ thống dùng thuật ngữ "buổi tập"; không còn "credit".
- [x] Học viên chỉ đặt được lớp đúng hình thức gói (1-1, 1-2, 1-4…) và phải đăng ký trước ≥ 3 ngày; tới ngày tập có thông báo lịch tập kèm Phòng tập rõ ràng.
- [x] Quản lý tạo/khóa được voucher 1 lần và nhiều lần (có hạn); nhân viên chỉ nhập mã khi đăng ký.
- [x] Học viên đánh giá được lớp đã tham dự (sao + nhận xét); đánh giá hiển thị đúng quyền trên dashboard 4 vai trò; đánh giá thấp có luồng xử lý.
- [x] Chuyển trang có hoạt ảnh sinh động và các trang danh sách lớn đều phân trang theo `PageSize` (Bước 10).
- [x] Toàn bộ thực thể Domain được tổ chức chuẩn Code-First kèm Schema/Index catalog sẵn sàng kết nối CSDL thật (Bước 11).
- [x] Thanh menu chuyển lên hàng ngang phía trên; giao diện tinh giản, thoáng đãng, bỏ lạm dụng border/shadow; có Footer liên kết mạng xã hội ngoài (Bước 12.1 & 12.2).
- [x] Mã voucher tự động sinh khi tạo đơn lẻ hoặc tạo hàng loạt (Bước 12.3).
- [x] Có trang Tin tức do Quản lý hoặc Nhân viên đăng/quản lý, Học viên & HLV xem được (Bước 12.4).
- [x] Xem được đầy đủ hồ sơ chi tiết và lịch sử dạy/tập của cả Giáo viên (HLV) lẫn Học viên (Bước 12.5 & 12.6).
- [x] Báo cáo có so sánh tỷ lệ khách và tăng trưởng giữa các Tháng (MoM) và các Quý (QoQ) (Bước 12.7).
