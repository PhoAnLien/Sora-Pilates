# DESIGN.md — SORA Pilates & Yoga

> File này là "đề bài thiết kế" của website. AI agent phải đọc toàn bộ trước khi viết hoặc sửa bất kỳ giao diện nào. Khi có mâu thuẫn giữa file này và thói quen mặc định của AI, **file này thắng**.

---

## 0. Cách làm việc (dành cho AI agent)

1. Đọc hết file này, rồi tóm tắt lại bằng 5 ý ngắn trước khi làm.
2. Với mỗi trang hoặc section mới: đề xuất **2 hướng bố cục** bằng ASCII wireframe, chọn 1 và nêu lý do trong 1 câu. Sau đó mới code.
3. Mọi màu, font, khoảng cách, bo góc phải lấy từ **design tokens ở mục 10**. Không hard-code giá trị lẻ trong component.
4. Xong mỗi phần, tự đối chiếu **mục 12 (Điều cấm)** và **mục 13 (Checklist)**, rồi liệt kê các file đã sửa.
5. **Khi áp dụng lên web đã có:** giữ nguyên logic, dữ liệu, routing và nội dung. Chỉ đổi lớp trình bày (tokens → component dùng chung → bố cục section → chi tiết). Không thêm thư viện UI mới.

---

## 1. Thương hiệu và ý tưởng thiết kế

**Đây là gì:** SORA là phòng tập Pilates & Yoga. Thông điệp thương hiệu (lấy từ poster): *"một không gian tập luyện chất lượng, nơi mỗi người được chăm sóc cho thân – tâm – trí."*

**Người xem:** người đi làm, ưu tiên sức khỏe và sự cân bằng, thường xem web bằng điện thoại, muốn biết nhanh: lớp nào, lịch nào, ở đâu, đặt chỗ thế nào. Một nhóm nhỏ khác là ứng viên đang xem trang tuyển dụng.

**Ý tưởng chủ đạo: "Ánh sáng buổi sớm trong phòng tập."**
Logo là mặt trời nhô lên sau một vòng cung và đường chân trời mềm. Poster là không gian sáng, có cửa vòm, cây xanh, nắng xiên, bóng lá. Website phải cho cảm giác **yên, sáng, thoáng, ấm, chậm rãi** như bước vào phòng tập lúc bình minh, không phải trang bán hàng ồn ào.

**Ba họa tiết nhận diện (lấy từ logo và ảnh thật của thương hiệu):**
- **Vòm cửa (arch):** khung ảnh có đỉnh bo tròn hoàn toàn, đáy phẳng.
- **Mặt trời:** một hình tròn phẳng màu vàng cam, nhô lên sau vòm hoặc đường chân trời.
- **Đường chân trời:** hai nét sóng mảnh (olive và taupe) như trong logo, dùng làm đường phân cách.

**Một điểm nhớ duy nhất:** mặt trời mọc sau khung vòm ở hero. Mọi phần còn lại giữ yên, nhiều khoảng trắng, không cạnh tranh với điểm này.

**Tính cách:** điềm tĩnh, ấm áp, chỉn chu. Sang nhưng không phô.

---

## 2. Màu sắc

Bảng màu lấy từ logo và poster. **Màu chủ đạo là xanh olive, không phải cam.** Cam đồng chỉ xuất hiện ở họa tiết mặt trời/vòng cung và một ít link chữ.

| Token | Hex | Vai trò |
|---|---|---|
| `cream` | `#F6EEE2` | Nền trang chính |
| `ivory` | `#FCF8F0` | Bề mặt nâng nhẹ: panel, form, thẻ nổi |
| `sand` | `#EADFCB` | Nền section nhấn nhẹ, hover của nút phụ |
| `olive` | `#4A5232` | Màu thương hiệu: tiêu đề, nút chính, icon |
| `olive-deep` | `#343B22` | Chữ nội dung, hover nút chính, nền footer và khối tuyển dụng |
| `muted` | `#5F6448` | Chữ phụ, chú thích |
| `sage` | `#7C8560` | Viền ô nhập, icon phụ, nét sóng |
| `gold` | `#BC9250` | Viền mảnh, đường kẻ, viền vòng tròn logo (chỉ trang trí) |
| `gold-deep` | `#8A6A2E` | Chữ vàng cỡ lớn (≥ 24px) |
| `copper` | `#B7641E` | Vòng cung và họa tiết đồ họa lớn |
| `copper-text` | `#9A4F17` | Link và chữ nhấn nhỏ trên nền sáng |
| `sun` | `#E5A85A` | Hình mặt trời, điểm nhấn đồ họa lớn |
| `taupe` | `#B8A98C` | Nét sóng thứ hai, đường kẻ nhạt |

**Tỉ lệ sử dụng:** nền sáng (cream, ivory, sand) khoảng 70%, olive khoảng 20%, các màu nhấn (gold, copper, sun) tối đa 10%.

**Tương phản đã kiểm tra (WCAG):**
- `olive-deep` trên `cream`: 10.2 · `olive` trên `cream`: 7.2
- `muted` trên `cream`: 5.4, trên `ivory`: 5.8, trên `sand`: 4.7
- `copper-text` trên `cream`: 5.2, trên `ivory`: 5.7, trên `sand`: 4.5
- `cream` trên `olive`: 7.2 · `cream` trên `olive-deep`: 10.2 · `sun` trên `olive-deep`: 5.6
- `gold-deep` trên `cream`: 4.4 → chỉ dùng cho chữ ≥ 24px hoặc chữ đậm ≥ 19px
- `gold` trên `cream`: 2.5 → **không dùng làm chữ**, chỉ làm đường kẻ, viền, họa tiết
- `sage` trên `cream`: 3.4 → dùng cho viền ô nhập và icon, không dùng làm chữ

### Quy tắc về gradient
- **Không dùng gradient** cho nền trang, nền section, nút, thẻ, chữ, viền hay bóng.
- Không dùng hiệu ứng glow, blur màu, "mesh" hay "aurora".
- **Ngoại lệ duy nhất:** hình mặt trời ở hero được phép có chuyển sắc rất nhẹ giữa `#EBBB6E` và `#DB9440` (như trong logo). Mọi nơi khác dùng màu phẳng.
- Chiều sâu tạo bằng: màu nền xen kẽ, đường kẻ mảnh, ảnh thật, và bóng lá (mục 7).

---

## 3. Typography

Ba vai trò, hai họ chữ chính. Tôi nhận diện font từ ảnh logo và poster nên đây là bản **gần nhất trên Google Fonts**. Nếu có file font gốc của thương hiệu thì thay vào.

| Vai trò | Font | Dùng cho |
|---|---|---|
| Hiển thị (serif) | **Cormorant Garamond** | Tiêu đề, số lớn, trích dẫn. Gần với chữ "SORA" và "NHÂN SỰ" |
| Nội dung (sans) | **Be Vietnam Pro** | Đoạn văn, nút, menu, form, bảng lịch. Thiết kế cho tiếng Việt, dễ đọc ở cỡ nhỏ |
| Chữ viết tay (nhấn) | **Allura** (dự phòng: Great Vibes) | Chỉ cho một dòng cảm xúc như "Tuyển dụng" trên poster. **Tối đa 1 lần mỗi trang**, cỡ lớn. Kiểm tra dấu tiếng Việt hiển thị đúng trước khi chốt |

Luôn tải subset `vietnamese` và `latin`. Dùng `font-display: swap`.

**Thang chữ (fluid):**

| Cấp | Font / weight | Cỡ | Line-height |
|---|---|---|---|
| Display | Cormorant 500 | `clamp(2.75rem, 1.5rem + 5vw, 5.5rem)` | 1.1 |
| H2 | Cormorant 500 | `clamp(2rem, 1.2rem + 3vw, 3.25rem)` | 1.15 |
| H3 | Cormorant 600 | `1.75rem` | 1.25 |
| Body lớn | Be Vietnam Pro 400 | `1.125rem` | 1.7 |
| Body | Be Vietnam Pro 400 | `1rem` | 1.7 |
| Nhỏ | Be Vietnam Pro 500 | `0.875rem` | 1.5 |

**Quy tắc:**
- Tiêu đề màu `olive`, chữ nội dung màu `olive-deep`, chữ phụ màu `muted`.
- Cormorant có nét mảnh: dưới 32px dùng weight 500 trở lên, không dùng weight 300 cho chữ nhỏ.
- Tiếng Việt có dấu chồng nên **line-height tiêu đề không dưới 1.1**, và chữ in hoa có dấu (ví dụ "NHÂN SỰ") cần 1.2.
- Độ dài dòng: sans tối đa 65 ký tự, serif tối đa 72 ký tự.
- **Viết hoa toàn bộ chỉ dùng ở hai chỗ:** khối logo ("PILATES & YOGA" với letter-spacing `0.24em`) và tối đa một tiêu đề lớn mỗi trang để nhắc lại phong cách poster. Không dùng chữ hoa giãn chữ làm nhãn nhỏ phía trên tiêu đề.
- Mọi nhãn, nút, menu viết kiểu câu thường: "Đặt lịch tập thử", không phải "ĐẶT LỊCH TẬP THỬ".
- Không tô màu riêng cho một từ trong tiêu đề.

---

## 4. Bố cục và hình khối

**Lưới:** nội dung tối đa `1200px`, lề ngang `clamp(20px, 5vw, 64px)`. Dùng nền 8px. Khoảng cách giữa các section `clamp(72px, 10vw, 140px)`.

**Căn lề:** tiêu đề và đoạn văn **căn trái**. Chỉ căn giữa cho khối ngắn có tính nghi lễ (câu triết lý, CTA cuối trang). Hero **bất đối xứng**, không phải hero căn giữa kiểu template.

**Bo góc (chỉ 4 loại, theo thứ bậc):**
- `arch`: `border-radius: 9999px 9999px 0 0`, dành cho ảnh chính (HLV, bộ môn, hero).
- `pill`: `9999px`, dành cho nút và chip lọc.
- `md`: `16px`, dành cho panel, form, khối nội dung.
- `sm`: `8px`, dành cho ô nhập và tag nhỏ.

Không dùng một giá trị bo góc cho mọi thứ.

**Thẻ và khung:** hạn chế dùng thẻ. Nội dung đặt thẳng lên nền, ngăn cách bằng đường kẻ mảnh `1px` màu `gold` hoặc `taupe`. Chỉ dùng panel `ivory` khi nội dung cần tách rõ (form, bảng giá, lịch). **Không chia nội dung thành lưới các thẻ giống hệt nhau.**

**Bóng đổ:** gần như không dùng. Một bóng duy nhất cho phần tử nổi (thanh đặt lịch cố định trên mobile, modal): `0 8px 24px rgba(52, 59, 34, 0.12)`.

**Nhịp nền section:** `cream` → `sand` (nhẹ) → `cream` → … → khối tuyển dụng và footer nền `olive-deep`. Không nền gradient.

---

## 5. Cấu trúc trang

### Trang chủ (thứ tự gợi ý)
1. **Hero:** tiêu đề, 1 đến 2 câu mô tả, nút "Đặt lịch tập thử", link "Xem lịch tập"; bên phải là khung vòm có ảnh, mặt trời nhô sau vòm, đường chân trời ở đáy.
2. **Hai bộ môn (Pilates, Yoga):** hai khung vòm ảnh **lệch độ cao nhau**, mô tả ngắn và link tới trang lớp. Không dùng hai thẻ giống hệt.
3. **Thân – tâm – trí:** ba cột chữ + icon nét mảnh, ngăn bằng đường kẻ vàng mảnh, không có khung.
4. **Lịch tập tuần:** bảng thật, có bộ lọc Pilates / Yoga / Tất cả.
5. **Huấn luyện viên:** ảnh chân dung khung vòm, so le nhau, tên và chuyên môn.
6. **Không gian:** thư viện ảnh, một ảnh lớn khung vòm và các ảnh nhỏ.
7. **Gói tập:** 3 lựa chọn, giá và điều kiện rõ ràng.
8. **Cảm nhận học viên:** chỉ dùng lời thật. Chưa có thì bỏ section này, không bịa.
9. **Tuyển dụng:** khối nền `olive-deep`, mặt trời `sun` ở góc (lấy nội dung ở mục 8).
10. **Đặt lịch / liên hệ:** form ngắn, địa chỉ, bản đồ, giờ mở cửa.
11. **Footer.**

### Các trang khác
Lớp Pilates · Lớp Yoga · Lịch tập · Huấn luyện viên · Gói tập · Tuyển dụng · Liên hệ. Dùng lại cùng hệ thống, không tạo thêm kiểu riêng cho từng trang.

### Wireframe hero (desktop)

```
┌───────────────────────────────────────────────────────────────┐
│ (logo)   Lớp học  Lịch tập  HLV  Gói tập  Tuyển dụng  [Đặt lịch tập thử] │
│                                                               │
│  Display (Cormorant)                 ◖ mặt trời sun          │
│  2 dòng, căn trái                  ╭──────────────╮           │
│                                    │              │           │
│  1–2 câu mô tả (Be Vietnam)        │  ảnh khung   │           │
│                                    │    vòm       │           │
│  [Đặt lịch tập thử]  Xem lịch tập  │              │           │
│                                    └──────────────┘           │
│  ～～～ đường chân trời: sóng olive + sóng taupe ～～～        │
└───────────────────────────────────────────────────────────────┘
```

Mobile: tiêu đề → mô tả → nút → ảnh vòm (mặt trời nhô sau). Thanh "Đặt lịch tập thử" cố định ở đáy màn hình.

### Cách dựng mặt trời và vòm
- Khung vòm rộng khoảng `min(440px, 42vw)`, tỉ lệ `3 / 4.2`, bo kiểu `arch`.
- Mặt trời là hình tròn đường kính khoảng 55% bề rộng khung vòm, đặt **phía sau** khung ở vai trên bên trái, che một phần.
- Có thể thêm một vòng cung hở nét mảnh `copper` (3px) lớn, tràn ra ngoài mép màn hình, nhắc lại vòng cung trong logo. **Chỉ một lần trên cả trang.**
- Đường chân trời là SVG hai nét cong (olive 2.5px, taupe 1.5px). Dùng ở đáy hero và làm phân cách ở tối đa 2 chỗ nữa.

---

## 6. Component

**Nút chính:** nền `olive`, chữ `ivory`, bo `pill`, cao tối thiểu 48px, padding `14px 28px`, Be Vietnam Pro 500. Hover: nền `olive-deep`. Có thể có icon nét mảnh bên trái (như nút "Ứng tuyển ngay" trên poster). Mỗi khu vực chỉ **một** nút chính.

**Nút phụ:** nền trong suốt, viền `1.5px olive`, chữ `olive`. Hover: nền `sand`.

**Link chữ:** màu `copper-text`, gạch chân `1px`, `text-underline-offset: 4px`. Không thêm mũi tên "→" cuối link.

**Focus:** `outline: 3px solid var(--sora-copper-text); outline-offset: 3px` cho mọi phần tử tương tác. Không bao giờ tắt outline mà không thay thế.

**Header:** cao 72px (mobile 64px), nền `cream`, đường kẻ `gold` 1px ở đáy, dính trên cùng khi cuộn. Menu mobile mở dạng ngăn kéo nền `cream`, chữ lớn.

**Danh sách lớp học:** dạng hàng, không dạng thẻ: ảnh vòm nhỏ, tên lớp (serif), một dòng mô tả, thời lượng và cấp độ, nút "Đặt chỗ". Các hàng ngăn bằng đường kẻ `gold` mảnh.

**Lịch tập:** dùng `<table>` thật trên desktop; trên mobile chuyển sang nhóm theo ngày (accordion). Trạng thái "Còn chỗ / Hết chỗ" luôn có chữ, không chỉ dựa vào màu.

**Bảng giá:** 3 phương án đặt cạnh nhau. Phương án nên chọn nổi bật bằng nền `ivory` + viền `gold` 1.5px, **không** phóng to, không ruy-băng "Phổ biến nhất".

**Form:** nhãn nằm trên ô, viết kiểu câu thường. Ô cao 48px, viền `1px sage`, bo `sm`, nền `ivory`. Lỗi hiển thị bằng chữ `copper-text` + icon, nói rõ lỗi gì và cách sửa.

**Icon:** nét mảnh `1.5px`, đầu nét bo tròn, màu `olive` (điểm nhấn nhỏ `gold`), như bộ icon trên poster. Không dùng icon tô đặc hoặc icon trong ô tròn màu.

**Footer:** nền `olive-deep`, chữ `cream`, đường kẻ `gold`, logo bản sáng, thông tin liên hệ, link fanpage, giờ mở cửa.

---

## 7. Hình ảnh và họa tiết

**Phong cách ảnh (theo tinh thần poster):**
- Ánh sáng tự nhiên từ cửa sổ, nắng xiên, bóng lá lên tường.
- Tông be, kem, xanh olive, gỗ sáng, cây xanh. Màu ấm, độ tương phản thấp, không lọc màu nặng.
- Thiết bị thật của phòng tập: máy Reformer, thảm, khối gỗ, bóng.
- Người tập chuyển động tự nhiên, không tạo dáng kiểu ảnh stock, không quá nhiều người trong một khung.
- Cắt ảnh chính theo khung vòm. Mọi ảnh phải có `alt` mô tả thật.

**Bóng lá (họa tiết tùy chọn):** ảnh PNG/WebP bóng lá cọ, `opacity: 0.10–0.18`, `mix-blend-mode: multiply`, `pointer-events: none`, `aria-hidden="true"`. Dùng ở hero và khối đặt lịch, tối đa 2 chỗ.

**Khi chưa có ảnh thật:** dùng khối màu phẳng `sand` hoặc `taupe` đúng hình khung vòm làm chỗ giữ chỗ, kèm chú thích cần chụp gì. Không dùng ảnh stock chung chung, không dùng ảnh gradient.

**Logo:**
- File hiện có là huy hiệu tròn nền kem. Cần thêm bản **SVG nền trong suốt** (dạng ngang: biểu tượng mặt trời + chữ SORA) cho header và bản sáng cho footer.
- Header: logo cao tối thiểu 40px. Chừa khoảng trống quanh logo bằng chiều cao chữ "S".
- Không đổi màu logo, không kéo giãn, không đặt lên ảnh rối.
- Favicon: dùng riêng biểu tượng mặt trời và vòng cung.

---

## 8. Nội dung tuyển dụng (lấy từ poster, giữ nguyên ý)

**Tiêu đề:** Tuyển dụng nhân sự
**Giới thiệu:** Cùng SORA kiến tạo một không gian tập luyện chất lượng, nơi mỗi người được chăm sóc cho thân – tâm – trí.

**Vị trí tuyển:** Huấn luyện viên Pilates · Huấn luyện viên Yoga · Lễ tân (Receptionist)

**Chúng mình tìm kiếm:**
- Có chứng chỉ/chuyên môn phù hợp (cho vị trí HLV Pilates & Yoga).
- Yêu thích vận động và lối sống lành mạnh.
- Tận tâm, trách nhiệm, kỹ năng giao tiếp tốt.
- Có tinh thần học hỏi, mong muốn phát triển lâu dài cùng SORA.

**Quyền lợi:**
- Mức lương thỏa thuận, cạnh tranh cao.
- Môi trường làm việc chuyên nghiệp, chỉn chu, văn hóa tích cực.
- Cơ hội phát triển chuyên môn và gắn bó lâu dài.

**Nút:** "Ứng tuyển ngay", dẫn tới fanpage SORA Pilates & Yoga. Chữ phụ: "Liên hệ trực tiếp qua fanpage SORA Pilates & Yoga".

**Bố cục:** khối nền `olive-deep`. Ba vị trí trình bày dạng danh sách có icon nét mảnh, hai cột "Chúng mình tìm kiếm" và "Quyền lợi" đặt cạnh nhau, ngăn bằng đường kẻ `gold`. Hình mặt trời `sun` nhô ở góc phải trên.

---

## 9. Chuyển động

- **Một khoảnh khắc chính:** khi tải trang, mặt trời nhô lên từ sau khung vòm/đường chân trời (`translateY` từ `40px` về `0`, mặt trời bị cắt bởi `clip-path` của khung nên như đang mọc), kéo dài khoảng 1.4s, easing `cubic-bezier(0.22, 0.8, 0.24, 1)`. Đồng thời hai nét sóng "vẽ ra" bằng `stroke-dashoffset` trong 1.2s. Chỉ chạy một lần.
- Phản hồi hành động của người dùng thì được: đổi màu khi hover (150–200ms), mở/đóng accordion, chuyển tab lịch, hiện thông báo gửi form.
- **Không** hiệu ứng fade-up cho từng section, không parallax, không hover nâng/phóng to mọi thẻ, không hiệu ứng đếm số.
- Tôn trọng `prefers-reduced-motion: reduce`: hiện trạng thái cuối ngay lập tức.

---

## 10. Design tokens

```css
:root {
  /* Nền */
  --sora-cream: #F6EEE2;
  --sora-ivory: #FCF8F0;
  --sora-sand: #EADFCB;

  /* Thương hiệu và chữ */
  --sora-olive: #4A5232;
  --sora-olive-deep: #343B22;
  --sora-muted: #5F6448;
  --sora-sage: #7C8560;

  /* Điểm nhấn */
  --sora-gold: #BC9250;
  --sora-gold-deep: #8A6A2E;
  --sora-copper: #B7641E;
  --sora-copper-text: #9A4F17;
  --sora-sun: #E5A85A;
  --sora-taupe: #B8A98C;

  /* Font */
  --font-display: "Cormorant Garamond", "Times New Roman", serif;
  --font-body: "Be Vietnam Pro", system-ui, -apple-system, "Segoe UI", sans-serif;
  --font-script: "Allura", "Great Vibes", cursive;

  /* Bo góc */
  --radius-arch: 9999px 9999px 0 0;
  --radius-pill: 9999px;
  --radius-md: 16px;
  --radius-sm: 8px;

  /* Khoảng cách (nền 8px) */
  --space-1: 8px;  --space-2: 16px; --space-3: 24px;
  --space-4: 32px; --space-6: 48px; --space-8: 64px;
  --space-section: clamp(72px, 10vw, 140px);

  /* Bóng duy nhất */
  --shadow-float: 0 8px 24px rgba(52, 59, 34, 0.12);
}

html { background: var(--sora-cream); color: var(--sora-olive-deep); font-family: var(--font-body); }
h1, h2, h3 { font-family: var(--font-display); color: var(--sora-olive); }
```

**Tailwind (nếu dự án dùng):**

```js
// tailwind.config.js → theme.extend
colors: {
  cream: "#F6EEE2", ivory: "#FCF8F0", sand: "#EADFCB",
  olive: { DEFAULT: "#4A5232", deep: "#343B22" },
  muted: "#5F6448", sage: "#7C8560",
  gold: { DEFAULT: "#BC9250", deep: "#8A6A2E" },
  copper: { DEFAULT: "#B7641E", text: "#9A4F17" },
  sun: "#E5A85A", taupe: "#B8A98C",
},
fontFamily: {
  display: ['"Cormorant Garamond"', "serif"],
  body: ['"Be Vietnam Pro"', "system-ui", "sans-serif"],
  script: ["Allura", "cursive"],
},
```

**Nạp font (Google Fonts):** chọn subset `vietnamese` và `latin`. Nếu dùng Next.js: `next/font/google` với `subsets: ["vietnamese", "latin"]`.

---

## 11. Giọng văn

- Tiếng Việt, ấm, bình tĩnh, mời gọi. Xưng "SORA" hoặc "chúng mình" (như poster), gọi người đọc là "bạn".
- Câu ngắn, động từ rõ. Nói cụ thể thay vì hoa mỹ. Tránh sáo ngữ như "đẳng cấp", "trải nghiệm tuyệt vời", "hành trình thay đổi bản thân".
- **Tên nút giữ nhất quán toàn site:**
  - Nút chính: **Đặt lịch tập thử**
  - Nút phụ: **Xem lịch tập**
  - Tuyển dụng: **Ứng tuyển ngay**
  - Liên hệ: **Nhắn fanpage SORA**
- Không dùng chuỗi nhãn nối bằng dấu chấm giữa ("Reformer · 50 phút · Cơ bản"). Viết thành câu hoặc tách thành các trường rõ ràng: "Pilates Reformer, 50 phút, dành cho người mới."
- Lỗi và trạng thái rỗng nói rõ chuyện gì xảy ra và bước tiếp theo, không xin lỗi lan man. Ví dụ: "Lớp này đã đủ chỗ. Chọn khung giờ khác hoặc để lại số điện thoại để SORA báo khi có chỗ."
- **Không bịa dữ kiện:** giá, địa chỉ, số điện thoại, giờ mở cửa, tên HLV, số liệu, lời cảm nhận. Chưa có thì ghi `[CẦN ĐIỀN]`.
- Gợi ý tiêu đề hero (có thể đổi): "Chậm lại một chút, cơ thể sẽ nhẹ hơn." / "Một giờ cho thân, tâm, trí."

---

## 12. Điều cấm

- Gradient dưới mọi hình thức (trừ ngoại lệ mặt trời ở mục 2), glow, blur màu, hiệu ứng kính mờ.
- Font Inter, Roboto, Arial, Poppins làm font chính.
- Lưới thẻ giống hệt nhau cùng bo góc, cùng bóng. Một giá trị bo góc cho mọi thứ.
- Hero căn giữa kiểu template với một dòng tiêu đề, một nút và nền ảnh phủ mờ.
- Nhãn chữ hoa giãn chữ phía trên mỗi tiêu đề. Đánh số 01/02/03 khi nội dung không phải một chuỗi bước thật (chỉ dùng cho quy trình đặt lịch nếu có các bước thật).
- Mũi tên "→" nối vào cuối nút hoặc link. Tô riêng một từ trong tiêu đề bằng màu hoặc in nghiêng.
- Dùng cam/đồng làm màu nút hoặc màu nhấn chủ đạo. Nút chính luôn là `olive`.
- Dùng đen thuần `#000` hay xám trung tính. Mọi màu chữ lấy từ họ olive.
- Fade-up cho từng section, hover phóng to thẻ, parallax, hiệu ứng đếm số.
- Icon tô đặc trong ô tròn màu, emoji làm icon.
- Ảnh stock chung chung, ảnh phòng gym có tạ và đèn neon, ảnh người tạo dáng giả.
- Bịa giá, lời chứng thực, số liệu, tên người.
- Chữ nhỏ màu `gold` hoặc `sage` trên nền kem.

---

## 13. Chất lượng bắt buộc (checklist trước khi giao)

- [ ] Mọi giá trị màu, font, bo góc, khoảng cách đến từ tokens, không hard-code.
- [ ] Đã đối chiếu mục 12, không vi phạm điều nào.
- [ ] Hero có đúng một điểm nhớ (mặt trời + vòm), các phần khác yên tĩnh.
- [ ] Hiển thị tốt từ 360px trở lên; không cuộn ngang; bảng rộng cuộn trong khung riêng.
- [ ] Vùng chạm tối thiểu 44×44px; có thanh "Đặt lịch tập thử" cố định trên mobile.
- [ ] Tương phản chữ đạt tối thiểu 4.5:1 (chữ lớn 3:1); focus nhìn thấy rõ bằng bàn phím.
- [ ] Dấu tiếng Việt không bị cắt hoặc chồng ở tiêu đề serif, chữ hoa và chữ viết tay.
- [ ] `<html lang="vi">`, ảnh có `alt`, thẻ `title` và `meta description` đúng tên SORA Pilates & Yoga.
- [ ] `prefers-reduced-motion` được tôn trọng.
- [ ] Ảnh nén (WebP/AVIF), có kích thước khai báo, ảnh dưới màn hình đầu tải lười (`loading="lazy"`).
- [ ] Không còn nội dung giả: mọi chỗ thiếu thông tin ghi rõ `[CẦN ĐIỀN]`.
