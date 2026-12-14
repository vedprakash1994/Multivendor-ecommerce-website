using Marketplace.Application.Products;
using Marketplace.Application.Products.Catalog;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Domain.Products;
using Marketplace.Domain.Sellers;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Products;

public sealed class SqlProductRepository(MarketplaceDbContext dbContext) : IProductRepository
{
    /// <summary>
    /// Builds ONE SQL query step by step: each filter is only added when it is used.
    /// EF Core turns Contains into LIKE with parameters (no SQL injection) and
    /// Skip/Take into OFFSET ... FETCH NEXT. A second query counts the total for paging.
    /// </summary>
    public async Task<PagedResult<ProductListItem>> SearchCatalogAsync(CatalogQuery query, CancellationToken cancellationToken)
    {
        var rows =
            from product in dbContext.Products.AsNoTracking()
            join seller in dbContext.Sellers.AsNoTracking() on product.SellerId equals seller.Id
            join category in dbContext.Categories.AsNoTracking() on product.CategoryId equals category.Id
            where product.IsActive && seller.Status == SellerStatus.Approved
            select new { product, seller.ShopName, CategoryName = category.Name };

        if (query.Search is { } search)
            rows = rows.Where(row => row.product.Name.Contains(search)
                || row.product.Description.Contains(search)
                || row.ShopName.Contains(search));
        if (query.CategoryId is { } categoryId) rows = rows.Where(row => row.product.CategoryId == categoryId);
        if (query.SellerId is { } sellerId) rows = rows.Where(row => row.product.SellerId == sellerId);
        if (query.MinPrice is { } minPrice) rows = rows.Where(row => row.product.Price >= minPrice);
        if (query.MaxPrice is { } maxPrice) rows = rows.Where(row => row.product.Price <= maxPrice);
        if (query.InStockOnly) rows = rows.Where(row => row.product.StockQuantity > 0);

        var totalCount = await rows.CountAsync(cancellationToken);

        // Always end with a unique column (Id) so paging is stable when values tie.
        var ordered = query.Sort switch
        {
            CatalogSort.PriceAsc => rows.OrderBy(row => row.product.Price).ThenBy(row => row.product.Name).ThenBy(row => row.product.Id),
            CatalogSort.PriceDesc => rows.OrderByDescending(row => row.product.Price).ThenBy(row => row.product.Name).ThenBy(row => row.product.Id),
            CatalogSort.Newest => rows.OrderByDescending(row => row.product.CreatedAt).ThenBy(row => row.product.Id),
            _ => rows.OrderBy(row => row.product.Name).ThenBy(row => row.product.Id)
        };

        var items = await ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(row => new ProductListItem(row.product.Id, row.product.SellerId, row.ShopName, row.product.CategoryId,
                row.CategoryName, row.product.Name, row.product.Description, row.product.Price, row.product.StockQuantity))
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductListItem>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken) =>
        await dbContext.Products.AsNoTracking()
            .Where(product => product.SellerId == sellerId)
            .OrderBy(product => product.Name)
            .ToListAsync(cancellationToken);

    // Both conditions in ONE query: id AND owner. This is what prevents IDOR.
    public Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken) =>
        dbContext.Products.SingleOrDefaultAsync(product => product.Id == productId && product.SellerId == sellerId, cancellationToken);

    public async Task<IReadOnlyList<ProductForPurchase>> GetForPurchaseAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        // Products MUST be tracked here: checkout changes their stock and EF checks their RowVersion on save.
        // Do not add AsNoTracking() anywhere in this query: in EF Core it switches off tracking for the
        // WHOLE query, not just one table. That mistake once let two customers buy the same last item
        // (caught by CartAndCheckoutTests.Two_customers_racing_for_the_last_item_cannot_both_win).
        var rows = await (
            from product in dbContext.Products
            join seller in dbContext.Sellers on product.SellerId equals seller.Id
            where productIds.Contains(product.Id)
            select new { product, seller.ShopName, seller.Status })
            .ToListAsync(cancellationToken);
        return rows.Select(row => new ProductForPurchase(row.product, row.ShopName, row.Status == SellerStatus.Approved)).ToArray();
    }

    public async Task<IReadOnlyList<ProductListItem>> ListPublicAsync(IReadOnlyCollection<Guid>? productIds, CancellationToken cancellationToken)
    {
        var rows =
            from product in dbContext.Products.AsNoTracking()
            join seller in dbContext.Sellers.AsNoTracking() on product.SellerId equals seller.Id
            join category in dbContext.Categories.AsNoTracking() on product.CategoryId equals category.Id
            where product.IsActive && seller.Status == SellerStatus.Approved
            select new { product, seller.ShopName, CategoryName = category.Name };
        if (productIds is not null) rows = rows.Where(row => productIds.Contains(row.product.Id));
        return await rows
            .OrderBy(row => row.product.Name).ThenBy(row => row.product.Id)
            .Select(row => new ProductListItem(row.product.Id, row.product.SellerId, row.ShopName, row.product.CategoryId,
                row.CategoryName, row.product.Name, row.product.Description, row.product.Price, row.product.StockQuantity))
            .ToListAsync(cancellationToken);
    }

    public void Add(Product product) => dbContext.Products.Add(product);
}
