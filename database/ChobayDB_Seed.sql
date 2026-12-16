-- ============================================================================
-- Chobay - Script nạp dữ liệu mẫu phong phú cho SQL Server (ChobayDB)
-- Có thể chạy lại bất cứ lúc nào (idempotent): xoá dữ liệu cũ theo đúng thứ tự
-- khoá ngoại, reset IDENTITY về 0 (nếu bảng đã từng có dữ liệu) rồi nạp lại.
-- Mật khẩu chung của toàn bộ 14 tài khoản: Chobay@123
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

    -- Reset IDENTITY về 0 cho 10 bảng có IDENTITY (trừ ListingPrices không có IDENTITY).
    -- Kiểm tra last_value IS NOT NULL để tránh SQL Server đánh số bản ghi đầu tiên là 0 trên bảng mới tinh.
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

    -- Biến thời gian UTC hiện tại và PBKDF2 PasswordHash chuẩn ASP.NET Core Identity cho mật khẩu "Chobay@123"
    DECLARE @Now DATETIME2 = SYSUTCDATETIME();
    DECLARE @PwdHash NVARCHAR(256) = N'AQAAAAIAAYagAAAAEEgMtWOb82ExQp69vvepDiv/EEiz6VhHpg7Uwkej8AU9AeoAC3fu/z6e4G76fkVEXA==';

    -- ========================================================================
    -- 2. Nạp 14 Users (Id 1..14)
    -- ========================================================================
    INSERT INTO [dbo].[Users] ([Email], [DisplayName], [PasswordHash], [IsSellerVerified], [AdminPermissions], [IsLocked], [CreatedAtUtc])
    VALUES
        (N'admin.chobay@gmail.com',    N'Trần Quốc Huy',     @PwdHash, 0, 127, 0, DATEADD(DAY, -180, @Now)), -- 1: SuperAdmin
        (N'vanhanh.chobay@gmail.com',  N'Phạm Hoàng Nam',    @PwdHash, 0,   9, 0, DATEADD(DAY, -160, @Now)), -- 2: Monitor (1|8)
        (N'cskh.chobay@gmail.com',     N'Vũ Thanh Thảo',     @PwdHash, 0,  25, 0, DATEADD(DAY, -150, @Now)), -- 3: Support (1|8|16)
        (N'docuhanoi.shop@gmail.com',  N'Đồ Cũ Hà Nội',      @PwdHash, 1,   0, 0, DATEADD(DAY, -140, @Now)), -- 4: Shop 1
        (N'techcorner.vn@gmail.com',   N'Tech Corner',       @PwdHash, 1,   0, 0, DATEADD(DAY, -135, @Now)), -- 5: Shop 2
        (N'nhasachnho.vn@gmail.com',   N'Nhà Sách Nhỏ',      @PwdHash, 1,   0, 0, DATEADD(DAY, -130, @Now)), -- 6: Shop 3
        (N'saigon.retro@gmail.com',    N'Sài Gòn Retro',     @PwdHash, 1,   0, 0, DATEADD(DAY, -120, @Now)), -- 7: Shop 4
        (N'giadung.minhanh@gmail.com', N'Gia Dụng Minh Anh', @PwdHash, 1,   0, 0, DATEADD(DAY, -110, @Now)), -- 8: Shop 5
        (N'khoi.nguyenminh@gmail.com', N'Nguyễn Minh Khôi',  @PwdHash, 0,   0, 0, DATEADD(DAY,  -45, @Now)), -- 9: Chưa xác minh seller
        (N'an.nguyenvan98@gmail.com',  N'Nguyễn Văn An',     @PwdHash, 0,   0, 0, DATEADD(DAY,  -95, @Now)), -- 10: Buyer 1
        (N'binh.tranthi99@gmail.com',  N'Trần Thị Bình',     @PwdHash, 0,   0, 0, DATEADD(DAY,  -90, @Now)), -- 11: Buyer 2
        (N'chau.leminh2001@gmail.com', N'Lê Minh Châu',      @PwdHash, 0,   0, 0, DATEADD(DAY,  -85, @Now)), -- 12: Buyer 3
        (N'duc.phamhoang95@gmail.com', N'Phạm Hoàng Đức',    @PwdHash, 0,   0, 0, DATEADD(DAY,  -80, @Now)), -- 13: Buyer 4
        (N'linh.ngothuy97@gmail.com',  N'Ngô Thuỳ Linh',     @PwdHash, 0,   0, 0, DATEADD(DAY,  -75, @Now)); -- 14: Buyer 5

    -- ========================================================================
    -- 3. Nạp 9 Addresses tại Hà Nội, TP.HCM, Đà Nẵng, Hải Phòng, Cần Thơ
    -- ========================================================================
    INSERT INTO [dbo].[Addresses] ([UserId], [FullName], [Phone], [Line], [City], [IsDefault])
    VALUES
        (10, N'Nguyễn Văn An',           N'0912345678', N'12 Trần Duy Hưng, Cầu Giấy',            N'Hà Nội',         1), -- 1: Buyer 1 mặc định
        (10, N'Nguyễn Văn An (Công ty)', N'0912345678', N'Tòa nhà FPT, 17 Duy Tân, Cầu Giấy',     N'Hà Nội',         0), -- 2: Buyer 1 phụ
        (11, N'Trần Thị Bình',           N'0983456789', N'45 Nguyễn Huệ, Bến Nghé, Quận 1',       N'TP. Hồ Chí Minh',1), -- 3: Buyer 2 mặc định
        (11, N'Trần Thị Bình (Nhà)',     N'0983456789', N'210 Lê Văn Sỹ, Phường 14, Quận 3',      N'TP. Hồ Chí Minh',0), -- 4: Buyer 2 phụ
        (12, N'Lê Minh Châu',            N'0905678912', N'8 Bạch Đằng, Thạch Thang, Hải Châu',    N'Đà Nẵng',        1), -- 5: Buyer 3 mặc định
        (13, N'Phạm Hoàng Đức',          N'0934567890', N'118 Lạch Tray, Ngô Quyền',              N'Hải Phòng',      1), -- 6: Buyer 4 mặc định
        (14, N'Ngô Thuỳ Linh',           N'0978123456', N'56 Đường 30/4, An Phú, Ninh Kiều',      N'Cần Thơ',        1), -- 7: Buyer 5 mặc định
        ( 9, N'Nguyễn Minh Khôi',        N'0961234567', N'34 Phố Huế, Hai Bà Trưng',              N'Hà Nội',         1), -- 8: Khôi
        ( 7, N'Sài Gòn Retro',           N'0909888777', N'192 Nguyễn Đình Chiểu, Quận 3',         N'TP. Hồ Chí Minh',1); -- 9: Seller 4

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
    -- 5. Nạp 42 Listings (Id 1..42, 7 món/danh mục, phân bổ đều cho 5 shop)
    --    Condition: 0=New, 1=Used, 2=Refurbished, 3=ForParts
    --    Status:    0=Draft, 1=Published, 2=Ended
    --    Stock:     >=0 đang bán; <0 tạm ngừng với số lượng thực = ~Stock
    -- ========================================================================
    INSERT INTO [dbo].[Listings] ([SellerId], [CategoryId], [Title], [Description], [Condition], [ShippingFee], [Status], [Stock], [CreatedAtUtc])
    VALUES
        -- Danh mục 1: Điện thoại & Phụ kiện (1..7)
        (5, 1, N'iPhone 13 128GB Xanh dương, pin 89%',               N'Máy quốc tế nguyên bản, ngoại hình đẹp 98%, pin 89%, đầy đủ hộp và cáp zin theo máy.',                     1, 30000.00, 1,   4, DATEADD(DAY, -58, @Now)), -- 1
        (5, 1, N'Tai nghe Sony WH-1000XM4 chống ồn',                 N'Hàng tân trang chính hãng, đệm tai mới thay êm ái, chống ồn chủ động hoạt động hoàn hảo.',              2, 25000.00, 1,   6, DATEADD(DAY, -57, @Now)), -- 2
        (5, 1, N'Cáp sạc nhanh USB-C bọc dù 2m Anker',               N'Hàng mới nguyên hộp, hỗ trợ sạc nhanh PD 100W, dây dù bện chống đứt gãy siêu bền.',                       0, 15000.00, 1, 120, DATEADD(DAY, -56, @Now)), -- 3
        (5, 1, N'AirPods Pro Gen 2 (USB-C) nguyên seal',             N'Tai nghe Apple AirPods Pro 2 cổng USB-C mới 100% nguyên seal, bảo hành chính hãng 12 tháng.',             0,     0.00, 1,   9, DATEADD(DAY, -55, @Now)), -- 4
        (4, 1, N'iPad Air 5 M1 64GB Wi-Fi Xanh',                     N'Máy ít dùng còn rất mới, màn hình đã dán cường lực, tặng kèm bao da nam châm.',                           1, 35000.00, 1,   3, DATEADD(DAY, -54, @Now)), -- 5
        (8, 1, N'Củ sạc nhanh GaN 65W 3 cổng + cáp C',               N'Bộ sạc GaN nhỏ gọn 2 cổng Type-C và 1 cổng USB-A, sạc cùng lúc laptop và điện thoại.',                      0, 15000.00, 1,  18, DATEADD(DAY, -53, @Now)), -- 6
        (4, 1, N'iPhone 13 256GB (hỏng Face ID, bán linh kiện)',      N'Máy rơi nhẹ mất Face ID, màn OLED zin sáng đẹp, bán cho thợ lấy linh kiện hoặc sửa chữa.',               3, 25000.00, 1,   0, DATEADD(DAY, -52, @Now)), -- 7 (hết hàng)

        -- Danh mục 2: Máy tính (8..14)
        (5, 2, N'Laptop ThinkPad T480 Core i5 8GB/256GB',            N'Dòng máy doanh nhân siêu bền, bàn phím gõ êm, pin 2 cell còn tốt ~4 tiếng văn phòng.',                     1, 50000.00, 1,   3, DATEADD(DAY, -51, @Now)), -- 8
        (5, 2, N'MacBook Air M1 2020 8GB/256GB Gray',                N'Máy tân trang kiểm định kỹ, pin còn 94%, ngoại hình đẹp không cấn móp, kèm sạc zin 30W.',                  2,     0.00, 1,   4, DATEADD(DAY, -50, @Now)), -- 9
        (5, 2, N'Bàn phím cơ Keychron K2 V2 Hot-swap',               N'Bàn phím cơ không dây 75%, switch Gateron Brown, kết nối Bluetooth 5.1 tối đa 3 thiết bị.',               0, 30000.00, 1,  10, DATEADD(DAY, -49, @Now)), -- 10
        (5, 2, N'Chuột Logitech MX Master 3 (lỗi nút cuộn)',         N'Ngoại hình đẹp, cảm biến laser mượt, nút cuộn ngang bị kẹt nhẹ, phù hợp lấy linh kiện.',                  3, 20000.00, 1,   2, DATEADD(DAY, -48, @Now)), -- 11
        (5, 2, N'Màn hình Dell UltraSharp 24 inch P2419H',           N'Tấm nền IPS Full HD chuẩn màu đồ hoạ, chân xoay 90 độ linh hoạt, không điểm chết.',                       1, 80000.00, 1,  -4, DATEADD(DAY, -47, @Now)), -- 12 (tạm ngừng, còn 3)
        (4, 2, N'iPad Air 4 kèm bàn phím Folio làm việc',            N'Combo gọn nhẹ cho sinh viên và nhân viên văn phòng, bàn phím gõ nhạy, pin dùng cả ngày.',                  1, 40000.00, 1,   2, DATEADD(DAY, -46, @Now)), -- 13
        (8, 2, N'Balo laptop chống sốc 15.6 inch tối giản',          N'Chất liệu vải trượt nước cao cấp, ngăn chống sốc dày dặn, nhiều ngăn phụ tiện lợi.',                      0, 25000.00, 1,  15, DATEADD(DAY, -45, @Now)), -- 14

        -- Danh mục 3: Sách (15..21)
        (6, 3, N'Clean Code – Robert C. Martin (Bản tiếng Anh)',     N'Sách gốc giấy đẹp, không gạch chân ghi chú, phù hợp lập trình viên rèn kỹ năng viết code sạch.',         1, 20000.00, 1,   8, DATEADD(DAY, -44, @Now)), -- 15
        (6, 3, N'Design Patterns (GoF) – Bìa cứng sưu tầm',          N'Sách kinh điển về 23 mẫu thiết kế hướng đối tượng, bảo quản kỹ trong túi zip.',                           1, 20000.00, 1,   4, DATEADD(DAY, -43, @Now)), -- 16
        (6, 3, N'Domain-Driven Design – Eric Evans',                 N'Sách mới nguyên seal về thiết kế phần mềm theo miền nghiệp vụ, ấn bản bìa cứng.',                          0, 20000.00, 1,  12, DATEADD(DAY, -42, @Now)), -- 17
        (6, 3, N'Designing Data-Intensive Applications (DDIA)',      N'Tài liệu gối đầu giường về hệ thống phân tán và cơ sở dữ liệu hiện đại, sách mới 100%.',                   0,     0.00, 1,   7, DATEADD(DAY, -41, @Now)), -- 18
        (6, 3, N'Refactoring – Martin Fowler (Ấn bản 2)',            N'Hướng dẫn tái cấu trúc mã nguồn với ví dụ rõ ràng, sách mới nhập trực tiếp.',                             0, 20000.00, 1,   5, DATEADD(DAY, -40, @Now)), -- 19
        (6, 3, N'Sách giáo trình C# và .NET hiện đại',               N'Tổng hợp kiến thức C# 12 và ASP.NET Core Web API từ cơ bản đến nâng cao.',                                0, 20000.00, 0,  -6, DATEADD(DAY, -39, @Now)), -- 20 (Draft, còn 5)
        (6, 3, N'Từ điển Anh-Việt Oxford bìa cứng',                  N'Từ điển dày dặn cho người học tiếng Anh, giấy hơi ngả màu theo thời gian.',                               1, 20000.00, 2,  -1, DATEADD(DAY, -38, @Now)), -- 21 (Ended, còn 0)

        -- Danh mục 4: Thời trang (22..28)
        (4, 4, N'Áo khoác jean Levi''s Trucker size M',              N'Chất denim dày dặn đứng form, màu xanh wash tự nhiên, khuy đồng nguyên bản không gỉ.',                     1, 25000.00, 1,   3, DATEADD(DAY, -37, @Now)), -- 22
        (7, 4, N'Giày Converse Chuck 70 Hi Black size 41',           N'Phiên bản cổ cao đế ngà vintage, vải canvas 12oz bền chắc, mới nguyên hộp.',                              0, 30000.00, 1,   6, DATEADD(DAY, -36, @Now)), -- 23
        (7, 4, N'Giày sneaker trắng tối giản Classic size 40',       N'Thiết kế da tổng hợp mềm mại dễ phối đồ, đế cao su êm chân chống trơn trượt.',                             0,     0.00, 1,  11, DATEADD(DAY, -35, @Now)), -- 24
        (7, 4, N'Balo vải canvas vintage đi học đi làm',             N'Kiểu dáng cổ điển phối dây da, đựng vừa vở A4 và laptop 14 inch.',                                         0, 25000.00, 1,   9, DATEADD(DAY, -34, @Now)), -- 25
        (4, 4, N'Áo khoác denim wash cổ điển size L',                N'Đã giặt hấp vệ sinh sạch sẽ, đường may chắc chắn, phù hợp phong cách đường phố.',                         2, 25000.00, 1,  -6, DATEADD(DAY, -33, @Now)), -- 26 (tạm ngừng, còn 5)
        (7, 4, N'Converse Chuck 70 Low Parchment size 42',           N'Giày cổ thấp màu kem ngà dễ phối đồ, mới đi 3 lần, đế chưa mòn.',                                         1, 30000.00, 1,   0, DATEADD(DAY, -32, @Now)), -- 27 (hết hàng)
        (7, 4, N'Giày sneaker trắng phối da (bản giới hạn)',         N'Mẫu sneaker trắng phối chi tiết da lộn cao cấp, chuẩn bị mở bán cuối tuần.',                              0, 30000.00, 0,  -3, DATEADD(DAY, -31, @Now)), -- 28 (Draft, còn 2)

        -- Danh mục 5: Đồ gia dụng (29..35)
        (8, 5, N'Nồi cơm điện Sharp 1.8L lòng chống dính',           N'Nồi hoạt động bền bỉ, giữ ấm 12 giờ, lòng nồi còn nguyên lớp chống dính không bong tróc.',                1, 40000.00, 1,   5, DATEADD(DAY, -30, @Now)), -- 29
        (8, 5, N'Quạt đứng Panasonic F-409K có điều khiển',          N'Motor bạc đạn chạy êm ru, đã bảo dưỡng tra dầu, có hẹn giờ và 3 mức gió.',                                2, 60000.00, 1,   4, DATEADD(DAY, -29, @Now)), -- 30
        (8, 5, N'Máy pha cà phê Espresso mini 15 bar',              N'Áp suất chuẩn 15 bar cho lớp crema dày mịn, có vòi đánh sữa pha cappuccino tại nhà.',                     0, 35000.00, 1,   7, DATEADD(DAY, -28, @Now)), -- 31
        (8, 5, N'Nồi chiên không dầu Philips 4.1L',                  N'Công nghệ Rapid Air giảm 90% dầu mỡ, giỏ chiên tháo rời dễ vệ sinh, mới nguyên thùng.',                   0,     0.00, 1,   6, DATEADD(DAY, -27, @Now)), -- 32
        (8, 5, N'Nồi cơm điện tử Toshiba 1.0L nội địa',              N'Nồi cao tần nấu cơm dẻo thơm, phù hợp gia đình 2-3 người, kèm muỗng và cốc đong.',                        1, 40000.00, 1,   3, DATEADD(DAY, -26, @Now)), -- 33
        (8, 5, N'Máy pha cà phê nhỏ giọt văn phòng',                 N'Bình thuỷ tinh dung tích 1.2L pha được 10 ly cùng lúc, giữ nhiệt tự động.',                               1, 35000.00, 1,  -3, DATEADD(DAY, -25, @Now)), -- 34 (tạm ngừng, còn 2)
        (4, 5, N'Quạt cây Panasonic (hỏng mô tơ đảo gió)',           N'Quạt vẫn quay mát bình thường, chỉ kẹt trục đảo hướng, bán xác cho thợ lấy cánh và đế.',                  3, 50000.00, 2,  -2, DATEADD(DAY, -24, @Now)), -- 35 (Ended, còn 1)

        -- Danh mục 6: Đồ sưu tầm (36..42)
        (4, 6, N'Tem thư Việt Nam 1975 (bộ 10 con nguyên keo)',      N'Bộ tem kỷ niệm lịch sử còn nguyên keo mặt sau, không rách răng, đựng trong phơi bảo quản.',               1, 15000.00, 1,   2, DATEADD(DAY, -23, @Now)), -- 36
        (7, 6, N'Đồng hồ Orient cơ cổ mặt bạc dây da',               N'Máy cơ automatic hoạt động chuẩn xác, mặt kính mica trong, dây da bò thủ công mới thay.',                  1, 30000.00, 1,   2, DATEADD(DAY, -22, @Now)), -- 37
        (7, 6, N'Máy ảnh film Canon AE-1 kèm lens 50mm f/1.8',       N'Đã lau dầu kiểm tra tốc độ màn trập, đo sáng nhạy, ống kính trong không mốc rễ.',                        2, 35000.00, 1,   2, DATEADD(DAY, -21, @Now)), -- 38
        (4, 6, N'Đồng hồ Orient Bambino Gen 2 sưu tầm',              N'Mặt kính cong cổ điển, cọc số La Mã thanh lịch, kèm hộp gỗ sưu tầm nguyên bản.',                          1, 30000.00, 1,   3, DATEADD(DAY, -20, @Now)), -- 39
        (7, 6, N'Máy ảnh cơ cổ Pentax K1000 (trưng bày / sửa chữa)', N'Body kim loại nặng tay cực đẹp để trưng bày quán cà phê, màn trập kẹt nhẹ cần bảo dưỡng.',               3, 30000.00, 1,   2, DATEADD(DAY, -19, @Now)), -- 40
        (4, 6, N'Bộ tem bưu chính Đông Dương thập niên 1940',        N'Bộ 6 mẫu tem cổ sưu tầm hiếm gặp, màu sắc còn rõ nét, giao kèm album mini.',                              1, 15000.00, 1,   3, DATEADD(DAY, -18, @Now)), -- 41
        (6, 6, N'Sách ảnh Sài Gòn xưa ấn bản giới hạn 1995',         N'Ấn phẩm ảnh tư liệu in offset giấy mỹ thuật, bìa cứng gáy vải thích hợp sưu tầm.',                        1, 20000.00, 1,   4, DATEADD(DAY, -17, @Now)); -- 42

    -- ========================================================================
    -- 6. Nạp ListingImages (sử dụng đủ 22 file ảnh trong /images/products/)
    -- ========================================================================
    INSERT INTO [dbo].[ListingImages] ([ListingId], [Url], [SortOrder])
    VALUES
        ( 1, N'/images/products/iphone13.jpg',         0),
        ( 1, N'/images/products/usbc-cable.jpg',       1),
        ( 2, N'/images/products/sony-xm4.jpg',         0),
        ( 3, N'/images/products/usbc-cable.jpg',       0),
        ( 4, N'/images/products/airpods-pro.jpg',      0),
        ( 5, N'/images/products/ipad-air.jpg',         0),
        ( 6, N'/images/products/usbc-cable.jpg',       0),
        ( 7, N'/images/products/iphone13.jpg',         0),
        ( 8, N'/images/products/thinkpad.jpg',         0),
        ( 9, N'/images/products/macbook-air.jpg',      0),
        (10, N'/images/products/keychron-k2.jpg',      0),
        (10, N'/images/products/mx-master3.jpg',       1),
        (11, N'/images/products/mx-master3.jpg',       0),
        (12, N'/images/products/dell-monitor.jpg',     0),
        (13, N'/images/products/ipad-air.jpg',         0),
        (13, N'/images/products/keychron-k2.jpg',      1),
        (14, N'/images/products/backpack.jpg',         0),
        (15, N'/images/products/tech-books.jpg',       0),
        (16, N'/images/products/tech-books.jpg',       0),
        (17, N'/images/products/tech-books.jpg',       0),
        (18, N'/images/products/tech-books.jpg',       0),
        (19, N'/images/products/tech-books.jpg',       0),
        (20, N'/images/products/tech-books.jpg',       0),
        (21, N'/images/products/tech-books.jpg',       0),
        (22, N'/images/products/levis-jacket.jpg',     0),
        (23, N'/images/products/converse-chuck70.jpg', 0),
        (24, N'/images/products/sneakers-white.jpg',   0),
        (25, N'/images/products/backpack.jpg',         0),
        (26, N'/images/products/levis-jacket.jpg',     0),
        (27, N'/images/products/converse-chuck70.jpg', 0),
        (28, N'/images/products/sneakers-white.jpg',   0),
        (29, N'/images/products/rice-cooker.jpg',      0),
        (30, N'/images/products/panasonic-fan.jpg',    0),
        (31, N'/images/products/coffee-maker.jpg',     0),
        (32, N'/images/products/air-fryer.jpg',        0),
        (33, N'/images/products/rice-cooker.jpg',      0),
        (34, N'/images/products/coffee-maker.jpg',     0),
        (35, N'/images/products/panasonic-fan.jpg',    0),
        (36, N'/images/products/vietnam-stamps.jpg',   0),
        (37, N'/images/products/orient-watch.jpg',     0),
        (38, N'/images/products/camera-vintage.jpg',   0),
        (39, N'/images/products/orient-watch.jpg',     0),
        (40, N'/images/products/camera-vintage.jpg',   0),
        (41, N'/images/products/vietnam-stamps.jpg',   0),
        (42, N'/images/products/tech-books.jpg',       0),
        (42, N'/images/products/vietnam-stamps.jpg',   1);

    -- ========================================================================
    -- 7. Nạp ListingPrices (lịch sử điều chỉnh giá, giá hiện hành & giá hẹn giờ)
    -- ========================================================================
    INSERT INTO [dbo].[ListingPrices] ([ListingId], [EffectiveFromUtc], [Price])
    VALUES
        -- Tin 1: 3 mốc (giá đầu -> giảm lần 1 -> giá hiện tại)
        ( 1, DATEADD(DAY, -55, @Now),  9490000.00),
        ( 1, DATEADD(DAY, -30, @Now),  8890000.00),
        ( 1, DATEADD(DAY, -12, @Now),  8490000.00),
        -- Tin 2: 2 mốc
        ( 2, DATEADD(DAY, -45, @Now),  3650000.00),
        ( 2, DATEADD(DAY, -10, @Now),  3200000.00),
        -- Tin 3: 1 mốc
        ( 3, DATEADD(DAY, -40, @Now),    89000.00),
        -- Tin 4: 2 mốc quá khứ + 1 mốc hẹn giờ tương lai (+3 ngày)
        ( 4, DATEADD(DAY, -40, @Now),  5290000.00),
        ( 4, DATEADD(DAY,  -7, @Now),  4790000.00),
        ( 4, DATEADD(DAY,   3, @Now),  4590000.00),
        -- Tin 5: 2 mốc
        ( 5, DATEADD(DAY, -42, @Now), 11500000.00),
        ( 5, DATEADD(DAY,  -9, @Now), 10200000.00),
        -- Tin 6: 2 mốc
        ( 6, DATEADD(DAY, -35, @Now),   420000.00),
        ( 6, DATEADD(DAY,  -5, @Now),   360000.00),
        -- Tin 7: 1 mốc
        ( 7, DATEADD(DAY, -30, @Now),  4200000.00),
        -- Tin 8: 2 mốc quá khứ + 1 mốc hẹn giờ tương lai (+3 ngày)
        ( 8, DATEADD(DAY, -45, @Now),  6500000.00),
        ( 8, DATEADD(DAY, -14, @Now),  5900000.00),
        ( 8, DATEADD(DAY,   3, @Now),  5500000.00),
        -- Tin 9: 2 mốc
        ( 9, DATEADD(DAY, -40, @Now), 14900000.00),
        ( 9, DATEADD(DAY, -11, @Now), 13500000.00),
        -- Tin 10: 3 mốc
        (10, DATEADD(DAY, -42, @Now),  2090000.00),
        (10, DATEADD(DAY, -22, @Now),  1950000.00),
        (10, DATEADD(DAY,  -8, @Now),  1750000.00),
        -- Tin 11
        (11, DATEADD(DAY, -30, @Now),   350000.00),
        -- Tin 12: 2 mốc
        (12, DATEADD(DAY, -38, @Now),  2400000.00),
        (12, DATEADD(DAY, -15, @Now),  2100000.00),
        -- Tin 13
        (13, DATEADD(DAY, -25, @Now),  8200000.00),
        -- Tin 14: 2 mốc
        (14, DATEADD(DAY, -32, @Now),   580000.00),
        (14, DATEADD(DAY,  -6, @Now),   490000.00),
        -- Tin 15: 2 mốc
        (15, DATEADD(DAY, -40, @Now),   220000.00),
        (15, DATEADD(DAY, -12, @Now),   180000.00),
        -- Tin 16
        (16, DATEADD(DAY, -28, @Now),   260000.00),
        -- Tin 17: 2 mốc
        (17, DATEADD(DAY, -36, @Now),   750000.00),
        (17, DATEADD(DAY, -10, @Now),   690000.00),
        -- Tin 18: 2 mốc quá khứ + 1 mốc hẹn giờ tương lai (+3 ngày)
        (18, DATEADD(DAY, -34, @Now),   820000.00),
        (18, DATEADD(DAY,  -5, @Now),   740000.00),
        (18, DATEADD(DAY,   3, @Now),   710000.00),
        -- Tin 19
        (19, DATEADD(DAY, -22, @Now),   620000.00),
        -- Tin 20 (Draft)
        (20, DATEADD(DAY, -20, @Now),   120000.00),
        -- Tin 21 (Ended)
        (21, DATEADD(DAY, -35, @Now),    90000.00),
        -- Tin 22: 2 mốc
        (22, DATEADD(DAY, -34, @Now),   520000.00),
        (22, DATEADD(DAY,  -9, @Now),   420000.00),
        -- Tin 23: 2 mốc
        (23, DATEADD(DAY, -33, @Now),  1550000.00),
        (23, DATEADD(DAY, -10, @Now),  1350000.00),
        -- Tin 24: 2 mốc
        (24, DATEADD(DAY, -30, @Now),   980000.00),
        (24, DATEADD(DAY,  -7, @Now),   850000.00),
        -- Tin 25: 2 mốc
        (25, DATEADD(DAY, -28, @Now),   450000.00),
        (25, DATEADD(DAY,  -6, @Now),   390000.00),
        -- Tin 26
        (26, DATEADD(DAY, -25, @Now),   480000.00),
        -- Tin 27
        (27, DATEADD(DAY, -26, @Now),   950000.00),
        -- Tin 28 (Draft)
        (28, DATEADD(DAY, -15, @Now),  1290000.00),
        -- Tin 29: 2 mốc
        (29, DATEADD(DAY, -28, @Now),   550000.00),
        (29, DATEADD(DAY, -10, @Now),   450000.00),
        -- Tin 30: 2 mốc
        (30, DATEADD(DAY, -26, @Now),   920000.00),
        (30, DATEADD(DAY,  -8, @Now),   780000.00),
        -- Tin 31: 2 mốc quá khứ + 1 mốc hẹn giờ tương lai (+3 ngày)
        (31, DATEADD(DAY, -25, @Now),  2490000.00),
        (31, DATEADD(DAY, -12, @Now),  2150000.00),
        (31, DATEADD(DAY,   3, @Now),  1990000.00),
        -- Tin 32: 2 mốc
        (32, DATEADD(DAY, -24, @Now),  2190000.00),
        (32, DATEADD(DAY,  -9, @Now),  1850000.00),
        -- Tin 33
        (33, DATEADD(DAY, -20, @Now),   680000.00),
        -- Tin 34
        (34, DATEADD(DAY, -22, @Now),   620000.00),
        -- Tin 35 (Ended)
        (35, DATEADD(DAY, -24, @Now),   190000.00),
        -- Tin 36: 2 mốc
        (36, DATEADD(DAY, -22, @Now),   720000.00),
        (36, DATEADD(DAY, -14, @Now),   650000.00),
        -- Tin 37: 2 mốc
        (37, DATEADD(DAY, -21, @Now),  3200000.00),
        (37, DATEADD(DAY, -11, @Now),  2800000.00),
        -- Tin 38: 2 mốc
        (38, DATEADD(DAY, -20, @Now),  4600000.00),
        (38, DATEADD(DAY,  -8, @Now),  4150000.00),
        -- Tin 39
        (39, DATEADD(DAY, -18, @Now),  3450000.00),
        -- Tin 40
        (40, DATEADD(DAY, -17, @Now),  1150000.00),
        -- Tin 41: 2 mốc
        (41, DATEADD(DAY, -16, @Now),   980000.00),
        (41, DATEADD(DAY,  -7, @Now),   890000.00),
        -- Tin 42
        (42, DATEADD(DAY, -15, @Now),   540000.00);

    -- ========================================================================
    -- 8. Nạp 26 Orders (Id 1..26) đủ 6 trạng thái:
    --    7 Completed (4), 4 Delivered (3), 5 Shipped (2), 5 Paid (1),
    --    3 PendingPayment (0), 2 Cancelled (5)
    -- ========================================================================
    DECLARE @Addr10a NVARCHAR(400) = N'Nguyễn Văn An, 0912345678, 12 Trần Duy Hưng, Cầu Giấy, Hà Nội';
    DECLARE @Addr10b NVARCHAR(400) = N'Nguyễn Văn An (Công ty), 0912345678, Tòa nhà FPT, 17 Duy Tân, Cầu Giấy, Hà Nội';
    DECLARE @Addr11a NVARCHAR(400) = N'Trần Thị Bình, 0983456789, 45 Nguyễn Huệ, Bến Nghé, Quận 1, TP. Hồ Chí Minh';
    DECLARE @Addr11b NVARCHAR(400) = N'Trần Thị Bình (Nhà), 0983456789, 210 Lê Văn Sỹ, Phường 14, Quận 3, TP. Hồ Chí Minh';
    DECLARE @Addr12  NVARCHAR(400) = N'Lê Minh Châu, 0905678912, 8 Bạch Đằng, Thạch Thang, Hải Châu, Đà Nẵng';
    DECLARE @Addr13  NVARCHAR(400) = N'Phạm Hoàng Đức, 0934567890, 118 Lạch Tray, Ngô Quyền, Hải Phòng';
    DECLARE @Addr14  NVARCHAR(400) = N'Ngô Thuỳ Linh, 0978123456, 56 Đường 30/4, An Phú, Ninh Kiều, Cần Thơ';

    INSERT INTO [dbo].[Orders]
        ([BuyerId], [SellerId], [Status], [Subtotal], [ShippingFee], [Total], [ShippingAddress],
         [Carrier], [TrackingNumber], [CancelReason],
         [CreatedAtUtc], [PaidAtUtc], [ShippedAtUtc], [DeliveredAtUtc], [CompletedAtUtc], [CancelledAtUtc])
    VALUES
        -- 7 Completed (Id 1..7)
        (10, 6, 4,  1130000.00, 20000.00,  1150000.00, @Addr10a, N'GHN',          N'GHN840101', NULL, DATEADD(DAY, -45, @Now), DATEADD(MINUTE, 5, DATEADD(DAY, -45, @Now)), DATEADD(DAY, -44, @Now), DATEADD(DAY, -42, @Now), DATEADD(DAY, -41, @Now), NULL), -- 1
        (11, 5, 4,  3378000.00, 25000.00,  3403000.00, @Addr11a, N'GHTK',         N'GHTK840102',NULL, DATEADD(DAY, -38, @Now), DATEADD(MINUTE, 6, DATEADD(DAY, -38, @Now)), DATEADD(DAY, -37, @Now), DATEADD(DAY, -35, @Now), DATEADD(DAY, -34, @Now), NULL), -- 2
        (12, 5, 4,  1839000.00, 30000.00,  1869000.00, @Addr12,  N'Viettel Post', N'VTP840103', NULL, DATEADD(DAY, -30, @Now), DATEADD(MINUTE, 4, DATEADD(DAY, -30, @Now)), DATEADD(DAY, -29, @Now), DATEADD(DAY, -27, @Now), DATEADD(DAY, -26, @Now), NULL), -- 3
        (13, 7, 4,  1740000.00, 30000.00,  1770000.00, @Addr13,  N'GHN',          N'GHN840104', NULL, DATEADD(DAY, -25, @Now), DATEADD(MINUTE, 8, DATEADD(DAY, -25, @Now)), DATEADD(DAY, -24, @Now), DATEADD(DAY, -22, @Now), DATEADD(DAY, -20, @Now), NULL), -- 4
        (14, 8, 4,   810000.00, 40000.00,   850000.00, @Addr14,  N'GHTK',         N'GHTK840105',NULL, DATEADD(DAY, -20, @Now), DATEADD(MINUTE, 3, DATEADD(DAY, -20, @Now)), DATEADD(DAY, -19, @Now), DATEADD(DAY, -17, @Now), DATEADD(DAY, -16, @Now), NULL), -- 5
        (10, 4, 4,  1070000.00, 25000.00,  1095000.00, @Addr10b, N'GHN',          N'GHN840106', NULL, DATEADD(DAY, -16, @Now), DATEADD(MINUTE, 7, DATEADD(DAY, -16, @Now)), DATEADD(DAY, -15, @Now), DATEADD(DAY, -13, @Now), DATEADD(DAY, -12, @Now), NULL), -- 6
        (11, 8, 4,  2340000.00, 25000.00,  2365000.00, @Addr11b, N'Viettel Post', N'VTP840107', NULL, DATEADD(DAY, -12, @Now), DATEADD(MINUTE, 5, DATEADD(DAY, -12, @Now)), DATEADD(DAY, -11, @Now), DATEADD(DAY,  -9, @Now), DATEADD(DAY,  -8, @Now), NULL), -- 7

        -- 4 Delivered (Id 8..11, DeliveredAtUtc trong 5 ngày gần đây để chưa bị auto-complete sau 7 ngày)
        (10, 5, 3,  8579000.00, 30000.00,  8609000.00, @Addr10a, N'GHN',          N'GHN840108', NULL, DATEADD(DAY,  -6, @Now), DATEADD(MINUTE, 5, DATEADD(DAY,  -6, @Now)), DATEADD(DAY,  -5, @Now), DATEADD(DAY,  -2, @Now), NULL, NULL), -- 8
        (12, 6, 3,  1360000.00, 20000.00,  1380000.00, @Addr12,  N'GHTK',         N'GHTK840109',NULL, DATEADD(DAY,  -5, @Now), DATEADD(MINUTE, 4, DATEADD(DAY,  -5, @Now)), DATEADD(DAY,  -4, @Now), DATEADD(DAY,  -2, @Now), NULL, NULL), -- 9
        (13, 4, 3, 10200000.00, 35000.00, 10235000.00, @Addr13,  N'Viettel Post', N'VTP840110', NULL, DATEADD(DAY,  -5, @Now), DATEADD(MINUTE,10, DATEADD(DAY,  -5, @Now)), DATEADD(DAY,  -4, @Now), DATEADD(DAY,  -1, @Now), NULL, NULL), -- 10
        (14, 7, 3,  3650000.00, 30000.00,  3680000.00, @Addr14,  N'GHN',          N'GHN840111', NULL, DATEADD(DAY,  -4, @Now), DATEADD(MINUTE, 6, DATEADD(DAY,  -4, @Now)), DATEADD(DAY,  -3, @Now), DATEADD(DAY,  -1, @Now), NULL, NULL), -- 11

        -- 5 Shipped (Id 12..16)
        (11, 7, 2,  4150000.00, 35000.00,  4185000.00, @Addr11a, N'GHN',          N'GHN840112', NULL, DATEADD(DAY,  -3, @Now), DATEADD(MINUTE, 5, DATEADD(DAY,  -3, @Now)), DATEADD(DAY,  -2, @Now), NULL, NULL, NULL), -- 12
        (10, 8, 2,  2930000.00, 60000.00,  2990000.00, @Addr10a, N'GHTK',         N'GHTK840113',NULL, DATEADD(DAY,  -3, @Now), DATEADD(MINUTE, 7, DATEADD(DAY,  -3, @Now)), DATEADD(DAY,  -2, @Now), NULL, NULL, NULL), -- 13
        (12, 4, 2,  4340000.00, 30000.00,  4370000.00, @Addr12,  N'Viettel Post', N'VTP840114', NULL, DATEADD(DAY,  -2, @Now), DATEADD(MINUTE, 4, DATEADD(DAY,  -2, @Now)), DATEADD(DAY,  -1, @Now), NULL, NULL, NULL), -- 14
        (13, 5, 2,  6250000.00, 50000.00,  6300000.00, @Addr13,  N'GHN',          N'GHN840115', NULL, DATEADD(DAY,  -2, @Now), DATEADD(MINUTE, 9, DATEADD(DAY,  -2, @Now)), DATEADD(DAY,  -1, @Now), NULL, NULL, NULL), -- 15
        (14, 6, 2,   720000.00, 20000.00,   740000.00, @Addr14,  N'GHTK',         N'GHTK840116',NULL, DATEADD(DAY,  -2, @Now), DATEADD(MINUTE, 5, DATEADD(DAY,  -2, @Now)), DATEADD(DAY,  -1, @Now), NULL, NULL, NULL), -- 16

        -- 5 Paid (Id 17..21)
        (10, 5, 1, 18290000.00,     0.00, 18290000.00, @Addr10b, NULL, NULL, NULL, DATEADD(HOUR, -24, @Now), DATEADD(MINUTE, 4, DATEADD(HOUR, -24, @Now)), NULL, NULL, NULL, NULL), -- 17
        (11, 4, 1,  8200000.00, 40000.00,  8240000.00, @Addr11a, NULL, NULL, NULL, DATEADD(HOUR, -20, @Now), DATEADD(MINUTE, 6, DATEADD(HOUR, -20, @Now)), NULL, NULL, NULL, NULL), -- 18
        (12, 8, 1,  1400000.00, 40000.00,  1440000.00, @Addr12,  NULL, NULL, NULL, DATEADD(HOUR, -18, @Now), DATEADD(MINUTE, 5, DATEADD(HOUR, -18, @Now)), NULL, NULL, NULL, NULL), -- 19
        (13, 6, 1,  1430000.00, 20000.00,  1450000.00, @Addr13,  NULL, NULL, NULL, DATEADD(HOUR, -12, @Now), DATEADD(MINUTE, 3, DATEADD(HOUR, -12, @Now)), NULL, NULL, NULL, NULL), -- 20
        (14, 7, 1,  2200000.00, 30000.00,  2230000.00, @Addr14,  NULL, NULL, NULL, DATEADD(HOUR,  -6, @Now), DATEADD(MINUTE, 4, DATEADD(HOUR,  -6, @Now)), NULL, NULL, NULL, NULL), -- 21

        -- 3 PendingPayment (Id 22..24, CreatedAtUtc = -2 phút để chưa bị background service tự huỷ)
        (10, 7, 0,   390000.00, 25000.00,   415000.00, @Addr10a, NULL, NULL, NULL, DATEADD(MINUTE, -2, @Now), NULL, NULL, NULL, NULL, NULL), -- 22
        (11, 6, 0,   880000.00, 20000.00,   900000.00, @Addr11a, NULL, NULL, NULL, DATEADD(MINUTE, -2, @Now), NULL, NULL, NULL, NULL, NULL), -- 23
        (13, 8, 0,  2150000.00, 35000.00,  2185000.00, @Addr13,  NULL, NULL, NULL, DATEADD(MINUTE, -2, @Now), NULL, NULL, NULL, NULL, NULL), -- 24

        -- 2 Cancelled (Id 25..26)
        (12, 5, 5,  1750000.00, 30000.00,  1780000.00, @Addr12,  NULL, NULL, N'Quá hạn thanh toán',                    DATEADD(DAY, -7, @Now), NULL, NULL, NULL, NULL, DATEADD(MINUTE, 16, DATEADD(DAY, -7, @Now))), -- 25
        (14, 4, 5,   420000.00, 25000.00,   445000.00, @Addr14,  NULL, NULL, N'Người mua đổi ý trước khi thanh toán', DATEADD(DAY, -4, @Now), NULL, NULL, NULL, NULL, DATEADD(MINUTE,  8, DATEADD(DAY, -4, @Now))); -- 26

    -- ========================================================================
    -- 9. Nạp OrderItems cho toàn bộ 26 đơn (nhiều đơn gộp 2-3 món cùng shop)
    -- ========================================================================
    INSERT INTO [dbo].[OrderItems] ([OrderId], [ListingId], [TitleSnapshot], [UnitPrice], [Quantity])
    VALUES
        -- Order 1 (S6: L15, L16, L17)
        ( 1, 15, N'Clean Code – Robert C. Martin (Bản tiếng Anh)',     180000.00, 1),
        ( 1, 16, N'Design Patterns (GoF) – Bìa cứng sưu tầm',          260000.00, 1),
        ( 1, 17, N'Domain-Driven Design – Eric Evans',                 690000.00, 1),
        -- Order 2 (S5: L2, L3)
        ( 2,  2, N'Tai nghe Sony WH-1000XM4 chống ồn',                3200000.00, 1),
        ( 2,  3, N'Cáp sạc nhanh USB-C bọc dù 2m Anker',                89000.00, 2),
        -- Order 3 (S5: L10, L3)
        ( 3, 10, N'Bàn phím cơ Keychron K2 V2 Hot-swap',              1750000.00, 1),
        ( 3,  3, N'Cáp sạc nhanh USB-C bọc dù 2m Anker',                89000.00, 1),
        -- Order 4 (S7: L23, L25)
        ( 4, 23, N'Giày Converse Chuck 70 Hi Black size 41',          1350000.00, 1),
        ( 4, 25, N'Balo vải canvas vintage đi học đi làm',             390000.00, 1),
        -- Order 5 (S8: L29, L6)
        ( 5, 29, N'Nồi cơm điện Sharp 1.8L lòng chống dính',           450000.00, 1),
        ( 5,  6, N'Củ sạc nhanh GaN 65W 3 cổng + cáp C',               360000.00, 1),
        -- Order 6 (S4: L22, L36)
        ( 6, 22, N'Áo khoác jean Levi''s Trucker size M',              420000.00, 1),
        ( 6, 36, N'Tem thư Việt Nam 1975 (bộ 10 con nguyên keo)',      650000.00, 1),
        -- Order 7 (S8: L32, L14)
        ( 7, 32, N'Nồi chiên không dầu Philips 4.1L',                 1850000.00, 1),
        ( 7, 14, N'Balo laptop chống sốc 15.6 inch tối giản',          490000.00, 1),
        -- Order 8 (S5: L1, L3)
        ( 8,  1, N'iPhone 13 128GB Xanh dương, pin 89%',              8490000.00, 1),
        ( 8,  3, N'Cáp sạc nhanh USB-C bọc dù 2m Anker',                89000.00, 1),
        -- Order 9 (S6: L18, L19)
        ( 9, 18, N'Designing Data-Intensive Applications (DDIA)',      740000.00, 1),
        ( 9, 19, N'Refactoring – Martin Fowler (Ấn bản 2)',            620000.00, 1),
        -- Order 10 (S4: L5)
        (10,  5, N'iPad Air 5 M1 64GB Wi-Fi Xanh',                   10200000.00, 1),
        -- Order 11 (S7: L24, L37)
        (11, 24, N'Giày sneaker trắng tối giản Classic size 40',       850000.00, 1),
        (11, 37, N'Đồng hồ Orient cơ cổ mặt bạc dây da',              2800000.00, 1),
        -- Order 12 (S7: L38)
        (12, 38, N'Máy ảnh film Canon AE-1 kèm lens 50mm f/1.8',      4150000.00, 1),
        -- Order 13 (S8: L30, L31)
        (13, 30, N'Quạt đứng Panasonic F-409K có điều khiển',          780000.00, 1),
        (13, 31, N'Máy pha cà phê Espresso mini 15 bar',             2150000.00, 1),
        -- Order 14 (S4: L39, L41)
        (14, 39, N'Đồng hồ Orient Bambino Gen 2 sưu tầm',             3450000.00, 1),
        (14, 41, N'Bộ tem bưu chính Đông Dương thập niên 1940',        890000.00, 1),
        -- Order 15 (S5: L8, L11)
        (15,  8, N'Laptop ThinkPad T480 Core i5 8GB/256GB',           5900000.00, 1),
        (15, 11, N'Chuột Logitech MX Master 3 (lỗi nút cuộn)',         350000.00, 1),
        -- Order 16 (S6: L15, L42)
        (16, 15, N'Clean Code – Robert C. Martin (Bản tiếng Anh)',     180000.00, 1),
        (16, 42, N'Sách ảnh Sài Gòn xưa ấn bản giới hạn 1995',         540000.00, 1),
        -- Order 17 (S5: L4, L9)
        (17,  4, N'AirPods Pro Gen 2 (USB-C) nguyên seal',            4790000.00, 1),
        (17,  9, N'MacBook Air M1 2020 8GB/256GB Gray',              13500000.00, 1),
        -- Order 18 (S4: L13)
        (18, 13, N'iPad Air 4 kèm bàn phím Folio làm việc',           8200000.00, 1),
        -- Order 19 (S8: L33, L6)
        (19, 33, N'Nồi cơm điện tử Toshiba 1.0L nội địa',              680000.00, 1),
        (19,  6, N'Củ sạc nhanh GaN 65W 3 cổng + cáp C',               360000.00, 2),
        -- Order 20 (S6: L17, L18)
        (20, 17, N'Domain-Driven Design – Eric Evans',                 690000.00, 1),
        (20, 18, N'Designing Data-Intensive Applications (DDIA)',      740000.00, 1),
        -- Order 21 (S7: L23, L24)
        (21, 23, N'Giày Converse Chuck 70 Hi Black size 41',          1350000.00, 1),
        (21, 24, N'Giày sneaker trắng tối giản Classic size 40',       850000.00, 1),
        -- Order 22 (S7: L25)
        (22, 25, N'Balo vải canvas vintage đi học đi làm',             390000.00, 1),
        -- Order 23 (S6: L16, L19)
        (23, 16, N'Design Patterns (GoF) – Bìa cứng sưu tầm',          260000.00, 1),
        (23, 19, N'Refactoring – Martin Fowler (Ấn bản 2)',            620000.00, 1),
        -- Order 24 (S8: L31)
        (24, 31, N'Máy pha cà phê Espresso mini 15 bar',             2150000.00, 1),
        -- Order 25 (S5: L10)
        (25, 10, N'Bàn phím cơ Keychron K2 V2 Hot-swap',              1750000.00, 1),
        -- Order 26 (S4: L22)
        (26, 22, N'Áo khoác jean Levi''s Trucker size M',              420000.00, 1);

    -- ========================================================================
    -- 10. Nạp 21 Payments cho toàn bộ 21 đơn từ Paid trở đi (Order 1..21)
    --     Method: 0=ChobayPay, 1=CashOnDelivery; Status: 0=Succeeded
    -- ========================================================================
    INSERT INTO [dbo].[Payments] ([OrderId], [Amount], [Method], [Status], [IdempotencyKey], [ProviderTxnId], [CreatedAtUtc])
    SELECT
        o.[Id],
        o.[Total],
        CASE WHEN o.[Id] IN (4, 9, 13, 16, 20) THEN 1 ELSE 0 END,
        0,
        CONCAT(N'cbp-order-', RIGHT(CONCAT(N'000000', o.[Id]), 6)),
        CONCAT(N'CBP-',       RIGHT(CONCAT(N'000000', o.[Id]), 6)),
        o.[PaidAtUtc]
    FROM [dbo].[Orders] o
    WHERE o.[Status] IN (1, 2, 3, 4)
    ORDER BY o.[Id];

    -- ========================================================================
    -- 11. Nạp 18 Feedbacks (cả BuyerToSeller lẫn SellerToBuyer)
    --     Direction: 0=BuyerToSeller, 1=SellerToBuyer
    --     Rating:    1=Positive, 0=Neutral, -1=Negative (SellerToBuyer luôn = 1)
    -- ========================================================================
    INSERT INTO [dbo].[Feedbacks] ([OrderId], [FromUserId], [ToUserId], [Direction], [Rating], [Comment], [CreatedAtUtc])
    VALUES
        ( 1, 10,  6, 0,  1, N'Sách bản đẹp, bọc chống sốc cẩn thận, giao rất nhanh.',                          DATEADD(DAY, -41, @Now)), -- 1
        ( 1,  6, 10, 1,  1, N'Khách hàng thân thiện, thanh toán nhanh gọn.',                                    DATEADD(DAY, -41, @Now)), -- 2
        ( 2, 11,  5, 0,  1, N'Tai nghe chống ồn tốt như mô tả, cáp sạc chắc chắn.',                             DATEADD(DAY, -34, @Now)), -- 3
        ( 2,  5, 11, 1,  1, N'Người mua xác nhận nhận hàng rất sớm, cảm ơn bạn.',                               DATEADD(DAY, -34, @Now)), -- 4
        ( 3, 12,  5, 0,  0, N'Phím gõ ngon nhưng hộp ngoài hơi móp nhẹ khi vận chuyển.',                        DATEADD(DAY, -26, @Now)), -- 5 (Neutral)
        ( 3,  5, 12, 1,  1, N'Cảm ơn bạn đã ủng hộ Tech Corner.',                                               DATEADD(DAY, -26, @Now)), -- 6
        ( 4, 13,  7, 0,  1, N'Giày chính hãng đẹp xuất sắc, balo vải dày dặn.',                                 DATEADD(DAY, -20, @Now)), -- 7
        ( 4,  7, 13, 1,  1, N'Khách dễ tính, giao dịch nhanh chóng.',                                           DATEADD(DAY, -20, @Now)), -- 8
        ( 5, 14,  8, 0,  1, N'Nồi cơm nấu ngon, củ sạc GaN sạc laptop ổn định.',                                DATEADD(DAY, -16, @Now)), -- 9
        ( 5,  8, 14, 1,  1, N'Người mua uy tín, hẹn gặp lại lần sau.',                                          DATEADD(DAY, -16, @Now)), -- 10
        ( 6, 10,  4, 0,  1, N'Áo khoác jean form chuẩn, tem thư giữ nguyên keo rất quý.',                       DATEADD(DAY, -12, @Now)), -- 11
        ( 6,  4, 10, 1,  1, N'Khách quen nhiệt tình, thanh toán đúng hẹn.',                                     DATEADD(DAY, -12, @Now)), -- 12
        ( 7, 11,  8, 0, -1, N'Giao hàng hơi chậm so với dự kiến, phụ kiện hộp bị trầy.',                        DATEADD(DAY,  -8, @Now)), -- 13 (Negative)
        ( 7,  8, 11, 1,  1, N'Shop xin lỗi vì đơn vị vận chuyển giao trễ, cảm ơn bạn đã góp ý.',                DATEADD(DAY,  -8, @Now)), -- 14
        ( 8, 10,  5, 0,  1, N'Máy đẹp như ảnh, pin đúng 89%, kiểm hàng rất yên tâm.',                           DATEADD(DAY,  -1, @Now)), -- 15
        ( 9, 12,  6, 0,  1, N'Hai cuốn sách kỹ thuật mới tinh, giấy in sắc nét.',                               DATEADD(DAY,  -1, @Now)), -- 16
        ( 9,  6, 12, 1,  1, N'Người mua nhận hàng nhanh và phản hồi lịch sự.',                                  DATEADD(DAY,  -1, @Now)), -- 17
        (11, 14,  7, 0,  1, N'Đồng hồ chạy chuẩn giờ, đóng gói hai lớp rất kỹ.',                                DATEADD(HOUR, -6, @Now)); -- 18

    -- ========================================================================
    -- 12. Nạp 5 CartItems cho an.nguyenvan98 (3 món / 2 shop) và binh.tranthi99 (2 món / 2 shop)
    -- ========================================================================
    INSERT INTO [dbo].[CartItems] ([BuyerId], [ListingId], [Quantity], [AddedAtUtc])
    VALUES
        (10, 10, 1, DATEADD(HOUR, -3, @Now)), -- Buyer 10: Bàn phím Keychron K2 (Shop 5)
        (10,  3, 2, DATEADD(HOUR, -2, @Now)), -- Buyer 10: Cáp USB-C Anker x2 (Shop 5 - test gộp đơn cùng shop)
        (10, 31, 1, DATEADD(HOUR, -1, @Now)), -- Buyer 10: Máy pha cà phê Espresso (Shop 8)
        (11, 15, 1, DATEADD(HOUR, -4, @Now)), -- Buyer 11: Sách Clean Code (Shop 6)
        (11, 24, 1, DATEADD(HOUR, -2, @Now)); -- Buyer 11: Giày sneaker trắng (Shop 7)

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
