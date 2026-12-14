using Marketplace.Application.Products.Catalog;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Domain.Products;

namespace Marketplace.Application.Products;

/// <summary>A product loaded for buying, with what checkout needs to know about its shop.</summary>
public sealed record ProductForPurchase(Product Product, string ShopName, bool ShopApproved);

public interface IProductRepository
{
    /// <summary>Public catalog: active products of approved shops, filtered, sorted and paged in SQL.</summary>
    Task<PagedResult<ProductListItem>> SearchCatalogAsync(CatalogQuery query, CancellationToken cancellationToken);

    /// <summary>All products of one shop, active or not (seller dashboard).</summary>
    Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken);

    /// <summary>
    /// The ownership check: returns the product only if it belongs to this seller.
    /// Another seller's product id gives null, exactly like an id that does not exist.
    /// </summary>
    Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken);

    /// <summary>Loads products (tracked, so stock can be changed) together with their shop's status.</summary>
    Task<IReadOnlyList<ProductForPurchase>> GetForPurchaseAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);

    /// <summary>
    /// Public products (active, approved shop) with live price and stock. With ids: only those products,
    /// so hidden ones simply do not come back. Without ids: the whole public catalog (used for indexing).
    /// </summary>
    Task<IReadOnlyList<ProductListItem>> ListPublicAsync(IReadOnlyCollection<Guid>? productIds, CancellationToken cancellationToken);

    void Add(Product product);
}
