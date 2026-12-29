# Hướng Dẫn Sao Lưu & Khôi Phục Dữ Liệu — SORA Pilates & Yoga (`DATA-004`)

## 1. Thông tin hạ tầng
- **Firebase / Firestore Project:** `sora-pilates-1d050`
- **Database ID:** `sorapilates`
- **Ứng dụng Web:** Render.com (Docker `.NET 10`)

## 2. Sao lưu Firestore định kỳ (Khuyến nghị hằng ngày)
1. Mở **Google Cloud Console** → chọn project `sora-pilates-1d050` → **Firestore** → chọn database `sorapilates`.
2. Chọn mục **Import/Export** → **Schedule exports** (hoặc chạy bằng `gcloud` CLI):
   ```bash
   gcloud firestore export gs://<TEN-BUCKET-BACKUP-SORA>/backups/$(date +%Y-%m-%d) \
     --project=sora-pilates-1d050 \
     --database=sorapilates
   ```
3. Bật **Point-in-Time Recovery (PITR)** trong cài đặt Firestore để có thể khôi phục dữ liệu về bất kỳ phút nào trong vòng 7 ngày gần nhất.
4. Lưu giữ bản sao lưu tối thiểu **30 ngày** (thiết lập Lifecycle Rule tự xóa trên Cloud Storage bucket sau 30 ngày để tối ưu chi phí).

## 3. Sao lưu Nhật ký hệ thống (Audit Log `.txt`)
- Container Render sử dụng ổ đĩa tạm (ephemeral), nên tệp cục bộ `logs/sora-audit-log.txt` sẽ được tạo lại sau mỗi lần deploy.
- Toàn bộ bản ghi nhật ký vẫn được lưu trên collection `auditLogs` của Firestore. Cuối mỗi tháng, Quản lý vào trang **Duyệt xóa hồ sơ & Tải nhật ký hệ thống** (`/audit`) → bấm **`Tải tệp nhật ký (.txt)`** để lưu trữ ngoại tuyến.

## 4. Quy trình Khôi phục (Disaster Recovery)
1. Dừng dịch vụ Web trên Render (Suspend service) để tránh ghi đè trong khi khôi phục.
2. Khôi phục dữ liệu từ Cloud Storage vào Firestore:
   ```bash
   gcloud firestore import gs://<TEN-BUCKET-BACKUP-SORA>/backups/<NGAY-CAN-KHOI-PHUC> \
     --project=sora-pilates-1d050 \
     --database=sorapilates
   ```
3. Kiểm tra lại các biến môi trường bắt buộc trên Render trước khi bật lại:
   - `Jwt__SecretKey` (tối thiểu 32 ký tự bí mật)
   - `Ops__HealthKey` (khóa nội bộ tối thiểu 16 ký tự để xem chi tiết `/api/health` và gọi `/api/health/resync`)
   - `GOOGLE_APPLICATION_CREDENTIALS` = `/etc/secrets/firebase-adminsdk.json` (hoặc `FIREBASE_SERVICE_ACCOUNT_JSON`)
4. Bật lại dịch vụ Web và kiểm tra `GET /api/health` kèm header `X-Ops-Key` để xác nhận `firestoreConnected: true` và `counts` khớp bản sao lưu.

