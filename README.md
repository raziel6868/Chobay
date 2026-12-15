# Chobay – sàn thương mại điện tử C2C (đồ án PRN232)

ASP.NET Core **Web API** + **Razor Pages** (Razor đóng vai client gọi API) + **SQL Server**. Nghiệp vụ lấy cảm hứng từ các sàn C2C như eBay, chỉ dùng cho mục đích học tập và không liên kết với thương hiệu nào.

> Trợ lý AI: đọc [AGENTS.md](AGENTS.md) trước khi sửa code.

## 1. Cài đặt (mỗi máy làm một lần)

1. Đặt biến môi trường người dùng `DB_USER` và `DB_PASS` (tài khoản SQL Server, ví dụ `sa`), rồi **mở lại** Visual Studio hoặc terminal.
2. Chạy `scripts/setup-dev.ps1`. Script kiểm tra biến môi trường, tạo `Jwt:Key` ngẫu nhiên trong user-secrets và build solution.
3. Chạy `scripts/run-dev.ps1`. Lệnh này mở API ở https://localhost:7267 và Web ở https://localhost:7274.
   - Trong Visual Studio: chuột phải Solution → *Configure Startup Projects* → *Multiple*, chọn `Chobay.Api` và `Chobay.Web`.
   - Lần chạy đầu, API tự tạo database `ChobayDB` và seed dữ liệu mẫu.

**Tài khoản demo** (mật khẩu chung `Chobay@123`):

| Email | Vai trò |
|---|---|
| `superadmin@chobay.local` | Admin, quyền 127 (toàn quyền) |
| `monitor@chobay.local` | Admin, quyền 9 (xem dashboard + xem mọi đơn) |
| `support@chobay.local` | Admin, quyền 25 (Monitor + phân xử khiếu nại) |
| `seller1/2/3@chobay.local` | Người bán đã xác minh |
| `newseller@chobay.local` | Chưa xác minh, không được đăng bán |
| `buyer1/2/3@chobay.local` | Người mua, đã có địa chỉ mặc định |

## 2. Cấu trúc

```
src/Chobay.Domain   quy tắc nghiệp vụ thuần (không EF, không ASP.NET), nơi unit test nhắm vào
src/Chobay.Api      Web API: controller, EF Core (Data/), JWT (Auth/), xử lý lỗi (Infrastructure/)
src/Chobay.Web      Razor Pages: gọi API qua Services/ChobayApiClient, lưu JWT trong cookie HttpOnly
tests/Chobay.Tests  Slice1_Seller / Slice2_Buyer / Slice3_PostSale (unit) + Integration (API + SQL Server thật)
```

**Phần đã làm sẵn (test phải luôn xanh):**
- Solution, database, migration, dữ liệu mẫu.
- Đăng ký / đăng nhập (JWT, hash mật khẩu PBKDF2, rate limit đăng nhập).
- ProblemDetails có mã lỗi `code`; `NotImplementedException` được trả về dạng 501.
- Layout, trang đăng nhập/đăng ký, HttpClient tự gắn Bearer token.

**Phần mỗi người tự làm:** các method đang ném `NotImplementedException("BR-xx: Người N implement")` trong `Chobay.Domain`, rồi tới API và trang Razor theo hợp đồng ở mục 4.

## 3. Phân công theo lát dọc

| | Người 1: Người bán & Sản phẩm | Người 2: Giỏ → Đơn → Thanh toán | Người 3: Sau bán hàng & Quản trị |
|---|---|---|---|
| Domain | `Listings/StockLevel.cs`, `Listing.cs`, `ListingPrice.cs` | `Orders/Checkout.cs`, phần "Người 2" trong `Order.cs`, `OrderStateMachine.cs` | `Admin/AdminPermission.cs`, `Trust/Feedback.cs`, phần "Người 3" trong `Order.cs` |
| Unit test | `Slice1_Seller/*` | `Slice2_Buyer/*` | `Slice3_PostSale/*` |
| Integration test | `Integration/Slice1ApiTests.cs` | `Integration/Slice2ApiTests.cs` | `Integration/Slice3ApiTests.cs` |
| Bài giảng của thầy | Tồn kho lật bit `~n`; bảng giá thực thể yếu | Đơn chụp giá tại thời điểm đặt | Bitmask phân quyền |
| Chương PRN232 | Ch4 OData, Ch5 Validation | Ch1–2 REST/DTO, Ch7 JS client | Ch6 Security, Ch3 Content negotiation (CSV) |

`OrderStateMachine` dùng chung cho cả hai người: ai làm trước thì implement, người kia dùng lại.

### Danh mục yêu cầu (BR)

| Mã | Yêu cầu | Người |
|---|---|---|
| BR-CAT-01 | Đăng tin, vòng đời Draft → Published ⇄ tạm ngừng → Ended, tồn kho lật bit | 1 |
| BR-CAT-02 | Tìm kiếm, lọc, phân trang bằng OData (`$top` tối đa 50) | 1 |
| BR-CAT-03 | Giá theo thời gian (thực thể yếu), giá hẹn giờ, "giá trước đó" | 1 |
| BR-CHK-01 | Giỏ hàng lưu trên server | 2 |
| BR-CHK-02 | Checkout tách đơn theo seller, combined shipping, giữ hàng nguyên tử (không oversell) | 2 |
| BR-PAY-01 | Thanh toán giả lập, Idempotency-Key, server tự tính số tiền | 2 |
| BR-ORD-01 | Máy trạng thái đơn hàng | 2 (+3) |
| BR-ORD-02 | Huỷ đơn, hoàn kho, tự huỷ đơn quá 15 phút chưa thanh toán (BackgroundService) | 2 |
| BR-ORD-03 | Giao hàng (mã vận đơn), nhận hàng, tự hoàn tất sau 7 ngày, chống IDOR | 3 |
| BR-TRU-01 | Feedback sau giao dịch (seller chỉ được Positive), điểm uy tín | 3 |
| BR-ADM-01 | Phân quyền admin bằng bitmask, policy ở API | 3 |
| BR-ADM-02 | Dashboard, khoá user, ẩn tin vi phạm | 3 |

## 4. Hợp đồng API

Mọi lỗi trả về dạng ProblemDetails có `code`. Các mã lỗi được ghi trong XML doc của Domain.

### Lát 1 (Người 1)
| Method | Route | Ghi chú |
|---|---|---|
| POST | `/api/listings` | `{categoryId,title,description,condition,price,quantity,shippingFee}` → 201 `{id}`; chưa xác minh → 403 `seller.not_verified` |
| POST | `/api/listings/{id}/publish` · `/pause` · `/resume` · `/end` | 204; không phải chủ tin → 404 |
| POST | `/api/listings/{id}/prices` | `{price,effectiveFromUtc}` → 204 |
| GET | `/api/listings/{id}` | `{id,title,description,condition,sellerId,sellerName,categoryId,currentPrice,previousPrice,quantity,isPurchasable,shippingFee,images}`; tin nháp hoặc đã kết thúc (với người không phải chủ) → 404 |
| GET | `/api/seller/listings` | tin của tôi, mọi trạng thái |
| GET | `/odata/Listings` | chỉ tin Published và đang bán; `$filter,$orderby,$top(≤50),$skip,$count,$select` |

### Lát 2 (Người 2)
| Method | Route | Ghi chú |
|---|---|---|
| GET | `/api/cart` | giỏ nhóm theo seller: subtotal, phí ship, total của từng nhóm |
| POST | `/api/cart/items` | `{listingId,quantity}` → 204; tin không mua được → 409; mua tin của chính mình → 400 `cart.own_listing` |
| PUT / DELETE | `/api/cart/items/{listingId}` | sửa số lượng / xoá |
| POST | `/api/checkout` | `{addressId}` → 201 `[{orderId,sellerId,total}]`. **Một transaction**: với mỗi dòng chạy `UPDATE ... SET Stock = Stock - @q WHERE Id=@id AND Stock >= @q`, nếu 0 dòng bị ảnh hưởng thì rollback và trả 409 `stock.insufficient`; thành công thì dọn giỏ |
| GET | `/api/orders` | đơn tôi đã mua |
| POST | `/api/orders/{id}/pay` | header `Idempotency-Key`, `{method}` → 200 `{paymentId,providerTxnId}`; lặp lại cùng key → trả kết quả cũ; đã trả → 409; đơn của người khác → 404 |
| POST | `/api/orders/{id}/cancel` | `{reason}` → 204, hoàn kho |

### Lát 3 (Người 3)
| Method | Route | Ghi chú |
|---|---|---|
| GET | `/api/orders/{id}` | chỉ buyer, seller hoặc admin có `ViewAllOrders`; người khác → 404 |
| GET | `/api/seller/orders?status=Paid` | đơn cần giao |
| POST | `/api/orders/{id}/ship` | `{carrier,trackingNumber}` → 204; không phải seller của đơn → 404 |
| POST | `/api/orders/{id}/confirm-delivery` · `/complete` | buyer → 204 |
| POST | `/api/orders/{id}/feedback` | `{rating,comment}` → 201; lần hai → 409 `feedback.duplicate` |
| GET | `/api/sellers/{id}/feedback-summary` | `{positive,neutral,negative,score,positivePercent}` |
| GET | `/api/seller/sales-report?from=&to=` | JSON, hoặc CSV khi gửi `Accept: text/csv` (custom OutputFormatter) |
| POST | `/api/admin/users/{id}/lock` · `/unlock` | cần bit `ManageUsers`, không có → 403 |
| GET | `/api/admin/dashboard` | cần bit `ViewDashboard` |
| POST | `/api/admin/listings/{id}/hide` | cần bit `ModerateListings` |

## 5. Quy trình TDD

```powershell
dotnet test --filter "FullyQualifiedName~Slice1"    # chỉ chạy test của lát mình
dotnet test                                         # chạy toàn bộ trước khi push
```

1. Chọn một test đỏ, đọc XML doc của method tương ứng. XML doc chính là spec.
2. Implement **vừa đủ** để test đó xanh. Không sửa test (xem AGENTS.md).
3. Commit `feat(BR-xx): green ...`. Tính năng mới thì viết test trước, commit `test(BR-xx): red`, sau đó mới implement.
4. Khi domain xanh hết thì làm API rồi tới trang Razor.

Hiện có vài integration test "xanh giả" vì route chưa tồn tại nên API trả 404 trùng với kỳ vọng (ví dụ `draft_listing_is_not_public`). Sau khi làm xong API, các test này vẫn phải xanh.

**Kiểm tra test có "láo" không (mutation testing):**

```powershell
dotnet tool restore
cd tests/Chobay.Tests
dotnet stryker --project Chobay.Domain.csproj
```

Stryker cố tình làm sai code (ví dụ đổi `>=` thành `>`). Test nào vẫn xanh sau khi code bị sửa sai nghĩa là test đó chưa đủ chặt. Mục tiêu: điểm mutation của Domain ≥ 80%.
