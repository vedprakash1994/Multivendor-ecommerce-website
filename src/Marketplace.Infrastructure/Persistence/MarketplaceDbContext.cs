using Marketplace.Domain.Products;
using Marketplace.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence;

public sealed class MarketplaceDbContext(DbContextOptions<MarketplaceDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<MarketplaceUser> Users => Set<MarketplaceUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Name).HasMaxLength(200).IsRequired();
            entity.Property(product => product.Price).HasPrecision(18, 2);
            entity.HasIndex(product => new { product.IsActive, product.Name });
            entity.HasIndex(product => product.SellerId);
            entity.HasData(
                new { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"), SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111"), Name = "Demo coffee beans", Price = 14.50m, StockQuantity = 25, IsActive = true },
                new { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"), SellerId = Guid.Parse("22222222-2222-2222-2222-222222222222"), Name = "Demo ceramic mug", Price = 18m, StockQuantity = 12, IsActive = true });
        });

        modelBuilder.Entity<MarketplaceUser>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(320).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(1000).IsRequired();
            entity.Property(user => user.Role).HasMaxLength(50).IsRequired();
            entity.HasIndex(user => user.Email).IsUnique();
        });
    }
}
