using Chobay.Domain.Listings;
using Chobay.Domain.Orders;
using Chobay.Domain.Trust;
using Chobay.Domain.Users;
using Microsoft.EntityFrameworkCore;

// Giữ nguyên namespace Chobay.Api.Data để tests/Chobay.Tests/Integration/ApiFactory.cs chạy bình thường mà không sửa test.
namespace Chobay.Api.Data;

public class ChobayDbContext(DbContextOptions<ChobayDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<ListingPrice> ListingPrices => Set<ListingPrice>();
    public DbSet<ListingImage> ListingImages => Set<ListingImage>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Tiền: luôn decimal(18,2), không bao giờ float.
        b.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(256);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.DisplayName).HasMaxLength(100);
            e.Property(x => x.PasswordHash).HasMaxLength(256);
            // Bitmask: enum [Flags] lưu thành một cột INT.
            e.Property(x => x.AdminPermissions).HasConversion<int>();
        });

        b.Entity<Address>(e =>
        {
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.Property(x => x.FullName).HasMaxLength(100);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Line).HasMaxLength(200);
            e.Property(x => x.City).HasMaxLength(100);
        });

        b.Entity<Category>(e => e.Property(x => x.Name).HasMaxLength(100));

        b.Entity<Listing>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_Listings_ShippingFee", "[ShippingFee] >= 0"));
            e.Property(x => x.Title).HasMaxLength(120);
            e.Property(x => x.Status).HasConversion<int>();
            e.Property(x => x.Condition).HasConversion<int>();
            // Bài giảng của thầy: Stock là MỘT cột INT có dấu (xem StockLevel).
            e.Property(x => x.Stock)
                .HasConversion(s => s.Raw, raw => StockLevel.FromRaw(raw))
                .HasColumnName("Stock");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.SellerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Prices).WithOne().HasForeignKey(p => p.ListingId);
            e.HasMany(x => x.Images).WithOne().HasForeignKey(i => i.ListingId);
            e.HasIndex(x => new { x.Status, x.CategoryId });
            e.HasIndex(x => x.SellerId);
        });

        // Thực thể yếu: khoá chính ghép (ListingId, EffectiveFromUtc), không có Id riêng.
        b.Entity<ListingPrice>(e =>
        {
            e.HasKey(x => new { x.ListingId, x.EffectiveFromUtc });
            e.ToTable(t => t.HasCheckConstraint("CK_ListingPrices_Price", "[Price] > 0"));
        });

        b.Entity<ListingImage>(e => e.Property(x => x.Url).HasMaxLength(500));

        b.Entity<CartItem>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_CartItems_Quantity", "[Quantity] > 0"));
            e.HasIndex(x => new { x.BuyerId, x.ListingId }).IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.BuyerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Listing>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Order>(e =>
        {
            e.Property(x => x.Status).HasConversion<int>();
            e.Property(x => x.ShippingAddress).HasMaxLength(400);
            e.Property(x => x.Carrier).HasMaxLength(50);
            e.Property(x => x.TrackingNumber).HasMaxLength(50);
            e.Property(x => x.CancelReason).HasMaxLength(300);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.BuyerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.SellerId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Items).WithOne().HasForeignKey(i => i.OrderId);
            e.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        });

        b.Entity<OrderItem>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_OrderItems_Quantity", "[Quantity] > 0"));
            e.Property(x => x.TitleSnapshot).HasMaxLength(120);
            e.HasOne<Listing>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Payment>(e =>
        {
            e.Property(x => x.Method).HasConversion<int>();
            e.Property(x => x.Status).HasConversion<int>();
            e.Property(x => x.IdempotencyKey).HasMaxLength(100);
            e.Property(x => x.ProviderTxnId).HasMaxLength(100);
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId);
        });

        b.Entity<Feedback>(e =>
        {
            e.Property(x => x.Rating).HasConversion<int>();
            e.Property(x => x.Direction).HasConversion<int>();
            e.Property(x => x.Comment).HasMaxLength(500);
            e.HasIndex(x => new { x.OrderId, x.Direction }).IsUnique();
            e.HasIndex(x => x.ToUserId);
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId);
        });
    }
}
