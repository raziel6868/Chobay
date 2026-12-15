# Luật làm việc cho AI trong repo Chobay

File này dành cho mọi trợ lý AI (Gemini, Claude, Copilot…) mà nhóm dùng khi code. Đọc hết trước khi sửa bất cứ thứ gì.

## Bối cảnh

- Đồ án môn PRN232 (ASP.NET Core Web API). Chobay là sàn thương mại điện tử C2C mô phỏng, nghiệp vụ lấy cảm hứng từ các sàn như eBay. Chỉ dùng cho mục đích học tập.
- 3 sinh viên phải **tự giải thích được từng dòng** khi bảo vệ. Code ngắn, rõ ràng, có chú thích tiếng Việt ở chỗ khó, quan trọng hơn code "thông minh".
- Phạm vi chốt nằm trong README (mã BR-xx). **Không thêm tính năng ngoài danh sách.**

## Luật về test (bắt buộc)

1. **KHÔNG sửa, xoá, đổi tên, `Skip` hay comment bất kỳ test nào đang có.** Không đổi giá trị expected. Test là spec: tính năng sai thì sửa code, không sửa test.
2. Nếu nghi một test sai, **DỪNG LẠI** và báo người dùng kèm lý do. Không tự "sửa cho xanh".
3. Cấm: `Assert.True(true)`, test không có assert, `try/catch` nuốt exception trong test, mock chính thứ đang được test, tính expected bằng chính công thức của code.
4. Tính năng mới đi theo đúng 4 bước TDD:
   1. Viết test với expected là **hằng số tính tay**.
   2. Chạy và thấy đỏ **đúng lý do**.
   3. Commit `test(BR-xx): red`.
   4. Implement tới khi xanh, rồi commit `feat(BR-xx): green`.
5. Tên test bắt đầu bằng mã BR, ví dụ `BR_CHK_02_...`.
6. Integration test chạy trên SQL Server thật (database `ChobayDB_Test`). Không chuyển sang EF InMemory.

## Luật kiến trúc

- `Chobay.Domain`: quy tắc nghiệp vụ thuần, KHÔNG tham chiếu EF Core hay ASP.NET. Vi phạm quy tắc thì ném `DomainException(code, message)`, với mã lỗi đúng như ghi trong XML doc.
- `Chobay.Api`: controller mỏng, gọi domain, dùng EF Core. Không trả entity ra ngoài; dùng DTO `record`.
- `Chobay.Web`: Razor Pages chỉ gọi API qua `ChobayApiClient`, **KHÔNG truy cập DB**.
- Tiền: `decimal`, không bao giờ `float`/`double`. Thời gian: UTC, lấy qua `TimeProvider`, không dùng `DateTime.Now` trong code nghiệp vụ.
- Stock: chỉ thao tác qua `StockLevel` (lật bit). Khi trừ kho trong DB phải dùng câu lệnh điều kiện nguyên tử (`ExecuteUpdate ... WHERE Stock >= @n`) bên trong transaction.

## Luật bảo mật

- Id người dùng lấy từ JWT (`User.GetUserId()`), **không bao giờ** nhận từ body hay query.
- Người không có quyền truy cập tài nguyên của người khác thì trả **404**, không trả 403, để không lộ việc tài nguyên đó tồn tại.
- Quyền admin kiểm tra bằng bitmask (`Permissions.HasAll`) ở API. Ẩn nút trên UI chỉ để tiện dùng, không thay cho kiểm tra ở API.
- Không commit secrets. DB dùng biến môi trường `DB_USER`/`DB_PASS`; JWT key nằm trong user-secrets.

## Khi giao việc xong

Kèm 3–5 dòng tiếng Việt mô tả **luồng chạy**: bấm nút nào, đi qua những file và method nào, ra câu SQL gì. Mục đích là để người học thuộc được.
