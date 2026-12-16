using Chobay.Domain.Admin;
using Chobay.Domain.Listings;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;
using Chobay.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

// Giữ nguyên namespace Chobay.Api.Data để tests/Chobay.Tests/Integration/ApiFactory.cs chạy bình thường mà không sửa test.
namespace Chobay.Api.Data;

/// <summary>
/// Dữ liệu khởi tạo mặc định cho hệ thống. Mọi tài khoản dùng chung mật khẩu <see cref="DefaultPassword"/>.
/// Dữ liệu được gán trực tiếp vào entity khi seed; tồn kho ghi bằng giá trị thô theo quy ước dấu bit.
/// </summary>
public static class DbSeeder
{
    public const string DefaultPassword = "Chobay@123";

    public static async Task MigrateAndSeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChobayDbContext>();
        await db.Database.MigrateAsync();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        await SeedAsync(db, now);
    }

    /// <summary>Seed dữ liệu mẫu nếu DB chưa có dữ liệu (dùng cho mô hình DB-First, không gọi MigrateAsync).</summary>
    public static async Task SeedIfEmptyAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChobayDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        await SeedAsync(db, now);
    }

    public static async Task SeedAsync(ChobayDbContext db, DateTime now)
    {
        if (await db.Users.AnyAsync()) return;

        var hasher = new PasswordHasher<User>();
        User U(string email, string name, bool seller = false, AdminPermission perm = AdminPermission.None)
        {
            var u = new User { Email = email, DisplayName = name, IsSellerVerified = seller, AdminPermissions = perm, CreatedAtUtc = now.AddDays(-90) };
            u.PasswordHash = hasher.HashPassword(u, DefaultPassword);
            return u;
        }

        // ------------------------------------------------------------ Users
        var superAdmin = U("admin.chobay@gmail.com", "Trần Quốc Huy", perm: Permissions.SuperAdmin);
        var monitor    = U("vanhanh.chobay@gmail.com", "Phạm Hoàng Nam", perm: Permissions.Monitor);
        var support    = U("cskh.chobay@gmail.com", "Vũ Thanh Thảo", perm: Permissions.Support);
        var seller1    = U("docuhanoi.shop@gmail.com", "Đồ Cũ Hà Nội", seller: true);
        var seller2    = U("techcorner.vn@gmail.com", "Tech Corner", seller: true);
        var seller3    = U("nhasachnho.vn@gmail.com", "Nhà Sách Nhỏ", seller: true);
        var newSeller  = U("khoi.nguyenminh@gmail.com", "Nguyễn Minh Khôi");
        var buyer1     = U("an.nguyenvan98@gmail.com", "Nguyễn Văn An");
        var buyer2     = U("binh.tranthi99@gmail.com", "Trần Thị Bình");
        var buyer3     = U("chau.leminh2001@gmail.com", "Lê Minh Châu");
        db.Users.AddRange(superAdmin, monitor, support, seller1, seller2, seller3, newSeller, buyer1, buyer2, buyer3);
        await db.SaveChangesAsync();

        var buyer1Addr = new Address { UserId = buyer1.Id, FullName = "Nguyễn Văn An", Phone = "0912345678", Line = "12 Trần Duy Hưng, Cầu Giấy", City = "Hà Nội", IsDefault = true };
        var buyer1OfficeAddr = new Address { UserId = buyer1.Id, FullName = "Nguyễn Văn An (công ty)", Phone = "0912345678", Line = "Toà FPT, Duy Tân", City = "Hà Nội" };
        var buyer2Addr = new Address { UserId = buyer2.Id, FullName = "Trần Thị Bình", Phone = "0983456789", Line = "45 Nguyễn Huệ, Quận 1", City = "TP. Hồ Chí Minh", IsDefault = true };
        var buyer3Addr = new Address { UserId = buyer3.Id, FullName = "Lê Minh Châu", Phone = "0905678912", Line = "8 Bạch Đằng, Hải Châu", City = "Đà Nẵng", IsDefault = true };
        db.Addresses.AddRange(buyer1Addr, buyer1OfficeAddr, buyer2Addr, buyer3Addr);

        // ------------------------------------------------------------ Categories
        var cats = new[] { "Điện thoại & Phụ kiện", "Máy tính", "Sách", "Thời trang", "Đồ gia dụng", "Đồ sưu tầm" }
            .Select(n => new Category { Name = n }).ToArray();
        db.Categories.AddRange(cats);
        await db.SaveChangesAsync();

        // ------------------------------------------------------------ Listings
        // raw stock: >=0 đang bán; <0 tạm ngừng với số lượng ~raw (vd -4 = tạm ngừng còn 3)
        var n = 0;
        Listing L(User seller, int cat, string title, ItemCondition cond, decimal price, int rawStock, decimal ship, string imageFile,
                  ListingStatus status = ListingStatus.Published, decimal? oldPrice = null, decimal? futurePrice = null)
        {
            n++;
            var l = new Listing
            {
                SellerId = seller.Id, CategoryId = cats[cat].Id, Title = title, Condition = cond,
                Description = $"{title}. Hàng mô tả đúng tình trạng, đóng gói cẩn thận. Hỗ trợ đổi trả theo chính sách của shop.",
                ShippingFee = ship, Status = status, Stock = StockLevel.FromRaw(rawStock), CreatedAtUtc = now.AddDays(-60 + n),
            };
            if (oldPrice is not null) l.Prices.Add(new ListingPrice { EffectiveFromUtc = now.AddDays(-45), Price = oldPrice.Value });
            l.Prices.Add(new ListingPrice { EffectiveFromUtc = now.AddDays(-20 + n % 5), Price = price });
            if (futurePrice is not null) l.Prices.Add(new ListingPrice { EffectiveFromUtc = now.AddDays(3), Price = futurePrice.Value });
            l.Images.Add(new ListingImage { Url = $"/images/products/{imageFile}", SortOrder = 0 });
            return l;
        }

        var listings = new[]
        {
            L(seller2, 0, "iPhone 13 128GB xanh, pin 89%",           ItemCondition.Used,        8_490_000m,  2,  30_000m, "iphone13.jpg",         oldPrice: 8_990_000m),
            L(seller2, 0, "Tai nghe Sony WH-1000XM4",               ItemCondition.Refurbished, 3_200_000m,  5,  25_000m, "sony-xm4.jpg"),
            L(seller2, 0, "Cáp sạc USB-C 2m bọc dù",                 ItemCondition.New,            89_000m, 120,  15_000m, "usbc-cable.jpg"),
            L(seller2, 1, "Laptop ThinkPad T480 i5 8GB/256GB",      ItemCondition.Used,        5_900_000m,  1,  50_000m, "thinkpad.jpg",         futurePrice: 5_500_000m),
            L(seller2, 1, "Bàn phím cơ Keychron K2",                 ItemCondition.New,         1_750_000m,  8,  30_000m, "keychron-k2.jpg"),
            L(seller2, 1, "Chuột Logitech MX Master 3 (lỗi cuộn)",   ItemCondition.ForParts,      350_000m,  1,  20_000m, "mx-master3.jpg"),
            L(seller2, 1, "Màn hình Dell 24 inch P2419H",            ItemCondition.Used,        2_100_000m, -4,  80_000m, "dell-monitor.jpg"), // tạm ngừng, còn 3
            L(seller1, 4, "Nồi cơm điện Sharp 1.8L",                 ItemCondition.Used,          450_000m,  3,  40_000m, "rice-cooker.jpg"),
            L(seller1, 4, "Quạt đứng Panasonic",                     ItemCondition.Used,          380_000m,  0,  60_000m, "panasonic-fan.jpg"), // đang bán nhưng hết hàng
            L(seller1, 5, "Tem thư Việt Nam 1975 (bộ 10 con)",       ItemCondition.Used,          650_000m,  1,  15_000m, "vietnam-stamps.jpg",   oldPrice: 720_000m),
            L(seller1, 5, "Đồng hồ Orient cơ cổ",                    ItemCondition.Used,        2_800_000m,  1,  30_000m, "orient-watch.jpg"),
            L(seller1, 3, "Áo khoác jean Levi's size M",             ItemCondition.Used,          420_000m,  2,  25_000m, "levis-jacket.jpg"),
            L(seller1, 3, "Giày Converse Chuck 70 size 41",          ItemCondition.New,         1_350_000m,  4,  30_000m, "converse-chuck70.jpg"),
            L(seller3, 2, "Clean Code – Robert C. Martin",           ItemCondition.Used,          180_000m,  6,  20_000m, "tech-books.jpg"),
            L(seller3, 2, "Design Patterns (GoF) bản tiếng Anh",     ItemCondition.Used,          260_000m,  2,  20_000m, "tech-books.jpg"),
            L(seller3, 2, "Domain-Driven Design – Eric Evans",       ItemCondition.New,           690_000m, 10,  20_000m, "tech-books.jpg"),
            L(seller3, 2, "Sách giáo trình C# cơ bản",             ItemCondition.New,           120_000m, -6,  20_000m, "tech-books.jpg",       status: ListingStatus.Draft),
            L(seller3, 2, "Từ điển Anh-Việt Oxford",                ItemCondition.Used,           90_000m, -1,  20_000m, "tech-books.jpg",       status: ListingStatus.Ended),
        };
        db.Listings.AddRange(listings);
        await db.SaveChangesAsync();

        // ------------------------------------------------------------ Đơn hàng khởi tạo theo các trạng thái
        var buyerAddresses = new Dictionary<int, string>
        {
            [buyer1.Id] = buyer1Addr.ToSnapshot(),
            [buyer2.Id] = buyer2Addr.ToSnapshot(),
            [buyer3.Id] = buyer3Addr.ToSnapshot(),
        };
        Order O(User buyer, Listing l, decimal unit, int qty, OrderStatus status, int daysAgo)
        {
            var created = now.AddDays(-daysAgo);
            var o = new Order
            {
                BuyerId = buyer.Id, SellerId = l.SellerId, Status = status, ShippingAddress = buyerAddresses[buyer.Id],
                Subtotal = unit * qty, ShippingFee = l.ShippingFee, Total = unit * qty + l.ShippingFee, CreatedAtUtc = created,
                Items = [new OrderItem { ListingId = l.Id, TitleSnapshot = l.Title, UnitPrice = unit, Quantity = qty }],
            };
            if (status is not OrderStatus.PendingPayment and not OrderStatus.Cancelled) o.PaidAtUtc = created.AddMinutes(5);
            if (status is OrderStatus.Shipped or OrderStatus.Delivered or OrderStatus.Completed)
            { o.ShippedAtUtc = created.AddDays(1); o.Carrier = "GHN"; o.TrackingNumber = $"GHN{100000 + l.Id}"; }
            if (status is OrderStatus.Delivered or OrderStatus.Completed) o.DeliveredAtUtc = created.AddDays(3);
            if (status is OrderStatus.Completed) o.CompletedAtUtc = created.AddDays(4);
            if (status is OrderStatus.Cancelled) { o.CancelledAtUtc = created.AddMinutes(16); o.CancelReason = "Quá hạn thanh toán"; }
            return o;
        }

        var completed1 = O(buyer1, listings[13], 180_000m, 1, OrderStatus.Completed, 30);
        var completed2 = O(buyer2, listings[2], 89_000m, 2, OrderStatus.Completed, 25);
        var completed3 = O(buyer3, listings[1], 3_200_000m, 1, OrderStatus.Completed, 20);
        db.Orders.AddRange(
            completed1, completed2, completed3,
            O(buyer1, listings[4], 1_750_000m, 1, OrderStatus.Delivered, 5),
            O(buyer2, listings[11], 420_000m, 1, OrderStatus.Shipped, 2),
            O(buyer3, listings[7], 450_000m, 1, OrderStatus.Paid, 1),
            O(buyer1, listings[15], 690_000m, 1, OrderStatus.Cancelled, 3));
        await db.SaveChangesAsync();

        db.Payments.AddRange(new[] { completed1, completed2, completed3 }.Select(o => new Payment
        {
            OrderId = o.Id, Amount = o.Total, Method = PaymentMethod.ChobayPay, Status = PaymentStatus.Succeeded,
            IdempotencyKey = $"cbp-order-{o.Id:D6}", ProviderTxnId = $"CBP-{o.Id:D6}", CreatedAtUtc = o.PaidAtUtc!.Value,
        }));

        db.Feedbacks.AddRange(
            new Feedback { OrderId = completed1.Id, FromUserId = buyer1.Id, ToUserId = seller3.Id, Direction = FeedbackDirection.BuyerToSeller, Rating = FeedbackRating.Positive, Comment = "Sách đẹp, giao nhanh.", CreatedAtUtc = now.AddDays(-26) },
            new Feedback { OrderId = completed1.Id, FromUserId = seller3.Id, ToUserId = buyer1.Id, Direction = FeedbackDirection.SellerToBuyer, Rating = FeedbackRating.Positive, Comment = "Người mua thanh toán nhanh.", CreatedAtUtc = now.AddDays(-26) },
            new Feedback { OrderId = completed2.Id, FromUserId = buyer2.Id, ToUserId = seller2.Id, Direction = FeedbackDirection.BuyerToSeller, Rating = FeedbackRating.Neutral, Comment = "Hàng ổn nhưng đóng gói sơ sài.", CreatedAtUtc = now.AddDays(-21) },
            new Feedback { OrderId = completed3.Id, FromUserId = buyer3.Id, ToUserId = seller2.Id, Direction = FeedbackDirection.BuyerToSeller, Rating = FeedbackRating.Positive, Comment = "Tai nghe như mới.", CreatedAtUtc = now.AddDays(-16) });

        await db.SaveChangesAsync();
    }
}
