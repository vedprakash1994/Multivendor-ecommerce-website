using Marketplace.Application.Products;
using Marketplace.Domain.Products;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Products;

public sealed class SqlProductRepository(MarketplaceDbContext dbContext) : IProductRepository
{
    public async Task<IReadOnlyList<Product>> GetActiveAsync(CancellationToken cancellationToken) =>
        await dbContext.Products.AsNoTracking().Where(product => product.IsActive)
            .OrderBy(product => product.Name).ToListAsync(cancellationToken);
}
