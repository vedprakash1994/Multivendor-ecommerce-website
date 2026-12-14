using Marketplace.Application.Carts;
using Marketplace.Domain.Carts;
using Marketplace.Domain.Sellers;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Carts;

public sealed class SqlCartRepository(MarketplaceDbContext dbContext) : ICartRepository
{
    public async Task<IReadOnlyList<CartItem>> GetItemsAsync(Guid userId, CancellationToken cancellationToken) =>
        await dbContext.CartItems.Where(item => item.UserId == userId).ToListAsync(cancellationToken);

    public Task<CartItem?> FindAsync(Guid userId, Guid productId, CancellationToken cancellationToken) =>
        dbContext.CartItems.SingleOrDefaultAsync(item => item.UserId == userId && item.ProductId == productId, cancellationToken);

    public async Task<IReadOnlyList<CartLineView>> GetLinesAsync(Guid userId, CancellationToken cancellationToken) =>
        await (
            from item in dbContext.CartItems.AsNoTracking()
            join product in dbContext.Products.AsNoTracking() on item.ProductId equals product.Id
            join seller in dbContext.Sellers.AsNoTracking() on product.SellerId equals seller.Id
            where item.UserId == userId
            orderby seller.ShopName, item.AddedAt
            select new CartLineView(product.Id, product.Name, seller.Id, seller.ShopName, product.Price, item.Quantity,
                product.StockQuantity, product.IsActive && seller.Status == SellerStatus.Approved))
            .ToListAsync(cancellationToken);

    public void Add(CartItem item) => dbContext.CartItems.Add(item);
    public void Remove(CartItem item) => dbContext.CartItems.Remove(item);
}
