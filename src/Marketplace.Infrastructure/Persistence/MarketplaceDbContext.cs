using Marketplace.Application.Persistence;
using Marketplace.Domain.Carts;
using Marketplace.Domain.Categories;
using Marketplace.Domain.Orders;
using Marketplace.Domain.Products;
using Marketplace.Domain.Sellers;
using Marketplace.Domain.Users;
using Marketplace.Infrastructure.Knowledge;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence;

public sealed class MarketplaceDbContext(DbContextOptions<MarketplaceDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<MarketplaceUser> Users => Set<MarketplaceUser>();
    public DbSet<Seller> Sellers => Set<Seller>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<SellerOrder> SellerOrders => Set<SellerOrder>();
    public DbSet<KnowledgeChunkRecord> KnowledgeChunks => Set<KnowledgeChunkRecord>();

    async Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // A RowVersion changed (or a row disappeared) since we read it: someone else saved first.
            throw new ConcurrencyConflictException("The data was changed by another request.", exception);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Name).HasMaxLength(Product.NameMaxLength).IsRequired();
            entity.Property(product => product.Description).HasMaxLength(Product.DescriptionMaxLength).IsRequired();
            entity.Property(product => product.Price).HasPrecision(18, 2);
            entity.Property(product => product.RowVersion).IsRowVersion();
            // Existing rows get "Other"; new products always set their category.
            entity.Property(product => product.CategoryId).HasDefaultValue(DemoData.OtherCategoryId);
            entity.Property(product => product.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            entity.HasIndex(product => new { product.IsActive, product.Name });
            entity.HasIndex(product => new { product.IsActive, product.CategoryId });   // category filter
            entity.HasIndex(product => new { product.IsActive, product.Price });        // price filter and sort
            entity.HasIndex(product => product.SellerId);
            entity.HasOne<Seller>().WithMany().HasForeignKey(product => product.SellerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Category>().WithMany().HasForeignKey(product => product.CategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasData(
                new { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"), SellerId = DemoData.RoasteryShopId, CategoryId = DemoData.CoffeeCategoryId, CreatedAt = DemoData.SeededAt, Name = "Demo coffee beans", Description = "Medium roast, whole beans, 250 g.", Price = 14.50m, StockQuantity = 25, IsActive = true },
                new { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"), SellerId = DemoData.ClayShopId, CategoryId = DemoData.CeramicsCategoryId, CreatedAt = DemoData.SeededAt, Name = "Demo ceramic mug", Description = "Hand-thrown stoneware mug, 350 ml.", Price = 18m, StockQuantity = 12, IsActive = true });
        });

        // RAG knowledge index: text chunks with their embedding vectors (FDE step 4).
        modelBuilder.Entity<KnowledgeChunkRecord>(entity =>
        {
            entity.HasKey(row => row.Key);
            entity.Property(row => row.Key).HasMaxLength(KnowledgeChunkRecord.KeyMaxLength);
            entity.Property(row => row.SourceType).HasMaxLength(KnowledgeChunkRecord.SourceTypeMaxLength).IsRequired();
            entity.Property(row => row.SourceId).HasMaxLength(KnowledgeChunkRecord.SourceIdMaxLength).IsRequired();
            entity.Property(row => row.Title).HasMaxLength(KnowledgeChunkRecord.TitleMaxLength).IsRequired();
            entity.Property(row => row.Content).IsRequired();
            entity.Property(row => row.ContentHash).HasMaxLength(64).IsFixedLength().IsRequired();
            entity.Property(row => row.Model).HasMaxLength(KnowledgeChunkRecord.ModelMaxLength).IsRequired();
            entity.Property(row => row.Vector).IsRequired();
            entity.HasIndex(row => new { row.Model, row.UpdatedAt });
        });

        modelBuilder.Entity<CartItem>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.UserId, item.ProductId }).IsUnique();   // one line per product
            entity.HasOne<MarketplaceUser>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Product>().WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(order => order.Id);
            entity.Property(order => order.OrderNumber).HasMaxLength(32).IsRequired();
            entity.HasIndex(order => order.OrderNumber).IsUnique();
            entity.Property(order => order.Total).HasPrecision(18, 2);
            entity.HasIndex(order => new { order.CustomerId, order.CreatedAt });
            entity.HasOne<MarketplaceUser>().WithMany().HasForeignKey(order => order.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(order => order.SellerOrders).WithOne().HasForeignKey(sellerOrder => sellerOrder.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(order => order.SellerOrders).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SellerOrder>(entity =>
        {
            entity.HasKey(sellerOrder => sellerOrder.Id);
            entity.Property(sellerOrder => sellerOrder.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(sellerOrder => sellerOrder.Subtotal).HasPrecision(18, 2);
            entity.HasIndex(sellerOrder => new { sellerOrder.SellerId, sellerOrder.Status });   // seller's incoming orders
            entity.HasOne<Seller>().WithMany().HasForeignKey(sellerOrder => sellerOrder.SellerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(sellerOrder => sellerOrder.Lines).WithOne().HasForeignKey(line => line.SellerOrderId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(sellerOrder => sellerOrder.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<OrderLine>(entity =>
        {
            entity.HasKey(line => line.Id);
            entity.Property(line => line.ProductName).HasMaxLength(Product.NameMaxLength).IsRequired();
            entity.Property(line => line.UnitPrice).HasPrecision(18, 2);
            entity.Property(line => line.LineTotal).HasPrecision(18, 2);
            entity.HasOne<Product>().WithMany().HasForeignKey(line => line.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Name).HasMaxLength(Category.NameMaxLength).IsRequired();
            entity.Property(category => category.Slug).HasMaxLength(Category.SlugMaxLength).IsRequired();
            entity.HasIndex(category => category.Slug).IsUnique();
            entity.HasIndex(category => category.Name).IsUnique();
            entity.HasData(
                new { Id = DemoData.CoffeeCategoryId, Name = "Coffee & Tea", Slug = "coffee-and-tea", SortOrder = 1 },
                new { Id = DemoData.CeramicsCategoryId, Name = "Ceramics", Slug = "ceramics", SortOrder = 2 },
                new { Id = Guid.Parse("c0000000-0000-0000-0000-000000000003"), Name = "Home & Living", Slug = "home-and-living", SortOrder = 3 },
                new { Id = Guid.Parse("c0000000-0000-0000-0000-000000000004"), Name = "Jewellery", Slug = "jewellery", SortOrder = 4 },
                new { Id = Guid.Parse("c0000000-0000-0000-0000-000000000005"), Name = "Clothing", Slug = "clothing", SortOrder = 5 },
                new { Id = Guid.Parse("c0000000-0000-0000-0000-000000000006"), Name = "Art & Prints", Slug = "art-and-prints", SortOrder = 6 },
                new { Id = Guid.Parse("c0000000-0000-0000-0000-000000000007"), Name = "Food & Pantry", Slug = "food-and-pantry", SortOrder = 7 },
                new { Id = DemoData.OtherCategoryId, Name = "Other", Slug = "other", SortOrder = 99 });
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
    public static readonly Guid CoffeeCategoryId = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    public static readonly Guid CeramicsCategoryId = Guid.Parse("c0000000-0000-0000-0000-000000000002");
    public static readonly Guid OtherCategoryId = Guid.Parse("c0000000-0000-0000-0000-000000000008");
}
