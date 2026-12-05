# Hệ thống Quản lý Sora Pilates & Yoga (Web-first · Clean Architecture · In-Memory Mock · Spec v1.2)

Tài liệu đặc tả: [`spec.md`](spec.md) (**v1.2**) · Kế hoạch triển khai: [`plan.md`](plan.md)

Ứng dụng Web (`PilatesStudio.Web`) cung cấp **đầy đủ 100% chức năng** theo đặc tả **v1.2** cho đúng **4 vai trò** (**Quản lý**, **Nhân viên**, **HLV**, **Học viên**), xây dựng theo chuẩn **Clean Architecture** và **Security-by-Design**, vận hành hoàn toàn bằng dữ liệu giả trong bộ nhớ (**In-Memory Mock Store**).

---

## 1. Kiến trúc Clean Architecture

```
src/
  PilatesStudio.Domain/           # Tầng lõi: Entities, Enums, Rules (CL-01..CL-15, RatingRules, Sổ buổi tập bất biến)
  PilatesStudio.Application/      # Tầng ứng dụng: Interfaces, DTOs, Security PermissionMatrix (4 vai trò)
  PilatesStudio.Infrastructure/   # Tầng hạ tầng: InMemoryStudioStore (thread-safe lock), Services
  PilatesStudio.Web/              # Tầng giao diện: Blazor Web App (Interactive Server) + Security Headers
```

Toàn bộ giao diện Blazor trong `PilatesStudio.Web` chỉ gọi qua các interface của tầng `Application`:
- `IStudioScheduleService` (Module 1: Lịch lớp theo hình thức `1-1`/`1-2`/`1-4`, quy tắc đăng ký trước 3 ngày, thông báo Phòng tập)
- `ICrmAndPackageService` (Module 2 & 3: CRM, Lead Pipeline, Gói tập theo hình thức & Sổ buổi tập bất biến `SessionLedger`)
- `IStudioOperationsService` (Module 4, 5, 6, 7: Đăng ký gói & Học phí, Quản lý Voucher 1 lần / nhiều lần có hạn, HLV & Lương, Thông báo, Báo cáo)
- `IAccountService` (Cấp & Quản lý tài khoản đăng nhập cho Học viên và Nhân sự, mật khẩu tạm đổi lần đầu)
- `IRatingService` (Học viên đánh giá lớp đã học RT-01..RT-07, nhận xét ẩn danh với HLV, xử lý đánh giá thấp ≤ 2 sao)

---

## 2. Cách chạy ứng dụng

Yêu cầu: **.NET SDK 10.0+**

```powershell
dotnet build PilatesStudio.slnx
dotnet run --project src/PilatesStudio.Web/PilatesStudio.Web.csproj
```

---

## 3. Hướng dẫn kiểm thử nhanh theo Nghiệp vụ v1.2 (4 Vai trò)

Trên thanh **TopBar** góc phải có bộ chuyển đổi **4 vai trò**: **Quản lý (Manager)**, **Nhân viên (Staff)**, **HLV (Instructor)**, **Học viên (Member)**.

1. **Phân quyền 4 vai trò & Cấp tài khoản (`/accounts`)**:
   - Học viên không tự đăng ký; **Nhân viên** tạo tài khoản học viên tại quầy → sinh mật khẩu tạm hiển thị 1 lần và buộc đổi mật khẩu khi đăng nhập lần đầu.
   - **Quản lý** tạo/khóa tài khoản Nhân viên và HLV.
2. **Gói tập & Lớp học theo hình thức `1-1`, `1-2`, `1-4` + Đặt trước 3 ngày & Thông báo Phòng tập (`/booking/schedule`)**:
   - **Quy tắc CL-15**: Học viên đăng ký gói hình thức nào (`1-1`, `1-2`, `1-4`) chỉ đặt được lớp thuộc đúng hình thức đó (VD: Học viên Trần Bảo Ngọc `mem-02` có gói `1-2` sẽ bị khóa khi đặt lớp `1-4`).
   - **Đặt trước 3 ngày (72 giờ)**: Các lớp cách dưới 3 ngày tự động khóa nút tự đặt online đối với Học viên (Nhân viên/Quản lý vẫn đặt hộ được tại quầy kèm Audit Log `CL-13`).
   - **Hiển thị & Thông báo Phòng tập**: Mọi lớp học hiển thị rõ `📍 Phòng tập`; Học viên có khung **"🔔 Thông báo Lịch tập & Phòng tập"** ngay trên Dashboard và trang Lịch.
3. **Quản lý Voucher dành riêng cho Quản lý (`/vouchers` & `/payments/register`)**:
   - Hỗ trợ **1 mã dùng 1 lần (`SingleUse`)** (có tính năng phát hành hàng loạt lô mã) và **1 mã dùng nhiều lần có thời hạn (`MultiUse`)**.
   - Nhân viên/Học viên chỉ nhập/áp mã tại `/payments/register`; truy cập `/vouchers` bằng vai trò Nhân viên sẽ bị chặn.
4. **Học viên đánh giá lớp đã học (`/ratings` & Dashboard 4 vai trò)**:
   - Chỉ buổi đã điểm danh **`Có mặt` (`Attended`)** mới đánh giá được trong vòng 7 ngày (sửa trong 24 giờ); buổi `No-show` bị chặn (`RT-01`, `RT-02`).
   - Nhận xét mặc định **ẩn danh với HLV** (`RT-03`); điểm trung bình HLV chỉ hiển thị khi có từ 3 đánh giá trở lên (`RT-04`).
   - Đánh giá thấp (`≤ 2 sao`) tự động sinh cảnh báo cho Quản lý & Nhân viên CSKH theo dõi (`Mới → Đang xử lý → Đã xử lý`, `RT-05`); Quản lý có quyền ẩn nhận xét vi phạm kèm Audit Log (`RT-06`).
