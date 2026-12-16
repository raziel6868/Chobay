-- ============================================================================
-- Chobay - Script tạo cơ sở dữ liệu theo mô hình DB-First (SQL Server T-SQL)
-- Khớp 100% với ChobayDbContext và migration InitialCreate.
--
-- Lưu ý dữ liệu mẫu:
--   Script này CHỈ tạo database, 11 bảng, các ràng buộc và index.
--   KHÔNG cần insert dữ liệu mẫu bằng SQL vì khi chạy Chobay.Api ở môi trường
--   Development, DbSeeder.SeedIfEmptyAsync sẽ tự seed dữ liệu mẫu nếu bảng
--   Users đang trống (đảm bảo giữ đúng password hash PBKDF2 của ASP.NET Core Identity).
-- ============================================================================

IF DB_ID(N'ChobayDB') IS NULL
BEGIN
    CREATE DATABASE [ChobayDB];
END;
GO

USE [ChobayDB];
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

-- ============================================================================
-- 1. Categories - Danh mục sản phẩm
-- ============================================================================
IF OBJECT_ID(N'[dbo].[Categories]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Categories] (
        [Id]   INT           IDENTITY(1, 1) NOT NULL,
        [Name] NVARCHAR(100) NOT NULL,
        CONSTRAINT [PK_Categories] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO

-- ============================================================================
-- 2. Users - Người dùng & phân quyền quản trị
-- ============================================================================
IF OBJECT_ID(N'[dbo].[Users]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Users] (
        [Id]               INT           IDENTITY(1, 1) NOT NULL,
        [Email]            NVARCHAR(256) NOT NULL,
        [DisplayName]      NVARCHAR(100) NOT NULL,
        [PasswordHash]     NVARCHAR(256) NOT NULL,
        [IsSellerVerified] BIT           NOT NULL,
        -- AdminPermissions: bitmask [Flags] lưu dạng một cột INT.
        --   1  = ViewDashboard    (xem dashboard thống kê)
        --   2  = ModerateListings (ẩn/hiện tin đăng vi phạm)
        --   4  = ManageUsers      (khoá/mở khoá tài khoản)
        --   8  = ViewAllOrders    (xem mọi đơn hàng trong hệ thống)
        --   16 = ResolveDisputes  (phân xử khiếu nại / trả hàng)
        --   32 = Broadcast        (gửi thông báo toàn hệ thống)
        --   64 = ManageAdmins     (cấp/thu hồi quyền admin khác)
        --   127 = toàn quyền (SuperAdmin)
        [AdminPermissions] INT           NOT NULL,
        [IsLocked]         BIT           NOT NULL,
        [CreatedAtUtc]     DATETIME2     NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO

-- ============================================================================
-- 3. Addresses - Địa chỉ nhận hàng của người dùng
-- ============================================================================
IF OBJECT_ID(N'[dbo].[Addresses]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Addresses] (
        [Id]        INT           IDENTITY(1, 1) NOT NULL,
        [UserId]    INT           NOT NULL,
        [FullName]  NVARCHAR(100) NOT NULL,
        [Phone]     NVARCHAR(20)  NOT NULL,
        [Line]      NVARCHAR(200) NOT NULL,
        [City]      NVARCHAR(100) NOT NULL,
        [IsDefault] BIT           NOT NULL,
        CONSTRAINT [PK_Addresses] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_Addresses_Users_UserId]
            FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE CASCADE
    );
END;
GO

-- ============================================================================
-- 4. Listings - Tin đăng bán sản phẩm
-- ============================================================================
IF OBJECT_ID(N'[dbo].[Listings]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Listings] (
        [Id]           INT            IDENTITY(1, 1) NOT NULL,
        [SellerId]     INT            NOT NULL,
        [CategoryId]   INT            NOT NULL,
        [Title]        NVARCHAR(120)  NOT NULL,
        [Description]  NVARCHAR(MAX)  NOT NULL,
        [Condition]    INT            NOT NULL,
        -- Tiền: luôn dùng DECIMAL(18,2), không bao giờ dùng float/double.
        [ShippingFee]  DECIMAL(18, 2) NOT NULL,
        [Status]       INT            NOT NULL,
        -- Stock (tồn kho lật bit ~n): gộp "số lượng" và "đang kinh doanh" vào 1 cột INT có dấu.
        --   Stock >= 0: đang bán, số lượng thực = Stock (vd: 9 -> 9, 0 -> 0).
        --   Stock <  0: tạm ngừng bán, số lượng thực = ~Stock = -Stock - 1 (vd: ~9 = -10, ~0 = -1).
        --   Nhờ đó câu lệnh giữ hàng nguyên tử:
        --     UPDATE Listings SET Stock = Stock - @q WHERE Id = @id AND Status = 1 AND Stock >= @q
        --   kiểm tra cùng lúc "đang bán" (không âm) và "đủ số lượng".
        [Stock]        INT            NOT NULL,
        [CreatedAtUtc] DATETIME2      NOT NULL,
        CONSTRAINT [PK_Listings] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [CK_Listings_ShippingFee] CHECK ([ShippingFee] >= 0),
        CONSTRAINT [FK_Listings_Categories_CategoryId]
            FOREIGN KEY ([CategoryId]) REFERENCES [dbo].[Categories] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Listings_Users_SellerId]
            FOREIGN KEY ([SellerId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

-- ============================================================================
-- 5. Orders - Đơn hàng (tách theo từng seller khi checkout)
-- ============================================================================
IF OBJECT_ID(N'[dbo].[Orders]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Orders] (
        [Id]              INT            IDENTITY(1, 1) NOT NULL,
        [BuyerId]         INT            NOT NULL,
        [SellerId]        INT            NOT NULL,
        [Status]          INT            NOT NULL,
        -- Tiền: luôn dùng DECIMAL(18,2), chụp giá trị tại thời điểm đặt đơn.
        [Subtotal]        DECIMAL(18, 2) NOT NULL,
        [ShippingFee]     DECIMAL(18, 2) NOT NULL,
        [Total]           DECIMAL(18, 2) NOT NULL,
        [ShippingAddress] NVARCHAR(400)  NOT NULL,
        [Carrier]         NVARCHAR(50)   NULL,
        [TrackingNumber]  NVARCHAR(50)   NULL,
        [CancelReason]    NVARCHAR(300)  NULL,
        [CreatedAtUtc]    DATETIME2      NOT NULL,
        [PaidAtUtc]       DATETIME2      NULL,
        [ShippedAtUtc]    DATETIME2      NULL,
        [DeliveredAtUtc]  DATETIME2      NULL,
        [CompletedAtUtc]  DATETIME2      NULL,
        [CancelledAtUtc]  DATETIME2      NULL,
        CONSTRAINT [PK_Orders] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_Orders_Users_BuyerId]
            FOREIGN KEY ([BuyerId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Orders_Users_SellerId]
            FOREIGN KEY ([SellerId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

-- ============================================================================
-- 6. CartItems - Sản phẩm trong giỏ hàng
-- ============================================================================
IF OBJECT_ID(N'[dbo].[CartItems]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[CartItems] (
        [Id]         INT       IDENTITY(1, 1) NOT NULL,
        [BuyerId]    INT       NOT NULL,
        [ListingId]  INT       NOT NULL,
        [Quantity]   INT       NOT NULL,
        [AddedAtUtc] DATETIME2 NOT NULL,
        CONSTRAINT [PK_CartItems] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [CK_CartItems_Quantity] CHECK ([Quantity] > 0),
        CONSTRAINT [FK_CartItems_Listings_ListingId]
            FOREIGN KEY ([ListingId]) REFERENCES [dbo].[Listings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CartItems_Users_BuyerId]
            FOREIGN KEY ([BuyerId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

-- ============================================================================
-- 7. ListingImages - Ảnh sản phẩm của tin đăng
-- ============================================================================
IF OBJECT_ID(N'[dbo].[ListingImages]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ListingImages] (
        [Id]        INT           IDENTITY(1, 1) NOT NULL,
        [ListingId] INT           NOT NULL,
        [Url]       NVARCHAR(500) NOT NULL,
        [SortOrder] INT           NOT NULL,
        CONSTRAINT [PK_ListingImages] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_ListingImages_Listings_ListingId]
            FOREIGN KEY ([ListingId]) REFERENCES [dbo].[Listings] ([Id]) ON DELETE CASCADE
    );
END;
GO

-- ============================================================================
-- 8. ListingPrices - Lịch sử & lịch hẹn giá của tin đăng
--    Thực thể yếu: khoá chính ghép (ListingId, EffectiveFromUtc), không có Id riêng.
--    Giá hiện hành = bản ghi có EffectiveFromUtc <= UTC hiện tại mới nhất.
-- ============================================================================
IF OBJECT_ID(N'[dbo].[ListingPrices]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ListingPrices] (
        [ListingId]        INT            NOT NULL,
        [EffectiveFromUtc] DATETIME2      NOT NULL,
        -- Tiền: luôn dùng DECIMAL(18,2).
        [Price]            DECIMAL(18, 2) NOT NULL,
        CONSTRAINT [PK_ListingPrices] PRIMARY KEY CLUSTERED ([ListingId] ASC, [EffectiveFromUtc] ASC),
        CONSTRAINT [CK_ListingPrices_Price] CHECK ([Price] > 0),
        CONSTRAINT [FK_ListingPrices_Listings_ListingId]
            FOREIGN KEY ([ListingId]) REFERENCES [dbo].[Listings] ([Id]) ON DELETE CASCADE
    );
END;
GO

-- ============================================================================
-- 9. Feedbacks - Đánh giá uy tín sau đơn hàng
-- ============================================================================
IF OBJECT_ID(N'[dbo].[Feedbacks]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Feedbacks] (
        [Id]           INT           IDENTITY(1, 1) NOT NULL,
        [OrderId]      INT           NOT NULL,
        [FromUserId]   INT           NOT NULL,
        [ToUserId]     INT           NOT NULL,
        [Direction]    INT           NOT NULL,
        [Rating]       INT           NOT NULL,
        [Comment]      NVARCHAR(500) NOT NULL,
        [CreatedAtUtc] DATETIME2     NOT NULL,
        CONSTRAINT [PK_Feedbacks] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_Feedbacks_Orders_OrderId]
            FOREIGN KEY ([OrderId]) REFERENCES [dbo].[Orders] ([Id]) ON DELETE CASCADE
    );
END;
GO

-- ============================================================================
-- 10. OrderItems - Chi tiết dòng hàng trong đơn (chụp TitleSnapshot & UnitPrice)
-- ============================================================================
IF OBJECT_ID(N'[dbo].[OrderItems]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[OrderItems] (
        [Id]            INT            IDENTITY(1, 1) NOT NULL,
        [OrderId]       INT            NOT NULL,
        [ListingId]     INT            NOT NULL,
        [TitleSnapshot] NVARCHAR(120)  NOT NULL,
        -- Tiền: luôn dùng DECIMAL(18,2), chụp đơn giá tại thời điểm checkout.
        [UnitPrice]     DECIMAL(18, 2) NOT NULL,
        [Quantity]      INT            NOT NULL,
        CONSTRAINT [PK_OrderItems] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [CK_OrderItems_Quantity] CHECK ([Quantity] > 0),
        CONSTRAINT [FK_OrderItems_Listings_ListingId]
            FOREIGN KEY ([ListingId]) REFERENCES [dbo].[Listings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OrderItems_Orders_OrderId]
            FOREIGN KEY ([OrderId]) REFERENCES [dbo].[Orders] ([Id]) ON DELETE CASCADE
    );
END;
GO

-- ============================================================================
-- 11. Payments - Giao dịch thanh toán cho đơn hàng (hỗ trợ Idempotency-Key)
-- ============================================================================
IF OBJECT_ID(N'[dbo].[Payments]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Payments] (
        [Id]             INT            IDENTITY(1, 1) NOT NULL,
        [OrderId]        INT            NOT NULL,
        -- Tiền: luôn dùng DECIMAL(18,2).
        [Amount]         DECIMAL(18, 2) NOT NULL,
        [Method]         INT            NOT NULL,
        [Status]         INT            NOT NULL,
        [IdempotencyKey] NVARCHAR(100)  NOT NULL,
        [ProviderTxnId]  NVARCHAR(100)  NOT NULL,
        [CreatedAtUtc]   DATETIME2      NOT NULL,
        CONSTRAINT [PK_Payments] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_Payments_Orders_OrderId]
            FOREIGN KEY ([OrderId]) REFERENCES [dbo].[Orders] ([Id]) ON DELETE CASCADE
    );
END;
GO

-- ============================================================================
-- Indexes (4 UNIQUE + 13 non-unique)
-- ============================================================================

-- Unique indexes
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Users_Email' AND object_id = OBJECT_ID(N'[dbo].[Users]'))
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Users_Email] ON [dbo].[Users] ([Email] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CartItems_BuyerId_ListingId' AND object_id = OBJECT_ID(N'[dbo].[CartItems]'))
    CREATE UNIQUE NONCLUSTERED INDEX [IX_CartItems_BuyerId_ListingId] ON [dbo].[CartItems] ([BuyerId] ASC, [ListingId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Payments_IdempotencyKey' AND object_id = OBJECT_ID(N'[dbo].[Payments]'))
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Payments_IdempotencyKey] ON [dbo].[Payments] ([IdempotencyKey] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Feedbacks_OrderId_Direction' AND object_id = OBJECT_ID(N'[dbo].[Feedbacks]'))
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Feedbacks_OrderId_Direction] ON [dbo].[Feedbacks] ([OrderId] ASC, [Direction] ASC);
GO

-- Non-unique indexes
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Addresses_UserId' AND object_id = OBJECT_ID(N'[dbo].[Addresses]'))
    CREATE NONCLUSTERED INDEX [IX_Addresses_UserId] ON [dbo].[Addresses] ([UserId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CartItems_ListingId' AND object_id = OBJECT_ID(N'[dbo].[CartItems]'))
    CREATE NONCLUSTERED INDEX [IX_CartItems_ListingId] ON [dbo].[CartItems] ([ListingId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Feedbacks_ToUserId' AND object_id = OBJECT_ID(N'[dbo].[Feedbacks]'))
    CREATE NONCLUSTERED INDEX [IX_Feedbacks_ToUserId] ON [dbo].[Feedbacks] ([ToUserId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ListingImages_ListingId' AND object_id = OBJECT_ID(N'[dbo].[ListingImages]'))
    CREATE NONCLUSTERED INDEX [IX_ListingImages_ListingId] ON [dbo].[ListingImages] ([ListingId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Listings_CategoryId' AND object_id = OBJECT_ID(N'[dbo].[Listings]'))
    CREATE NONCLUSTERED INDEX [IX_Listings_CategoryId] ON [dbo].[Listings] ([CategoryId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Listings_SellerId' AND object_id = OBJECT_ID(N'[dbo].[Listings]'))
    CREATE NONCLUSTERED INDEX [IX_Listings_SellerId] ON [dbo].[Listings] ([SellerId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Listings_Status_CategoryId' AND object_id = OBJECT_ID(N'[dbo].[Listings]'))
    CREATE NONCLUSTERED INDEX [IX_Listings_Status_CategoryId] ON [dbo].[Listings] ([Status] ASC, [CategoryId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrderItems_ListingId' AND object_id = OBJECT_ID(N'[dbo].[OrderItems]'))
    CREATE NONCLUSTERED INDEX [IX_OrderItems_ListingId] ON [dbo].[OrderItems] ([ListingId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrderItems_OrderId' AND object_id = OBJECT_ID(N'[dbo].[OrderItems]'))
    CREATE NONCLUSTERED INDEX [IX_OrderItems_OrderId] ON [dbo].[OrderItems] ([OrderId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Orders_BuyerId' AND object_id = OBJECT_ID(N'[dbo].[Orders]'))
    CREATE NONCLUSTERED INDEX [IX_Orders_BuyerId] ON [dbo].[Orders] ([BuyerId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Orders_SellerId' AND object_id = OBJECT_ID(N'[dbo].[Orders]'))
    CREATE NONCLUSTERED INDEX [IX_Orders_SellerId] ON [dbo].[Orders] ([SellerId] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Orders_Status_CreatedAtUtc' AND object_id = OBJECT_ID(N'[dbo].[Orders]'))
    CREATE NONCLUSTERED INDEX [IX_Orders_Status_CreatedAtUtc] ON [dbo].[Orders] ([Status] ASC, [CreatedAtUtc] ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Payments_OrderId' AND object_id = OBJECT_ID(N'[dbo].[Payments]'))
    CREATE NONCLUSTERED INDEX [IX_Payments_OrderId] ON [dbo].[Payments] ([OrderId] ASC);
GO
