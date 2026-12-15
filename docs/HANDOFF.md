# HANDOFF – Bối cảnh dự án Chobay (dán vào chat mới)

> Bắt đầu chat mới bằng câu: "Đọc `docs/HANDOFF.md`, `AGENTS.md` và `README.md` rồi tiếp tục giúp nhóm."
> Cập nhật lúc 03:00 thứ Tư 16/12/2026.

## 1. Bối cảnh
- Môn **PRN232** (ASP.NET Core Web API), FPT. Nhóm có **3 sinh viên ngang trình độ, kiến thức nền yếu**. Môn chỉ học 3 tuần, hôm nay là thứ Tư tuần thứ 3. **Review vào thứ Năm 17/12 hoặc thứ Sáu 18/12** (chưa biết chắc ngày nào, nên lên kế hoạch theo trường hợp xấu nhất là thứ Năm).
- Khi bảo vệ, **mỗi người nói 10–15 phút** (quy ước của thầy: nói 1 phút tương đương tìm hiểu 1 giờ). Phải giải thích được luồng logic chứ không chỉ demo, và sẽ bị hỏi vặn, hỏi phản biện.
- Thầy muốn dùng **Razor Pages/MVC** (không dùng React/Angular). Đề tài tự chọn; nhóm chọn **eBay Clone**.
  - Đề: `Project Requiments/Ebay Clone Requiments.pdf`.
  - Schema mẫu: `Project Requiments/clone_ebay_sqlserver_schema.sql`.
  - Thư mục `Tham khao/` chứa 5 project của các nhóm khác. Thư mục này đã bị gitignore.
- Lời dặn của người dùng: project chỉ phục vụ học tập; chỉ mô phỏng nghiệp vụ quan sát công khai, không dịch ngược eBay. Vì vậy đã đổi tên thành **Chobay** (tránh dùng nhãn hiệu eBay; trên UI ghi "lấy cảm hứng từ eBay").
- **Bài giảng của thầy phải thể hiện được trong project** (để thầy ghi nhận nhóm có tiếp thu):
  1. **Bitmask phân quyền** (ví dụ 59 = 0011 1011).
  2. **Gộp amount + active** bằng lật bit: `n >= 0` là đang bán còn n; `n < 0` là ngừng bán còn `~n`. Ví dụ ngừng bán còn 9 thì lưu `-10`.
  3. **Tách dữ liệu phụ thuộc thời gian**: bảng giá là thực thể yếu, khoá chính `(ProductId, DateTime)`.
  4. Lưu ngày sinh trên quy mô lớn: dùng `date`, không lưu tuổi. Mặc định không thu ngày sinh (tối thiểu hoá dữ liệu).

## 2. Các quyết định đã chốt
- **Đề:** eBay Clone, C2C/B2C, giá cố định. **Bỏ đấu giá** (đề không bắt buộc; chỉ nói ở phần "hướng mở rộng"). TalentHub (tài liệu nằm trong `Project Requiments/App danh gia performance cong ty/`) bị loại vì quá rủi ro với deadline; chỉ học cách viết spec của nó (mã BR, ví dụ số, AC).
- **Kiến trúc:** Web API + Razor Pages.
  - Razor đóng vai client: gọi API qua `HttpClient`, lưu JWT trong cookie HttpOnly.
  - Không dùng CQRS/MediatR/Repository (theo YAGNI). Domain được tách riêng để unit test.
- **Chia việc theo lát dọc**, độ sâu ngang nhau:
  - **Người 1, Người bán & Sản phẩm:** StockLevel lật bit, vòng đời Listing, bảng giá `ListingPrice`, OData (Ch4), Validation (Ch5).
  - **Người 2, Giỏ → Đơn → Thanh toán:** tách đơn theo seller, combined shipping, trừ kho nguyên tử (không oversell), Idempotency-Key, tự huỷ đơn sau 15 phút, REST/DTO (Ch1–2), JS client (Ch7).
  - **Người 3, Sau bán hàng & Quản trị:** bitmask quyền admin, ship/nhận hàng/tự hoàn tất sau 7 ngày, feedback (seller chỉ được cho Positive) + điểm uy tín, chống IDOR (trả 404), JWT/policy (Ch6), xuất CSV (Ch3).
- **Chương PRN232:**
  - Ch8 WCF: không làm; chuẩn bị câu trả lời "legacy, nay thay bằng CoreWCF/gRPC".
  - Ch9 gRPC tính phí ship và Ch10 Microservices: P1, chỉ làm nếu còn thời gian.
- **Môi trường:** .NET SDK 11, project target **net10.0**. SQL Server 2022 tại `localhost`; biến môi trường **user-level** `DB_USER`/`DB_PASS`. Không dùng Docker.

## 3. Trạng thái repo (`c:\Users\raziel6868\source\repos\PRN232\EbayClone`)
- Git branch `main`, gồm 2 commit:
  - `chore: nền tảng...`
  - `test(BR-*): red...`
- Solution `Chobay.slnx`:
  - `src/Chobay.Domain`: entity + quy tắc nghiệp vụ. Các method nghiệp vụ đang ném `NotImplementedException("BR-xx: Người N implement")`. XML doc của từng method chính là spec (quy tắc + mã lỗi `DomainException`).
  - `src/Chobay.Api`:
    - `Data/ChobayDbContext.cs`: Stock lưu một cột INT có converter; `ListingPrice` có khoá ghép; có check constraint và unique index.
    - `Data/DbSeeder.cs`: dữ liệu mẫu.
    - `Data/Migrations/InitialCreate`.
    - `Auth/TokenService.cs`: JWT, claims `sub`, `perm`, `seller_verified`; có `User.GetUserId()`.
    - `Controllers/AuthController.cs`: register / login / me.
    - `Infrastructure/ChobayExceptionHandler.cs`: map `DomainException` sang 4xx kèm `code`; `NotImplementedException` sang 501.
    - Đã có rate limit cho login và `JsonStringEnumConverter`.
    - **Chưa có policy bitmask**: TODO của Người 3 trong `Program.cs`.
  - `src/Chobay.Web`:
    - Layout và đăng nhập/đăng ký/đăng xuất chạy thật.
    - `Services/ChobayApiClient.cs` + `BearerTokenHandler`.
    - Các trang Listings / Cart / Orders / Seller / Admin hiện chỉ là placeholder "Đang xây dựng".
  - `tests/Chobay.Tests`:
    - Unit test: `Slice1_Seller/`, `Slice2_Buyer/`, `Slice3_PostSale/`.
    - Integration test: `Integration/` (WebApplicationFactory + SQL thật, DB `ChobayDB_Test`).
    - **Tổng 207 test: 9 xanh, 198 đỏ, tất cả đỏ đúng lý do.**
    - 9 test xanh: 7 Auth, 1 preset quyền, và 1 "xanh giả" (`draft_listing_is_not_public`, xanh chỉ vì route chưa có nên trả 404).
- Tài liệu: `README.md` (cài đặt, tài khoản demo, bảng BR, **hợp đồng API của từng lát**, quy trình TDD, Stryker) và `AGENTS.md` (luật cho AI).
- Script: `scripts/setup-dev.ps1` (tạo `Jwt:Key` trong user-secrets) và `scripts/run-dev.ps1` (API ở https://localhost:7267, Web ở https://localhost:7274).
- Công cụ local (`dotnet-tools.json`): `dotnet-ef` 10.0.15 và `dotnet-stryker` 5.2.0.
- Tài khoản demo (mật khẩu chung `Chobay@123`):
  - `superadmin@` (127), `monitor@` (9), `support@` (25)
  - `seller1/2/3@` (đã xác minh), `newseller@` (chưa xác minh)
  - `buyer1/2/3@`
  - Tất cả dùng domain `@chobay.local`.

## 4. Việc nhóm phải tự làm thủ công
- Đóng Visual Studio, xoá thư mục trống `EbayClone\EbayClone` và thư mục `.vs` cũ. Có thể đổi tên thư mục gốc nếu muốn.
- Mở lại Visual Studio để nhận biến `DB_USER`/`DB_PASS`. Cấu hình *Multiple startup projects*: Api + Web.

## 5. Kế hoạch tiếp theo
| Mốc | Việc |
|---|---|
| T4 08:00–09:00 | Mỗi người đọc test đỏ của lát mình. Test là spec; đây là buổi học đầu tiên |
| T4 09:00–18:00 | Implement domain cho tới khi xanh, rồi làm API theo hợp đồng trong README, rồi làm trang Razor. Commit `feat(BR-xx): green` |
| T4 19:00–22:00 | Ghép luồng chính end-to-end + **vòng học 1** (giải thích lại, bị hỏi vặn) |
| T5 07:00–10:00 | Sửa bug, **đóng băng code lúc 10:00**, bảo vệ thử có bấm giờ |
| Nếu review thứ Sáu | Chiều T5 làm thêm P1 (coupon, trả hàng, gRPC tính phí ship) + 2 vòng hỏi vặn |

## 6. Kế hoạch học (sau khi code xong từng lát)
- **"Gói bảo vệ" cho mỗi người:** sequence diagram, state diagram, 5 quy tắc BR, 3 đánh đổi thiết kế, khoảng 20 câu hỏi vặn kèm đáp án, và bản đồ "từ nút bấm tới câu SQL".
- **Khung bài nói 12 phút:**
  1. Bài toán và ràng buộc (luật → stakeholder → chuẩn ngành).
  2. Dữ liệu + bài giảng của thầy.
  3. Demo luồng chính.
  4. Code ở các điểm nóng.
  5. Test: đỏ/xanh, mutation testing.
  6. Đánh đổi và hướng mở rộng.
- **Các vòng luyện với AI:**
  - Feynman: tự giải thích lại.
  - Hỏi vặn leo thang, lặp lại ngắt quãng.
  - Săn bug do AI cài lén.
  - Truy vết luồng mà không mở IDE.
  - Đổi vai: trình bày module của người khác.
  - Bảo vệ thử: 12 phút nói + 5 phút hỏi vặn.
- **Câu hỏi vặn chắc chắn gặp:**
  - Hai người cùng mua món cuối cùng thì sao?
  - Bấm thanh toán 2 lần có bị trừ tiền 2 lần không?
  - Vì sao `-10` nghĩa là còn 9, và đánh đổi so với dùng 2 cột?
  - Khi nào không nên dùng bitmask? (`WHERE perm & 8` không dùng được index; quyền nằm trong JWT nên thu hồi phải đợi token hết hạn)
  - Phản biện ví dụ 59 của thầy: VIP1–4 loại trừ nhau, nên dùng bit độc lập sẽ cho phép trạng thái vô nghĩa.
  - Vì sao dùng decimal cho tiền?
  - Vì sao đơn hàng lưu snapshot giá?
  - OData chặn query nặng thế nào?
  - CSRF và vì sao không lưu JWT trong localStorage?

## 7. Tài liệu tham mưu đầy đủ
Nằm trong thư mục artifact của chat cũ: `C:\Users\raziel6868\.gemini\antigravity\brain\bde347ac-7846-422b-9663-390ba1a0a2eb\tham_muu_du_an_prn232.md`. Nội dung gồm: ba tầng ràng buộc pháp lý, nhận xét schema mẫu, bài học từ 5 project tham khảo, ánh xạ 10 chương PRN232, giao diện, TDD chống test láo, kế hoạch học.
