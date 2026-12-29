# Hướng dẫn sử dụng Hệ thống SORA Pilates & Yoga

Tài liệu này hướng dẫn chi tiết cách thao tác từng chức năng quan trọng trên hệ thống quản lý & đặt lịch **SORA Pilates & Yoga** theo đúng quy trình vận hành thực tế hằng ngày.

---

## 1. Phân quyền theo 4 vai trò

| Vai trò | Phạm vi sử dụng chính |
|---|---|
| **Quản lý (Manager / Admin)** | Toàn quyền vận hành: mở/sửa/hủy lớp, quản lý Học viên · Giảng viên · Nhân viên, thiết lập gói tập, phát hành Voucher & Ưu đãi tự động, bán gói, xem Báo cáo doanh thu, gửi thông báo, duyệt xóa hồ sơ và tải nhật ký hệ thống. |
| **Nhân viên (Staff / Lễ tân)** | Xếp học viên vào lớp, điểm danh, điểm danh Face ID, cấp tài khoản học viên tại quầy, bán gói & thu học phí, quản lý gói khách đang dùng, đăng tin tức. |
| **Giảng viên (Instructor / HLV)** | Xem lịch đứng lớp, xác nhận nhận lớp, điểm danh học viên trong lớp mình dạy, xem lưu ý sức khỏe học viên và đọc phản hồi ẩn danh. |
| **Học viên (Member)** | Xem lịch lớp, tự đặt/hủy lịch tập theo gói đã mua, đặt lịch riêng gói 1-1, mua/gia hạn gói trực tuyến (có QR chuyển khoản động), theo dõi số buổi còn lại và đánh giá sau buổi tập. |

---

## 2. Đăng nhập, Đăng ký & Trang chủ

- **Trang chủ (`/`)**: Hiển thị không gian studio, gói tập nổi bật và tin tức mới nhất. Khi đã đăng nhập, bấm logo **SORA** hoặc mục **Trang chủ** luôn quay về Trang chủ.
- **Đăng nhập (`/login`)**: Đăng nhập bằng **Email** (hoặc SĐT) và **Mật khẩu**. Hệ thống tự động khóa tạm 15 phút nếu nhập sai quá 5 lần liên tiếp để bảo vệ tài khoản.
- **Đăng ký tài khoản học viên (`/register`)**: Học viên mới có thể tự tạo tài khoản trực tuyến. Nếu SĐT hoặc Email đã tồn tại, hệ thống sẽ báo trùng để tránh tạo hồ sơ lặp.
- **Quên mật khẩu (`/forgot-password`)**: Nhập Email đã đăng ký để nhận liên kết đặt lại mật khẩu qua Firebase Authentication.
- **Đổi mật khẩu lần đầu**: Tài khoản do lễ tân/quản lý cấp sẽ nhận mật khẩu tạm 1 lần và hiển thị khung yêu cầu đổi mật khẩu riêng ngay khi đăng nhập lần đầu.

---

## 3. Bàn làm việc (`/workspace`) & Tìm nhanh (`Ctrl + K`)

- **Cần xử lý hôm nay**: Tự động gom các việc ưu tiên trong ngày (yêu cầu tư vấn mới, lớp chưa điểm danh, gói sắp hết hạn/hết buổi, phản hồi ≤ 2 sao, hồ sơ chờ duyệt xóa).
- **Lịch lớp hôm nay**: Hiển thị toàn bộ ca tập trong ngày kèm trạng thái (`Sắp diễn ra`, `Chưa điểm danh`, `Đã điểm danh`). Bấm trực tiếp vào từng lớp để mở trang chi tiết hoặc điểm danh.
- **Ghim lối tắt (`★`)**: Bấm ngôi sao bên cạnh bất kỳ chức năng nào ở khu *Tất cả chức năng* để ghim lên mục *Hay dùng* (lưu riêng theo từng vai trò).
- **Tìm nhanh chức năng (`Ctrl + K`)**: Nhấn tổ hợp phím `Ctrl + K` (hoặc bấm nút *Tìm chức năng* trên thanh menu) để gõ từ khóa không dấu và nhảy thẳng tới màn hình cần dùng.

---

## 4. Lịch lớp, Mở lớp & Điểm danh

### 4.1. Xem lịch tuần & Điểm danh nhanh (`/booking/schedule`)
1. Chọn tuần cần xem hoặc lọc theo hình thức lớp (**1-1**, **1-2**, **1-4**), phòng tập (**Phòng 1** – **Phòng 4**), hoặc giảng viên.
2. Bấm vào một buổi học để mở popup thao tác nhanh:
   - **Xếp học viên vào lớp** (chỉ cho phép học viên có gói hợp lệ đúng hình thức lớp).
   - **Điểm danh trực tiếp**: Đánh dấu *Có mặt* / *Vắng mặt* hoặc hoàn tác trạng thái điểm danh ngay trong popup.
   - Bấm **Mở trang chi tiết lớp** (`/booking/session/{id}`) nếu cần đổi giảng viên dạy thay, ghi chú buổi học hoặc xử lý danh sách chờ.

### 4.2. Mở lớp học mới (`/booking/create` — Quản lý)
1. Nhập **Tên lớp học**, chọn **Hình thức lớp** (`1-1`, `1-2`, `1-4`), **Phòng tập** (`Phòng 1` – `Phòng 4`), **Giảng viên chính** (và trợ giảng nếu có).
2. Chọn ngày, giờ bắt đầu và thời lượng (mặc định **60 phút**).
3. Chọn lặp lại **Một buổi** (mặc định) hoặc **Lặp hàng tuần** nếu mở lịch cố định.
4. Hệ thống tự động kiểm tra **trùng phòng** và **trùng lịch giảng viên / trợ giảng** trước khi lưu.

### 4.3. Điểm danh bằng máy Face ID (`/face-id`)
- **Tab Gán mã Face ID cho học viên**: Chọn học viên và nhập mã định danh khuôn mặt (`ExternalFaceUserId`) trùng với máy chấm công tại phòng tập.
- **Tab Cấu hình kết nối thiết bị & Đồng bộ**: Nhập địa chỉ API thiết bị chấm công và bấm đồng bộ để tự động đối chiếu lượt quét khuôn mặt với lịch lớp trong ngày.

---

## 5. Quản lý Học viên, Giảng viên & Nhân sự (`/people`)

Toàn bộ danh bạ con người và tài khoản đăng nhập được gom gọn trên **1 màn hình chia 3 tab**:

- **Tab 1 — Học viên**:
  - Tìm nhanh theo tên, SĐT, Email hoặc lọc theo nhóm (*Sắp hết buổi/hạn*, *Vắng trên 30 ngày*, *Lưu ý sức khỏe*, *VIP*).
  - Bấm **`+ Cấp tài khoản học viên`** để tạo nhanh hồ sơ + mật khẩu tạm 1 lần (có thể gán luôn mã Face ID).
  - Bấm **`Quản lý ▾`** ở mỗi dòng để: *Bán gói tập cho khách*, *Gán/Sửa Face ID*, *Chỉnh sửa hồ sơ*, *Cấp lại mật khẩu tạm*, *Khóa/Mở tài khoản*, hoặc *Xóa mềm hồ sơ*.
  - Bấm **`Xuất Excel (.csv)`** để tải danh sách học viên đang lọc.
- **Tab 2 — Giảng viên / HLV**:
  - Quản lý danh sách HLV trực tiếp trên Firestore: **`+ Thêm hồ sơ giảng viên`**, **`Sửa`**, **`Xóa`**, thiết lập chứng chỉ, hình thức lớp phụ trách (`1-1`, `1-2`, `1-4`) và ngày nghỉ cố định.
  - Bấm **`+ Cấp tài khoản HLV`** để tạo tài khoản đăng nhập cho giảng viên; quản lý cấp lại mật khẩu / khóa tài khoản ngay trên thẻ HLV.
- **Tab 3 — Nhân viên & Quản trị** *(chỉ hiển thị với Quản lý)*:
  - Quản lý toàn bộ tài khoản nội bộ (Quản lý, Nhân viên, Giảng viên), cấp tài khoản nhân sự mới, cấp lại mật khẩu tạm và khóa/mở khóa tài khoản tức thì (tự động thu hồi phiên đăng nhập khi khóa).

---

## 6. Bán gói tập, QR chuyển khoản động & Quản lý gói

### 6.1. Đăng ký gói & Thu học phí (`/payments/register`)
1. Chọn **Học viên** (hoặc tự điền nếu học viên đang tự mua) và chọn **Gói tập** cần đăng ký.
2. Hệ thống tự động kiểm tra và áp dụng **Chương trình ưu đãi tự động** (nếu đang chạy cho gói đó hoặc toàn bộ gói).
3. Nếu khách có **Mã Voucher**, nhập mã và bấm kiểm tra để áp giảm giá.
4. Chọn phương thức thanh toán (**Chuyển khoản QR động**, **Tiền mặt**, **Quẹt thẻ**):
   - Khi chọn **Chuyển khoản**, hệ thống tự sinh **Mã QR VietQR động** kèm đúng số tiền cần chuyển và **Mã phiên chuyển khoản riêng** để đối soát nhanh. Có nút phóng to mã QR cho khách quét trực tiếp tại quầy.
5. Bấm **Xác nhận thu phí & Kích hoạt gói**. Có thể tải biên nhận `.txt` hoặc xuất danh sách phiếu thu ra Excel (`.csv`).

### 6.2. Thiết lập danh mục gói tập (`/packages/catalog` — Quản lý)
- Thêm gói tập mới, chỉnh sửa giá niêm yết, số buổi, thời hạn sử dụng (ngày), hình thức lớp (`1-1`, `1-2`, `1-4`) hoặc xóa gói không còn bán.

### 6.3. Theo dõi & Bảo lưu gói khách đang dùng (`/packages/member-packages`)
- Xem toàn bộ gói đang hoạt động của học viên, thực hiện **Bảo lưu ngày nghỉ**, **Cộng/trừ buổi điều chỉnh** (có ghi lý do) hoặc **Chuyển nhượng gói**.

---

## 7. Mã ưu đãi (Voucher) & Ưu đãi tự động (`/vouchers` — Quản lý)

Màn hình chia 4 tab rõ ràng:
1. **Kho chương trình & Cấp mã**: Tạo chiến dịch Voucher mới (giảm theo % hoặc số tiền cố định, giới hạn lượt dùng, thời hạn) và bấm **Lấy mã theo số lượng** qua popup (hỗ trợ xuất Excel `.xlsx` ngay).
2. **Phiên đã lấy mã**: Quản lý các lô mã đã cấp theo từng phiên gọn gàng, bấm mở lại popup bất cứ lúc nào để xem đủ mã hoặc xuất lại Excel.
3. **Lịch sử sử dụng**: Theo dõi chi tiết mã nào đã được học viên nào dùng cho phiếu đăng ký nào.
4. **Ưu đãi tự động theo gói**: Tạo chương trình khuyến mãi tự áp dụng cho **1 gói cụ thể** hoặc **toàn bộ gói tập**. Khi kích hoạt, hệ thống tự động thông báo nổi bật trên danh mục gói và tự trừ tiền khi khách tự mua hoặc nhân viên bán hộ tại quầy.

---

## 8. Báo cáo doanh thu & Vận hành (`/reports` — Quản lý)

- **Bộ lọc kỳ dữ liệu** ở đầu trang (*Tháng này*, *Tháng trước*, *30 ngày gần nhất*, *Tất cả*) áp dụng đồng bộ cho toàn bộ màn hình.
- **4 chỉ số cốt lõi trên cùng**: Doanh thu thực nhận, Tỷ lệ lấp đầy lớp, Tỷ lệ vắng mặt (No-show) và Tổng số buổi còn tồn (kèm so sánh kỳ trước).
- **Biểu đồ chính & 5 nhóm chi tiết thu gọn**: Bấm mở từng mục (*Vận hành lớp học*, *Hiệu suất giảng viên*, *Đánh giá lớp học*, *Hiệu quả mã ưu đãi*, *Tăng trưởng khách hàng MoM/QoQ*) khi cần xem sâu.
- Nút **Tải báo cáo Excel** giúp xuất nhanh báo cáo tổng hợp.

---

## 9. Tin tức, Gửi thông báo & Duyệt xóa / Nhật ký

- **Tin tức (`/news`)**: Quản lý và Nhân viên đăng bài giới thiệu, workshop hoặc thông báo ưu đãi hiển thị ngoài Trang chủ.
- **Gửi thông báo (`/admin/notifications` — Quản lý)**: Chọn nhóm đối tượng nhận, chọn loại thông báo và nhập nội dung để gửi thẳng tới Hộp thư của học viên.
- **Duyệt xóa & Nhật ký (`/audit` — Quản lý)**:
  - Phê duyệt hoặc khôi phục các hồ sơ học viên do nhân viên xóa mềm.
  - Nhật ký thao tác nhạy cảm được lưu an toàn vào tệp văn bản (`logs/sora-audit-log.txt`), không hiển thị công khai trên giao diện — Quản lý bấm **Tải tệp nhật ký (.txt)** khi cần kiểm tra.

