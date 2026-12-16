-- ============================================================================
-- Chobay - Script nạp dữ liệu mẫu thực tế cho SQL Server (ChobayDB)
-- Có thể chạy lại bất cứ lúc nào (idempotent): xoá dữ liệu cũ theo đúng thứ tự
-- khoá ngoại, reset IDENTITY về 0 rồi nạp lại đồng bộ.
-- Mật khẩu chung của toàn bộ 15 tài khoản: Chobay@123
-- ============================================================================

USE [ChobayDB];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    -- ========================================================================
    -- 1. Xoá dữ liệu cũ theo đúng thứ tự phụ thuộc FK và reset IDENTITY
    -- ========================================================================
    DELETE FROM [dbo].[Payments];
    DELETE FROM [dbo].[Feedbacks];
    DELETE FROM [dbo].[OrderItems];
    DELETE FROM [dbo].[Orders];
    DELETE FROM [dbo].[CartItems];
    DELETE FROM [dbo].[ListingImages];
    DELETE FROM [dbo].[ListingPrices];
    DELETE FROM [dbo].[Listings];
    DELETE FROM [dbo].[Addresses];
    DELETE FROM [dbo].[Categories];
    DELETE FROM [dbo].[Users];

    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[Payments]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[Payments]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[Feedbacks]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[Feedbacks]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[OrderItems]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[OrderItems]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[Orders]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[Orders]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[CartItems]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[CartItems]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[ListingImages]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[ListingImages]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[Listings]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[Listings]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[Addresses]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[Addresses]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[Categories]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[Categories]', RESEED, 0) WITH NO_INFOMSGS;
    IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND last_value IS NOT NULL)
        DBCC CHECKIDENT ('[dbo].[Users]', RESEED, 0) WITH NO_INFOMSGS;

    -- Mốc UTC hiện tại và PBKDF2 PasswordHash chuẩn ASP.NET Core Identity cho mật khẩu "Chobay@123"
    DECLARE @Now DATETIME2 = SYSUTCDATETIME();
    DECLARE @PwdHash NVARCHAR(256) = N'AQAAAAIAAYagAAAAEEgMtWOb82ExQp69vvepDiv/EEiz6VhHpg7Uwkej8AU9AeoAC3fu/z6e4G76fkVEXA==';

    -- ========================================================================
    -- 2. Nạp 15 Users (Id 1..15)
    -- ========================================================================
    INSERT INTO [dbo].[Users] ([Email], [DisplayName], [PasswordHash], [IsSellerVerified], [AdminPermissions], [IsLocked], [CreatedAtUtc])
    VALUES
        (N'admin.chobay@gmail.com',     N'Trần Quốc Huy',     @PwdHash, 0, 127, 0, DATEADD(DAY, -180, @Now)), -- 1: SuperAdmin (toàn quyền)
        (N'vanhanh.chobay@gmail.com',   N'Phạm Hoàng Nam',    @PwdHash, 0,   9, 0, DATEADD(DAY, -160, @Now)), -- 2: Monitor (1|8)
        (N'cskh.chobay@gmail.com',      N'Vũ Thanh Thảo',     @PwdHash, 0,  25, 0, DATEADD(DAY, -150, @Now)), -- 3: Support (1|8|16)
        (N'kiemduyet.chobay@gmail.com', N'Đặng Minh Tuấn',    @PwdHash, 0,   7, 0, DATEADD(DAY, -145, @Now)), -- 4: Moderator (1|2|4)
        (N'docuhanoi.shop@gmail.com',   N'Đồ Cũ Hà Nội',      @PwdHash, 1,   0, 0, DATEADD(DAY, -140, @Now)), -- 5: Shop 1
        (N'techcorner.vn@gmail.com',    N'Tech Corner',       @PwdHash, 1,   0, 0, DATEADD(DAY, -135, @Now)), -- 6: Shop 2
        (N'nhasachnho.vn@gmail.com',    N'Nhà Sách Nhỏ',      @PwdHash, 1,   0, 0, DATEADD(DAY, -130, @Now)), -- 7: Shop 3
        (N'saigon.retro@gmail.com',     N'Sài Gòn Retro',     @PwdHash, 1,   0, 0, DATEADD(DAY, -120, @Now)), -- 8: Shop 4
        (N'giadung.minhanh@gmail.com',  N'Gia Dụng Minh Anh', @PwdHash, 1,   0, 0, DATEADD(DAY, -110, @Now)), -- 9: Shop 5
        (N'khoi.nguyenminh@gmail.com',  N'Nguyễn Minh Khôi',  @PwdHash, 0,   0, 0, DATEADD(DAY,  -45, @Now)), -- 10: Chưa xác minh seller
        (N'an.nguyenvan98@gmail.com',   N'Nguyễn Văn An',     @PwdHash, 0,   0, 0, DATEADD(DAY,  -95, @Now)), -- 11: Buyer 1
        (N'binh.tranthi99@gmail.com',   N'Trần Thị Bình',     @PwdHash, 0,   0, 0, DATEADD(DAY,  -90, @Now)), -- 12: Buyer 2
        (N'chau.leminh2001@gmail.com',  N'Lê Minh Châu',      @PwdHash, 0,   0, 0, DATEADD(DAY,  -85, @Now)), -- 13: Buyer 3
        (N'duc.phamhoang95@gmail.com',  N'Phạm Hoàng Đức',    @PwdHash, 0,   0, 0, DATEADD(DAY,  -80, @Now)), -- 14: Buyer 4
        (N'linh.ngothuy97@gmail.com',   N'Ngô Thuỳ Linh',     @PwdHash, 0,   0, 0, DATEADD(DAY,  -75, @Now)); -- 15: Buyer 5

    -- ========================================================================
    -- 3. Nạp 9 Addresses tại Hà Nội, TP.HCM, Đà Nẵng, Hải Phòng, Cần Thơ
    -- ========================================================================
    INSERT INTO [dbo].[Addresses] ([UserId], [FullName], [Phone], [Line], [City], [IsDefault])
    VALUES
        (11, N'Nguyễn Văn An',           N'0912345678', N'12 Trần Duy Hưng, Cầu Giấy',        N'Hà Nội',          1), -- 1: Buyer 1 mặc định
        (11, N'Nguyễn Văn An (Công ty)', N'0912345678', N'Tòa nhà FPT, 17 Duy Tân, Cầu Giấy', N'Hà Nội',          0), -- 2: Buyer 1 phụ
        (12, N'Trần Thị Bình',           N'0983456789', N'45 Nguyễn Huệ, Bến Nghé, Quận 1',   N'TP. Hồ Chí Minh', 1), -- 3: Buyer 2 mặc định
        (12, N'Trần Thị Bình (Nhà)',     N'0983456789', N'210 Lê Văn Sỹ, Phường 14, Quận 3',  N'TP. Hồ Chí Minh', 0), -- 4: Buyer 2 phụ
        (13, N'Lê Minh Châu',            N'0905678912', N'8 Bạch Đằng, Thạch Thang, Hải Châu',N'Đà Nẵng',         1), -- 5: Buyer 3 mặc định
        (14, N'Phạm Hoàng Đức',          N'0934567890', N'118 Lạch Tray, Ngô Quyền',          N'Hải Phòng',       1), -- 6: Buyer 4 mặc định
        (15, N'Ngô Thuỳ Linh',           N'0978123456', N'56 Đường 30/4, An Phú, Ninh Kiều',  N'Cần Thơ',         1), -- 7: Buyer 5 mặc định
        (10, N'Nguyễn Minh Khôi',        N'0961234567', N'34 Phố Huế, Hai Bà Trưng',          N'Hà Nội',          1), -- 8: Khôi
        ( 8, N'Sài Gòn Retro',           N'0909888777', N'192 Nguyễn Đình Chiểu, Quận 3',     N'TP. Hồ Chí Minh', 1); -- 9: Seller 4

    -- ========================================================================
    -- 4. Nạp 6 Categories (Id 1..6)
    -- ========================================================================
    INSERT INTO [dbo].[Categories] ([Name])
    VALUES
        (N'Điện thoại & Phụ kiện'), -- 1
        (N'Máy tính'),              -- 2
        (N'Sách'),                  -- 3
        (N'Thời trang'),            -- 4
        (N'Đồ gia dụng'),           -- 5
        (N'Đồ sưu tầm');            -- 6

    -- ========================================================================
    -- 5. Nạp 27 Listings (24 tin đang bán = đúng 2 trang 12 món, 1 tạm ngừng, 1 nháp, 1 kết thúc)
    --    Condition: 0=New, 1=Used, 2=Refurbished, 3=ForParts
    --    Status:    0=Draft, 1=Published, 2=Ended
    --    Stock:     >=0 đang bán; <0 tạm ngừng với số lượng thực = ~Stock
    -- ========================================================================
    INSERT INTO [dbo].[Listings] ([SellerId], [CategoryId], [Title], [Description], [Condition], [ShippingFee], [Status], [Stock], [CreatedAtUtc])
    VALUES
        -- Danh mục 1: Điện thoại & Phụ kiện (1..6)
        (6, 1, N'iPhone 13 128GB Xanh dương, pin 89%',           N'Máy quốc tế nguyên bản, ngoại hình đẹp 98%, pin 89%, đầy đủ hộp và cáp zin theo máy.',                     1, 30000.00, 1,   4, DATEADD(DAY, -58, @Now)), -- 1
        (6, 1, N'Tai nghe Sony WH-1000XM4 chống ồn',             N'Hàng tân trang chính hãng, đệm tai mới thay êm ái, chống ồn chủ động hoạt động hoàn hảo.',              2, 25000.00, 1,   6, DATEADD(DAY, -57, @Now)), -- 2
        (6, 1, N'Cáp sạc nhanh USB-C bọc dù 2m Anker',           N'Hàng mới nguyên hộp, hỗ trợ sạc nhanh PD 100W, dây dù bện chống đứt gãy siêu bền.',                       0, 15000.00, 1, 120, DATEADD(DAY, -56, @Now)), -- 3
        (6, 1, N'AirPods Pro Gen 2 (USB-C) nguyên seal',         N'Tai nghe Apple AirPods Pro 2 cổng USB-C mới 100% nguyên seal, bảo hành chính hãng 12 tháng.',             0,     0.00, 1,   9, DATEADD(DAY, -55, @Now)), -- 4
        (5, 1, N'iPad Air 5 M1 64GB Wi-Fi Xanh',                 N'Máy ít dùng còn rất mới, màn hình đã dán cường lực, tặng kèm bao da nam châm.',                           1, 35000.00, 1,   3, DATEADD(DAY, -54, @Now)), -- 5
        (9, 1, N'Củ sạc nhanh GaN 65W 3 cổng + cáp USB-C',       N'Bộ sạc GaN nhỏ gọn 2 cổng Type-C và 1 cổng USB-A, sạc cùng lúc laptop và điện thoại.',                      0, 15000.00, 1,  18, DATEADD(DAY, -53, @Now)), -- 6

        -- Danh mục 2: Máy tính (7..11)
        (6, 2, N'Laptop ThinkPad T480 Core i5 8GB/256GB',        N'Dòng máy doanh nhân siêu bền, bàn phím gõ êm, pin 2 cell còn tốt ~4 tiếng văn phòng.',                     1, 50000.00, 1,   3, DATEADD(DAY, -51, @Now)), -- 7
        (6, 2, N'MacBook Air M1 2020 8GB/256GB Gray',            N'Máy tân trang kiểm định kỹ, pin còn 94%, ngoại hình đẹp không cấn móp, kèm sạc zin 30W.',                  2,     0.00, 1,   4, DATEADD(DAY, -50, @Now)), -- 8
        (6, 2, N'Bàn phím cơ Keychron K2 V2 Hot-swap',           N'Bàn phím cơ không dây 75%, switch Gateron Brown, kết nối Bluetooth 5.1 tối đa 3 thiết bị.',               0, 30000.00, 1,  10, DATEADD(DAY, -49, @Now)), -- 9
        (6, 2, N'Chuột Logitech MX Master 3 (lỗi nút cuộn)',     N'Ngoại hình đẹp, cảm biến laser mượt, nút cuộn ngang bị kẹt nhẹ, phù hợp lấy linh kiện.',                  3, 20000.00, 1,   2, DATEADD(DAY, -48, @Now)), -- 10
        (6, 2, N'Màn hình Dell UltraSharp 24 inch P2419H',       N'Tấm nền IPS Full HD chuẩn màu đồ hoạ, chân xoay 90 độ linh hoạt, không điểm chết.',                       1, 80000.00, 1,  -4, DATEADD(DAY, -47, @Now)), -- 11 (tạm ngừng, còn 3)

        -- Danh mục 3: Sách (12..16)
        (7, 3, N'Clean Code – Robert C. Martin (Bản tiếng Anh)', N'Sách gốc giấy đẹp, không gạch chân ghi chú, phù hợp lập trình viên rèn kỹ năng viết code sạch.',         1, 20000.00, 1,   8, DATEADD(DAY, -44, @Now)), -- 12
        (7, 3, N'Designing Data-Intensive Applications (DDIA)',  N'Tài liệu gối đầu giường về hệ thống phân tán và cơ sở dữ liệu hiện đại, sách mới 100%.',                   0,     0.00, 1,   7, DATEADD(DAY, -41, @Now)), -- 13
        (7, 3, N'Nhà Giả Kim – Ấn bản bìa vải sưu tầm',          N'Ấn bản bìa cứng bọc vải cổ điển, giấy ngà chống loá bảo quản như mới trong túi bọc.',                   0, 20000.00, 1,   5, DATEADD(DAY, -40, @Now)), -- 14
        (7, 3, N'Sách lập trình C# và .NET hiện đại',            N'Tổng hợp kiến thức C# và ASP.NET Core Web API từ cơ bản đến nâng cao.',                                   0, 20000.00, 0,  -6, DATEADD(DAY, -39, @Now)), -- 15 (Draft, còn 5)
        (7, 3, N'Từ điển Anh-Việt Oxford bìa cứng',              N'Từ điển dày dặn cho người học tiếng Anh, giấy hơi ngả màu theo thời gian.',                               1, 20000.00, 2,  -1, DATEADD(DAY, -38, @Now)), -- 16 (Ended, còn 0)

        -- Danh mục 4: Thời trang (17..20)
        (5, 4, N'Áo khoác jean Levi''s Trucker size M',          N'Chất denim dày dặn đứng form, màu xanh wash tự nhiên, khuy đồng nguyên bản không gỉ.',                     1, 25000.00, 1,   3, DATEADD(DAY, -37, @Now)), -- 17
        (8, 4, N'Giày Converse Chuck 70 Hi Black size 41',       N'Phiên bản cổ cao đế ngà vintage, vải canvas 12oz bền chắc, mới nguyên hộp.',                              0, 30000.00, 1,   6, DATEADD(DAY, -36, @Now)), -- 18
        (8, 4, N'Giày sneaker trắng tối giản Classic size 40',   N'Thiết kế da tổng hợp mềm mại dễ phối đồ, đế cao su êm chân chống trơn trượt.',                             0,     0.00, 1,  11, DATEADD(DAY, -35, @Now)), -- 19
        (8, 4, N'Balo vải canvas vintage đi học đi làm',         N'Kiểu dáng cổ điển phối dây da, đựng vừa vở A4 và laptop 14 inch.',                                         0, 25000.00, 1,   9, DATEADD(DAY, -34, @Now)), -- 20

        -- Danh mục 5: Đồ gia dụng (21..24)
        (9, 5, N'Nồi cơm điện Sharp 1.8L lòng chống dính',       N'Nồi hoạt động bền bỉ, giữ ấm 12 giờ, lòng nồi còn nguyên lớp chống dính không bong tróc.',                1, 40000.00, 1,   5, DATEADD(DAY, -30, @Now)), -- 21
        (9, 5, N'Quạt đứng Panasonic F-409K có điều khiển',      N'Motor bạc đạn chạy êm ru, đã bảo dưỡng tra dầu, có hẹn giờ và 3 mức gió.',                                2, 60000.00, 1,   0, DATEADD(DAY, -29, @Now)), -- 22 (hết hàng)
        (9, 5, N'Máy pha cà phê Espresso mini 15 bar',          N'Áp suất chuẩn 15 bar cho lớp crema dày mịn, có vòi đánh sữa pha cappuccino tại nhà.',                     0, 35000.00, 1,   7, DATEADD(DAY, -28, @Now)), -- 23
        (9, 5, N'Nồi chiên không dầu Philips 4.1L',              N'Công nghệ Rapid Air giảm 90% dầu mỡ, giỏ chiên tháo rời dễ vệ sinh, mới nguyên thùng.',                   0,     0.00, 1,   6, DATEADD(DAY, -27, @Now)), -- 24

        -- Danh mục 6: Đồ sưu tầm (25..27)
        (5, 6, N'Tem thư Việt Nam 1975 (bộ 10 con nguyên keo)',  N'Bộ tem kỷ niệm lịch sử còn nguyên keo mặt sau, không rách răng, đựng trong phơi bảo quản.',               1, 15000.00, 1,   2, DATEADD(DAY, -23, @Now)), -- 25
        (8, 6, N'Đồng hồ Orient cơ cổ mặt bạc dây da',           N'Máy cơ automatic hoạt động chuẩn xác, mặt kính mica trong, dây da bò thủ công mới thay.',                  1, 30000.00, 1,   2, DATEADD(DAY, -22, @Now)), -- 26
        (8, 6, N'Máy ảnh film Canon AE-1 kèm lens 50mm f/1.8',   N'Đã lau dầu kiểm tra tốc độ màn trập, đo sáng nhạy, ống kính trong không mốc rễ.',                        2, 35000.00, 1,   2, DATEADD(DAY, -21, @Now)); -- 27

    -- ========================================================================
    -- 6. Nạp ListingImages: 26 file ảnh riêng biệt ánh xạ 1-1 cho từng sản phẩm
    -- ========================================================================
    INSERT INTO [dbo].[ListingImages] ([ListingId], [Url], [SortOrder])
    VALUES
        ( 1, N'/images/products/iphone13.jpg',         0),
        ( 2, N'/images/products/sony-xm4.jpg',         0),
        ( 3, N'/images/products/usbc-cable.jpg',       0),
        ( 4, N'/images/products/airpods-pro.jpg',      0),
        ( 5, N'/images/products/ipad-air.jpg',         0),
        ( 6, N'/images/products/gan-charger.jpg',      0),
        ( 7, N'/images/products/thinkpad.jpg',         0),
        ( 8, N'/images/products/macbook-air.jpg',      0),
        ( 9, N'/images/products/keychron-k2.jpg',      0),
        (10, N'/images/products/mx-master3.jpg',       0),
        (11, N'/images/products/dell-monitor.jpg',     0),
        (12, N'/images/products/tech-books.jpg',       0),
        (13, N'/images/products/ddia-book.jpg',        0),
        (14, N'/images/products/novel-book.jpg',       0),
        (15, N'/images/products/tech-books.jpg',       0),
        (16, N'/images/products/oxford-dict.jpg',      0),
        (17, N'/images/products/levis-jacket.jpg',     0),
        (18, N'/images/products/converse-chuck70.jpg', 0),
        (19, N'/images/products/sneakers-white.jpg',   0),
        (20, N'/images/products/backpack.jpg',         0),
        (21, N'/images/products/rice-cooker.jpg',      0),
        (22, N'/images/products/panasonic-fan.jpg',    0),
        (23, N'/images/products/coffee-maker.jpg',     0),
        (24, N'/images/products/air-fryer.jpg',        0),
        (25, N'/images/products/vietnam-stamps.jpg',   0),
        (26, N'/images/products/orient-watch.jpg',     0),
        (27, N'/images/products/camera-vintage.jpg',   0);

    -- ========================================================================
    -- 7. Nạp ListingPrices (giá lịch sử, giá hiện hành & 4 tin hẹn giờ tương lai +3 ngày)
    -- ========================================================================
    INSERT INTO [dbo].[ListingPrices] ([ListingId], [EffectiveFromUtc], [Price])
    VALUES
        ( 1, DATEADD(DAY, -55, @Now),  9490000.00),
        ( 1, DATEADD(DAY, -30, @Now),  8890000.00),
        ( 1, DATEADD(DAY, -12, @Now),  8490000.00),
        ( 2, DATEADD(DAY, -45, @Now),  3650000.00),
        ( 2, DATEADD(DAY, -10, @Now),  3200000.00),
        ( 3, DATEADD(DAY, -40, @Now),    89000.00),
        ( 4, DATEADD(DAY, -40, @Now),  5290000.00),
        ( 4, DATEADD(DAY,  -7, @Now),  4790000.00),
        ( 4, DATEADD(DAY,   3, @Now),  4590000.00), -- Hẹn giờ +3 ngày
        ( 5, DATEADD(DAY, -42, @Now), 11500000.00),
        ( 5, DATEADD(DAY,  -9, @Now), 10200000.00),
        ( 6, DATEADD(DAY, -35, @Now),   420000.00),
        ( 6, DATEADD(DAY,  -5, @Now),   360000.00),
        ( 7, DATEADD(DAY, -45, @Now),  6500000.00),
        ( 7, DATEADD(DAY, -14, @Now),  5900000.00),
        ( 7, DATEADD(DAY,   3, @Now),  5500000.00), -- Hẹn giờ +3 ngày
        ( 8, DATEADD(DAY, -40, @Now), 14900000.00),
        ( 8, DATEADD(DAY, -11, @Now), 13500000.00),
        ( 9, DATEADD(DAY, -42, @Now),  2090000.00),
        ( 9, DATEADD(DAY, -22, @Now),  1950000.00),
        ( 9, DATEADD(DAY,  -8, @Now),  1750000.00),
        (10, DATEADD(DAY, -30, @Now),   350000.00),
        (11, DATEADD(DAY, -38, @Now),  2400000.00),
        (11, DATEADD(DAY, -15, @Now),  2100000.00),
        (12, DATEADD(DAY, -40, @Now),   220000.00),
        (12, DATEADD(DAY, -12, @Now),   180000.00),
        (13, DATEADD(DAY, -34, @Now),   820000.00),
        (13, DATEADD(DAY,  -5, @Now),   740000.00),
        (13, DATEADD(DAY,   3, @Now),   710000.00), -- Hẹn giờ +3 ngày
        (14, DATEADD(DAY, -28, @Now),   320000.00),
        (14, DATEADD(DAY,  -9, @Now),   260000.00),
        (15, DATEADD(DAY, -20, @Now),   120000.00),
        (16, DATEADD(DAY, -35, @Now),    90000.00),
        (17, DATEADD(DAY, -34, @Now),   520000.00),
        (17, DATEADD(DAY,  -9, @Now),   420000.00),
        (18, DATEADD(DAY, -33, @Now),  1550000.00),
        (18, DATEADD(DAY, -10, @Now),  1350000.00),
        (19, DATEADD(DAY, -30, @Now),   980000.00),
        (19, DATEADD(DAY,  -7, @Now),   850000.00),
        (20, DATEADD(DAY, -28, @Now),   450000.00),
        (20, DATEADD(DAY,  -6, @Now),   390000.00),
        (21, DATEADD(DAY, -28, @Now),   550000.00),
        (21, DATEADD(DAY, -10, @Now),   450000.00),
        (22, DATEADD(DAY, -26, @Now),   920000.00),
        (22, DATEADD(DAY,  -8, @Now),   780000.00),
        (23, DATEADD(DAY, -25, @Now),  2490000.00),
        (23, DATEADD(DAY, -12, @Now),  2150000.00),
        (23, DATEADD(DAY,   3, @Now),  1990000.00), -- Hẹn giờ +3 ngày
        (24, DATEADD(DAY, -24, @Now),  2190000.00),
        (24, DATEADD(DAY,  -9, @Now),  1850000.00),
        (25, DATEADD(DAY, -22, @Now),   720000.00),
        (25, DATEADD(DAY, -14, @Now),   650000.00),
        (26, DATEADD(DAY, -21, @Now),  3200000.00),
        (26, DATEADD(DAY, -11, @Now),  2800000.00),
        (27, DATEADD(DAY, -20, @Now),  4600000.00),
        (27, DATEADD(DAY,  -8, @Now),  4150000.00);

    -- ========================================================================
    -- 8. Nạp 20 Orders (Id 1..20) đủ 6 trạng thái:
    --    5 Completed (4), 3 Delivered (3), 3 Shipped (2), 4 Paid (1),
    --    3 PendingPayment (0), 2 Cancelled (5)
    -- ========================================================================
    DECLARE @Addr11a NVARCHAR(400) = N'Nguyễn Văn An, 0912345678, 12 Trần Duy Hưng, Cầu Giấy, Hà Nội';
    DECLARE @Addr11b NVARCHAR(400) = N'Nguyễn Văn An (Công ty), 0912345678, Tòa nhà FPT, 17 Duy Tân, Cầu Giấy, Hà Nội';
    DECLARE @Addr12a NVARCHAR(400) = N'Trần Thị Bình, 0983456789, 45 Nguyễn Huệ, Bến Nghé, Quận 1, TP. Hồ Chí Minh';
    DECLARE @Addr12b NVARCHAR(400) = N'Trần Thị Bình (Nhà), 0983456789, 210 Lê Văn Sỹ, Phường 14, Quận 3, TP. Hồ Chí Minh';
    DECLARE @Addr13  NVARCHAR(400) = N'Lê Minh Châu, 0905678912, 8 Bạch Đằng, Thạch Thang, Hải Châu, Đà Nẵng';
    DECLARE @Addr14  NVARCHAR(400) = N'Phạm Hoàng Đức, 0934567890, 118 Lạch Tray, Ngô Quyền, Hải Phòng';
    DECLARE @Addr15  NVARCHAR(400) = N'Ngô Thuỳ Linh, 0978123456, 56 Đường 30/4, An Phú, Ninh Kiều, Cần Thơ';

    INSERT INTO [dbo].[Orders]
        ([BuyerId], [SellerId], [Status], [Subtotal], [ShippingFee], [Total], [ShippingAddress],
         [Carrier], [TrackingNumber], [CancelReason],
         [CreatedAtUtc], [PaidAtUtc], [ShippedAtUtc], [DeliveredAtUtc], [CompletedAtUtc], [CancelledAtUtc])
    VALUES
        -- 5 Completed (Id 1..5)
        (11, 7, 4,   920000.00, 20000.00,   940000.00, @Addr11a, N'GHN',          N'GHN840101',  NULL, DATEADD(DAY, -40, @Now), DATEADD(MINUTE, 5, DATEADD(DAY, -40, @Now)), DATEADD(DAY, -39, @Now), DATEADD(DAY, -37, @Now), DATEADD(DAY, -36, @Now), NULL), -- 1
        (12, 6, 4,  3378000.00, 25000.00,  3403000.00, @Addr12a, N'GHTK',         N'GHTK840102', NULL, DATEADD(DAY, -35, @Now), DATEADD(MINUTE, 6, DATEADD(DAY, -35, @Now)), DATEADD(DAY, -34, @Now), DATEADD(DAY, -32, @Now), DATEADD(DAY, -31, @Now), NULL), -- 2
        (13, 6, 4,  1839000.00, 30000.00,  1869000.00, @Addr13,  N'Viettel Post', N'VTP840103',  NULL, DATEADD(DAY, -28, @Now), DATEADD(MINUTE, 4, DATEADD(DAY, -28, @Now)), DATEADD(DAY, -27, @Now), DATEADD(DAY, -25, @Now), DATEADD(DAY, -24, @Now), NULL), -- 3
        (14, 8, 4,  1740000.00, 30000.00,  1770000.00, @Addr14,  N'GHN',          N'GHN840104',  NULL, DATEADD(DAY, -22, @Now), DATEADD(MINUTE, 8, DATEADD(DAY, -22, @Now)), DATEADD(DAY, -21, @Now), DATEADD(DAY, -19, @Now), DATEADD(DAY, -18, @Now), NULL), -- 4
        (15, 9, 4,   810000.00, 40000.00,   850000.00, @Addr15,  N'GHTK',         N'GHTK840105', NULL, DATEADD(DAY, -16, @Now), DATEADD(MINUTE, 3, DATEADD(DAY, -16, @Now)), DATEADD(DAY, -15, @Now), DATEADD(DAY, -13, @Now), DATEADD(DAY, -12, @Now), NULL), -- 5

        -- 3 Delivered (Id 6..8, DeliveredAtUtc trong 3 ngày gần đây)
        (11, 5, 3,  1070000.00, 25000.00,  1095000.00, @Addr11b, N'GHN',          N'GHN840106',  NULL, DATEADD(DAY,  -6, @Now), DATEADD(MINUTE, 7, DATEADD(DAY,  -6, @Now)), DATEADD(DAY,  -5, @Now), DATEADD(DAY,  -3, @Now), NULL, NULL), -- 6
        (12, 9, 3,  1850000.00,     0.00,  1850000.00, @Addr12b, N'Viettel Post', N'VTP840107',  NULL, DATEADD(DAY,  -5, @Now), DATEADD(MINUTE, 5, DATEADD(DAY,  -5, @Now)), DATEADD(DAY,  -4, @Now), DATEADD(DAY,  -2, @Now), NULL, NULL), -- 7
        (11, 6, 3,  8579000.00, 30000.00,  8609000.00, @Addr11a, N'GHN',          N'GHN840108',  NULL, DATEADD(DAY,  -4, @Now), DATEADD(MINUTE, 5, DATEADD(DAY,  -4, @Now)), DATEADD(DAY,  -3, @Now), DATEADD(DAY,  -1, @Now), NULL, NULL), -- 8

        -- 3 Shipped (Id 9..11)
        (13, 7, 2,   260000.00, 20000.00,   280000.00, @Addr13,  N'GHTK',         N'GHTK840109', NULL, DATEADD(DAY,  -3, @Now), DATEADD(MINUTE, 4, DATEADD(DAY,  -3, @Now)), DATEADD(DAY,  -2, @Now), NULL, NULL, NULL), -- 9
        (14, 5, 2, 10200000.00, 35000.00, 10235000.00, @Addr14,  N'Viettel Post', N'VTP840110',  NULL, DATEADD(DAY,  -2, @Now), DATEADD(MINUTE, 9, DATEADD(DAY,  -2, @Now)), DATEADD(DAY,  -1, @Now), NULL, NULL, NULL), -- 10
        (15, 8, 2,  2800000.00, 30000.00,  2830000.00, @Addr15,  N'GHN',          N'GHN840111',  NULL, DATEADD(DAY,  -2, @Now), DATEADD(MINUTE, 6, DATEADD(DAY,  -2, @Now)), DATEADD(DAY,  -1, @Now), NULL, NULL, NULL), -- 11

        -- 4 Paid (Id 12..15)
        (12, 8, 1,  4150000.00, 35000.00,  4185000.00, @Addr12a, NULL, NULL, NULL, DATEADD(HOUR, -20, @Now), DATEADD(MINUTE, 5, DATEADD(HOUR, -20, @Now)), NULL, NULL, NULL, NULL), -- 12
        (11, 6, 1, 18290000.00,     0.00, 18290000.00, @Addr11b, NULL, NULL, NULL, DATEADD(HOUR, -16, @Now), DATEADD(MINUTE, 4, DATEADD(HOUR, -16, @Now)), NULL, NULL, NULL, NULL), -- 13
        (13, 9, 1,  2150000.00, 35000.00,  2185000.00, @Addr13,  NULL, NULL, NULL, DATEADD(HOUR, -10, @Now), DATEADD(MINUTE, 6, DATEADD(HOUR, -10, @Now)), NULL, NULL, NULL, NULL), -- 14
        (14, 6, 1,  6250000.00, 50000.00,  6300000.00, @Addr14,  NULL, NULL, NULL, DATEADD(HOUR,  -5, @Now), DATEADD(MINUTE, 7, DATEADD(HOUR,  -5, @Now)), NULL, NULL, NULL, NULL), -- 15

        -- 3 PendingPayment (Id 16..18, CreatedAtUtc = -2 phút để chờ đối soát VietQR)
        (11, 8, 0,   390000.00, 25000.00,   415000.00, @Addr11a, NULL, NULL, NULL, DATEADD(MINUTE, -2, @Now), NULL, NULL, NULL, NULL, NULL), -- 16
        (12, 7, 0,   920000.00, 20000.00,   940000.00, @Addr12a, NULL, NULL, NULL, DATEADD(MINUTE, -2, @Now), NULL, NULL, NULL, NULL, NULL), -- 17
        (14, 9, 0,  2150000.00, 35000.00,  2185000.00, @Addr14,  NULL, NULL, NULL, DATEADD(MINUTE, -2, @Now), NULL, NULL, NULL, NULL, NULL), -- 18

        -- 2 Cancelled (Id 19..20)
        (13, 6, 5,  1750000.00, 30000.00,  1780000.00, @Addr13,  NULL, NULL, N'Quá hạn thanh toán',                    DATEADD(DAY, -7, @Now), NULL, NULL, NULL, NULL, DATEADD(MINUTE, 16, DATEADD(DAY, -7, @Now))), -- 19
        (15, 5, 5,   420000.00, 25000.00,   445000.00, @Addr15,  NULL, NULL, N'Người mua đổi ý trước khi thanh toán', DATEADD(DAY, -4, @Now), NULL, NULL, NULL, NULL, DATEADD(MINUTE,  8, DATEADD(DAY, -4, @Now))); -- 20

    -- ========================================================================
    -- 9. Nạp OrderItems cho toàn bộ 20 đơn
    -- ========================================================================
    INSERT INTO [dbo].[OrderItems] ([OrderId], [ListingId], [TitleSnapshot], [UnitPrice], [Quantity])
    VALUES
        ( 1, 12, N'Clean Code – Robert C. Martin (Bản tiếng Anh)',     180000.00, 1),
        ( 1, 13, N'Designing Data-Intensive Applications (DDIA)',      740000.00, 1),
        ( 2,  2, N'Tai nghe Sony WH-1000XM4 chống ồn',                3200000.00, 1),
        ( 2,  3, N'Cáp sạc nhanh USB-C bọc dù 2m Anker',                89000.00, 2),
        ( 3,  9, N'Bàn phím cơ Keychron K2 V2 Hot-swap',              1750000.00, 1),
        ( 3,  3, N'Cáp sạc nhanh USB-C bọc dù 2m Anker',                89000.00, 1),
        ( 4, 18, N'Giày Converse Chuck 70 Hi Black size 41',          1350000.00, 1),
        ( 4, 20, N'Balo vải canvas vintage đi học đi làm',             390000.00, 1),
        ( 5, 21, N'Nồi cơm điện Sharp 1.8L lòng chống dính',           450000.00, 1),
        ( 5,  6, N'Củ sạc nhanh GaN 65W 3 cổng + cáp USB-C',           360000.00, 1),
        ( 6, 17, N'Áo khoác jean Levi''s Trucker size M',              420000.00, 1),
        ( 6, 25, N'Tem thư Việt Nam 1975 (bộ 10 con nguyên keo)',      650000.00, 1),
        ( 7, 24, N'Nồi chiên không dầu Philips 4.1L',                 1850000.00, 1),
        ( 8,  1, N'iPhone 13 128GB Xanh dương, pin 89%',              8490000.00, 1),
        ( 8,  3, N'Cáp sạc nhanh USB-C bọc dù 2m Anker',                89000.00, 1),
        ( 9, 14, N'Nhà Giả Kim – Ấn bản bìa vải sưu tầm',              260000.00, 1),
        (10,  5, N'iPad Air 5 M1 64GB Wi-Fi Xanh',                   10200000.00, 1),
        (11, 26, N'Đồng hồ Orient cơ cổ mặt bạc dây da',              2800000.00, 1),
        (12, 27, N'Máy ảnh film Canon AE-1 kèm lens 50mm f/1.8',      4150000.00, 1),
        (13,  4, N'AirPods Pro Gen 2 (USB-C) nguyên seal',            4790000.00, 1),
        (13,  8, N'MacBook Air M1 2020 8GB/256GB Gray',              13500000.00, 1),
        (14, 23, N'Máy pha cà phê Espresso mini 15 bar',             2150000.00, 1),
        (15,  7, N'Laptop ThinkPad T480 Core i5 8GB/256GB',           5900000.00, 1),
        (15, 10, N'Chuột Logitech MX Master 3 (lỗi nút cuộn)',         350000.00, 1),
        (16, 20, N'Balo vải canvas vintage đi học đi làm',             390000.00, 1),
        (17, 13, N'Designing Data-Intensive Applications (DDIA)',      740000.00, 1),
        (17, 12, N'Clean Code – Robert C. Martin (Bản tiếng Anh)',     180000.00, 1),
        (18, 23, N'Máy pha cà phê Espresso mini 15 bar',             2150000.00, 1),
        (19,  9, N'Bàn phím cơ Keychron K2 V2 Hot-swap',              1750000.00, 1),
        (20, 17, N'Áo khoác jean Levi''s Trucker size M',              420000.00, 1);

    -- ========================================================================
    -- 10. Nạp 15 Payments VietQR cho toàn bộ 15 đơn từ Paid trở đi (Order 1..15)
    --     Method: 2=VietQr; Status: 0=Succeeded
    -- ========================================================================
    INSERT INTO [dbo].[Payments] ([OrderId], [Amount], [Method], [Status], [IdempotencyKey], [ProviderTxnId], [CreatedAtUtc])
    SELECT
        o.[Id],
        o.[Total],
        2,
        0,
        CONCAT(N'vietqr:FT26', RIGHT(CONCAT(N'000000', o.[Id]), 6)),
        CONCAT(N'FT26',        RIGHT(CONCAT(N'000000', o.[Id]), 6)),
        o.[PaidAtUtc]
    FROM [dbo].[Orders] o
    WHERE o.[Status] IN (1, 2, 3, 4)
    ORDER BY o.[Id];

    -- ========================================================================
    -- 11. Nạp 14 Feedbacks khớp đúng BuyerId / SellerId của Order 1..8
    --     Direction: 0=BuyerToSeller, 1=SellerToBuyer
    --     Rating:    1=Positive, 0=Neutral, -1=Negative
    -- ========================================================================
    INSERT INTO [dbo].[Feedbacks] ([OrderId], [FromUserId], [ToUserId], [Direction], [Rating], [Comment], [CreatedAtUtc])
    VALUES
        (1, 11,  7, 0,  1, N'Sách bản đẹp, bọc chống sốc cẩn thận, giao rất nhanh.',              DATEADD(DAY, -36, @Now)),
        (1,  7, 11, 1,  1, N'Khách hàng thân thiện, chuyển khoản nhanh gọn.',                       DATEADD(DAY, -36, @Now)),
        (2, 12,  6, 0,  1, N'Tai nghe chống ồn tốt như mô tả, cáp sạc chắc chắn.',                 DATEADD(DAY, -31, @Now)),
        (2,  6, 12, 1,  1, N'Người mua xác nhận nhận hàng rất sớm, cảm ơn bạn.',                   DATEADD(DAY, -31, @Now)),
        (3, 13,  6, 0,  0, N'Phím gõ ngon nhưng hộp ngoài hơi móp nhẹ khi vận chuyển.',            DATEADD(DAY, -24, @Now)),
        (3,  6, 13, 1,  1, N'Cảm ơn bạn đã ủng hộ Tech Corner.',                                   DATEADD(DAY, -24, @Now)),
        (4, 14,  8, 0,  1, N'Giày chính hãng đẹp xuất sắc, balo vải dày dặn.',                     DATEADD(DAY, -18, @Now)),
        (4,  8, 14, 1,  1, N'Khách dễ tính, giao dịch nhanh chóng.',                               DATEADD(DAY, -18, @Now)),
        (5, 15,  9, 0,  1, N'Nồi cơm nấu ngon, củ sạc GaN sạc laptop ổn định.',                    DATEADD(DAY, -12, @Now)),
        (5,  9, 15, 1,  1, N'Người mua uy tín, hẹn gặp lại lần sau.',                              DATEADD(DAY, -12, @Now)),
        (6, 11,  5, 0,  1, N'Áo khoác jean form chuẩn, tem thư giữ nguyên keo rất quý.',           DATEADD(DAY,  -2, @Now)),
        (6,  5, 11, 1,  1, N'Khách quen nhiệt tình, thanh toán đúng hẹn.',                         DATEADD(DAY,  -2, @Now)),
        (7, 12,  9, 0, -1, N'Giao hàng hơi chậm so với dự kiến, vỏ thùng ngoài hơi móp.',          DATEADD(DAY,  -1, @Now)),
        (8, 11,  6, 0,  1, N'Máy đẹp như ảnh, pin đúng 89%, kiểm hàng rất yên tâm.',               DATEADD(HOUR, -8, @Now));

    -- ========================================================================
    -- 12. Nạp 5 CartItems cho an.nguyenvan98 (3 món / 2 shop) và binh.tranthi99 (2 món / 2 shop)
    -- ========================================================================
    INSERT INTO [dbo].[CartItems] ([BuyerId], [ListingId], [Quantity], [AddedAtUtc])
    VALUES
        (11,  9, 1, DATEADD(HOUR, -3, @Now)), -- An: Keychron K2 (Shop 6)
        (11,  3, 2, DATEADD(HOUR, -2, @Now)), -- An: Cáp USB-C Anker x2 (Shop 6 - gộp đơn)
        (11, 23, 1, DATEADD(HOUR, -1, @Now)), -- An: Máy pha cà phê Espresso (Shop 9)
        (12, 12, 1, DATEADD(HOUR, -4, @Now)), -- Bình: Clean Code (Shop 7)
        (12, 19, 1, DATEADD(HOUR, -2, @Now)); -- Bình: Giày sneaker trắng (Shop 8)

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
