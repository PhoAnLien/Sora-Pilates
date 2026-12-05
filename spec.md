# SPEC – Hệ thống quản lý Sora Pilates & Yoga (Web-first, đầy đủ chức năng)

Phiên bản 1.8 · 02/12/2026
Nguồn: yêu cầu 7 module của chủ studio + các bản cập nhật vận hành thực tế của chủ studio.

> **Quy tắc quy trình bắt buộc:** Mỗi lần thực thi thay đổi, **bắt buộc phải đọc qua `spec.md` và lên kế hoạch thực thi** trước khi chỉnh sửa mã nguồn.
>
> **Thay đổi v1.8 (Chuẩn hóa Voucher, Bảo mật danh sách tài khoản, Phân quyền Admin & Thông báo thân thiện – 02/12/2026):**
> - **Voucher (Bắt buộc Tên chương trình, trống Mã tự sinh):** Khi tạo/phát hành voucher, **Tên chương trình ưu đãi** là thông tin bắt buộc phải đặt; còn ô **Mã voucher** (hoặc Tiền tố lô mã) nếu bỏ trống sẽ tự động sinh mã duy nhất.
> - **Ẩn mật khẩu mã hóa & SĐT trong Danh sách Tài khoản hệ thống (`/accounts`):** Loại bỏ hoàn toàn cột SĐT đăng nhập và chuỗi hash mật khẩu mã hóa (`PBKDF2...`) khỏi bảng danh sách tài khoản hệ thống và hộp kết quả cấp tài khoản; chỉ hiển thị họ tên, vai trò, email, trạng thái đổi mật khẩu và trạng thái khóa.
> - **Admin chỉnh sửa thông tin Học viên:** Bổ sung giao diện & nghiệp vụ cho phép **Admin (`Quản lý`)** chỉnh sửa trực tiếp hồ sơ học viên (Họ tên, SĐT, Email, Ngày sinh, Giới tính, Liên hệ khẩn cấp, Nguồn, Trạng thái, Nhãn, Đồng ý nhận tin) kèm đồng bộ SĐT/Email sang tài khoản đăng nhập liên kết.
> - **Cả Nhân viên và Admin đều đăng ký lớp cho Học viên kèm thanh tìm kiếm:** Trên Lịch lớp (`/booking/schedule`), Chi tiết buổi học (`/booking/session/{id}`), Tạo lớp 1-1 và Đăng ký gói tập, bổ sung bộ chọn học viên tích hợp **thanh tìm kiếm nhanh** (theo tên, SĐT, Email kèm trạng thái gói phù hợp) giúp Nhân viên và Admin đăng ký lớp hộ thuận tiện.
> - **Khóa lớp đã bắt đầu & Chỉ Admin được chỉnh sửa thông tin lớp học đã diễn ra:** Khi buổi học đã bắt đầu hoặc đã kết thúc, hệ thống khóa chỉnh sửa đối với Nhân viên/HLV/Học viên; **chỉ Admin (`Quản lý`)** mới được phép chỉnh sửa thông tin lớp học đã diễn ra (có bắt buộc lý do và lưu Audit Log), trong khi thao tác Hủy lớp/Hoàn buổi vẫn khóa để bảo toàn sổ buổi tập.
> - **Thông báo thân thiện cho khách hàng, xóa thông báo đã diễn ra & Việt hóa Loại sự kiện:** Loại bỏ thuật ngữ lập trình/biến code (`{{MemberName}}`, mã phiếu nội bộ, `Delivered`, `QueuedQuietHours`, `CSFLE`, `Webhook Idempotent`...) khỏi toàn bộ thông báo và mẫu gửi khách; Việt hóa toàn bộ **Loại sự kiện (`NotificationEventType`)** và **Kênh gửi (`NotificationChannel`)**; đồng thời bổ sung danh sách lịch sử thông báo cho phép **xóa từng thông báo đã diễn ra** hoặc **xóa tất cả thông báo đã diễn ra**.
>
> **Thay đổi v1.7 (Chuẩn hóa tạo/phát hành Voucher, Lấy mã theo giới hạn khả dụng & Xuất Excel – 01/12/2026):**
> - **Tự sinh mã khi để trống tên/mã voucher:** Trên màn hình Quản lý Voucher (`/vouchers`), ô **Mã voucher** (hoặc Tiền tố lô mã) và **Tên chương trình** cho phép bỏ trống; nếu không điền, hệ thống **tự động sinh mã duy nhất** (hỗ trợ tạo đơn lẻ hoặc theo lô nhiều mã) và cho phép **xuất ra file Excel (`.xlsx`)**.
> - **Ẩn danh sách mã thô trên màn hình chính, chỉ hiện số mã Đã sử dụng & Chưa sử dụng:** Danh sách hiển thị theo chương trình/đợt phát hành, chỉ công bố **số mã đã sử dụng**, **số mã chưa sử dụng** và **số mã khả dụng còn lại để lấy**. Mã dùng 1 lần không bị lộ công khai trên trang đăng ký gói.
> - **Cơ chế Lấy mã theo số lượng giới hạn:** Mỗi chương trình có nút **Lấy mã** kèm ô chọn số lượng lấy (tối đa đúng bằng **số mã khả dụng còn lại**); khi bấm sẽ xuất ra đúng số lượng mã **chưa sử dụng**, cập nhật số mã khả dụng còn lại, cho phép sao chép nhanh hoặc xuất Excel ngay.
> - **Xuất Excel (`.xlsx`) đầy đủ cột trạng thái sử dụng:** Tải về file Excel `.xlsx` chuẩn (cho từng chương trình, lô mã vừa tạo/lấy hoặc toàn bộ kho voucher) có đầy đủ cột phân biệt rõ **Đã sử dụng / Chưa sử dụng**, tình trạng cấp phát, thời hạn và thông tin lượt áp dụng.
>
> **Thay đổi v1.6 (Chuẩn hóa gói 1-2/1-4 một tháng, chọn lớp, thống kê học viên lâu dài & tinh gọn UI – 01/12/2026):**
> 1. **Chuẩn hóa gói 1-2 và 1-4 (Thời hạn 1 tháng & chọn lớp theo số buổi):** Học viên mua gói `1-2` hoặc `1-4` (số buổi tùy gói mua) có **thời hạn chuẩn 1 tháng (30 ngày)**. Nếu không kích hoạt bảo lưu theo quyền lợi mà không đi tập hết tháng, toàn bộ số buổi còn dư tự động hết hạn và mất về `0` (ghi nhận minh bạch trên Sổ buổi tập). Số buổi tập chính là số lượt **chọn lớp** trực tiếp trên lịch lớp `1-2` / `1-4` (giảm cửa sổ đóng đăng ký online xuống còn 2 giờ trước giờ học để học viên dễ dàng đăng ký).
> 2. **Theo dõi Học viên gắn bó lâu dài:** Bổ sung màn hình chuyên biệt hiển thị danh sách học viên học lâu theo **thời gian đăng ký** (ngày bắt đầu & thâm niên) và **số buổi đã tập**, đầy đủ bộ lọc (theo mốc thời gian, theo số buổi đã tập) và tìm kiếm.
> 3. **Đại tu Lịch lớp & Giao diện chuyên nghiệp:** Nâng cấp thẻ lịch trực quan, nút chọn/đăng ký lớp 1 chạm ngay trên lịch, sửa tiêu đề đúng nội dung từng phần, loại bỏ toàn bộ mã kế hoạch/chú thích nội bộ khỏi giao diện và gỡ bỏ các trang thừa không cần thiết (`/demo-guide`, `/members/leads`, `/roadmap`).
>
> **Thay đổi v1.5 (Chuẩn hóa vận hành thực tế – 28/11/2026):**
> 1. **Gỡ bỏ Sổ công nợ & Khách hàng tiềm năng (Lead):** Bỏ toàn bộ màn hình/chỉ số Sổ công nợ học phí và Pipeline Lead / Chuyển đổi tập thử; thay bằng theo dõi **Khách tập lâu dài (sử dụng ≥ 2 gói tập)**, **Gói tập đang hoạt động**, Hoàn tiền 2 bước và Đối soát/Chốt ca thu ngân.
> 2. **Gỡ bỏ Waitlist & Nút test chức năng:** Lớp đã đủ sĩ số (`Full`) không nhận thêm và không còn danh sách chờ (Waitlist); loại bỏ các nút test/nạp kịch bản giả lập khỏi giao diện vận hành.
> 3. **Khóa tuyệt đối buổi tập đã hoàn thành / đã diễn ra:** Không cho phép chỉnh sửa lớp, đổi giảng viên, phân công lại hoặc hủy lịch/hủy chỗ đối với buổi tập đã hoàn thành hoặc đã bắt đầu (kiểm tra cả trên UI và tầng Service).
> 4. **Xác thực JWT + Refresh & Header Cá nhân:** Dùng JWT Access Token (hạn 1 giờ) kèm Refresh (1 phút) giữ phiên đăng nhập ổn định khi F5; bỏ nút Cá nhân rời rạc, tích hợp thẳng vào tên tài khoản sát phải Header kèm icon đăng xuất; đồng bộ tài khoản mẫu (`admin`, `Sora1`, `Sora2`, 3 khách mẫu trong `Taikhoan.md`).
> 5. **Tư vấn Gói Online & Thông báo Nhân viên/Quản lý:** Gói online có nút **Tư vấn** (kiểm tra trùng Email/SĐT trong CSDL, lưu vào bảng riêng và xóa khi nhân viên xác nhận *Đã tư vấn* hoặc *Khách không nghe máy*); mọi lượt mua gói online hoặc yêu cầu tư vấn đều thông báo trực tiếp lên màn hình Nhân viên và Quản lý.
> 6. **Thẩm mỹ biểu mẫu tạo mới:** Chuẩn hóa lưới biểu mẫu (nhãn 1 dòng gọn gàng, ô nhập liệu đồng đều 38px, không bị lệch hàng do chữ dài).
> 7. **Khóa tuyệt đối thao tác khi chưa đăng nhập & Tách quy tắc xếp lịch 1-1/1-2 vs 1-4 (28–30/11/2026):**
>    - Khách chưa đăng nhập chỉ xem Trang chủ công khai, Danh mục gói tập (kèm nút Tư vấn), Tin tức đã xuất bản và Cổng đăng nhập; không hiển thị/thao tác bất kỳ chức năng chỉnh sửa, tạo mới hay quản trị nào cả trên UI lẫn Service.
>    - Lớp **1-1 / 1-2**: **Quản lý hoặc Nhân viên** tạo và xếp lịch từng buổi hàng tuần (không tạo lịch lặp cố định từ đầu).
>    - Lớp **1-4**: **Cố định suốt 1 tháng (4 tuần)** theo khung giờ chuẩn; khi điều chỉnh buổi lớp **1-4**, **chỉ Quản lý hoặc Nhân viên** thực hiện và **chỉ được chọn chỉnh Ngày hoặc Xóa/Hủy buổi học**.
>    - **Màn hình của khách (Học viên):** Hiển thị song song **Lịch của bản thân đã đăng ký** và danh sách **Các lớp có thể đăng ký** (đặc biệt là lịch cố định **1 tháng** của lớp `1-4`) để xem và bấm đăng ký/hủy trực tiếp theo gói tập hợp lệ.

> **Thay đổi v1.3 so với v1.2 (theo yêu cầu mở rộng của chủ studio):**
> 1. **Giao diện Top-Navigation & Thiết kế tối giản tinh tế**: chuyển thanh menu từ dọc bên trái lên **hàng ngang phía trên (Top Navigation Bar)**; bỏ lối trang trí lạm dụng `border` và `box-shadow` dày, ưu tiên phân tách bằng khoảng trắng (whitespace), sự tương phản nền nhẹ (`Warm Ivory` vs `Surface`), chữ serif thanh lịch đúng tinh thần boutique wellness.
> 2. **Footer thương hiệu & Liên kết mạng xã hội ngoài**: thêm chân trang chung toàn hệ thống hiển thị địa chỉ, hotline, giờ mở cửa và các liên kết mạng xã hội chính thức ngoài trang (Facebook, Instagram, TikTok, Zalo OA, Google Maps – mở tab mới an toàn `rel="noopener noreferrer"`).
> 3. **Mã Voucher tự động sinh**: khi tạo voucher (cả đơn lẻ lẫn tạo lô hàng loạt), hệ thống **tự động sinh mã ngẫu nhiên duy nhất, dễ đọc** (loại bỏ ký tự dễ nhầm `O/0`, `I/1`, có thể kèm tiền tố như `SORA-...`) mà không bắt Quản lý tự nghĩ mã thủ công (vẫn cho phép tạo lại mã khác bằng 1 nút bấm).
> 4. **So sánh tỷ lệ & tăng trưởng khách hàng giữa các Tháng và Quý**: bổ sung báo cáo đối chiếu học viên mới, học viên hoạt động, tỷ lệ quay lại, chuyển đổi tập thử và tỷ lệ rời bỏ theo **Tháng (MoM – Month-over-Month)** và **Quý (QoQ – Quarter-over-Quarter)** kèm phần trăm tăng/giảm trực quan.
> 5. **Xem đầy đủ Hồ sơ 360° của cả Giảng viên (HLV) lẫn Học viên**: bổ sung trang hồ sơ chi tiết cho từng HLV (`/instructors/{id}`) tương tự hồ sơ 360° của học viên (tiểu sử, chứng chỉ, hình thức lớp phụ trách, điểm đánh giá TB, lịch dạy sắp tới & **lịch sử dạy**), phân quyền ẩn thông tin lương/hợp đồng đối với Học viên & Nhân viên.
> 6. **Xem rõ Lịch sử Dạy (HLV) và Lịch sử Tập (Học viên)**: trang/tab chuyên biệt tra cứu lịch sử các buổi đã dạy của HLV và các buổi đã tập của Học viên (lọc theo khoảng ngày, hình thức lớp `1-1/1-2/1-4`, trạng thái điểm danh, phân trang `PageSize`).
> 7. **Trang Tin tức & Thông báo Studio (mục 3.9)**: chuyên mục bài viết (tin tức, kiến thức Pilates & sức khỏe, ưu đãi, lịch nghỉ lễ) do **Quản lý hoặc Nhân viên** đăng/chỉnh sửa/ghim nổi bật; Học viên và HLV xem danh sách & đọc chi tiết bài viết.
>
> **Thay đổi v1.2 so với v1.1:**
> 1. Chỉ còn **4 vai trò**: Quản lý, Nhân viên, HLV, Học viên. **Bỏ vai trò Admin** (và Kế toán).
> 2. **Nhân viên tạo tài khoản cho khách** (học viên không tự đăng ký).
> 3. Bỏ khái niệm *credit*, thay bằng **số buổi tập** (số buổi mua theo gói).
> 4. Gói tập theo **hình thức lớp 1-1, 1-2, 1-4, …**; học viên đăng ký gói nào thì **chỉ tập được lớp thuộc hình thức đó**.
> 5. Quản lý có **trang quản lý Voucher**: mã dùng 1 lần hoặc mã dùng nhiều lần (có thời hạn).
> 6. **Học viên đánh giá lớp đã học** (sao + nhận xét); kết quả hiển thị trên dashboard theo từng vai trò (mục 3.8).
> 7. **Lịch lớp hiện sẵn cố định & quy tắc đăng ký trước 3 ngày**: hệ thống hiển thị sẵn lịch các lớp cố định theo tuần; **học viên phải chọn đăng ký lớp trước tối thiểu 3 ngày (72 giờ trước giờ học)**; khi tới ngày tập hệ thống gửi **thông báo nhắc lịch tập kèm tên phòng tập** (và trên lịch/chi tiết/thông báo của học viên luôn hiển thị rõ **Phòng tập**).
>
> *Quy ước cập nhật tài liệu: nội dung thuộc phân tích nghiệp vụ → sửa `spec.md`; chỉ là việc triển khai/tiến độ → sửa `plan.md`.*

---

## 1. Tổng quan

### 1.1 Mục tiêu
- Số hóa vận hành toàn diện trên **nền tảng Web**: đặt lịch, đăng ký gói tập, thu học phí, tính lương HLV, chăm sóc học viên.
- Thay thế Excel/Zalo/sổ tay; giảm sai sót trừ buổi và thất thoát doanh thu.
- Học viên tự đặt/hủy lịch, xem gói tập và số buổi còn lại trên **Web (responsive cho điện thoại & máy tính)**; quản lý xem số liệu gần thời gian thực.

### 1.2 Phạm vi
- **Ứng dụng Web duy nhất (`PilatesStudio.Web`)** đầy đủ chức năng cho **4 vai trò**: Quản lý, Nhân viên, HLV, Học viên (responsive desktop, tablet của nhân viên quầy, điện thoại của học viên/HLV).
- **Core nghiệp vụ** theo Clean Architecture (`Domain`, `Application`, `Infrastructure`), sẵn sàng mở API/tích hợp cổng thanh toán, hóa đơn điện tử, push/SMS/Zalo/email.
- **Mobile app native**: làm sau.
- **Ngoài phạm vi giai đoạn 1**: Mobile app native, kế toán tổng hợp, quản lý từng máy Reformer/bảo trì, POS/cửa từ, lớp online livestream, đa quốc gia.

### 1.3 Giả định (cần xác nhận)
- 1 studio, thiết kế sẵn `branchId` để mở rộng đa chi nhánh.
- Quy mô: 200–1.000 học viên active, 5–15 HLV, 6–20 Reformer.
- Việt/Anh; múi giờ Asia/Ho_Chi_Minh (UTC+7); tiền tệ VND.

### 1.4 Chỉ số thành công
- >80% lượt đặt lịch do học viên/nhân viên thao tác trực tiếp trên Web, đồng bộ trạng thái lịch theo thời gian thực.
- Sai lệch số buổi còn lại giữa hệ thống và thực tế = 0.
- Giảm no-show, tăng tỷ lệ lấp đầy lớp và gia tăng số **khách tập lâu dài (≥ 2 gói)**.
- Nhân viên không cần Excel phụ để theo dõi gói tập, hoàn tiền và chốt ca.

---

## 2. Vai trò & phân quyền

**4 vai trò cố định**, mỗi vai trò có bộ quyền mặc định. Không có Admin: Quản lý nắm quyền cao nhất (cấu hình, tài khoản nhân sự, lương, doanh thu, voucher, audit log).

| Vai trò | Phạm vi chính |
| --- | --- |
| Quản lý | Toàn quyền vận hành: tạo/xếp lịch lớp 1-1/1-2 hàng tuần, chỉnh ngày/xóa lớp 1-4, quản lý HLV/nhân viên, xem hồ sơ 360° HLV & học viên, cấu hình gói & giá, **quản lý Voucher (mã tự sinh)**, duyệt hoàn tiền, điều chỉnh số buổi, lương/hoa hồng, đối soát, báo cáo doanh thu & **so sánh tỷ lệ khách theo Tháng/Quý**, **đăng/quản lý Tin tức**, audit log, tạo tài khoản nhân viên & HLV |
| Nhân viên | Quầy lễ tân & tư vấn: **tạo/xếp lịch lớp 1-1/1-2 hàng tuần**, **chỉnh ngày hoặc xóa (hủy) buổi lớp 1-4**, **tạo tài khoản cho khách (học viên)**, quản lý hồ sơ học viên, xem hồ sơ công khai HLV, tiếp nhận & xử lý yêu cầu **Tư vấn / Mua gói online**, **đăng ký gói tập & thu học phí**, áp voucher, đặt lịch hộ, check-in/điểm danh, **đăng/chỉnh sửa bài viết Tin tức**; đề xuất hoàn tiền (Quản lý duyệt); không xem lương, không xóa giao dịch, không tạo/sửa voucher |
| HLV | Lịch của mình, hồ sơ 360° & **lịch sử dạy của mình**, danh sách học viên lớp mình, điểm danh, ghi chú buổi tập, xem lương của mình, nhờ dạy thay, đọc tin tức |
| Học viên | Chỉ dữ liệu của chính mình: hồ sơ & **lịch sử tập của mình**, xem hồ sơ chuyên môn HLV, gói tập & số buổi còn lại, đặt/hủy lịch (chỉ lớp đúng hình thức gói), lịch sử thanh toán, đăng ký gói trực tuyến, đọc tin tức |

### Tài khoản
- **Học viên không tự đăng ký.** Nhân viên (hoặc Quản lý) tạo tài khoản cho khách khi khách đến đăng ký/tập thử: nhập họ tên, SĐT (định danh chính, duy nhất), email, ngày sinh…; hệ thống sinh mật khẩu tạm / mã kích hoạt, buộc học viên đổi mật khẩu khi đăng nhập lần đầu (gửi qua Zalo/SMS/email).
- **Quản lý** tạo/khóa tài khoản **Nhân viên** và **HLV**; thu hồi phiên đăng nhập ngay khi nhân sự nghỉ việc.

### Ma trận quyền
R xem · W tạo/sửa · A duyệt · own chỉ dữ liệu của mình · — không có quyền.

| Chức năng | Quản lý | Nhân viên | HLV | Học viên |
| --- | --- | --- | --- | --- |
| Lịch lớp, lịch HLV | RW (1-1/1-2 xếp tuần; 1-4 chỉnh ngày/xóa) | RW (1-1/1-2 xếp tuần; 1-4 chỉnh ngày/xóa) | R (own) | R |
| Đặt / hủy / đổi lịch | RW | RW (đặt hộ) | R, điểm danh lớp mình | RW (own) |
| **Tạo tài khoản học viên** | RW | RW | — | — |
| Hồ sơ học viên & **Lịch sử tập** | RW | RW | R (lớp mình) | RW (own) |
| **Hồ sơ HLV (chuyên môn, chứng chỉ, đánh giá)** | RW (đầy đủ + lương) | R (công khai, ẩn lương) | RW (own) | R (hồ sơ giới thiệu HLV, ẩn lương/SĐT riêng) |
| **Lịch sử dạy của HLV** | R (tất cả HLV) | R (lịch lớp chung) | R (own) | — |
| Ghi chú sức khỏe | RW | R | RW (lớp mình) | RW (own) |
| Cấu hình gói & giá | RW | R | — | R |
| Đăng ký gói, thu học phí | RW | RW | — | Thanh toán (own) |
| **Quản lý Voucher (mã tự sinh, khóa/mở)** | RW | — (chỉ áp mã khi đăng ký) | — | — (chỉ nhập mã) |
| **Tin tức & Bài viết Studio** | RWA (đăng, sửa, ghim, ẩn/xóa mềm) | RW (đăng, sửa bài viết) | R (xem tin đã xuất bản) | R (xem tin đã xuất bản) |
| **So sánh tỷ lệ khách Tháng / Quý** | R (đầy đủ biểu đồ & tỷ lệ) | — | — | — |
| **Đánh giá lớp** – gửi đánh giá | — | — | — | W (own, lớp đã tham dự) |
| **Đánh giá lớp** – xem | R (đầy đủ, kể cả tên người đánh giá) | R (đánh giá thấp & tổng hợp để chăm sóc) | R (own, nhận xét ẩn danh) | R (own) |
| **Đánh giá lớp** – ẩn nhận xét không phù hợp | RW (có lý do) | — | — | — |
| Hoàn tiền | RWA | Đề xuất | — | — |
| Điều chỉnh số buổi thủ công | RW (có lý do) | — | — | — |
| Lương, hoa hồng HLV | RWA | — | R (own) | — |
| Báo cáo doanh thu | R | — | — | — |
| Báo cáo vận hành | R | R (trong ngày) | R (own) | — |
| Thông báo, template | RW | R, gửi thủ công | — | Nhận |
| Tài khoản nhân viên/HLV, cấu hình hệ thống | RW | — | — | — |
| Audit log | R | — | — | — |

### Nguyên tắc bảo mật
- Kiểm tra quyền ở **tầng Application/API** (policy-based); quyền "own" luôn lọc theo user đăng nhập.
- Phạm vi dữ liệu theo `branchId`.
- Hành động nhạy cảm (hoàn tiền, hủy giao dịch, sửa số buổi/giá, tạo/khóa voucher, xem lương) bắt buộc có lý do + audit log (ai, khi nào, trước/sau).
- 2FA cho Quản lý (và Nhân viên nếu bật); thu hồi phiên đăng nhập ngay khi nhân sự nghỉ việc.
- Không xóa cứng dữ liệu nghiệp vụ; dùng trạng thái hủy/vô hiệu hóa.

---

## 3. Đặc tả module

### 3.1 Booking & Class Schedule (BK)

**Hình thức lớp theo tỷ lệ HLV : học viên** – thay cho cách chia Private/Semi-private/Group cũ:

| Hình thức | Ý nghĩa | Sức chứa tối đa của lớp |
| --- | --- | --- |
| **1-1** | 1 HLV – 1 học viên | 1 |
| **1-2** | 1 HLV – 2 học viên | 2 |
| **1-4** | 1 HLV – 4 học viên | 4 |
| 1-N (mở rộng) | Quản lý cấu hình thêm khi cần (vd 1-6, 1-8) | N ≤ số Reformer của phòng |

> **Quy tắc then chốt:** mỗi **gói tập gắn với đúng một hình thức**. Học viên đăng ký gói 1-2 **chỉ đặt được lớp 1-2**, gói 1-4 chỉ đặt được lớp 1-4… Học viên có thể sở hữu nhiều gói thuộc nhiều hình thức khác nhau; hệ thống tự chọn gói đúng hình thức của lớp để trừ buổi.

**Chức năng**
| Mã | Mô tả |
| --- | --- |
| BK-01 | Hình thức lớp (1-1, 1-2, 1-4…), bộ môn (Reformer/Mat/Yoga – chỉ để hiển thị), thời lượng, cấp độ, sức chứa |
| BK-02 | Sức chứa lớp = N của hình thức, không vượt số Reformer của phòng; không quản lý từng máy; Quản lý hạ sức chứa theo buổi khi cần |
| BK-03 | Lịch các lớp cố định hiển thị sẵn theo tuần (lớp lẻ hoặc lặp hàng tuần); sửa một buổi hoặc cả chuỗi; hủy lớp; sao chép lịch tuần |
| BK-04 | Lịch HLV: giờ rảnh, ngày nghỉ; cảnh báo trùng giờ HLV/phòng |
| BK-05 | Đặt chỗ (học viên hoặc nhân viên đặt hộ): kiểm tra **có gói đúng hình thức lớp**, còn số buổi, còn hạn, không trùng giờ; **học viên tự đặt phải đăng ký trước tối thiểu 3 ngày (72 giờ trước giờ học)** |
| BK-06 | **Đăng ký tập tự kiểm tra gói (trừ gói 1-4):** Với các gói không phải `1-4` (`1-1`, `1-2`), hệ thống tự kiểm tra gói đang có của học viên và cho chọn lớp/khung giờ & HLV phù hợp. **Nếu HLV đã có lớp hoặc đã có lớp trùng trong thời gian đó thì không thể đăng ký** |
| BK-07 | *(Đã gỡ bỏ theo v1.5)* Không sử dụng danh sách chờ (Waitlist); lớp đạt sĩ số tối đa chuyển trạng thái **Đầy (Full)** và khóa nhận thêm |
| BK-08 | Hủy/đổi lịch theo chính sách; hoàn/trừ buổi tự động. **Buổi tập đã hoàn thành / đã diễn ra không thể đổi hay hủy bất kỳ thông tin nào** |
| BK-09 | Check-in/điểm danh (QR): Attended / No-show / Late cancel |
| BK-10 | Thay HLV, hủy lớp: thông báo, gợi ý đổi lớp, hoàn buổi tự động |
| **BK-11** | **Đánh giá lớp sau buổi học** (chi tiết mục 3.8): học viên đã tham dự chấm sao cho lớp & HLV, kèm nhận xét tùy chọn |

**Quy tắc**
- Không overbooking: giữ chỗ là thao tác **nguyên tử** (nhiều người đặt cùng lúc lớp 1-4 chỉ nhận tối đa 4 người, lớp đủ sĩ số sẽ khóa nhận thêm).
- **Mỗi lượt đặt tiêu hao 1 buổi tập** của gói đúng hình thức.
- **Gói 1-2 và 1-4 (Hạn 1 tháng & Số buổi = Chọn lớp):**
  - Học viên mua gói `1-2` hoặc `1-4` theo số buổi cấu hình trong gói; mỗi gói có thời hạn tiêu chuẩn **1 tháng (30 ngày)**.
  - Nếu hết hạn 1 tháng mà học viên không kích hoạt bảo lưu theo quyền lợi, toàn bộ số buổi còn dư sẽ tự động hết hạn và bị thu hồi về `0` (ghi nhận dòng Hết hạn trên Sổ buổi tập).
  - Số buổi trong gói dùng để **chọn/đăng ký trực tiếp từng lớp** thuộc hình thức tương ứng (`1-2` chọn lớp `1-2`, `1-4` chọn lớp `1-4`) trên lịch lớp mở sẵn; mặc định đóng đăng ký trực tuyến trước giờ học **2 giờ** để học viên dễ dàng đăng ký ngay trong tuần.
  - Trên màn hình Trang chủ và Lịch lớp của Học viên luôn hiển thị rõ **Lịch của bản thân đã đăng ký** và danh sách **Các lớp có thể chọn đăng ký** (mặc định tự lọc theo gói đang có).
- **Lịch lớp 1-1:** Do Quản lý hoặc Nhân viên xếp từng buổi theo tuần (hoặc học viên đặt khung giờ không trùng lịch HLV / phòng đối với gói `1-1`).
- **Thông báo tới ngày tập kèm Phòng tập:** khi tới ngày tập (buổi sáng ngày có lịch và trước giờ học), hệ thống tự động gửi thông báo nhắc lịch ghi rõ **Giờ học, Tên lớp, Hình thức (1-1/1-2/1-4), Giảng viên và Phòng tập**; đồng thời hiển thị thẻ nhắc nổi bật ngay trên trang chủ/lịch tập của học viên.
- Hạn hủy mặc định: ≥ 6 giờ trước giờ học hoàn lại 1 buổi, muộn hơn bị trừ buổi; lớp 1-1 mặc định 12–24 giờ (cấu hình theo hình thức).
- Số học viên tối thiểu: tới mốc kiểm tra (vd 2 giờ trước) mà thiếu thì cảnh báo Quản lý (mặc định không tự hủy, có tùy chọn). Lớp 1-1 mặc định tối thiểu = 1.
- Gói Unlimited giới hạn hợp lý (vd tối đa 2 lớp/ngày).
- Mỗi học viên chỉ một booking hiệu lực/buổi; không đặt hai lớp trùng giờ.
- Biên: gói hết hạn khi đã có booking tương lai; đổi giờ/HLV lớp đã có người đặt; waitlist nhưng hết buổi; **học viên không có gói đúng hình thức → hiển thị lý do và gợi ý đăng ký gói tương ứng**; đặt hộ cho khách chưa có tài khoản → nhân viên tạo tài khoản trước.

#### 3.1.1 Quản lý lớp (Quản lý & Nhân viên tạo/xếp lịch; HLV xem lớp mình)
- **Quy tắc hình thức 1-1 / 1-2:** Không tạo lịch lặp cố định sẵn từ đầu. **Quản lý hoặc Nhân viên** tạo và xếp từng buổi học hàng tuần theo nhu cầu học viên (khóa lặp `Weekly`, chỉ tạo từng buổi cụ thể và gắn/xếp học viên).
- **Quy tắc hình thức 1-4:** Lớp nhóm **1-4** cố định sẵn 1 khung giờ chuẩn và mặc định mở lịch cố định **suốt 1 tháng (4 tuần, mở đăng ký trước 30 ngày)**; khi điều chỉnh buổi đã tạo chỉ **Quản lý hoặc Nhân viên** được phép thực hiện và **chỉ được chọn chỉnh Ngày học hoặc Xóa (Hủy) buổi học**, không thay đổi khung giờ cố định hay sức chứa.
Mỗi lần tạo lớp sinh một hoặc nhiều **buổi học (session)**; học viên đăng ký theo từng buổi.

**Trường dữ liệu khi tạo lớp**
| Nhóm | Trường | Bắt buộc | Ghi chú |
| --- | --- | --- | --- |
| Chung | Tên lớp (Việt/Anh) | Có | ≤ 100 ký tự |
| | **Hình thức lớp (1-1, 1-2, 1-4…)** | Có | Quyết định sức chứa tối đa và **gói nào được đặt lớp này** |
| | Bộ môn, Cấp độ | Không | Reformer/Mat/Yoga; Beginner/Intermediate/Advanced/All levels |
| | Mô tả, ảnh bìa, thẻ | Không | Hiển thị cho học viên |
| Thời gian | Ngày bắt đầu | Có | Không ở quá khứ |
| | Giờ bắt đầu + thời lượng | Có | Giờ kết thúc tự tính |
| | Kiểu lặp | Có | Một lần / hằng tuần theo thứ; kết thúc theo ngày hoặc số buổi; loại trừ ngày lễ |
| Giảng viên | Chính | Có | Chỉ liệt kê HLV rảnh, đúng chuyên môn |
| | Phụ/trợ giảng | Không | |
| Địa điểm | Chi nhánh, phòng | Có | Phòng quyết định số Reformer tối đa |
| Sức chứa | Tối đa | Có | = N của hình thức, không vượt số Reformer của phòng |
| | Tối thiểu để mở lớp | Không | ≤ tối đa |
| | Chỗ giữ cho nhân viên/vãng lai | Không | Học viên không thấy |
| Đăng ký | Thời điểm mở / đóng | Có | Mặc định mở trước 14 ngày, **đóng đăng ký online trước 3 ngày (72 giờ)** đối với học viên tự đặt |
| | Hạn hủy miễn phí | Có | Theo hình thức lớp, ghi đè được |
| Hiển thị | Trạng thái | Có | Nháp / Công khai / Ẩn |
| | Hiện số chỗ còn lại | Không | Bật/tắt |
| | Ghi chú học viên / nội bộ | Không | |

**Luồng Quản lý:** tạo mới hoặc nhân bản → nhập thông tin (kiểm tra tức thời) → gán HLV rảnh → đặt sức chứa/đăng ký/hạn hủy → xem trước giao diện học viên → lưu nháp hoặc xuất bản (lớp lặp: xem danh sách buổi trước khi xác nhận) → audit log + thông báo HLV (HLV xác nhận/từ chối trong 24 giờ).

**Vòng đời buổi học:** Nháp → Đã xuất bản (chưa mở) → Đang mở đăng ký → Đầy → Đã đóng đăng ký → Đang diễn ra → Hoàn thành. Từ trạng thái 2–5 có thể sang **Đã hủy**; **lớp đã diễn ra hoặc đã hoàn thành bị khóa tuyệt đối (không sửa, không đổi giảng viên, không hủy lớp hay hủy chỗ)**.

**Hiển thị cho học viên:** thời gian, lớp, **nhãn hình thức (1-1/1-2/1-4)**, HLV, phòng, chỗ trống, hạn hủy, giờ mở/đóng đăng ký, nút hành động (Đã đặt · Lớp đã đầy · Chưa mở · Đã đóng · Lớp đã hủy · Đã diễn ra · **Cần đăng ký gói 1-N**); xem theo ngày/tuần/danh sách; lọc theo ngày, hình thức, HLV, khung giờ, cấp độ.

**Quy tắc kiểm tra**
| Mã | Quy tắc |
| --- | --- |
| CL-01 | Không tạo lớp ở quá khứ; Quản lý ghi bù có lý do |
| CL-02 | HLV không trùng giờ; khoảng nghỉ giữa hai lớp mặc định 10 phút; vi phạm thì chặn lưu |
| CL-03 | Phòng không có hai lớp cùng lúc |
| CL-04 | Sức chứa tối đa = N của hình thức và ≤ số Reformer của phòng; tối thiểu ≤ tối đa |
| CL-05 | Mở < đóng ≤ giờ bắt đầu; **mặc định đóng đăng ký tự động cho học viên trước 3 ngày (72 giờ trước giờ học)** |
| CL-06 | Không giảm sức chứa dưới số người đã đăng ký |
| CL-07 | Đổi giờ/HLV/phòng khi đã có người đặt: hiện số người bị ảnh hưởng, bắt buộc lý do, tự thông báo; đổi giờ thì học viên hủy miễn phí bất kể hạn |
| CL-08 | Sửa lớp lặp: "chỉ buổi này / buổi này và sau / cả chuỗi"; buổi đã diễn ra không đổi |
| CL-09 | Lớp vào ngày lễ cần xác nhận; gợi ý bỏ qua ngày lễ khi tạo chuỗi |
| CL-10 | Hủy lớp: bắt buộc lý do; tự hủy đăng ký, hoàn buổi, thông báo học viên + HLV, gợi ý lớp thay thế |
| CL-11 | Thiếu học viên tối thiểu: cảnh báo Quản lý; mặc định không tự hủy |
| CL-12 | Chỉ xóa được lớp nháp chưa có đăng ký; còn lại chỉ hủy |
| CL-13 | Thời gian đăng ký chỉ áp cho học viên tự đặt; Quản lý/nhân viên đặt hộ sau khi đóng, có log |
| CL-14 | Mọi thay đổi lớp ghi audit log (người, thời điểm, trước/sau) |
| **CL-15** | **Học viên chỉ đặt được lớp có hình thức trùng với hình thức của một gói còn hạn và còn buổi** (gói 1-2 không đặt lớp 1-1 hay 1-4) |

**Màn hình web:** lịch tuần/ngày (theo phòng/HLV, tô màu trạng thái cập nhật trực tiếp, nhãn hình thức), danh sách lớp (tìm, lọc), form tạo/sửa có preview (khóa khi buổi tập đã hoàn thành), chi tiết lớp (đã đăng ký, điểm danh, hủy lớp/đổi HLV khi chưa diễn ra). Kéo thả đổi giờ: giai đoạn 2.

**Nghiệm thu mẫu**
- Lớp lặp thứ 2-4-6 trong 4 tuần sinh đúng 12 buổi, bỏ ngày lễ đã chọn.
- Gán HLV đã có lớp cùng khung giờ → chặn và nêu lớp bị trùng.
- 9 người đặt đồng thời lớp 8 chỗ → 8 thành công, 1 vào waitlist; lớp 1-4 đặt đồng thời 6 người → đúng 4 thành công.
- **Học viên chỉ có gói 1-2 mở lớp 1-4 → nút đặt bị khóa, hiện "Cần đăng ký gói 1-4"; server cũng từ chối nếu gọi trực tiếp.**
- Trước giờ mở nút đặt bị khóa và hiện giờ mở; sau giờ đóng hiện "Đã đóng đăng ký".
- Hủy lớp có 6 người → 6 người được hoàn buổi và thông báo, HLV được thông báo, audit log ghi lý do.

### 3.2 CRM – Quản lý học viên (CR)

| Mã | Mô tả |
| --- | --- |
| CR-01 | Hồ sơ: họ tên, SĐT (10 số, định danh chính), email, **ngày tháng năm sinh (bắt buộc khi đăng ký)**, giới tính (tùy chọn), liên hệ khẩn cấp (người dùng hoặc nhân viên bổ sung) |
| **CR-01a** | **Tạo & đăng ký tài khoản**: Quản lý tạo tài khoản Nhân viên/HLV; Nhân viên/Quản lý tạo tài khoản khách hoặc khách tự đăng ký với SĐT 10 số/Email, ngày sinh bắt buộc và mật khẩu đạt chuẩn bảo mật |
| CR-02 | Sức khỏe & cam kết: chấn thương, thai kỳ, bệnh nền, mục tiêu; giấy miễn trừ ký điện tử, lưu theo phiên bản và thời điểm |
| CR-03 | **Tư vấn gói Online & Nguồn khách**: Lưu yêu cầu tư vấn (họ tên + Email/SĐT chưa tồn tại trong CSDL) vào bảng riêng, thông báo lên màn hình Nhân viên/Quản lý và xóa khi hoàn tất tư vấn hoặc khách không nghe máy |
| CR-04 | Lịch sử tập: đặt, tham dự, no-show, hủy; HLV thường tập; tần suất/tuần |
| CR-05 | Lịch sử đăng ký gói: gói, thanh toán, voucher đã dùng, hoàn tiền, **số lượng gói để xác định khách tập lâu dài (≥ 2 gói)** |
| CR-06 | Ghi chú và tag (VIP, mang thai, chấn thương…); có người tạo/thời gian; tách ghi chú nội bộ và cho HLV |
| CR-07 | Phân khúc/tìm kiếm: active, sắp hết hạn, ngủ đông > 30 ngày, nguồn, độ tuổi, HLV yêu thích |
| CR-08 | Phát hiện/gộp hồ sơ trùng; import/export Excel |
| CR-09 | Ghi nhận đồng ý marketing; xử lý yêu cầu xem/sửa/xóa dữ liệu cá nhân |

**Vòng đời học viên:** Active → Expiring → Expired / Frozen → Inactive (quay lại Active khi gia hạn/đăng ký gói mới; gắn nhãn **Khách tập lâu dài** khi sở hữu ≥ 2 gói).

**Lưu ý:** dữ liệu sức khỏe là dữ liệu nhạy cảm — mã hóa, giới hạn người xem (Quản lý, HLV của lớp, chính học viên; nhân viên chỉ thấy cờ cảnh báo), có điều khoản đồng ý (NĐ 13/2023/NĐ-CP; Luật Bảo vệ dữ liệu cá nhân hiệu lực 01/01/2026 — cần pháp chế xác nhận).

### 3.3 Membership & Package – Gói tập & Số buổi (MP)

> **Thuật ngữ:** dùng **"buổi tập"** (số buổi mua theo gói, số buổi còn lại), **không dùng "credit"**. Sổ cái credit cũ đổi tên thành **Sổ buổi tập**.

| Mã | Mô tả |
| --- | --- |
| MP-01 | Danh mục gói: mỗi gói có **hình thức (1-1, 1-2, 1-4…)**, **số buổi** (vd 5/10/20), thời hạn (ngày), giá, giới hạn số lớp/ngày, có bán online hay không. Ví dụ: "Gói 1-1 – 10 buổi", "Gói 1-2 – 20 buổi", "Gói 1-4 – 10 buổi", gói tháng, unlimited, buổi tập thử. Giá khác nhau theo hình thức |
| MP-02 | Gán gói: đăng ký (nhân viên thực hiện hoặc học viên tự đăng ký trực tuyến), tặng, chuyển đổi, gán thủ công (Quản lý, có lý do) |
| MP-03 | Kích hoạt: ngay khi đăng ký / từ buổi tập đầu tiên / theo ngày chỉ định |
| MP-04 | Tự động trừ buổi: giữ 1 buổi khi đặt chỗ, trừ hẳn khi điểm danh/lớp bắt đầu, trả lại khi hủy hợp lệ — **chỉ trừ vào gói đúng hình thức của lớp** |
| MP-05 | Bảo lưu: giới hạn số lần/ngày, có thể thu phí; hạn gói tự kéo dài tương ứng; booking trong thời gian bảo lưu bị hủy và thông báo |
| MP-06 | Gia hạn: đăng ký gói mới khi gói cũ còn hạn thì nối tiếp; ưu đãi gia hạn bằng voucher; tự động gia hạn gói tháng (nếu cổng thanh toán hỗ trợ token thẻ) |
| MP-07 | Nâng cấp (trả chênh lệch; **chuyển hình thức gói chỉ qua Quản lý duyệt**), chuyển nhượng gói (theo chính sách) |
| MP-08 | Buổi tập thử: miễn phí hoặc giá ưu đãi, mỗi số điện thoại chỉ một lần, theo dõi tỷ lệ chuyển đổi sang gói chính |
| MP-09 | Hết hạn: số buổi còn dư khi hết hạn được ghi nhận riêng; cảnh báo trước 14/7/3 ngày |

**Quy tắc cốt lõi**
- Số buổi quản lý bằng **sổ buổi tập bất biến (ledger)**: +đăng ký, −sử dụng, +hoàn, −hết hạn, ±điều chỉnh; số dư = tổng các dòng; không sửa trực tiếp số dư.
- **Gói nào dùng cho hình thức đó:** nhiều gói cùng hình thức → trừ gói **sắp hết hạn trước** (FIFO theo hạn); gói khác hình thức không bị đụng tới.
- Mỗi lượt đặt = 1 buổi (đồng nhất cho mọi hình thức lớp).
- Điều chỉnh thủ công chỉ Quản lý, bắt buộc lý do, người thực hiện, hiển thị trong lịch sử gói.

### 3.4 Payment & Registration – Đăng ký gói & Thu học phí (PS)

> Hệ thống vận hành theo mô hình **đăng ký học / đăng ký gói tập** (chọn đúng 1 gói cho học viên và thu học phí), **không có giỏ hàng** hay bán lẻ hàng hóa.

| Mã | Mô tả |
| --- | --- |
| PS-01 | Phiếu đăng ký gói tập cho học viên (gắn với 1 gói cụ thể có hình thức 1-N), thuế VAT cấu hình được |
| PS-02 | Phương thức thu học phí: tiền mặt, chuyển khoản (VietQR), thẻ/POS, ví (MoMo, ZaloPay, VNPay), thanh toán online trên Web; một phiếu có thể tách nhiều lần/phương thức |
| PS-03 | *(Đã tinh giản theo v1.5)* Bỏ sổ công nợ học phí; theo dõi thanh toán đủ hoặc thanh toán theo đợt ngay trên phiếu đăng ký |
| PS-04 | Hoàn tiền gói tập (toàn phần hoặc một phần), tự thu hồi số buổi tương ứng; **Nhân viên đề xuất → Quản lý duyệt**; bắt buộc lý do |
| **PS-05** | **Voucher** (xem 3.4.1): nhân viên/học viên nhập mã khi đăng ký để được giảm học phí |
| PS-06 | Phụ phí dịch vụ (phí bảo lưu, phí chuyển nhượng gói nếu có) |
| PS-07 | Đối soát: so khớp cổng thanh toán/sao kê với phiếu đăng ký; phát hiện giao dịch treo, lệch; chốt ca cuối ngày (**Nhân viên chốt ca, Quản lý đối soát & xem lại**) |
| PS-08 | Phiếu thu nội bộ; hóa đơn điện tử theo yêu cầu (NĐ 123/2020/NĐ-CP; MISA/Viettel/VNPT) |

**Quy tắc**
- Giao dịch không xóa; chỉ void hoặc hoàn tiền có dấu vết.
- Webhook cổng thanh toán **idempotent**; đơn chờ thanh toán online tự hết hạn ~15 phút.
- Phân biệt **doanh thu thu về** (tiền thực nhận) và **doanh thu ghi nhận** (theo buổi đã dùng/hết hạn).

#### 3.4.1 Quản lý Voucher (VC) – trang riêng của Quản lý

Trang **Voucher** (chỉ Quản lý truy cập) để tạo và quản lý mã giảm giá học phí.

**Hai loại voucher**
| Loại | Cách dùng | Thời hạn |
| --- | --- | --- |
| **Dùng 1 lần** (Single-use) | Mỗi mã chỉ dùng được **một lần duy nhất** trong toàn hệ thống; dùng xong mã chuyển "Đã dùng". Có thể **tạo hàng loạt** nhiều mã 1 lần (vd 50 mã) để phát cho khách | Có hạn dùng (tùy chọn) |
| **Dùng nhiều lần** (Multi-use) | Một mã nhiều học viên cùng dùng, mỗi học viên tối đa N lần (mặc định 1) | **Bắt buộc có thời hạn** (từ ngày – đến ngày); tùy chọn giới hạn tổng số lượt |

**Trường dữ liệu voucher**
| Trường | Bắt buộc | Ghi chú |
| --- | --- | --- |
| Mã voucher (`Code`) / Tiền tố (`Prefix`) | **Không (Tự sinh nếu để trống)** | Quản lý có thể tự nhập mã/tiền tố mong muốn; nếu **không điền phần tên/mã voucher**, hệ thống **tự động sinh mã duy nhất** (8–12 ký tự chữ hoa & số không gây nhầm lẫn `O/0/I/1`, ví dụ `SORA-8K4P2M`). |
| Tên chương trình (`CampaignName`) | Không (Tự đặt nếu để trống) | Nếu để trống khi phát hành, tự động tạo tên mô tả từ mức giảm và thời hạn áp dụng. |
| Loại (1 lần / nhiều lần) | Có | |
| Số lượng mã phát hành (lô 1 lần) | Có (1–200) | Hỗ trợ sinh 1 mã hoặc cả lô hàng loạt dưới cùng 1 chương trình và **xuất file Excel (.xlsx)**. |
| Hình thức giảm | Có | Giảm % (kèm mức giảm tối đa) hoặc giảm số tiền cố định |
| Thời hạn (từ – đến) | Có với nhiều lần | Ngoài thời hạn → mã không hợp lệ |
| Tổng số lượt tối đa | Không | Chỉ cho loại nhiều lần; để trống = không giới hạn trong thời hạn |
| Số lần tối đa / học viên | Không | Mặc định 1 |
| Áp dụng cho gói / hình thức | Không | Mặc định mọi gói; có thể giới hạn theo gói hoặc hình thức 1-N |
| Chỉ cho học viên mới | Không | Dùng cho ưu đãi tập thử/đăng ký lần đầu |
| Trạng thái & Cấp phát | Có | Đang hoạt động / Tạm khóa / Hết hạn / Đã dùng (`UsedCount >= 1`); theo dõi thêm cờ đã lấy phát cho khách (`IsDispensed`) để khi ấn **Lấy mã** không cấp trùng mã |
| Mô tả nội bộ | Không | |

**Chức năng**
| Mã | Mô tả |
| --- | --- |
| VC-01 | Bảng chương trình voucher: **ẩn danh sách mã chi tiết trên giao diện**, chỉ hiển thị tổng quan chương trình, **số mã đã sử dụng**, **số mã chưa sử dụng** và **số mã khả dụng còn lại**. Tìm kiếm theo tên chương trình, lọc theo loại/trạng thái. |
| VC-02 | Tạo voucher đơn lẻ hoặc **lô nhiều mã 1 lần**: nếu bỏ trống phần tên/mã voucher thì hệ thống tự sinh mã duy nhất; hỗ trợ **xuất file Excel (`.xlsx`)** danh sách mã vừa tạo. |
| VC-03 | **Lấy mã chưa sử dụng theo giới hạn khả dụng:** Nút **Lấy mã** kèm ô chọn số lượng (giới hạn `1 .. số mã khả dụng còn lại`), trả ra đúng số mã chưa sử dụng kèm nút sao chép & **xuất file Excel (`.xlsx`)**. |
| VC-04 | **Xuất Excel (`.xlsx`):** Xuất file Excel cho từng chương trình, lô mã vừa lấy hoặc toàn bộ voucher; bắt buộc có **cột Trạng thái sử dụng (`Đã sử dụng` / `Chưa sử dụng`)**, tình trạng cấp phát, hạn dùng, học viên & thời điểm sử dụng. |
| VC-05 | Sửa (tên, thời hạn, mức giảm, áp dụng), **khóa/mở khóa** chương trình/voucher; không xóa cứng (giữ lịch sử). Khi đăng ký gói, chỉ gợi ý công khai các mã nhiều lần; mã dùng 1 lần giữ bí mật để nhập theo mã được cấp. |

**Quy tắc kiểm tra khi áp voucher**
- Mã tồn tại, đang hoạt động, còn trong thời hạn.
- Loại 1 lần: chưa từng dùng. Loại nhiều lần: chưa vượt tổng lượt và số lần tối đa của học viên.
- Đúng gói/hình thức áp dụng; thỏa điều kiện học viên mới (nếu có).
- Chỉ **một voucher cho mỗi phiếu đăng ký**; giảm tối đa bằng học phí (không âm).
- Dùng voucher là thao tác **nguyên tử + idempotent**: hai người cùng nhập một mã 1 lần → chỉ một người thành công; bấm đúp không trừ lượt hai lần.
- Phiếu đăng ký bị hoàn tiền/void: voucher loại 1 lần không tự hoàn lại (Quản lý có thể mở lại có lý do); loại nhiều lần được hoàn 1 lượt.
- Tạo/sửa/khóa voucher ghi **audit log** (người, lý do, trước/sau). Nhân viên chỉ nhập mã, **không** tạo/sửa voucher.

### 3.5 Instructor Management (IM)

| Mã | Mô tả |
| --- | --- |
| IM-01 | **Hồ sơ 360° của HLV (`/instructors/{id}`)**: ảnh đại diện, tiểu sử, chứng chỉ (BASI, Polestar, Balanced Body…), chuyên môn, hình thức lớp được dạy (`1-1/1-2/1-4`), điểm đánh giá trung bình & nhận xét tiêu biểu; **Quản lý** xem thêm hợp đồng & mức lương, **Nhân viên & Học viên** xem hồ sơ giới thiệu chuyên môn (ẩn lương & thông tin nội bộ) |
| IM-02 | Lịch làm việc: ca cố định, giờ rảnh, ngày nghỉ; xin nghỉ/duyệt nghỉ |
| IM-03 | Chấm công tự động theo lớp đã dạy (HLV check-in, Quản lý xác nhận); bổ sung ca trực/họp |
| IM-04 | Thay HLV: HLV nhờ đồng nghiệp → người nhận xác nhận → Quản lý duyệt; tính cho người dạy thực tế |
| IM-05 | **Lịch sử dạy & Thống kê**: tra cứu toàn bộ các buổi đã đứng lớp/trợ giảng (lọc theo thời gian, hình thức lớp, sĩ số thực tế Có mặt/Vắng mặt, phân trang `PageSize`), tổng giờ dạy, tỷ lệ lấp đầy, **điểm đánh giá trung bình từ học viên (mục 3.8)** |
| IM-06 | Lương/hoa hồng: theo buổi (khác nhau theo **hình thức lớp 1-1/1-2/1-4**), theo số học viên (bậc thang), lớp 1-1 theo % hoặc cố định, thưởng/phạt; chốt kỳ tháng; xuất phiếu lương |

**Quy tắc:** chốt kỳ lương thì khóa dữ liệu, chỉ sửa qua dòng điều chỉnh có lý do; **lương chỉ Quản lý và chính HLV xem**; mặc định lớp hủy trước 24 giờ không trả công; HLV phụ tính công theo mức trợ giảng.

### 3.6 Notifications (NT)

| Sự kiện | Kênh | Thời điểm |
| --- | --- | --- |
| **Tạo tài khoản học viên (gửi mật khẩu tạm/mã kích hoạt)** | Zalo/SMS, email | Tức thời |
| **Thông báo tới ngày tập (kèm giờ tập & Phòng tập)** | Push, Zalo/SMS, hiển thị thẻ trên Web | Sáng ngày tập (07:30) và 2 giờ trước giờ học — nội dung bắt buộc có **Phòng tập** |
| Xác nhận đặt/hủy/đổi lịch (kèm Phòng tập) | Push, email | Tức thời |
| Lớp bị hủy, đổi giờ, đổi HLV | Push + Zalo/SMS | Tức thời |
| Có chỗ từ waitlist | Push | Tức thời, hết hiệu lực sau N phút |
| Gói sắp hết (còn ≤ 2 buổi hoặc ≤ 7 ngày) | Push, Zalo | Theo quy tắc |
| Hết hạn, nhắc gia hạn | Push, Zalo, email | 14/7/3 ngày trước và ngày hết hạn |
| Thanh toán thành công, biên lai | Email, push | Tức thời |
| **Mời đánh giá lớp** sau khi điểm danh "có mặt" (nhắc lại 1 lần nếu chưa đánh giá) | Push, Zalo | 1–2 giờ sau khi lớp kết thúc; nhắc lại sau 24 giờ; hết hạn đánh giá sau 7 ngày |
| **Đánh giá thấp (≤ 2 sao) mới** | In-app, push (nội bộ) | Tức thời, gửi Quản lý (và Nhân viên chăm sóc) |
| Sinh nhật, chăm sóc, win-back (vắng > 21 ngày), phát voucher | Zalo, email | Theo chiến dịch |
| Nội bộ: HLV được phân lớp, yêu cầu thay, lớp thiếu người, yêu cầu hoàn tiền | Push, in-app, email | Tức thời |

**Yêu cầu chung:** template có biến và đa ngôn ngữ; học viên bật/tắt từng loại; giờ yên tĩnh 22:00–07:00 (trừ khẩn); log gửi, tự thử lại, chống gửi trùng; theo dõi chi phí SMS/Zalo; trung tâm thông báo trong app.

### 3.7 Dashboard & Reports (DR)

| Chỉ số | Định nghĩa |
| --- | --- |
| Doanh thu thu về | Thanh toán thành công trừ hoàn tiền trong kỳ |
| Doanh thu ghi nhận | Giá trị buổi đã dùng + buổi hết hạn trong kỳ |
| Học viên mới | Học viên đăng ký gói lần đầu (khác lead) |
| Tỷ lệ lấp đầy lớp | Học viên tham dự ÷ tổng sức chứa × 100% (xem được theo hình thức 1-1/1-2/1-4) |
| Buổi đã bán / đã dùng / còn tồn | Số buổi bán ra, tiêu thụ, số dư chưa dùng (theo từng hình thức gói) |
| Tỷ lệ quay lại | % học viên đăng ký lại trong 30 ngày sau khi gói hết hạn |
| Tỷ lệ no-show, hủy muộn | Số lượt ÷ tổng lượt đặt |
| **Khách tập lâu dài** | Số hội viên sở hữu **≥ 2 gói tập** (gắn bó lâu dài với studio) |
| **Gói tập đang hoạt động** | Số gói tập còn buổi, không bị bảo lưu và còn trong thời hạn sử dụng |
| **So sánh tỷ lệ khách Tháng & Quý (MoM / QoQ)** | Đối chiếu giữa các **Tháng** và các **Quý**: số học viên đăng ký mới, tổng học viên đang tập (Active), tỷ lệ gia hạn/quay lại (Retention %) và tỷ lệ rời bỏ/ngủ đông (%), kèm chỉ báo tăng/giảm (`+X%` / `-Y%`) so với kỳ liền trước |
| Hiệu suất HLV | Số lớp, học viên, lấp đầy, **điểm đánh giá**, doanh thu lớp 1-1 |
| **Điểm đánh giá lớp** | Điểm trung bình, số lượt đánh giá, tỷ lệ học viên có đánh giá, phân bố 1–5 sao; theo lớp/HLV/hình thức/khung giờ |

**Dashboard theo vai trò:** Quản lý (doanh thu, **khách tập lâu dài ≥ 2 gói**, vận hành hôm nay, lớp ít người, cảnh báo, **điểm đánh giá studio & đánh giá thấp cần xử lý**), Nhân viên (lịch hôm nay, học viên sắp hết hạn/hết buổi, **khách tập lâu dài ≥ 2 gói**, việc sắp xếp lớp & chốt ca, **yêu cầu tư vấn/mua gói online**, **đánh giá thấp cần gọi chăm sóc**), HLV (lớp của tôi, học viên có ghi chú sức khỏe, thu nhập tạm tính, **điểm đánh giá của tôi & nhận xét mới**), Học viên (số buổi còn lại theo gói, lịch sắp tới, gợi ý gia hạn, **lớp đã học đang chờ đánh giá**).

### 3.8 Đánh giá lớp học (RT – Rating)

**Mục đích:** thu phản hồi của học viên sau mỗi buổi để cải thiện chất lượng lớp, theo dõi hiệu suất HLV và chăm sóc kịp thời khi học viên chưa hài lòng.

**Luồng nghiệp vụ**
1. HLV/nhân viên điểm danh học viên **"Có mặt"** → buổi chuyển Hoàn thành.
2. Sau khi lớp kết thúc, hệ thống gửi **lời mời đánh giá** (push/Zalo) và hiện mục **"Chờ đánh giá"** trên dashboard học viên.
3. Học viên mở lớp cần đánh giá → chấm **sao cho lớp** và **sao cho HLV** (1–5), chọn nhanh vài thẻ lý do (vd *Dễ hiểu, Đúng trình độ, Phòng sạch, Lớp quá đông…*), nhận xét tùy chọn (≤ 500 ký tự), chọn **ẩn danh với HLV** (mặc định bật) → gửi.
4. Đánh giá được ghi nhận ngay; điểm trung bình của lớp/HLV cập nhật trên dashboard.
5. Nếu **≤ 2 sao** → tạo cảnh báo cho Quản lý (và Nhân viên chăm sóc): xem nội dung, liên hệ học viên, ghi chú xử lý, đánh dấu **Đã xử lý**.
6. Quản lý có thể **ẩn nhận xét không phù hợp** (kèm lý do, ghi audit); điểm sao vẫn được tính.

| Mã | Mô tả |
| --- | --- |
| RT-01 | Chỉ học viên **đã được điểm danh "Có mặt"** mới đánh giá được buổi đó; mỗi lượt tham dự **một đánh giá** |
| RT-02 | Cửa sổ đánh giá: từ lúc lớp kết thúc đến **7 ngày**; sửa được trong **24 giờ** sau khi gửi; không xóa (chỉ Quản lý ẩn nhận xét) |
| RT-03 | Nội dung: sao lớp (1–5, bắt buộc), sao HLV (1–5, bắt buộc), thẻ lý do (tùy chọn), nhận xét (tùy chọn), ẩn danh với HLV (mặc định bật) |
| RT-04 | Tổng hợp điểm trung bình theo lớp, HLV, hình thức 1-1/1-2/1-4, khung giờ, tháng; chỉ hiển thị điểm trung bình HLV khi có tối thiểu 3 đánh giá |
| RT-05 | Đánh giá thấp (≤ 2 sao) sinh cảnh báo xử lý: trạng thái *Mới → Đang xử lý → Đã xử lý*, có ghi chú người xử lý |
| RT-06 | Quản lý ẩn nhận xét vi phạm (lăng mạ, thông tin cá nhân…) có lý do + audit log |
| RT-07 | Điểm đánh giá hiển thị trong bảng thống kê/lương HLV (IM-05) nhưng **không tự động ảnh hưởng lương**; thưởng theo đánh giá là quyết định thủ công của Quản lý |

**Quy tắc bảo mật & quyền riêng tư**
- HLV chỉ xem đánh giá của **chính mình**; nhận xét **ẩn danh** (không lộ tên) nếu học viên chọn ẩn danh. Quản lý xem đầy đủ. Nhân viên xem tổng hợp và đánh giá thấp để chăm sóc. Học viên chỉ xem đánh giá của chính mình.
- Chống đánh giá trùng/giả: ràng buộc duy nhất `(bookingId)`; kiểm tra quyền ở tầng Application; sanitize nội dung nhận xét; thao tác gửi **idempotent**.

**Biên cần xử lý:** lớp bị hủy → không có đánh giá; buổi `No-show` → không được đánh giá; HLV dạy thay → đánh giá tính cho **HLV thực tế**; học viên hết hạn đánh giá chỉ thấy trạng thái "Đã hết hạn đánh giá".

**Nghiệm thu mẫu**
- Học viên No-show mở lớp → không thấy nút đánh giá, server từ chối nếu gọi trực tiếp.
- Học viên có mặt gửi 5 sao → điểm TB lớp/HLV cập nhật; gửi lần 2 cho cùng buổi bị từ chối (chỉ sửa trong 24 giờ).
- Gửi 1–2 sao → Quản lý & Nhân viên thấy cảnh báo; HLV xem nhận xét ẩn danh, không lộ tên.
- Quá 7 ngày → không đánh giá được.

**Yêu cầu:** lọc theo thời gian, HLV, hình thức lớp, gói, nguồn khách; xuất Excel/PDF; gửi báo cáo định kỳ qua email; báo cáo nặng chạy trên dữ liệu tổng hợp riêng.

### 3.9 Tin tức & Kiến thức Studio (NW – News & Announcements)

**Mục đích:** kênh truyền thông chính thức ngay trên Web giúp Studio đăng thông báo lịch nghỉ lễ, sự kiện workshop, ưu đãi mới và bài viết hướng dẫn tập luyện Pilates & Yoga đúng kỹ thuật cho học viên.

| Mã | Mô tả |
| --- | --- |
| NW-01 | Danh mục bài viết: *Thông báo Studio*, *Kiến thức Pilates & Cột sống*, *Ưu đãi & Sự kiện*, *Câu chuyện Học viên* |
| NW-02 | **Quản lý** và **Nhân viên** có quyền tạo mới, chỉnh sửa bài viết (tiêu đề, tóm tắt, nội dung, danh mục, ảnh bìa minh họa, tác giả, trạng thái *Nháp / Xuất bản*); **Quản lý** có thêm quyền ghim tin nổi bật lên đầu và ẩn/xóa mềm bài viết (có ghi Audit Log) |
| NW-03 | **Học viên** và **HLV** xem danh sách tin tức đã xuất bản (phân trang theo `PageSize`, lọc theo danh mục, tìm kiếm từ khóa), đọc chi tiết bài viết và xem đếm lượt đọc |
| NW-04 | Hiển thị mục *"Tin mới từ Sora"* (2–3 bài ghim/mới nhất) tinh gọn trên Trang chủ của Học viên |

**Quy tắc bảo mật:** nội dung bài viết bắt buộc đi qua bộ lọc chống XSS (sanitize HTML/script) ở tầng Application trước khi lưu; bài ở trạng thái *Nháp* chỉ Quản lý và Nhân viên thấy.

### 3.10 Bố cục Giao diện Chung, Trang trí Boutique Wellness & Chuyển động Mượt (UI & Motion)

- **Thanh điều hướng ngang phía trên (Top Horizontal Navigation):**
  - Bố cục thanh trên cùng gồm: Logo tròn **Sora Pilates & Yoga** bên trái kèm chữ serif thanh lịch → **Dãy mục menu nằm ngang** ở giữa (gạch chân/pill chuyển động mượt theo trạng thái đang mở/hover) → Khu vực Thông báo, Chi nhánh & Tài khoản bên phải.
- **Triết lý thẩm mỹ & Nhận diện Thương hiệu Sora Pilates & Yoga (Poster Brand System):**
  - **Hệ thống chữ (3 lớp có đủ dấu tiếng Việt):** Tiêu đề lớn `Cormorant Garamond` màu xanh rêu olive (`#455132`), nhấn chữ viết tay thư pháp `Dancing Script` màu vàng đồng ấm (`#A98249`), chữ nội dung `Be Vietnam Pro` màu nâu-rêu đậm (`#2D3324`).
  - **Bảng màu & Chất liệu:** Nền kem lụa ấm sáng (`#F6EFE6` / `#EFE6DA`) kết hợp ánh nắng nhẹ qua khung cửa & tán lá olive SVG góc trang; thẻ nền kem sáng bo góc mềm (`20px`) viền mảnh `rgba(69, 81, 50, 0.24)`, **thẻ có nhãn viên thuốc nổi trên viền trên** (kiểu *Chúng mình tìm kiếm / Quyền lợi*), **dải 3 ô viền mảnh ngăn vạch dọc**, và **nút bấm dạng pill bo tròn (`999px`)** kèm nút phụ có vòng tròn mũi tên vàng đồng.
  - **Cổng Tài khoản (`/login`, `/register`, `/forgot-password`)**: Thiết kế **Split Showcase 2 cột** đồng bộ màu kem sáng – olive – vàng đồng của thương hiệu (ảnh vòm Reformer + khẩu hiệu *Thân – Tâm – Trí* + biểu mẫu có icon, nút hiện/ẩn mật khẩu), tự thu gọn thành banner tinh tế trên điện thoại.
  - **Tối ưu hiển thị & Cache-busting đa thiết bị:** Tải CSS kèm tham số phiên bản tránh lệch giao diện do cache trình duyệt, sửa header mobile căn nút menu sát phải, loại bỏ `background-attachment: fixed` tránh xé hình khi cuộn, nút chạm tối thiểu `42px–44px`, ô nhập `16px` tránh iOS tự zoom và lịch tuần lướt ngang `scroll-snap` trên điện thoại.
- **Animation & Micro-interactions mượt mà:**
  - Chuyển động mượt theo đường cong `cubic-bezier(0.22, 1, 0.36, 1)`: hiệu ứng chuyển trang nhẹ, thẻ chỉ số & cột lịch xuất hiện tuần tự, hiệu ứng zoom nhẹ ảnh không gian (`Ken Burns`), ánh quét nút hành động chính, tương tác hover nâng nhẹ thẻ và thanh tiến trình điều hướng.
  - Luôn tôn trọng tùy chọn hệ điều hành `@media (prefers-reduced-motion: reduce)` và đảm bảo mọi phần tử luôn hiển thị ổn định trên Blazor Server (không chớp/mất hiển thị khi re-render).
- **Footer thương hiệu & Liên kết mạng xã hội ngoài:**
  - Đặt ở cuối mọi trang, gồm 3 cột thoáng: (1) Thương hiệu Sora Pilates & Yoga + địa chỉ chi nhánh & giờ mở cửa, (2) Liên kết nhanh, (3) Các nút biểu tượng SVG liên kết ra mạng xã hội ngoài (**Facebook Fanpage, Instagram, TikTok, Zalo OA, Google Maps** – mở tab mới với `target="_blank" rel="noopener noreferrer"`).

---

## 4. Yêu cầu phi chức năng

| Nhóm | Yêu cầu |
| --- | --- |
| Hiệu năng | Tải lịch < 2 giây; đặt chỗ < 1 giây giờ cao điểm (vd mở đặt 20:00); **mọi danh sách/API trả về nhiều bản ghi (học viên, tài khoản, buổi học, gói tập, voucher, đánh giá, nhật ký thông báo, audit log) bắt buộc phân trang theo `page` & `pageSize` (mặc định 5–10 dòng/trang, giới hạn tối đa 100 dòng/trang) để tránh tải chậm** |
| Đồng thời | Không overbooking; không trừ buổi hai lần; không dùng voucher 1 lần hai lần (idempotency key) |
| Sẵn sàng | Uptime ≥ 99,5%; backup hằng ngày, giữ ≥ 30 ngày; RPO ≤ 24h (nên 1h), RTO ≤ 4h |
| Bảo mật | HTTPS; mã hóa dữ liệu sức khỏe; rate limit, chống brute-force; OWASP Top 10; audit log không sửa được; mật khẩu tạm buộc đổi lần đầu |
| Quyền riêng tư | Đồng ý rõ ràng; xuất/xóa dữ liệu theo yêu cầu; vị trí lưu trữ đã thống nhất |
| Trải nghiệm | Web responsive (desktop/tablet/điện thoại); Việt/Anh; UTC+7; **khi chuyển trang hoặc thao tác điều hướng có thanh tiến trình mượt và hoạt ảnh chuyển trang sinh động (tôn trọng `prefers-reduced-motion`)** |
| Mở rộng | Thêm chi nhánh, hình thức lớp 1-N, loại gói, cổng thanh toán không sửa lõi |
| Vận hành | dev/staging/production; log tập trung; cảnh báo lỗi; dữ liệu mẫu đào tạo |
| Di trú dữ liệu | Import học viên, gói còn hạn, số buổi còn lại từ Excel, có bước đối chiếu |

---

## 5. Kiến trúc & công nghệ đề xuất

### 5.1 Yêu cầu bắt buộc về Clean Architecture & Bảo mật (Áp dụng xuyên suốt)

> **Quy tắc quy trình:** Trước khi bắt đầu triển khai bất kỳ bước nào hoặc yêu cầu mới nào, **bắt buộc phải đọc lại `spec.md` và lập kế hoạch thực thi (`plan.md`)** để đảm bảo tuân thủ đúng nghiệp vụ, cấu trúc Clean Architecture và các tiêu chuẩn bảo mật.

#### A. Cấu trúc Clean Architecture chuẩn
Các tầng độc lập trong `src/`, chiều phụ thuộc hướng vào tâm (`Domain`):

1. **`PilatesStudio.Domain`** (lõi – không phụ thuộc project nào): Entities, Value Objects, Enums, Domain Exceptions và quy tắc nghiệp vụ cốt lõi (CL-01..CL-15, sổ buổi tập bất biến `SessionLedger`, khớp hình thức gói–lớp, quy tắc hợp lệ voucher, vòng đời `ClassSession`, `Member`).
2. **`PilatesStudio.Application`** (phụ thuộc `Domain`): Use Cases/Services, Interfaces (`IStudioScheduleService`, `ICrmAndPackageService`, `IStudioOperationsService`, `IVoucherService`, `IAccountService`, `ICurrentUserContext`…), DTOs, Validators, ma trận phân quyền ở tầng nghiệp vụ.
3. **`PilatesStudio.Infrastructure`** (phụ thuộc `Application`, `Domain`): In-Memory Mock Repositories/Services (chưa nối DB), sau này thay bằng MongoDB, mã hóa dữ liệu nhạy cảm, cổng thanh toán, gửi thông báo mà không sửa `Domain`/`Application`.
4. **`PilatesStudio.Web`** (Presentation – phụ thuộc `Application`, đăng ký DI từ `Infrastructure`): đầy đủ 100% chức năng cho 4 vai trò; chỉ xử lý giao diện, điều hướng, binding; **không** viết logic nghiệp vụ hay truy cập dữ liệu trực tiếp.
   - *(`PilatesStudio.Api` và `PilatesStudio.Mobile` để dành giai đoạn sau.)*

#### B. Yêu cầu Bảo mật bắt buộc (Security-by-Design)
- **Phân quyền ở tầng Application/API:** mọi thao tác đọc/ghi qua kiểm tra vai trò (`Role`) và phạm vi (`branchId`, hoặc `own`). Không chỉ ẩn nút trên giao diện.
- **Bảo vệ dữ liệu nhạy cảm (PII & hồ sơ sức khỏe):** chỉ Quản lý và HLV trực tiếp dạy lớp đó (và chính học viên) xem chi tiết; Nhân viên chỉ xem cờ cảnh báo chung. Hỗ trợ che/mã hóa trường nhạy cảm.
- **Audit Log bất biến (Append-only):** mọi hành động nhạy cảm (tạo/sửa/hủy lớp, **tạo tài khoản**, điều chỉnh số buổi, hoàn tiền, đổi HLV, **tạo/khóa voucher**, xem hồ sơ sức khỏe/lương) bắt buộc có `reason` và ghi `AuditLog` (người, vai trò, thời gian UTC, hành động, trước/sau).
- **OWASP Top 10:** validate/sanitize đầu vào ở tầng `Application`; Anti-forgery/CSRF; Security Headers (`Content-Security-Policy`, `X-Content-Type-Options`, `X-Frame-Options`, HSTS); đặt chỗ, trừ buổi và dùng voucher **nguyên tử** và **idempotent**.
- **Tài khoản:** mật khẩu tạm do nhân viên tạo chỉ hiển thị/gửi một lần, buộc đổi lần đầu; không lưu mật khẩu dạng rõ.

---

### 5.2 Nguyên tắc kiến trúc tổng thể

- **Modular monolith** chia theo 7 module (+ Voucher & Tài khoản); API-first; thao tác tiền/số buổi/voucher idempotent và có dấu vết.

| Lớp | Đề xuất |
| --- | --- |
| Backend | ASP.NET Core (.NET 10 LTS – xác nhận khi khởi động) |
| CSDL | MongoDB replica set (MongoDB.Driver), transaction cho luồng bắt buộc nhất quán |
| Xác thực/phân quyền | JWT + refresh token; policy-based, claims gắn vai trò và `branchId`; 2FA; OTP SĐT cho học viên |
| Tác vụ nền | Hangfire hoặc Quartz.NET (nhắc lịch, hết hạn, waitlist, hết hạn voucher, đối soát, lương, báo cáo) |
| Realtime / cache | SignalR; Redis (cache lịch, khóa phân tán, rate limit) |
| Web | Blazor Web App |
| Tích hợp | VietQR/PayOS, VNPay, MoMo, ZaloPay; MISA/Viettel/VNPT e-invoice; SendGrid/SES, eSMS/SpeedSMS, Zalo ZNS (qua lớp trừu tượng) |
| Giám sát/DevOps | Serilog + Seq/ELK, OpenTelemetry, Sentry; Docker, CI/CD, staging |

**Thiết kế MongoDB**
- Chống overbooking: `findOneAndUpdate` có điều kiện (`bookedCount < capacity`) + unique index `(sessionId, memberId)` cho booking hiệu lực.
- Chống dùng voucher trùng: cập nhật có điều kiện trên `vouchers` (`usedCount < maxUses`, trạng thái, thời hạn) + unique `(voucherId, registrationOrderId)`.
- Tiền lưu số nguyên VND hoặc Decimal128; thời gian lưu UTC.
- `sessionLedger` append-only; số dư lưu trong `memberPackages` kèm job đối chiếu.
- Index: `(branchId, startTime)`, `(memberId, startTime)`, `phone` unique, `voucher.code` unique, TTL cho thông báo/phiên.
- Báo cáo qua aggregation + read model (`reportSnapshots`); cân nhắc CSFLE cho dữ liệu sức khỏe.

**Collection / Bảng chính (Triển khai theo hướng Code-First từ `PilatesStudio.Domain/Entities`):**
- Toàn bộ thực thể kế thừa `BaseEntity` (`[Key] Id`, `[ConcurrencyCheck] ConcurrencyStamp`) hoặc `AuditableEntity` (`CreatedAtUtc`, `CreatedBy`, `UpdatedAtUtc`, `UpdatedBy`, `IsDeleted`), có gắn đầy đủ `[Table]`, `[Required]`, `[MaxLength]`, `[ForeignKey]`, `[NotMapped]`, navigation properties và `[EncryptedPiiField]` cho trường nhạy cảm để sẵn sàng sinh schema tự động (EF Core Migrations hoặc MongoDB ClassMap/Indexes qua `CodeFirstModelCatalog`).
- Danh sách ánh xạ thực thể Code-First: `branches` (`Branch`), `rooms` (`Room`), `users` (`UserAccount`), `members` (`Member`), `memberNotes` (`MemberNoteItem`), `healthProfiles` (`HealthProfile`), `waivers` (`ElectronicWaiver`), `leads` (`Lead`), `instructors` (`Instructor`), `classSessions` (`ClassSession`), `bookings` (`Booking`), `waitlistEntries` (`WaitlistEntry`), `packageDefinitions` (`PackageDefinition`), `memberPackages` (`MemberPackage`), `sessionLedger` (`SessionLedgerEntry`), `registrationOrders` (`PackageRegistrationOrder`), `payments` (`PaymentTransaction`), `refunds` (`RefundRequest`), `cashierShiftClosures` (`CashierShiftClose`), `vouchers` (`Voucher`), `voucherRedemptions` (`VoucherRedemption`), `classRatings` (`ClassRating`), `ratingFollowUps` (`RatingFollowUp`), `substituteRequests` (`SubstituteTeachingRequest`), `payrollPeriods` (`PayrollPeriod`), `payrollLines` (`PayrollAdjustmentLine`), `timesheets` (`TimesheetEntry`), `notificationTemplates` (`NotificationTemplate`), `notificationLogs` (`NotificationLog`), `newsArticles` (`NewsArticle`), `customerCohorts` (`MonthlyCustomerCohort`), `reportSnapshots` (`ReportSnapshot`), `auditLogs` (`AuditLogEntry`).

---

## 6. Phạm vi MVP và giai đoạn sau

| Module | MVP | Giai đoạn 2–3 |
| --- | --- | --- |
| Booking | Hình thức lớp 1-1/1-2/1-4 & khớp gói; check-in QR; chính sách hủy/đổi tự động; cảnh báo thiếu học viên; **học viên đánh giá lớp sau buổi học (3.8)** | Đặt cố định hằng tuần; đồng bộ calendar; kéo thả đổi giờ; khóa cố định; đánh giá có ảnh/phân tích cảm xúc |
| CRM | Nhân viên tạo tài khoản khách; form tập thử tạo lead + nguồn; cam kết & khảo sát sức khỏe điện tử | Chiến dịch chăm sóc theo phân khúc; giới thiệu bạn bè; cảnh báo nguy cơ rời bỏ |
| Membership | Gói theo hình thức & số buổi cấu hình được; cảnh báo gói sắp hết | Tặng gói/quà tặng; tự gia hạn; tích điểm/hạng |
| Payment & Voucher | VietQR đối soát; chốt ca; biên lai; **trang Voucher (1 lần / nhiều lần có hạn)** | Thanh toán online nâng cao; hóa đơn điện tử; trả góp có lịch nhắc; voucher theo chiến dịch tự động |
| Instructor | Lịch, học viên, điểm danh; tổng hợp số lớp; lương theo hình thức lớp | Xin nghỉ/dạy thay trong app; đánh giá HLV |
| Notifications | Push + email: nhắc lịch, hủy lớp, waitlist, hết hạn, gửi tài khoản | Zalo ZNS/SMS dự phòng; kịch bản tự động; thống kê đọc và chi phí |
| Dashboard | Dashboard theo vai trò; báo cáo doanh thu, lấp đầy theo hình thức, buổi bán/dùng, hiệu quả voucher | Giờ vàng, lớp ít người; báo cáo định kỳ; dự báo nhu cầu |
| Dùng chung | Audit log; sandbox đào tạo; import Excel | Đa chi nhánh, báo cáo hợp nhất |

**Lộ trình tham khảo:** Giai đoạn 0 Khám phá (2–3 tuần) → 1 MVP (3–4 tháng) → 2 Mở rộng (2–3 tháng) → 3 Tối ưu (theo nhu cầu).

---

## 7. Mở rộng v1.4 – Cổng Tài khoản, Trang Cá nhân, Bảo mật Production & Quy tắc Vận hành Mới
- **Cổng Tài khoản (`/login`, `/register`, `/forgot-password`)**: Hỗ trợ đăng nhập bằng SĐT/Email, đăng ký tập thử trực tuyến (tự động lưu hồ sơ vào `Leads` CRM) và khôi phục mật khẩu tạm thời.
- **Trang Cá nhân (`/profile`)**: Học viên xem lại toàn bộ gói tập (còn buổi / đang bảo lưu), lịch sử tập có phân trang và danh sách nhận xét/đánh giá đã gửi.
- **Bảo mật triển khai Production (`Program.cs`)**: Rate Limiting (`120 req/phút/IP`), ẩn `Server` header, `UseForwardedHeaders`, `UseHttpsRedirection`, `UseHsts` và OWASP Security Headers + CSP chuẩn.
- **Quy tắc vận hành & Backlog**:
  - Lớp `1-4` chạy theo lịch cố định do Quản lý mở; lớp `1-1`/`1-2` được mở trước buổi học ≥ 3 ngày (từ nhu cầu đăng ký trước 1 tuần) và kiểm tra chống trùng lịch HLV.
  - **Màn hình Học viên (`/`, `/booking/schedule`)**: Hiển thị trực tiếp **Lịch của bản thân đã đăng ký** (kèm hủy lịch hợp lệ) và danh sách **Các lớp có thể đăng ký** (trong đó lớp `1-4` được cố định sẵn suốt **1 tháng**) để khách đăng ký ngay khi có gói đúng hình thức; lớp `1-1`/`1-2` do Quản lý hoặc Nhân viên tạo & xếp lịch hàng tuần; lớp đã đủ sĩ số tối đa (**Full**) khóa nhận thêm.
  - Quản lý có toàn quyền Thêm/Sửa/Xóa toàn hệ thống; Nhân viên được thêm và chỉnh sửa thông tin cá nhân khách / chuyển giao gói, nếu thao tác sai chỉ được **Xóa mềm** (cho phép bản mới ghi đè thông tin cũ), sau đó **Quản lý** vào trang **Lịch sử hành động (`/audit`)** duyệt **Xóa cứng** hoặc khôi phục; mọi thao tác đều lưu Audit Log.
  - Chỉ vận hành **1 chi nhánh duy nhất (`Sora Pilates – Thảo Điền`)**; tách riêng `/notifications` (khuyến mãi & nhắc lịch người dùng) và `/admin/notifications` (Quản lý); ghi nhận Backlog làm sau (Face ID điểm danh, Ưu đãi giới thiệu, App Push).
- **Kết nối Firebase (`sora-pilates-1d050`) & Font tiếng Việt**: Tích hợp Firebase Analytics (`App.razor`) và đồng bộ 28 collection (bao gồm `users`, `members`, `bookings`, `memberPackages`, `registrationOrders`...) lên Google Cloud Firestore (`DatabaseId = "sorapilates"` trong `FirestoreSyncService.cs`); sử dụng bộ font `Lora` + `Be Vietnam Pro` hiển thị chuẩn tiếng Việt.
- **Bảo mật mật khẩu & Token:** Mật khẩu băm bằng **PBKDF2-SHA256** (100.000 vòng lặp, salt ngẫu nhiên 16 byte; hỗ trợ nâng cấp tự động tài khoản legacy hash cũ khi đăng nhập). Secret JWT đọc từ cấu hình môi trường (`appsettings.json` / Environment Variable `Jwt:SecretKey`, bắt buộc thiết lập ở môi trường Production).
- **Đồng hồ thực tế & Lưu trữ bền vững (Write-through Persistence):** Hệ thống chạy theo giờ thực tế UTC+7 (`DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7))`); mọi thao tác thêm/sửa/xóa đều đồng bộ hai chiều và lưu bền vững xuống Google Cloud Firestore (`FirestoreSyncService`, bao gồm `staffAlerts`).
- **Tài khoản khách & Đăng ký:** Khách chưa đăng nhập chỉ truy cập Trang chủ (`/`), Danh mục gói tập (`/packages/catalog` kèm gửi yêu cầu Tư vấn), Tin tức đã xuất bản (`/news`, `/news/{id}`) và Cổng `/login` (`/register`, `/forgot-password`). Khi đăng xuất phải xóa JWT và reset quyền về khách; các màn hình công khai và Service ghi dữ liệu bắt buộc kiểm tra `IsAuthenticated`.
- **Tái cấu trúc, Xác thực JWT & Phân quyền khách**: Tách interface, DTO, extensions, endpoints và 4 file CSS riêng biệt; hỗ trợ `JwtBearer` (Access Token hạn **1 giờ**, Refresh mỗi **1 phút**) + `/api/auth/token`, giữ phiên ổn định khi F5 và đồng bộ đúng tài khoản đang đăng nhập; Header tích hợp truy cập `/profile` ngay trên tên tài khoản sát phải cùng icon đăng xuất; khách chưa đăng nhập chỉ xem được Trang chủ, Gói tập, Tin tức và `/login`.
- **Tư vấn gói Online & Tinh gọn v1.5**: Bổ sung nút **Tư vấn** gói online (kiểm tra trùng SĐT/Email, lưu bảng riêng `staffAlerts` và xóa sau khi xử lý *Đã tư vấn / Khách không nghe máy*); gỡ bỏ Sổ công nợ, Khách hàng tiềm năng (Lead), Waitlist và các nút test; khóa tuyệt đối đổi/hủy đối với buổi tập đã hoàn thành; chuẩn hóa thẩm mỹ form tạo mới thẳng hàng.

---

## 7. Các điểm cần chủ studio xác nhận (kèm mặc định đề xuất)

| # | Câu hỏi | Mặc định đề xuất |
| --- | --- | --- |
| 1 | Trừ buổi lúc đặt hay điểm danh? | Giữ 1 buổi khi đặt, trừ hẳn khi lớp bắt đầu/điểm danh |
| 2 | Hủy muộn / no-show xử lý thế nào? | Hủy muộn trừ 1 buổi; no-show trừ 1 buổi; Quản lý miễn trừ có lý do |
| 3 | Hạn dùng tính từ ngày đăng ký hay buổi đầu? | Từ buổi đầu, tối đa 30 ngày kể từ ngày đăng ký để kích hoạt |
| 4 | Chính sách bảo lưu? | Tối đa 1 lần/gói, 30 ngày, miễn phí khi có giấy tờ y tế |
| 5 | Chia sẻ/chuyển nhượng gói? | Không chia sẻ; chuyển nhượng do Quản lý duyệt, thu phí; chỉ chuyển trong cùng hình thức |
| 6 | Chọn vị trí/máy cụ thể? | Không, chỉ đặt theo số lượng |
| 7 | Cổng thanh toán online, ai chịu phí? | VietQR/chuyển khoản tự động đối soát + một cổng thẻ/ví |
| 8 | Trả góp, kích hoạt khi chưa trả đủ? | Kích hoạt khi đã trả tối thiểu 50%, còn lại có lịch thu |
| 9 | Cách tính lương HLV, lớp hủy có trả không? | Cấu hình theo HLV và hình thức lớp; hủy trước 24 giờ không trả công |
| 10 | Hóa đơn điện tử cho mọi giao dịch? | Theo yêu cầu khách; dùng nhà cung cấp kế toán đang dùng |
| 11 | Kênh nhắc lịch chính? | Push chính; Zalo/SMS cho thông báo quan trọng |
| 12 | Một hay nhiều chi nhánh trong 12 tháng? | Thiết kế sẵn đa chi nhánh, bật khi cần |
| 13 | Ai xem hồ sơ sức khỏe? | Quản lý, HLV của lớp, chính học viên; mã hóa trường |
| 14 | Dữ liệu hiện tại ở đâu, chất lượng? | Khảo sát ở giai đoạn 0 |
| 15 | Yêu cầu vị trí lưu trữ dữ liệu trong nước? | Xác nhận với pháp chế trước khi chọn hạ tầng |
| 16 | Có lớp dạng khóa cố định không? | Giai đoạn 2 |
| 17 | Giới hạn lớp/ngày của HLV? | Cảnh báo (không chặn) khi > 6 lớp/ngày |
| **18** | **Danh sách hình thức lớp ban đầu?** | **1-1, 1-2, 1-4 (thêm 1-6/1-8 khi cần); mỗi gói đúng 1 hình thức** |
| **19** | **Một học viên có thể giữ nhiều gói khác hình thức cùng lúc?** | **Có; buổi chỉ trừ vào gói đúng hình thức của lớp** |
| **20** | **Mỗi phiếu đăng ký dùng được mấy voucher?** | **Tối đa 1 voucher/phiếu** |
| **21** | **Voucher 1 lần có cần hạn dùng?** | **Tùy chọn (khuyến nghị đặt hạn); voucher nhiều lần bắt buộc có hạn** |
| **22** | **Mật khẩu tạm gửi cho học viên qua kênh nào?** | **Zalo/SMS (dự phòng email); buộc đổi lần đầu đăng nhập** |
| **23** | **Thang đánh giá & cửa sổ đánh giá?** | **Sao 1–5 cho lớp và HLV; đánh giá trong 7 ngày, sửa trong 24 giờ** |
| **24** | **Nhận xét có ẩn danh với HLV không?** | **Mặc định ẩn danh; Quản lý thấy đầy đủ** |
| **25** | **Đánh giá có ảnh hưởng lương HLV không?** | **Không tự động; chỉ để tham khảo/thưởng thủ công** |

---

## 8. Phân tích chi tiết các chỉnh sửa v1.8 (02/12/2026)

| Hạng mục | Thực trạng trước đó | Quy chuẩn mới (v1.8) |
| --- | --- | --- |
| 1. Voucher | Tên chương trình cho phép bỏ trống (tự sinh mô tả); nhãn ô Mã dễ nhầm với Tên chương trình | **Tên chương trình bắt buộc nhập**; ô **Mã voucher / Tiền tố** nếu bỏ trống tự sinh mã duy nhất |
| 2. Danh sách Tài khoản (`/accounts`) | Bảng hiển thị cả SĐT (`LoginPhone`) và chuỗi `PasswordHash` (`PBKDF2$...`) | **Xóa hiển thị chuỗi mã hóa mật khẩu & SĐT** khỏi bảng danh sách tài khoản hệ thống và hộp vừa cấp TK |
| 3. Chỉnh sửa thông tin Học viên | Màn `/members/{id}` chỉ xem thông tin, chưa có form sửa | **Admin (`Quản lý`)** có nút & form chỉnh sửa đầy đủ thông tin học viên, đồng bộ `UserAccount` liên kết |
| 4. Đăng ký lớp cho Học viên | Mới có dropdown `<select>` thô ở `/booking/session/{id}`, chưa có tìm kiếm và chưa có trên `/booking/schedule` | Cả **Nhân viên & Admin** đăng ký lớp cho học viên ngay từ popup Lịch lớp & Chi tiết buổi học qua **bộ chọn có thanh tìm kiếm** |
| 5. Sửa lớp học đã diễn ra | Khóa cứng chỉnh sửa sau khi lớp bắt đầu cho mọi vai trò (kể cả Admin) | Khóa với Nhân viên/HLV/Học viên, **chỉ Admin (`Quản lý`)** được chỉnh sửa thông tin lớp đã bắt đầu/đã diễn ra (kèm lý do & Audit Log); giữ khóa hủy lớp |
| 6. Xóa & Làm sạch thông báo | Chưa có màn lịch sử thông báo để xóa tin đã qua; mẫu/nội dung chứa biến code `{{Var}}` & thuật ngữ dev | Thêm thao tác **xóa thông báo đã diễn ra** (lẻ & hàng loạt); viết lại nội dung & mẫu tự nhiên cho khách hàng, không còn code/thuật ngữ kỹ thuật |
| 7. Loại sự kiện thông báo | Dropdown & log hiển thị tên enum tiếng Anh (`PackageExpiringSoon`, `InAppPush`...) | Việt hóa 100% **Loại sự kiện**, **Kênh gửi** và **Trạng thái gửi** trên giao diện và thông báo phản hồi |
