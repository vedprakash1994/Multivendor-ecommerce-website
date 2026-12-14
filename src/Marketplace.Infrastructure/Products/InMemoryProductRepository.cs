using Marketplace.Application.Products;
using Marketplace.Application.Products.Catalog;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Domain.Products;

namespace Marketplace.Infrastructure.Products;

/// <summary>In-memory stand-in for tests and demos without SQL Server.</summary>
public sealed class InMemoryProductRepository : IProductRepository
{
    private static readonly Guid OtherCategory = Guid.Parse("c0000000-0000-0000-0000-000000000008");
    private readonly List<Product> _products =
    [
        Product.Create(Guid.Parse("11111111-1111-1111-1111-111111111111"), OtherCategory, "Demo coffee beans", "Medium roast, whole beans.", 14.50m, 25),
        Product.Create(Guid.Parse("22222222-2222-2222-2222-222222222222"), OtherCategory, "Demo ceramic mug", "Hand-thrown stoneware mug.", 18m, 12)
    ];

    public Task<PagedResult<ProductListItem>> SearchCatalogAsync(CatalogQuery query, CancellationToken cancellationToken)
    {
        var matches = _products.Where(product => product.IsActive
            && (query.Search is null || product.Name.Contains(query.Search, StringComparison.OrdinalIgnoreCase))).ToArray();
        var items = matches.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(product => new ProductListItem(product.Id, product.SellerId, "Demo shop", product.CategoryId, "Other",
                product.Name, product.Description, product.Price, product.StockQuantity)).ToArray();
        return Task.FromResult(new PagedResult<ProductListItem>(items, query.Page, query.PageSize, matches.Length));
    }

    public Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Product>>(_products.Where(product => product.SellerId == sellerId).ToArray());

    public Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult(_products.SingleOrDefault(product => product.Id == productId && product.SellerId == sellerId));

    public Task<IReadOnlyList<ProductForPurchase>> GetForPurchaseAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductForPurchase>>(_products.Where(product => productIds.Contains(product.Id))
            .Select(product => new ProductForPurchase(product, "Demo shop", true)).ToArray());

    public Task<IReadOnlyList<ProductListItem>> ListPublicAsync(IReadOnlyCollection<Guid>? productIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductListItem>>(_products
            .Where(product => product.IsActive && (productIds is null || productIds.Contains(product.Id)))
            .Select(product => new ProductListItem(product.Id, product.SellerId, "Demo shop", product.CategoryId, "Other",
                product.Name, product.Description, product.Price, product.StockQuantity)).ToArray());

    public void Add(Product product) => _products.Add(product);
}
