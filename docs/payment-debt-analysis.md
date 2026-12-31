# Phân tích hiện trạng & Đề xuất thiết kế thống nhất Luồng Thu tiền – Công nợ – Đối soát (SORA Pilates & Yoga)

> **Ngày lập:** 31/12/2026  
> **Phạm vi:** Phân tích mã nguồn hiện tại (không sửa mã) và đề xuất kiến trúc thống nhất cho Thu tiền tại quầy, Chuyển khoản ngân hàng, Quản lý công nợ, Điều chỉnh/Hoàn tiền và Đối soát cuối ca.

---

## 0. Lưu ý quan trọng về kiến trúc triển khai thực tế

Trước khi đi vào chi tiết nghiệp vụ, cần làm rõ kiến trúc kỹ thuật thực tế trong mã nguồn hiện tại:
- Hệ thống **chạy trên ASP.NET Core Blazor Server (.NET 10)** (triển khai container trên Render), **không** dùng Firebase Cloud Functions hay gọi Firestore trực tiếp từ trình duyệt (client SDK).
- Dữ liệu được giữ trên bộ đệm RAM `InMemoryStudioStore` (Singleton) và đồng bộ hai chiều xuống **Google Cloud Firestore** (`ProjectId: sora-pilates-1d050`, `DatabaseId: sorapilates`) qua **Firebase Admin SDK** trong `src/PilatesStudio.Infrastructure/Persistence/FirestoreSyncService.cs:25-661`.
- Xác thực người dùng do `AccountService.cs` + `JwtTokenService` tự quản lý; kiểm soát phân quyền ở tầng Application thông qua `PermissionMatrix.cs`.
- **Cần kiểm tra thêm ngoài mã nguồn:** Repo hiện không chứa file `firestore.rules` hay thư mục `functions/`. Cần kiểm tra trực tiếp trên Firebase Console để đảm bảo Firestore Security Rules đang chặn hoàn toàn truy cập đọc/ghi trực tiếp từ client (`allow read, write: if false;`), vì mọi thao tác đều đi qua server Blazor bằng Admin SDK.

---

## 1. Khảo sát hiện trạng

### 1.1. Danh sách mã nguồn liên quan đã khảo sát

| Thành phần | Đường dẫn & dòng mã chính | Vai trò hiện tại |
|---|---|---|
| Thực thể tài chính | `src/PilatesStudio.Domain/Entities/PaymentAndVoucherEntities.cs:163-328` | `PackageRegistrationOrder`, `PaymentTransaction`, `RefundRequest`, `CashierShiftClose`, `StudioPromotion`, `Voucher`, `VoucherRedemption` |
| Trạng thái & Phương thức | `src/PilatesStudio.Domain/Enums/DomainEnums.cs:120-144` | `PaymentMethod`, `RegistrationPaymentStatus`, `RefundApprovalStatus` |
| Nghiệp vụ thu tiền, nợ, hoàn tiền, chốt ca | `src/PilatesStudio.Infrastructure/Services/StudioOperationsService.cs:989-1673` | `CalculateRegistrationPrice`, `CreatePendingBankTransferOrder`, `CancelPendingBankTransferOrder`, `ConfirmBankTransferByWebhook`, `RegisterPackageAndPay`, `CollectDebtPayment`, `ProposeRefund`, `ReviewRefund`, `ReconcileOrderWithBank`, `CloseCashierShift` |
| Webhook ngân hàng | `src/PilatesStudio.Web/Endpoints/PaymentWebhookEndpoints.cs:14-113` | `POST /api/payments/webhook` (tương thích SePay, Casso, PayOS) |
| Kho RAM & Đồng bộ Firestore | `src/PilatesStudio.Infrastructure/Services/InMemoryStudioStore.cs:146-185`<br>`src/PilatesStudio.Infrastructure/Persistence/FirestoreSyncService.cs:126-470` | Bộ đệm danh sách trong RAM, nạp lúc khởi động, Realtime Listener và ghi theo lô `WriteBatch` |
| Phân quyền | `src/PilatesStudio.Application/Security/PermissionMatrix.cs:12-112` | Ma trận quyền 4 vai trò: `Manager`, `Staff`, `Instructor`, `Member` |
| Giao diện thu tiền & đăng ký gói | `src/PilatesStudio.Web/Components/Pages/Payments/PackageRegistration.razor:1-884` | Đăng ký gói, chọn QR/tiền mặt, lịch sử phiếu thu, xuất CSV/phiếu TXT |
| Chi tiết hội viên & Báo cáo | `src/PilatesStudio.Web/Components/Pages/Members/MemberDetail.razor:82-98`<br>`src/PilatesStudio.Web/Components/Pages/Reports/ReportsHub.razor:55-85` | Chưa có tab thanh toán/nợ trên hồ sơ học viên; báo cáo chỉ cộng `PaidAmountVnd - RefundAmountVnd` |

### 1.2. Hiện trạng hai luồng thu tiền

#### A. Luồng thu tại quầy (`RegisterPackageAndPay`)
- **Điểm gọi:** `PackageRegistration.razor:755-775` → `StudioOperationsService.cs:1295-1420`.
- **Dữ liệu tạo/cập nhật:**
  - `registrationOrders`: Tạo 1 `PackageRegistrationOrder` (trạng thái `PaidFull` hoặc `PartiallyPaidDebt`).
  - `memberPackages` & `sessionLedger`: Cấp gói và ghi dòng `+TotalSessions` qua `CrmAndPackageService.AssignPackageToMember`.
  - `vouchers` & `voucherRedemptions`: Tăng `UsedCount` và lưu lượt dùng mã (nếu có).
  - `notificationLogs`, `staffAlerts`, `auditLogs`: Ghi biên lai email log, cảnh báo nhân viên và nhật ký.
  - **KHÔNG tạo bản ghi nào trong collection `payments` (`PaymentTransaction`).**
- **Ai được phép thao tác:** `Manager`, `Staff`, và **cả `Member`** (lỗi nghiêm trọng, xem mục 4 & 5).
- **Trạng thái dùng:** `PaidFull`, `PartiallyPaidDebt`.
- **Điểm bất nhất giữa UI và Backend:** Backend (`StudioOperationsService.cs:1327-1335`) hỗ trợ thu một phần (tối thiểu 50% học phí) và ghi nhận `DebtDueDate`, nhưng UI (`PackageRegistration.razor:757-758`) **ép cứng `Form.PaidNowVnd = totalVnd; Form.DebtDueDate = null;`**, nên thực tế trên web không thể tạo đơn trả một phần/ghi nợ.

#### B. Luồng chuyển khoản ngân hàng QR động (`CreatePendingBankTransferOrder` + Webhook)
- **Bước 1 (Tạo phiên chờ):** `PackageRegistration.razor:584-605` gọi `CreatePendingBankTransferOrder` (`StudioOperationsService.cs:1058-1126`) tạo `PackageRegistrationOrder` trạng thái `PendingTransfer`, lưu mã phiên `SORA{ddMM}{4HEX}` vào `BankReferenceCode`, hiển thị QR VietQR đếm ngược 10 phút và poll `IsBankTransferOrderPaid` mỗi 3 giây.
- **Bước 2a (Tự động qua Webhook):** `PaymentWebhookEndpoints.cs:14-66` nhận POST từ cổng biến động số dư (xác thực `Apikey` / `Bearer` / `X-Webhook-Key` bằng `FixedTimeEquals`), bỏ qua `transferType == "out"`, gọi `ConfirmBankTransferByWebhook` (`StudioOperationsService.cs:1165-1267`):
  - Khớp bằng `normalizedContent.Contains(o.BankReferenceCode, OrdinalIgnoreCase)` trên đơn `PendingTransfer`.
  - Chặn trùng bằng `ProcessedIdempotencyKeys` (lưu trong RAM).
  - Kiểm tra `amountVnd >= order.FinalAmountVnd`. Nếu đủ → tạo `MemberPackage`, ghi `SessionLedger`, đổi đơn sang `PaidFull`, `PaidAmountVnd = order.FinalAmountVnd`, `IsReconciledWithBank = true`, trừ lượt Voucher, ghi `AuditLog`.
- **Bước 2b (Nhân viên xác nhận thủ công trên modal QR):** `PackageRegistration.razor:689-698` (`ConfirmQrPaymentAndRegisterAsync`) gọi thẳng `HandleRegisterPackageAsync` → `RegisterPackageAndPay`. **Không đóng/chuyển trạng thái đơn `PendingTransfer` vừa tạo ở Bước 1.**
- **Hết hạn 10 phút / Hủy phiên:** Timer client gọi `CancelPendingBankTransferOrder` (`StudioOperationsService.cs:1128-1163`) đổi trạng thái từ `PendingTransfer` → `Voided`.

### 1.3. Cách lưu số tiền đã thu, công nợ, giao dịch & tính nhất quán

- **Nơi lưu:** Chỉ lưu trên `PackageRegistrationOrder`: `TuitionAmountVnd`, `DiscountAmountVnd`, `VatAmountVnd`, `PaidAmountVnd` (lưu thật), còn `FinalAmountVnd` và `DebtAmountVnd` là thuộc tính `[NotMapped]` tính động (`PaymentAndVoucherEntities.cs:194-200`). Hồ sơ `Member` (`CrmEntities.cs:77`) **không có trường số dư nợ**.
- **Chưa tách lần thu thực tế:** Thực thể `PaymentTransaction` (`[Table("payments")]`) đã được định nghĩa (`PaymentAndVoucherEntities.cs:225-259`) nhưng **hoàn toàn không được dùng**: `InMemoryStudioStore` không có danh sách `Payments`, `FirestoreSyncService` không tải/ghi `payments`, và cả `RegisterPackageAndPay`, `ConfirmBankTransferByWebhook`, `CollectDebtPayment` đều không ghi bản ghi lần thu.
- **Hệ quả khi thu nhiều lần:** `CollectDebtPayment` (`StudioOperationsService.cs:1445-1485`) chỉ cộng dồn `order.PaidAmountVnd += amountVnd` và ghi 1 dòng text vào `auditLogs`. Nếu lần 1 thu tiền mặt, lần 2 thu chuyển khoản, hệ thống **mất hoàn toàn phương thức và thời điểm của từng lần thu**, khiến đối soát tiền mặt/ngân hàng bị sai lệch.
- **Transaction & Đồng bộ Firestore:**
  - Trong RAM có `lock (_store.SyncLock)` đảm bảo tuần tự trên 1 tiến trình server.
  - Xuống Firestore (`FirestoreSyncService.cs:340-416`): Mỗi collection được đẩy vào hàng đợi bất đồng bộ `_writeChannel` và ghi bằng `WriteBatch` riêng lẻ từng collection (không có Firestore Transaction gộp đa collection, không lưu trạng thái hàng đợi xuống đĩa). Nếu server crash giữa lúc ghi `memberPackages` và `registrationOrders`, hai bảng sẽ lệch nhau.
- **Những gì đang làm đúng (cần giữ lại):**
  - Đã có sổ buổi tập bất biến `SessionLedgerEntry` (append-only) làm mẫu rất tốt cho tư duy sổ cái.
  - Đã có `AuditLogEntry` ghi lại người thực hiện, vai trò, hành động, giá trị trước/sau.
  - Webhook đã có xác thực API key an toàn (`CryptographicOperations.FixedTimeEquals`), lọc giao dịch tiền ra (`transferType == "out"`), và hỗ trợ nhiều định dạng payload (SePay/Casso/PayOS).
  - Đã có cơ chế Diff-Write bằng SHA-256 hash trong `FirestoreSyncService.cs:279-302` giúp tránh ghi lại toàn bộ bảng.

### 1.4. Các điểm sai, thiếu và mất dữ liệu nghiêm trọng

1. **Hội viên (`Member`) có thể tự chọn "Thu tại quầy" để tự cấp gói 0 đồng thực tế** (`PackageRegistration.razor:201`, `PermissionMatrix.cs:54`, `StudioOperationsService.cs:1295-1335`): `Member` có quyền `Write` trên `SalesAndPayment` và dropdown phương thức thanh toán không ẩn `PaymentMethod.Cash` với `Member`; backend cũng không chặn `Member` gửi `PaymentMethod.Cash`.
2. **Xác nhận thủ công trên modal QR tạo đơn trùng & nguy cơ cấp gói 2 lần** (`PackageRegistration.razor:689-698`): Tạo đơn `PaidFull` mới nhưng bỏ mặc đơn `PendingTransfer` cũ; nếu webhook về sau sẽ khớp đơn cũ và cấp gói lần 2.
3. **Collection `refunds` và `cashierShiftClosures` có GHI nhưng KHÔNG NẠP khi khởi động** (`FirestoreSyncService.cs:144-160` thiếu 2 bảng này dù `SnapshotCollectionForWrite` ở dòng `445-446` có ghi): Mỗi lần server restart, dữ liệu hoàn tiền và chốt ca trong RAM bị mất trắng.
4. **Mất hoàn toàn vết chuyển khoản bất thường** (`StudioOperationsService.cs:1174-1182`): Khi tiền vào ngân hàng nhưng sai mã nội dung, chuyển thiếu tiền, chuyển sau khi hết hạn 10 phút (`Voided`), hoặc chuyển dư tiền — webhook chỉ trả lỗi (hoặc ghi đúng `FinalAmountVnd` bỏ qua tiền dư), **không lưu bản ghi `bankTransactions` nào** để kế toán/quản lý xử lý.
5. **`CloseCashierShift` cộng dồn toàn bộ đơn từ trước tới nay** (`StudioOperationsService.cs:1646-1652`): Không lọc theo khoảng thời gian của ca/ngày, cộng theo `PrimaryMethod` của đơn thay vì phương thức từng lần thu, không có trường tiền mặt thực kiểm đếm và không có bước quản lý xác nhận.
6. **Không có màn hình UI cho Công nợ, Hoàn tiền, Đối soát, Chốt ca:** Toàn bộ các hàm `CollectDebtPayment`, `ProposeRefund`, `ReviewRefund`, `ReconcileOrderWithBank`, `CloseCashierShift` chưa được gắn vào bất kỳ màn hình Razor nào.
7. **Sinh `orderId` theo `_store.RegistrationOrders.Count + 1`** (`StudioOperationsService.cs:1098, 1348`): Dễ trùng ID nếu có dữ liệu chưa đồng bộ hoặc xóa, gây ghi đè document trên Firestore (`SetOptions.MergeAll`).
8. **`ProcessedIdempotencyKeys` chỉ nằm trên RAM** (`InMemoryStudioStore.cs:179`): Mất khi server khởi động lại; nếu webhook retry sau restart sẽ không còn khóa chống trùng bền vững.
9. **Hạn QR 10 phút chỉ chạy bằng Timer ở trình duyệt** (`PackageRegistration.razor:608-643`): Nếu người dùng đóng tab ngay sau khi mở QR, đơn `PendingTransfer` treo vĩnh viễn trong DB không tự hủy.

---

## 2. Phân tích & Đề xuất Mô hình Dữ liệu

### 2.1. Có nên tách 3 khái niệm: Khoản phải thu – Lần thu – Công nợ?

**Kết luận: BẮT BUỘC PHẢI TÁCH.**
- **Khoản phải thu (Receivable / `registrationOrders`):** Đại diện cho *nghĩa vụ tài chính* phát sinh khi đăng ký gói tập (tổng học phí niêm yết, giảm giá, số phải trả `FinalAmountVnd`, hạn thanh toán, trạng thái nghĩa vụ).
- **Lần thu thực tế (Payment Ledger / `paymentTransactions`):** Đại diện cho *dòng tiền thực sự ra/vào* (append-only, **bất biến** — không sửa, không xóa). Một khoản phải thu có thể có $0, 1, \dots, n$ lần thu bằng nhiều phương thức khác nhau (VD: lần 1 tiền mặt tại quầy, lần 2 chuyển khoản QR, lần 3 bút toán hoàn tiền hoặc miễn giảm).
- **Công nợ (Debt / Balance):** Là **trạng thái dẫn xuất (computed)** từ chênh lệch giữa Khoản phải thu và tổng các Lần thu/Điều chỉnh đã xác nhận:
  $$\text{DebtAmount} = \max\left(0,\ \text{FinalAmount} - \sum \text{ConfirmedPayments} - \sum \text{ApprovedWaivers} + \sum \text{Reversals}\right)$$

Việc tách 3 khái niệm giải quyết triệt để: trả góp nhiều đợt, trộn nhiều phương thức thanh toán, đối soát tiền mặt/ngân hàng theo ca chính xác từng đồng, và dấu vết kiểm toán không thể chối cãi.

### 2.2. Sơ đồ quan hệ dữ liệu (Mermaid)

```mermaid
erDiagram
    MEMBERS ||--o{ RECEIVABLES : "phát sinh nghĩa vụ"
    MEMBERS ||--o{ PAYMENT_TRANSACTIONS : "thực hiện thanh toán"
    RECEIVABLES ||--o{ PAYMENT_TRANSACTIONS : "được thanh toán bởi (0..N)"
    RECEIVABLES ||--o{ PAYMENT_REQUESTS : "tạo phiên QR / yêu cầu CK"
    BANK_TRANSACTIONS ||--o| PAYMENT_TRANSACTIONS : "khớp tự động hoặc thủ công"
    PAYMENT_REQUESTS ||--o| BANK_TRANSACTIONS : "đối chiếu mã nội dung"
```

### 2.3. Cấu trúc các Collection đề xuất trên Firestore (Tinh gọn theo quy định đã chốt)

> Đã lược bỏ `financialApprovals`, `refunds` và `cashierShifts` vì SORA không dùng quy trình duyệt, không hoàn tiền, không đảo bút toán và theo dõi trực tiếp theo tháng.

#### 1. `receivables` (Nâng cấp từ `registrationOrders` — Khoản phải thu)
| Trường | Kiểu | Mô tả |
|---|---|---|
| `id` | string | Mã duy nhất không phụ thuộc `Count` (VD: `RCV-20261231-A9F2`) |
| `branchId`, `memberId`, `memberNameSnapshot` | string | Chi nhánh & học viên (denormalize tên/SĐT để hiển thị bảng công nợ không cần join) |
| `packageDefinitionId`, `packageName`, `createdMemberPackageId` | string | Gói tập liên kết (cấp ngay khi đăng ký, không chặn theo tỷ lệ trả trước) |
| `tuitionAmountVnd`, `discountAmountVnd`, `finalAmountVnd` | long | Học phí gốc, giảm giá/voucher, tổng phải thu |
| `paidAmountVnd`, `remainingDebtVnd` | long | Tổng đã thu, **nợ còn lại** (cập nhật nguyên tử trong Transaction) |
| `status` | enum | `PendingPayment`, `PartiallyPaid`, `PaidFull`, `Voided` |
| `isDebtOpen` | bool | Cờ boolean phục vụ query nhanh danh sách đang có nợ (`where isDebtOpen == true`) |
| `createdBy`, `createdAtUtc`, `updatedAtUtc` | meta | Dấu vết tạo & cập nhật |

#### 2. `paymentTransactions` (Sổ cái lần thu — **BẤT BIẾN / APPEND-ONLY**)
| Trường | Kiểu | Mô tả |
|---|---|---|
| `id` | string | Mã giao dịch duy nhất (`PAY-20261231-XXXX`) |
| `branchId`, `receivableId`, `memberId`, `memberNameSnapshot` | string | Liên kết khoản phải thu & học viên |
| `monthKey` | string | Khóa tháng dạng `yyyy-MM` (VD: `2026-12`) phục vụ lọc & tổng hợp theo tháng cực nhanh |
| `amountVnd` | long | Số tiền thực thu (> 0) |
| `method` | enum | `Cash`, `VietQrTransfer`, `CardPos`, `BankTransferManual` |
| `referenceCode` | string | Mã biên nhận / mã phiên QR / mã giao dịch ngân hàng |
| `bankTransactionId` | string? | Trỏ tới bản ghi `bankTransactions` nếu thu qua chuyển khoản |
| `note` | string | Ghi chú giao dịch (tùy chọn) |
| `performedBy`, `performedByRole` | string | Người lập, vai trò (hoặc `BankWebhook`) |
| `occurredAtUtc` | timestamp | Thời điểm thực tế phát sinh giao dịch |

#### 3. `paymentRequests` (Yêu cầu chuyển khoản / Phiên QR)
- Tách riêng khỏi `receivables` để 1 khoản phải thu có thể tạo nhiều mã QR (VD: đợt 1 trả một phần, đợt 2 trả phần nợ còn lại, hoặc tạo lại QR khi hết hạn) mà **không bao giờ tạo trùng đơn hàng**.
- Trường chính: `id`, `receivableId`, `memberId`, `branchId`, `sessionCode` (VD `SORA3112A9F2`), `expectedAmountVnd`, `status` (`Pending`, `Completed`, `Expired`, `Cancelled`, `Underpaid`, `Overpaid`), `expiresAtUtc`, `createdBy`, `createdAtUtc`.

#### 4. `bankTransactions` (Nhật ký biến động số dư từ Webhook — **BẤT BIẾN**)
- Mọi webhook tiền vào đều **bắt buộc ghi vào `bankTransactions` trước** với `documentId = "bank_" + externalTransactionId` (chống trùng bền vững trên Firestore, không mất khi server restart).
- Trường chính: `id` (= `externalTransactionId`), `monthKey` (`yyyy-MM`), `amountVnd`, `content`, `bankAccount`, `receivedAtUtc`, `matchStatus` (`AutoMatched`, `Unmatched`, `AmountMismatch`, `ExpiredSession`, `ManualMatched`, `Ignored`), `matchedPaymentRequestId`, `matchedPaymentTransactionId`, `resolvedBy`, `resolvedNote`.

### 2.4. Số dư nợ trên hồ sơ học viên & Đối chiếu định kỳ

- Thêm các trường tổng hợp vào document `members/{memberId}`:
  - `totalDebtVnd` (long): Tổng nợ hiện tại của học viên.
  - `overdueDebtVnd` (long): Tổng nợ đã quá hạn.
  - `nearestDebtDueDate` (date?): Ngày đến hạn gần nhất.
  - `isBookingBlockedByDebt` (bool): Cờ chặn đặt lịch khi quá ngưỡng.
  - `debtUpdatedAtUtc` (timestamp).
- **Cập nhật nguyên tử bằng Firestore Transaction (`RunTransactionAsync`):** Mỗi khi ghi 1 `paymentTransaction` mới (thu tiền, đảo bút toán, miễn giảm), server thực thi **1 Firestore Transaction duy nhất** thực hiện đồng thời:
  1. Đọc `receivables/{receivableId}` và `members/{memberId}`.
  2. Kiểm tra điều kiện hợp lệ (không thu vượt quá `remainingDebtVnd`, chưa trùng `bankTransactionId`).
  3. Tạo `paymentTransactions/{payId}` (và cập nhật `bankTransactions`/`paymentRequests` nếu có).
  4. Cập nhật `paidAmountVnd`, `remainingDebtVnd`, `status`, `isDebtOpen` trên `receivables/{receivableId}`.
  5. Cập nhật `totalDebtVnd`, `nearestDebtDueDate`, `isBookingBlockedByDebt` trên `members/{memberId}`.
- **Đối chiếu định kỳ (Reconciliation Job):** Chạy 1 lần/ngày vào cuối ngày (hoặc nút "Kiểm tra cân đối sổ" cho Quản lý):
  - Với mỗi `receivable` có `isDebtOpen == true` hoặc phát sinh giao dịch trong ngày: tính lại tổng từ `paymentTransactions` của `receivableId` đó, so với `paidAmountVnd`/`remainingDebtVnd`.
  - Với mỗi `member` có `totalDebtVnd > 0`: so với tổng `remainingDebtVnd` của các `receivables` đang mở.
  - Nếu phát hiện lệch → tạo cảnh báo `AuditLog` + `StaffAlert` mức `Critical`, không tự ý ghi đè âm thầm.

### 2.5. Tối ưu chi phí đọc (Read Cost) trên Firestore

Hiện tại hệ thống từng chạm quota đọc miễn phí (`FirestoreSyncService.cs:135-140`). Thiết kế mới đảm bảo chi phí đọc cực thấp:
- **Màn hình Công nợ:** Query duy nhất `receivables` với điều kiện `where("branchId", "==", branchId).where("isDebtOpen", "==", true).orderBy("dueDate")` + phân trang `Limit(20)`. **Không quét `paymentTransactions` hay toàn bộ `receivables` đã trả xong.**
- **Hồ sơ học viên / Kiểm tra chặn đặt lịch:** Đọc thẳng trường `totalDebtVnd` và `isBookingBlockedByDebt` trên `members/{memberId}` (0 lượt đọc thêm).
- **Tab Lịch sử thu tiền:** Query `paymentTransactions` theo `branchId` + khoảng ngày `occurredAtUtc` + `Limit(25)` với cursor phân trang (`StartAfter`).
- **Tóm tắt đầu trang (KPI):** Duy trì document tổng hợp theo ngày `dailyFinancialStats/{branchId}_{yyyyMMdd}` cập nhật cộng dồn trong cùng Transaction thu tiền → đọc KPI ngày chỉ tốn **1 read** thay vì quét hàng trăm giao dịch.

---

## 3. Phân tích Luồng Nghiệp vụ Chi tiết

### 3.1. Thu tiền tại quầy (Tiền mặt / POS)

1. Lễ tân tìm học viên (tên/SĐT) → chọn **Tạo khoản đăng ký gói mới** hoặc chọn **Khoản công nợ đang mở**.
2. Hệ thống tính tự động `TuitionAmountVnd`, ưu đãi tự động (`StudioPromotion`), `Voucher` (nếu có) → hiển thị `FinalAmountVnd` hoặc `RemainingDebtVnd`.
3. Lễ tân nhập **Số tiền thực nhận** (`amountVnd` ≥ 0, có thể bằng 0đ nếu ghi nợ 100%, không yêu cầu tỷ lệ tối thiểu), chọn **Phương thức** (`Cash` / `CardPos`).
4. Nếu `amountVnd < remainingDebtVnd`:
   - Áp dụng cho **tất cả các gói tập** (không giới hạn loại gói hay giá trị).
   - Phần chênh lệch tự động chuyển thành công nợ (`remainingDebtVnd = finalAmountVnd - amountVnd`), **không bắt buộc nhập hạn thanh toán** (`dueDate` để trống, chỉ điền nếu khách tự hẹn ngày).
5. Bấm xác nhận → Server chạy **Firestore Transaction**:
   - Tạo `receivable` (nếu đơn mới) hoặc khóa đọc `receivable` cũ.
   - Nếu `amountVnd > 0`, ghi 1 bản ghi `paymentTransactions` (`entryType = Collection`).
   - Cập nhật `paidAmountVnd`, `remainingDebtVnd`, `status` (`PaidFull` hoặc `PartiallyPaid`), `isDebtOpen`.
   - Cập nhật `members.totalDebtVnd`.
   - Nếu là đơn mới → cấp ngay `MemberPackage` + ghi `SessionLedgerEntry` (không chặn theo tỷ lệ 50%).
   - Ghi `AuditLog`.
6. Hiển thị / in biên nhận (có mã giao dịch `PAY-...` nếu có thu tiền, số tiền đợt này, tổng đã đóng và nợ còn lại).

**Trường hợp ngoại lệ:**
- Thu vượt quá số nợ còn lại → Server chặn, báo lỗi rõ số nợ tối đa.
- Bấm nút xác nhận 2 lần (double-click) → Chặn bằng `idempotencyKey` sinh từ client cho mỗi lần mở form xác nhận.

### 3.2. Thu bằng Chuyển khoản ngân hàng (QR động + Webhook)

1. Lễ tân (hoặc Học viên tự mua trên web) chọn khoản cần thu (đơn mới hoặc đợt trả nợ) và nhập số tiền muốn thanh toán đợt này (`expectedAmountVnd`).
2. Server tạo bản ghi `paymentRequests` (mã `SORA{ddMM}{4HEX}`, `expiresAtUtc = now + 15 phút`), trả về ảnh VietQR gắn sẵn số tiền + nội dung CK.
3. Khi tiền về tài khoản ngân hàng, cổng webhook gọi `POST /api/payments/webhook`:
   - **Bước đầu tiên bắt buộc:** Ghi vào `bankTransactions/{externalTransactionId}` (nếu doc đã tồn tại → trả `200 OK DUPLICATE`, chống trùng tuyệt đối kể cả sau restart).
   - Tìm `paymentRequests` theo mã nội dung:
     - **Trường hợp chuẩn (`status == Pending` và `amount == expectedAmountVnd`):** Chạy Transaction → tạo `paymentTransactions`, cập nhật `receivable` & `member.totalDebtVnd`, kích hoạt gói (nếu đủ ngưỡng), đánh dấu `paymentRequest = Completed`, `bankTransaction = AutoMatched`.
     - **Tiền về thiếu (`amount < expectedAmountVnd`):** KHÔNG bỏ qua! Vẫn lưu `bankTransactions` với `matchStatus = AmountMismatch` và đẩy vào hàng đợi **Đối soát / Chuyển khoản chờ xử lý** để Quản lý/Lễ tân chọn: (a) Ghi nhận thanh toán một phần theo đúng số tiền thực nhận và giữ phần thiếu thành công nợ, hoặc (b) Chờ khách chuyển bù.
     - **Tiền về dư (`amount > expectedAmountVnd`):** Ghi nhận đúng số tiền thực nhận vào `bankTransactions` (`AmountMismatch`), chỉ khấu trừ tối đa bằng `remainingDebtVnd` trên `receivable`, phần chênh lệch dư ghi nhận rõ để hoàn trả hoặc cộng ví/chuyển khoản sau khi Quản lý xác nhận (tuyệt đối không "làm tròn bỏ qua" tiền dư như hiện tại).
     - **Không khớp mã nội dung / Sai người:** Lưu `bankTransactions` với `matchStatus = Unmatched` → hiển thị trong tab **Đối soát** để Quản lý gán thủ công vào đúng `receivable` (có ghi `AuditLog`).
     - **Tiền về sau khi QR hết hạn (`Expired`):** Lưu `bankTransactions` với `matchStatus = ExpiredSession`, liên kết sẵn gợi ý `receivableId` để Quản lý duyệt khớp 1 nút bấm (tránh khách đã chuyển tiền mà hệ thống từ chối).
     - **Nhân viên xác nhận thủ công trên modal QR:** Phải chuyển trạng thái chính `paymentRequest` đó sang `Completed` (kèm ghi chú xác nhận thủ công) chứ **không tạo đơn mới**; nếu webhook về sau sẽ thấy `paymentRequest` đã `Completed` và đánh dấu đối chiếu khớp thay vì cấp gói lần 2.

### 3.3. Quản lý Công nợ & Theo dõi theo tháng

- **Theo dõi công nợ linh hoạt (không có hạn bắt buộc, không duyệt, không hoàn tiền, không đảo bút toán):**
  - Tất cả các gói tập đều được ghi nợ với mọi mức trả trước (từ 0đ), không có hạn trả mặc định và không tự động chặn đặt lịch lớp.
  - Khi học viên đóng thêm tiền nợ (1 lần hoặc nhiều lần, bằng tiền mặt hay chuyển khoản QR), lễ tân/quản lý bấm **Thu nợ** ngay trên dòng công nợ → ghi thêm 1 `paymentTransaction` mới (bất biến) và tự động giảm `remainingDebtVnd` + `members.totalDebtVnd`.
  - Lễ tân/Quản lý có thể bấm **Gửi nhắc nợ thủ công** khi cần (ghi `NotificationLog`).
- **Theo dõi & đối soát theo tháng (thay thế chốt ca):**
  - Mọi `paymentTransactions` và `bankTransactions` đều gắn `monthKey` (`yyyy-MM`).
  - Hệ thống hiển thị trực tiếp tổng thực thu trong tháng (tách Tiền mặt / Chuyển khoản), tổng công nợ đang mở và danh sách giao dịch chuyển khoản chưa khớp để Quản lý đối chiếu với sao kê ngân hàng theo tháng.
- **Gỡ bỏ ràng buộc cũ trong code:** Bỏ kiểm tra ép tối thiểu 50% học phí tại `StudioOperationsService.cs:1330-1333` và bỏ gán mặc định `DebtDueDate = +14 ngày` tại `StudioOperationsService.cs:1352`.

---

## 4. Phân tích Quyền & Bảo mật

### 4.1. Thực trạng kiểm tra quyền phía Server

- **Điểm tốt:** Mọi service trong `Infrastructure/Services` đều chạy phía Server (Blazor Server) và gọi `PermissionMatrix.EnforceRead` / `EnforceWrite` / `CanApprove` trước khi thao tác dữ liệu.
- **Lỗ hổng bảo mật cần khắc phục ngay:**
  1. **Lỗ hổng phân quyền `Member` trên `SalesAndPayment`** (`PermissionMatrix.cs:54`, `PackageRegistration.razor:201`, `StudioOperationsService.cs:1295-1335`): `Member` được phép gọi `RegisterPackageAndPay` với `PaymentMethod.Cash` (tự xác nhận đã thu tiền mặt tại quầy và nhận buổi tập!). **Bắt buộc:** Chặn tuyệt đối `UserRole.Member` gọi `RegisterPackageAndPay`; học viên chỉ được phép gọi `CreatePendingBankTransferOrder` (tạo QR) và chỉ được kích hoạt gói khi **Webhook ngân hàng** xác nhận.
  2. **Thiếu vai trò Kế toán (`Accountant`) hoặc tách quyền xem doanh thu/đối soát:** Hiện `PermissionMatrix.cs:15` gộp Kế toán vào `Manager` (nên người đối soát sổ sách có toàn quyền sửa lịch, xóa tài khoản, đổi cấu hình). Nếu studio có nhân sự kế toán riêng, nên thêm vai trò `Accountant` với quyền đọc doanh thu, đối soát, duyệt chốt ca, xuất báo cáo nhưng không sửa dữ liệu vận hành.
  3. **Kiểm tra thao tác duyệt:**
     - `ReviewRefund` (`StudioOperationsService.cs:1544`) đã kiểm tra `PermissionMatrix.CanApprove(role, RefundAndSpecialDiscount)` (chỉ `Manager`) và có ghi `AuditLog`.
     - Chưa có chức năng duyệt **gia hạn nợ**, **miễn giảm nợ**, **đảo bút toán**, **ký chốt ca** → khi xây dựng mới, bắt buộc dùng `PermissionMatrix.CanApprove` ở tầng Application và ghi `AuditLog` đầy đủ.
  4. **Khả năng client tự sửa số dư nợ / trạng thái thanh toán:**
     - Qua giao diện Blazor Server: Client không ghi trực tiếp Firestore, nhưng mọi hàm service nhận DTO từ UI phải **tự tính lại giá và kiểm tra số dư ở server** (không tin `FinalVnd` từ client; hiện `RegisterPackageAndPay` đã tự gọi lại `CalculateRegistrationPrice` ở dòng 1323 — điểm tốt).
     - **Cần kiểm tra thêm:** Xác minh trực tiếp Firestore Security Rules trên Firebase Console (`sora-pilates-1d050`) đang từ chối toàn bộ truy cập từ client SDK, vì file `appsettings.json` có chứa `Firebase:WebApiKey` (đã ghi nhận tại `QA_LOG.md` mục `SEC-005`).

---

## 5. Danh sách Rủi ro (Phân loại theo mức độ ưu tiên)

| Mã | Mức độ | Rủi ro | Bằng chứng trong mã | Ảnh hưởng |
|---|---|---|---|---|
| **FIN-01** | **Nghiêm trọng** | Hội viên (`Member`) tự chọn `Thu tại quầy` và tự cấp gói tập miễn phí | `PackageRegistration.razor:201`, `PermissionMatrix.cs:54`, `StudioOperationsService.cs:1295-1335` | Thất thoát doanh thu trực tiếp, gian lận buổi tập |
| **FIN-02** | **Nghiêm trọng** | Bấm xác nhận thủ công trên modal QR tạo đơn trùng với đơn `PendingTransfer`, Webhook về sau cấp gói 2 lần | `PackageRegistration.razor:689-698`, `StudioOperationsService.cs:1165-1267` | Cấp đôi buổi tập, ghi trùng doanh thu |
| **FIN-03** | **Nghiêm trọng** | Không lưu `PaymentTransaction` (bảng `payments` trống); cộng dồn trực tiếp lên `order.PaidAmountVnd` | `PaymentAndVoucherEntities.cs:225-259`, `StudioOperationsService.cs:1351, 1466` | Mất dấu vết từng lần thu, sai phương thức thanh toán khi trả nhiều đợt, không đối soát được két |
| **FIN-04** | **Nghiêm trọng** | Mất hoàn toàn vết chuyển khoản bất thường (sai nội dung, thiếu tiền, dư tiền, quá hạn 10 phút) | `StudioOperationsService.cs:1174-1182, 1218` | Tiền đã vào ngân hàng nhưng mất dấu trong hệ thống, khách khiếu nại khó đối chiếu |
| **FIN-05** | **Cao** | `refunds` và `cashierShiftClosures` không được nạp lại khi server khởi động | `FirestoreSyncService.cs:144-160` vs `445-446` | Mất lịch sử hoàn tiền & chốt ca trên RAM sau mỗi lần deploy/restart |
| **FIN-06** | **Cao** | Không dùng Firestore Transaction đa bảng & `ProcessedIdempotencyKeys` chỉ nằm trên RAM | `FirestoreSyncService.cs:370-385`, `InMemoryStudioStore.cs:179` | Lệch giữa gói tập và phiếu thu khi crash; webhook retry sau restart mất khóa chống trùng |
| **FIN-07** | **Cao** | `CloseCashierShift` cộng dồn toàn bộ lịch sử thay vì theo ca, không có kiểm đếm tiền mặt và duyệt | `StudioOperationsService.cs:1639-1673` | Số liệu chốt ca hoàn toàn sai lệch |
| **FIN-08** | **Trung bình** | Sinh `orderId` theo `RegistrationOrders.Count + 1` | `StudioOperationsService.cs:1098, 1348` | Nguy cơ trùng ID và ghi đè document trên Firestore |
| **FIN-09** | **Trung bình** | Đơn `PendingTransfer` treo vĩnh viễn nếu khách đóng trình duyệt trước khi hết 10 phút | `PackageRegistration.razor:608-643` | Rác dữ liệu chờ thanh toán, dễ khớp nhầm sau này |
| **FIN-10** | **Cần kiểm tra thêm** | Chưa rõ cấu hình Firestore Security Rules trên Firebase Console | Không có file `firestore.rules` trong repo | Nếu Rules đang mở, client có thể sửa trực tiếp dữ liệu |

---

## 6. Quy định nghiệp vụ đã chốt toàn bộ (31/12/2026)

1. **Gói tập được phép ghi nợ:** **Tất cả các gói tập** đều được ghi nợ.
2. **Tỷ lệ thanh toán tối thiểu:** **Không yêu cầu** (thu từ 0đ vẫn kích hoạt gói tập; gỡ quy định 50% cũ).
3. **Hạn thanh toán công nợ & Chặn đặt lịch:** **Không có hạn bắt buộc**, không tự động quá hạn hay chặn đặt lớp.
4. **Duyệt / Hoàn tiền / Đảo bút toán:** **Không dùng** quy trình phê duyệt, **không có hoàn tiền**, **không đảo bút toán** (giữ sổ thu `paymentTransactions` bất biến, ghi nhận đúng các lần thu thực tế).
5. **Đối soát & Báo cáo:** **Không cần chốt theo ca** — toàn bộ giao dịch thu tiền, chuyển khoản và công nợ hiển thị và tổng hợp trực tiếp **theo tháng** trên hệ thống.
6. **Phân quyền:** **Không cần vai trò Kế toán** — giữ nguyên 4 vai trò hiện có (`Manager`, `Staff`, `Instructor`, `Member`).
7. **Chuyển khoản QR:** Miễn phí chuyển khoản; mã QR có hiệu lực **15 phút**, mọi biến động số dư từ Webhook (kể cả chuyển muộn / lệch tiền / sai nội dung) đều lưu vào `bankTransactions` để xử lý 1 chạm không bỏ sót.

---

## 7. Đề xuất Cấu trúc Màn hình & Phân quyền (Bản tinh gọn)

### 7.1. Màn hình Trung tâm Thu tiền & Công nợ (`/payments`)

Gộp và nâng cấp thành 1 trung tâm tài chính gọn nhẹ, theo dõi theo tháng:
- **Thanh tóm tắt đầu trang (chọn Tháng `MM/yyyy`):** Thực thu trong tháng (tách **Tiền mặt** / **Chuyển khoản**), Tổng **Công nợ đang mở** (toàn studio), Số giao dịch **Chuyển khoản chờ khớp**.
- **4 Tab chức năng:**
  1. **Thu tiền & Đăng ký gói** *(Nâng cấp từ `PackageRegistration.razor`)*: Bán gói mới, cho phép nhập **số tiền thực nhận** (thu đủ, thu một phần, hoặc 0đ ghi nợ) — áp dụng cho mọi gói.
  2. **Chờ thanh toán & CK lệch** *(Làm mới)*: Danh sách phiên QR đang chờ (`paymentRequests`) + các giao dịch `bankTransactions` bị lệch tiền / sai nội dung / chuyển sau khi QR hết hạn để Quản lý/Lễ tân khớp thủ công 1 chạm.
  3. **Công nợ** *(Làm mới)*: Danh sách tất cả khoản nợ đang mở (`isDebtOpen == true`), tìm theo tên/SĐT; bấm **Thu nợ** mở **panel thu tiền ngay tại chỗ** (không chuyển trang), hỗ trợ thu tiền mặt hoặc tạo QR trả nợ.
  4. **Lịch sử giao dịch theo tháng** *(Nâng cấp từ Tab 2 `PackageRegistration.razor`)*: Hiển thị toàn bộ lần thu (`paymentTransactions`) theo tháng đã chọn, lọc theo phương thức (Tiền mặt / Chuyển khoản), tải biên nhận và xuất Excel (`.csv`).

### 7.2. Hồ sơ Học viên (`MemberDetail.razor`) — Bổ sung Tab "Thanh toán & Công nợ"

- Bổ sung tab thứ 5 **`Payments` (Thanh toán & Công nợ)** hiển thị: Tổng nợ hiện tại (`totalDebtVnd`), danh sách gói đã đăng ký & số nợ từng gói (`receivables`), lịch sử từng lần thu (`paymentTransactions`), nút **Thu nợ ngay** (mở panel) và tải biên nhận.

### 7.3. Bảng tổng hợp màn hình

| Màn hình / Khu vực | Trạng thái hiện tại | Đề xuất |
|---|---|---|
| `PackageRegistration.razor` (`/payments/register`) | Đã có (bán gói + lịch sử đơn) | **Gộp & mở rộng** thành Trung tâm Thu tiền & Công nợ (`/payments`, giữ route `/payments/register`) |
| Tab `Chờ thanh toán & CK lệch` | Chưa có | **Làm mới** |
| Tab `Công nợ` + Panel thu nợ nhanh | Chưa có | **Làm mới** |
| `MemberDetail.razor` — Tab `Thanh toán & Công nợ` | Chưa có | **Làm mới** |
| `VoucherManagement.razor` | Đã có đầy đủ | **Giữ nguyên** |
| `ReportsHub.razor` | Đã có | **Cập nhật nguồn dữ liệu** tổng hợp thực thu theo tháng từ `paymentTransactions` |

### 7.4. Ma trận phân quyền tài chính (4 vai trò hiện có)

| Chức năng | Quản lý (`Manager`) | Lễ tân (`Staff`) | HLV (`Instructor`) | Học viên (`Member`) |
|---|---|---|---|---|
| Tự mua gói / trả nợ qua QR động (Webhook kích hoạt) | Có | Có | Không | **Có (chỉ QR)** |
| Thu tiền tại quầy (Tiền mặt / POS) & Ghi nợ | Có | Có | Không | **Cấm tuyệt đối** |
| Thu thêm công nợ (Tiền mặt / QR) | Có | Có | Không | Chỉ trả nợ của mình qua QR |
| Khớp chuyển khoản lệch / sai nội dung | Có | Có (ghi AuditLog) | Không | Không |
| Xem lịch sử thu tiền theo tháng & Xuất Excel | Có | Có | Không | Chỉ xem lịch sử của mình |
| Xem báo cáo doanh thu tổng & Audit Log | Có | Không | Không | Không |

---

## 8. Lộ trình Triển khai Tinh gọn (3 Giai đoạn, không gián đoạn thu tiền hiện tại)

### Giai đoạn 1 — Vá khẩn cấp lỗ hổng sai tiền & bảo mật (1–2 ngày)
1. **Chặn `Member` gọi thu tiền tại quầy** ở cả UI (`PackageRegistration.razor`) và Server (`RegisterPackageAndPay`).
2. **Sửa lỗi tạo đơn trùng trên modal QR**: Khi nhân viên bấm "Đã nhận tiền" thủ công, chuyển chính đơn `PendingTransfer` hiện tại sang `PaidFull` (không tạo đơn mới).
3. **Đổi cơ chế sinh `orderId`** sang định dạng không trùng (timestamp + random) thay vì `Count + 1`.
4. **Gỡ bỏ giới hạn 50% và hạn 14 ngày** trong `StudioOperationsService.cs:1330-1352`.
5. **Kiểm tra & khóa Firestore Security Rules** trên Firebase Console.

### Giai đoạn 2 — Chuẩn hóa Sổ cái `paymentTransactions`, `paymentRequests`, `bankTransactions` & Transaction (3–4 ngày)
1. Thêm entity & collection `paymentTransactions` (có `monthKey`), `paymentRequests`, `bankTransactions`, và trường `totalDebtVnd` trên `members`.
2. Backfill 1 lần từ `registrationOrders` cũ sang `paymentTransactions` và tính `members.totalDebtVnd` để bảo toàn dữ liệu hiện có.
3. Dùng **Firestore Transaction (`RunTransactionAsync`)** cho mọi thao tác thu tiền / thu nợ / khớp webhook; lưu mọi webhook vào `bankTransactions/{externalTransactionId}` để chống trùng bền vững và không mất vết chuyển khoản bất thường.
4. Tự động đánh dấu hết hạn `paymentRequests` sau 15 phút ở phía server.

### Giai đoạn 3 — Giao diện Trung tâm Thu tiền & Công nợ theo tháng + Hồ sơ Học viên (3–4 ngày)
1. Nâng cấp `PackageRegistration.razor` thành Trung tâm Thu tiền & Công nợ (4 tab + bộ lọc tháng + KPI thực thu tháng & tổng công nợ + cho phép nhập số tiền thu một phần/0đ).
2. Xây dựng tab **Chờ thanh toán & CK lệch** và tab **Công nợ** với **panel thu nợ nhanh** không chuyển trang.
3. Thêm tab **Thanh toán & Công nợ** vào `MemberDetail.razor` và cập nhật `ReportsHub.razor` tính doanh thu thực thu theo tháng từ `paymentTransactions`.
