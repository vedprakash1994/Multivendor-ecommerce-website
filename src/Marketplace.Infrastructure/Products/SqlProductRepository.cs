using Marketplace.Application.Products;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Domain.Products;
using Marketplace.Domain.Sellers;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Products;

public sealed class SqlProductRepository(MarketplaceDbContext dbContext) : IProductRepository
{
    public async Task<IReadOnlyList<ProductListItem>> GetCatalogAsync(CancellationToken cancellationToken) =>
        await (
            from product in dbContext.Products.AsNoTracking()
            join seller in dbContext.Sellers.AsNoTracking() on product.SellerId equals seller.Id
            where product.IsActive && seller.Status == SellerStatus.Approved
            orderby product.Name
            select new ProductListItem(product.Id, product.SellerId, seller.ShopName, product.Name,
                product.Description, product.Price, product.StockQuantity))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken) =>
        await dbContext.Products.AsNoTracking()
            .Where(product => product.SellerId == sellerId)
            .OrderBy(product => product.Name)
            .ToListAsync(cancellationToken);

    // Both conditions in ONE query: id AND owner. This is what prevents IDOR.
    public Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken) =>
        dbContext.Products.SingleOrDefaultAsync(product => product.Id == productId && product.SellerId == sellerId, cancellationToken);

    public void Add(Product product) => dbContext.Products.Add(product);
}
