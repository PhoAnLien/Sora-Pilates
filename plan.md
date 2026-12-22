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

