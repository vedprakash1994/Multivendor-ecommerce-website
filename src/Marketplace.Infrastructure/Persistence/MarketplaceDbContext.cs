using Marketplace.Application.Persistence;
using Marketplace.Domain.Products;
using Marketplace.Domain.Sellers;
using Marketplace.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence;

public sealed class MarketplaceDbContext(DbContextOptions<MarketplaceDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<MarketplaceUser> Users => Set<MarketplaceUser>();
    public DbSet<Seller> Sellers => Set<Seller>();

    Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Name).HasMaxLength(Product.NameMaxLength).IsRequired();
            entity.Property(product => product.Description).HasMaxLength(Product.DescriptionMaxLength).IsRequired();
            entity.Property(product => product.Price).HasPrecision(18, 2);
            entity.Property(product => product.RowVersion).IsRowVersion();
            entity.HasIndex(product => new { product.IsActive, product.Name });
            entity.HasIndex(product => product.SellerId);
            entity.HasOne<Seller>().WithMany().HasForeignKey(product => product.SellerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasData(
                new { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"), SellerId = DemoData.RoasteryShopId, Name = "Demo coffee beans", Description = "Medium roast, whole beans, 250 g.", Price = 14.50m, StockQuantity = 25, IsActive = true },
                new { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"), SellerId = DemoData.ClayShopId, Name = "Demo ceramic mug", Description = "Hand-thrown stoneware mug, 350 ml.", Price = 18m, StockQuantity = 12, IsActive = true });
        });

        modelBuilder.Entity<MarketplaceUser>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(320).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(1000).IsRequired();
            entity.Property(user => user.Role).HasMaxLength(50).IsRequired();
            entity.HasIndex(user => user.Email).IsUnique();
            entity.HasData(
                new { Id = DemoData.RoasteryUserId, Email = "demo-roastery@marketlane.local", PasswordHash = DemoData.DisabledPasswordHash, Role = Roles.Seller },
                new { Id = DemoData.ClayUserId, Email = "demo-clay@marketlane.local", PasswordHash = DemoData.DisabledPasswordHash, Role = Roles.Seller });
        });

        modelBuilder.Entity<Seller>(entity =>
        {
            entity.HasKey(seller => seller.Id);
            entity.Property(seller => seller.ShopName).HasMaxLength(Seller.ShopNameMaxLength).IsRequired();
            entity.Property(seller => seller.Description).HasMaxLength(Seller.DescriptionMaxLength).IsRequired();
            entity.Property(seller => seller.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(seller => seller.RejectionReason).HasMaxLength(Seller.RejectionReasonMaxLength);
            entity.HasIndex(seller => seller.UserId).IsUnique();      // one shop per user
            entity.HasIndex(seller => seller.ShopName).IsUnique();    // shop names are unique
            entity.HasIndex(seller => seller.Status);                 // admin filters by status
            entity.HasOne<MarketplaceUser>().WithOne().HasForeignKey<Seller>(seller => seller.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasData(
                new { Id = DemoData.RoasteryShopId, UserId = DemoData.RoasteryUserId, ShopName = "Northside Roastery", Description = "Small-batch coffee roasted every week.", Status = SellerStatus.Approved, AppliedAt = DemoData.SeededAt, ReviewedAt = (DateTimeOffset?)DemoData.SeededAt },
                new { Id = DemoData.ClayShopId, UserId = DemoData.ClayUserId, ShopName = "Clay & Kiln Studio", Description = "Hand-thrown ceramics for everyday use.", Status = SellerStatus.Approved, AppliedAt = DemoData.SeededAt, ReviewedAt = (DateTimeOffset?)DemoData.SeededAt });
        });
    }
}

/// <summary>
/// Fixed ids for demo shops so the two demo products belong to real, approved sellers.
/// The demo accounts cannot sign in: their password hash is deliberately invalid.
/// </summary>
internal static class DemoData
{
    public static readonly Guid RoasteryShopId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid ClayShopId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid RoasteryUserId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid ClayUserId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly DateTimeOffset SeededAt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    public const string DisabledPasswordHash = "AA==";
}
