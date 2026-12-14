using Marketplace.Application.Categories;
using Marketplace.Domain.Sellers;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Categories;

public sealed class SqlCategoryRepository(MarketplaceDbContext dbContext) : ICategoryRepository
{
    public Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken) =>
        dbContext.Categories.AnyAsync(category => category.Id == categoryId, cancellationToken);

    // Translates to one SQL query with a correlated COUNT subquery per category.
    public async Task<IReadOnlyList<CategoryView>> ListWithCountsAsync(CancellationToken cancellationToken) =>
        await dbContext.Categories.AsNoTracking()
            .OrderBy(category => category.SortOrder)
            .Select(category => new CategoryView(
                category.Id,
                category.Name,
                category.Slug,
                dbContext.Products.Count(product =>
                    product.CategoryId == category.Id && product.IsActive &&
                    dbContext.Sellers.Any(seller => seller.Id == product.SellerId && seller.Status == SellerStatus.Approved))))
            .ToListAsync(cancellationToken);
}
