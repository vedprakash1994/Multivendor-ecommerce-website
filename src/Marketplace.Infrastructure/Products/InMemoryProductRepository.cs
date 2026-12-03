using Marketplace.Application.Products;
using Marketplace.Domain.Products;

namespace Marketplace.Infrastructure.Products;

public sealed class InMemoryProductRepository : IProductRepository
{
    private readonly IReadOnlyList<Product> _products =
    [
        Product.Create(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Demo coffee beans", 14.50m, 25),
        Product.Create(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Demo ceramic mug", 18m, 12)
    ];

    public Task<IReadOnlyList<Product>> GetActiveAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Product>>(_products.Where(product => product.IsActive).ToArray());
}
