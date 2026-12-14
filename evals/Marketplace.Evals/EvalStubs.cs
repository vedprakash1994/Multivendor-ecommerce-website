using Marketplace.Application.Categories;
using Marketplace.Application.Products;
using Marketplace.Application.Products.Catalog;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Application.Sellers;
using Marketplace.Domain.Products;
using Marketplace.Domain.Sellers;

namespace Marketplace.Evals;

// Evals test the AI layer only, so the database is replaced by fixed in-memory data.
// The category ids and names match the real seed data in MarketplaceDbContext.

public sealed class EvalCategories : ICategoryRepository
{
    public static readonly IReadOnlyList<CategoryView> All =
    [
        new(Guid.Parse("c0000000-0000-0000-0000-000000000001"), "Coffee & Tea", "coffee-and-tea", 1),
        new(Guid.Parse("c0000000-0000-0000-0000-000000000002"), "Ceramics", "ceramics", 1),
        new(Guid.Parse("c0000000-0000-0000-0000-000000000003"), "Home & Living", "home-and-living", 1),
        new(Guid.Parse("c0000000-0000-0000-0000-000000000004"), "Jewellery", "jewellery", 1),
        new(Guid.Parse("c0000000-0000-0000-0000-000000000005"), "Clothing", "clothing", 1),
        new(Guid.Parse("c0000000-0000-0000-0000-000000000006"), "Art & Prints", "art-and-prints", 1),
        new(Guid.Parse("c0000000-0000-0000-0000-000000000007"), "Food & Pantry", "food-and-pantry", 1),
        new(Guid.Parse("c0000000-0000-0000-0000-000000000008"), "Other", "other", 1)
    ];

    public static Guid IdOf(string slug) => All.Single(category => category.Slug == slug).Id;
    public static string? SlugOf(Guid? id) => All.FirstOrDefault(category => category.Id == id)?.Slug;

    public Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken) => Task.FromResult(All.Any(category => category.Id == categoryId));
    public Task<IReadOnlyList<CategoryView>> ListWithCountsAsync(CancellationToken cancellationToken) => Task.FromResult(All);
}

/// <summary>Always "finds" one product, so the assistant never relaxes the filters during an eval.</summary>
public sealed class EvalProducts : IProductRepository
{
    public Task<PagedResult<ProductListItem>> SearchCatalogAsync(CatalogQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedResult<ProductListItem>([], query.Page, query.PageSize, 1));
    public Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Product>>([]);
    public Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken) => Task.FromResult<Product?>(null);
    public Task<IReadOnlyList<ProductForPurchase>> GetForPurchaseAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductForPurchase>>([]);
    public void Add(Product product) { }
}

/// <summary>Every user owns one approved shop called "Eval Studio".</summary>
public sealed class EvalSellers : ISellerRepository
{
    public Task<Seller?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var shop = Seller.Apply(userId, "Eval Studio", "");
        shop.Approve(Guid.NewGuid());
        return Task.FromResult<Seller?>(shop);
    }
    public Task<Seller?> FindByIdAsync(Guid sellerId, CancellationToken cancellationToken) => Task.FromResult<Seller?>(null);
    public Task<bool> ShopNameTakenAsync(string shopName, Guid? exceptSellerId, CancellationToken cancellationToken) => Task.FromResult(false);
    public Task<IReadOnlyList<SellerApplicationView>> ListAsync(SellerStatus? status, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SellerApplicationView>>([]);
    public void Add(Seller seller) { }
}
