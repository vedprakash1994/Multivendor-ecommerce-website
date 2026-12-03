using Marketplace.Domain.Products;

namespace Marketplace.Application.Products;

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetActiveAsync(CancellationToken cancellationToken);
}
