using Marketplace.Application.Products;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Domain.Products;

namespace Marketplace.Infrastructure.Products;

/// <summary>In-memory stand-in for tests and demos without SQL Server.</summary>
public sealed class InMemoryProductRepository : IProductRepository
{
    private readonly List<Product> _products =
    [
        Product.Create(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Demo coffee beans", "Medium roast, whole beans.", 14.50m, 25),
        Product.Create(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Demo ceramic mug", "Hand-thrown stoneware mug.", 18m, 12)
    ];

    public Task<IReadOnlyList<ProductListItem>> GetCatalogAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductListItem>>(_products.Where(product => product.IsActive)
            .Select(product => new ProductListItem(product.Id, product.SellerId, "Demo shop", product.Name,
                product.Description, product.Price, product.StockQuantity)).ToArray());

    public Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Product>>(_products.Where(product => product.SellerId == sellerId).ToArray());

    public Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult(_products.SingleOrDefault(product => product.Id == productId && product.SellerId == sellerId));

    public void Add(Product product) => _products.Add(product);
}
