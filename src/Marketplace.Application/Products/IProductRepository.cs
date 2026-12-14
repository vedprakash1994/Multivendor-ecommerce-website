using Marketplace.Application.Products.ListProducts;
using Marketplace.Domain.Products;

namespace Marketplace.Application.Products;

public interface IProductRepository
{
    /// <summary>Public catalog: active products of approved shops, with the shop name.</summary>
    Task<IReadOnlyList<ProductListItem>> GetCatalogAsync(CancellationToken cancellationToken);

    /// <summary>All products of one shop, active or not (seller dashboard).</summary>
    Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken);

    /// <summary>
    /// The ownership check: returns the product only if it belongs to this seller.
    /// Another seller's product id gives null, exactly like an id that does not exist.
    /// </summary>
    Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken);

    void Add(Product product);
}
