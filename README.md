# Chobay – Sàn thương mại điện tử C2C

ASP.NET Core **Web API** + **Razor Pages** (Razor đóng vai client gọi API) + **SQL Server**.

> Trợ lý AI: đọc [AGENTS.md](AGENTS.md) trước khi sửa code.

## 1. Cài đặt theo mô hình DB-First (mỗi máy làm một lần)

1. Mở SQL Server Management Studio (SSMS) hoặc `sqlcmd`, chạy lần lượt 2 script (đều đã lưu dạng **UTF-8 with BOM**; nếu chạy `sqlcmd` thì truyền thêm `-f 65001` để giữ nguyên dấu tiếng Việt):
   - [`database/ChobayDB.sql`](database/ChobayDB.sql) để tạo database `ChobayDB` cùng 11 bảng, ràng buộc và index.
   - [`database/ChobayDB_Seed.sql`](database/ChobayDB_Seed.sql) để nạp dữ liệu mẫu vào `ChobayDB` (ví dụ: `sqlcmd -S localhost -U sa -P ... -C -f 65001 -d ChobayDB -i database\ChobayDB_Seed.sql`, có thể chạy lại bất cứ lúc nào để reset dữ liệu về trạng thái ban đầu).
2. Mở [`src/Chobay.Api/appsettings.json`](src/Chobay.Api/appsettings.json), sửa `ConnectionStrings:MyCnn` (điền `User Id` và `Password` tài khoản SQL Server của máy bạn, ví dụ `sa`), và có thể tuỳ chỉnh mục `Jwt` (`Key`, `Issuer`, `Audience`, `AccessTokenMinutes`, `Claims`) nếu muốn.
   - Tuỳ chọn: chạy `scripts/setup-dev.ps1` để kiểm tra cấu hình `MyCnn`, khôi phục tool (`dotnet tool restore`) và build toàn bộ solution.
3. Chạy `scripts/run-dev.ps1`. Lệnh này mở API ở https://localhost:7267 và Web ở https://localhost:7274.
   - Trong Visual Studio: chuột phải Solution → *Configure Startup Projects* → *Multiple*, chọn `Chobay.Api` và `Chobay.Web`.

**Tài khoản mặc định khi chạy `ChobayDB_Seed.sql`** (mật khẩu chung `Chobay@123`):

| Email | Vai trò |
|---|---|
| `admin.chobay@gmail.com` | Admin, quyền 127 (toàn quyền) |
| `vanhanh.chobay@gmail.com` | Admin, quyền 9 (xem dashboard + xem mọi đơn) |
| `cskh.chobay@gmail.com` | Admin, quyền 25 (xem dashboard + xem mọi đơn + phân xử khiếu nại & đối soát VietQR) |
| `kiemduyet.chobay@gmail.com` | Admin, quyền 7 (xem dashboard + kiểm duyệt tin + quản lý user thường) |
| `docuhanoi.shop@gmail.com` | Người bán đã xác minh (Đồ Cũ Hà Nội) |
| `techcorner.vn@gmail.com` | Người bán đã xác minh (Tech Corner) |
| `nhasachnho.vn@gmail.com` | Người bán đã xác minh (Nhà Sách Nhỏ) |
| `saigon.retro@gmail.com` | Người bán đã xác minh (Sài Gòn Retro) |
| `giadung.minhanh@gmail.com` | Người bán đã xác minh (Gia Dụng Minh Anh) |
| `khoi.nguyenminh@gmail.com` | Người bán chưa xác minh, không được đăng bán (Nguyễn Minh Khôi) |
| `an.nguyenvan98@gmail.com` | Người mua, 2 địa chỉ tại Hà Nội (Nguyễn Văn An) |
| `binh.tranthi99@gmail.com` | Người mua, 2 địa chỉ tại TP.HCM (Trần Thị Bình) |
| `chau.leminh2001@gmail.com` | Người mua, địa chỉ mặc định tại Đà Nẵng (Lê Minh Châu) |
| `duc.phamhoang95@gmail.com` | Người mua, địa chỉ mặc định tại Hải Phòng (Phạm Hoàng Đức) |
| `linh.ngothuy97@gmail.com` | Người mua, địa chỉ mặc định tại Cần Thơ (Ngô Thuỳ Linh) |

## 2. Cấu trúc (3-Layer Architecture)

Solution được tổ chức gọn thành **3 project** dưới `src/` (`Chobay.Domain`, `Chobay.Api`, `Chobay.Web`), trong đó `Chobay.Api` tách rõ **3 tầng** (`Controllers` → `Services` → `Repositories` → `Data/ChobayDbContext`) theo mô hình DB-First:

```
database/ChobayDB.sql            Script T-SQL (DB-First, UTF-8 BOM) tạo database ChobayDB, 11 bảng, PK/FK, CHECK và index
database/ChobayDB_Seed.sql       Script T-SQL (UTF-8 BOM) nạp dữ liệu mẫu phong phú vào ChobayDB (idempotent)
src/Chobay.Domain                Domain Layer: entity, value object (StockLevel), máy trạng thái & quy tắc nghiệp vụ thuần
src/Chobay.Api                   Web API (chứa 3 tầng tách biệt rõ theo thư mục):
  ├── Controllers/               Controller Layer: nhận HTTP request, uỷ quyền cho Service Layer
  ├── Services/                  Service Layer: điều phối nghiệp vụ Domain + Repository Layer + background maintenance
  ├── Repositories/              Repository Layer: truy vấn SQL Server qua ChobayDbContext (atomic stock update, OData projection)
  ├── DTOs/                      Request/Response DTO & ListingODataDto
  ├── Data/                      ChobayDbContext & DbSeeder (dùng cho test ChobayDB_Test)
  └── Auth/ & Infrastructure/    JWT bitmask authorization, DomainExceptionMiddleware & ChobayExceptionHandler (ProblemDetails), CSV OutputFormatter
src/Chobay.Web                   Client UI: Razor Pages gọi API qua Services/ChobayApiClient, lưu JWT trong cookie HttpOnly (không truy cập DB)
tests/Chobay.Tests               Slice1_Seller / Slice2_Buyer / Slice3_PostSale (unit) + Integration (API + SQL Server thật ChobayDB_Test)
```

**Luồng phụ thuộc giữa các tầng:**
- `Chobay.Web` → HTTP (`ChobayApiClient` + `BearerTokenHandler`) → `Controller Layer` → `Service Layer` → `Repository Layer` → `ChobayDbContext` → SQL Server (`ChobayDB`).
- `Chobay.Domain` nằm ở lõi, được `Services`, `Repositories`, `Data`, `Auth`, `Infrastructure` và unit test sử dụng trực tiếp.

**Sơ đồ kiến trúc chi tiết (Repository & 3-Layer Flow):**

```mermaid
flowchart TB
    subgraph sg_web["src/Chobay.Web (Razor Pages Client UI)"]
        web_account["Pages/Account/<br/>Login, Register, Logout, AccessDenied"]
        web_listings["Pages/Listings & Index<br/>Index, Listings/Index, Listings/Detail, Terms"]
        web_cart_orders["Pages/Cart & Orders<br/>Cart/Index, Orders/Index, Orders/Detail"]
        web_seller["Pages/Seller/<br/>Seller/Index"]
        web_admin["Pages/Admin/<br/>Admin/Index"]
        web_shared["Pages/Shared/<br/>_Layout, _ValidationScriptsPartial"]
        web_wwwroot["wwwroot/<br/>css/site.css, js/site.js, images/products/"]
        web_services["Services/<br/>ChobayApiClient + BearerTokenHandler + ApiDtos"]
    end

    subgraph sg_api["src/Chobay.Api (ASP.NET Core Web API - 3 Layers)"]
        api_auth["Auth/<br/>TokenService + PermissionAuthorization"]
        api_infra["Infrastructure/<br/>DomainExceptionMiddleware, ChobayExceptionHandler,<br/>CsvSalesReportOutputFormatter"]
        api_ctrl["Controllers/<br/>9 REST & OData Controllers"]
        api_dtos["DTOs/<br/>AuthDtos, CatalogDtos, ListingODataDto, OrderDtos, AdminDtos"]
        api_svc["Services/<br/>10 Business Services + OrderMaintenanceBackgroundService"]
        api_repo["Repositories/<br/>8 IRepository Interfaces & Implementations"]
        api_data["Data/<br/>ChobayDbContext + DbSeeder"]
    end

    subgraph sg_domain["src/Chobay.Domain (Pure Domain Core)"]
        dom_users["Users/<br/>User"]
        dom_listings["Listings/<br/>Listing, ListingPrice, StockLevel"]
        dom_orders["Orders/<br/>Order, OrderStateMachine, Checkout"]
        dom_trust["Trust/<br/>Feedback"]
        dom_admin["Admin/<br/>AdminPermission"]
        dom_common["Common/<br/>DomainException"]
    end

    subgraph sg_db["database/ & SQL Server"]
        db_scripts["database/<br/>ChobayDB.sql & ChobayDB_Seed.sql"]
        db_main[("SQL Server<br/>ChobayDB (11 Tables)")]
    end

    subgraph sg_tests["tests/Chobay.Tests (xUnit + WebApplicationFactory)"]
        test_s1["Slice1_Seller/<br/>ListingTests, PriceScheduleTests, StockLevelTests"]
        test_s2["Slice2_Buyer/<br/>CheckoutCalculatorTests, OrderPaymentTests"]
        test_s3["Slice3_PostSale/<br/>FeedbackTests, FulfilmentTests, PermissionsTests"]
        test_int["Integration/<br/>ApiFactory, AuthApiTests, Slice1ApiTests, Slice2ApiTests, Slice3ApiTests"]
        db_test[("SQL Server<br/>ChobayDB_Test")]
    end

    web_account --> web_services
    web_listings --> web_services
    web_cart_orders --> web_services
    web_seller --> web_services
    web_admin --> web_services
    web_shared --> web_services
    web_shared -.->|"Static Assets"| web_wwwroot
    web_services -->|"HTTPS + Bearer JWT"| api_ctrl

    api_auth -->|"JWT & Permission Policy"| api_ctrl
    api_infra -->|"Middleware, ProblemDetails & CSV"| api_ctrl
    api_ctrl -->|"Request / Response DTOs"| api_dtos
    api_ctrl -->|"DI Service Interfaces"| api_svc
    api_svc -->|"IRepository + Domain Rules"| api_repo
    api_repo -->|"EF Core + Atomic SQL"| api_data
    api_data -->|"EF Core SQL Server"| db_main

    api_auth -->|"Bitmask Flags"| dom_admin
    api_infra -->|"Maps Error Code"| dom_common
    api_svc -->|"Listing & Stock Rules"| dom_listings
    api_svc -->|"OrderStateMachine & Checkout"| dom_orders
    api_svc -->|"Feedback & Trust Rules"| dom_trust
    api_svc -->|"User & DomainException"| dom_users
    api_data -->|"DbSet Entity Mapping"| dom_users

    db_scripts -->|"T-SQL DB-First"| db_main

    test_s1 -->|"Unit Tests"| dom_listings
    test_s2 -->|"Unit Tests"| dom_orders
    test_s3 -->|"Unit Tests"| dom_trust
    test_s3 -->|"Unit Tests"| dom_admin
    test_int -->|"WebApplicationFactory HTTP"| api_ctrl
    test_int -->|"Run database/ChobayDB.sql + DbSeeder"| db_test
```

**Hạ tầng dùng chung:**
- DB-First qua [`database/ChobayDB.sql`](database/ChobayDB.sql) và dữ liệu mẫu thuần SQL qua [`database/ChobayDB_Seed.sql`](database/ChobayDB_Seed.sql) (mật khẩu hash PBKDF2 chuẩn ASP.NET Core Identity).
- Đăng ký / đăng nhập (JWT đọc cấu hình `Jwt` + `Jwt:Claims` từ `appsettings.json`, rate limit đăng nhập).
- `DomainExceptionMiddleware` & `ChobayExceptionHandler` chuẩn hoá lỗi về `ProblemDetails` có mã `code`; ngoại lệ nghiệp vụ `DomainException` được map sang HTTP status code tương ứng.
- Layout, các trang Razor cho Buyer / Seller / Admin, `HttpClient` tự gắn Bearer token.

## 3. Phân công theo lát dọc

| | Người 1: Người bán & Sản phẩm | Người 2: Giỏ → Đơn → Thanh toán | Người 3: Sau bán hàng & Quản trị |
|---|---|---|---|
| Domain | `Listings/StockLevel.cs`, `Listing.cs`, `ListingPrice.cs` | `Orders/Checkout.cs`, phần "Người 2" trong `Order.cs`, `OrderStateMachine.cs` | `Admin/AdminPermission.cs`, `Trust/Feedback.cs`, phần "Người 3" trong `Order.cs` |
| Unit test | `Slice1_Seller/*` | `Slice2_Buyer/*` | `Slice3_PostSale/*` |
| Integration test | `Integration/Slice1ApiTests.cs` | `Integration/Slice2ApiTests.cs` | `Integration/Slice3ApiTests.cs` |

`OrderStateMachine` dùng chung cho cả hai người: ai làm trước thì implement, người kia dùng lại.

### Danh mục yêu cầu (BR)

| Mã | Yêu cầu | Người |
|---|---|---|
| BR-CAT-01 | Đăng tin, vòng đời Draft → Published ⇄ tạm ngừng → Ended, tồn kho lật bit | 1 |
| BR-CAT-02 | Tìm kiếm, lọc, phân trang bằng OData (`$top` tối đa 50) | 1 |
| BR-CAT-03 | Giá theo thời gian (thực thể yếu), giá hẹn giờ, "giá trước đó" | 1 |
| BR-CHK-01 | Giỏ hàng lưu trên server | 2 |
| BR-CHK-02 | Checkout tách đơn theo seller, combined shipping, giữ hàng nguyên tử (không oversell) | 2 |
| BR-PAY-01 | Thanh toán chuyển khoản VietQR + Admin đối soát (xác thực khớp số tiền, mã FT chống trùng, giữ tương thích API nội bộ + `Idempotency-Key`, không hỗ trợ COD) | 2 (+3) |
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
| POST | `/api/listings/{id}/images` | `multipart/form-data` (`files`: 1–5 ảnh JPG/PNG/WebP ≤ 5MB, kiểm tra magic bytes) → 200 |
| DELETE | `/api/listings/{id}/images/{imageId}` | 204 (tin `Published` không được xoá ảnh cuối) |
| GET | `/api/uploads/listings/{fileName}` | Trả tệp ảnh đã upload (`X-Content-Type-Options: nosniff`) |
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
| POST | `/api/admin/orders/{id}/confirm-transfer` | `{bankTransactionId,receivedAmount}` → 200 `{paymentId,providerTxnId}`; cần bit `ViewAllOrders \| ResolveDisputes` |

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
