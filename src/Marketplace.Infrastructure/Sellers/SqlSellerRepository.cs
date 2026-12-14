using Marketplace.Application.Sellers;
using Marketplace.Domain.Sellers;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Sellers;

public sealed class SqlSellerRepository(MarketplaceDbContext dbContext) : ISellerRepository
{
    public Task<Seller?> FindByIdAsync(Guid sellerId, CancellationToken cancellationToken) =>
        dbContext.Sellers.SingleOrDefaultAsync(seller => seller.Id == sellerId, cancellationToken);

    public Task<Seller?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        dbContext.Sellers.SingleOrDefaultAsync(seller => seller.UserId == userId, cancellationToken);

    // SQL Server's default collation is case-insensitive, so "Clay Studio" and "clay studio" collide.
    public Task<bool> ShopNameTakenAsync(string shopName, Guid? exceptSellerId, CancellationToken cancellationToken) =>
        dbContext.Sellers.AnyAsync(seller => seller.ShopName == shopName && seller.Id != exceptSellerId, cancellationToken);

    public async Task<IReadOnlyList<SellerApplicationView>> ListAsync(SellerStatus? status, CancellationToken cancellationToken)
    {
        var query =
            from seller in dbContext.Sellers.AsNoTracking()
            join user in dbContext.Users.AsNoTracking() on seller.UserId equals user.Id
            select new { seller, user.Email };
        if (status is not null)
            query = query.Where(row => row.seller.Status == status);

        var rows = await query.OrderBy(row => row.seller.AppliedAt).ToListAsync(cancellationToken);
        return rows.Select(row => new SellerApplicationView(
            row.seller.Id, row.seller.UserId, row.Email, row.seller.ShopName, row.seller.Description,
            row.seller.Status.ToString(), row.seller.RejectionReason, row.seller.AppliedAt, row.seller.ReviewedAt)).ToArray();
    }

    public void Add(Seller seller) => dbContext.Sellers.Add(seller);
}
