using Marketplace.Application.Authentication;
using Marketplace.Application.Categories;
using Marketplace.Application.Persistence;
using Marketplace.Application.Products;
using Marketplace.Application.Products.Catalog;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Application.Sellers;
using Marketplace.Domain.Products;
using Marketplace.Domain.Sellers;
using Marketplace.Domain.Users;

namespace Marketplace.UnitTests.Fakes;

// Hand-written fakes: simple in-memory versions of the repository interfaces.
// They make tests read like the real flow, with no mocking library to learn.
// (Moq or NSubstitute would also work; fakes are often clearer for repositories.)

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }
    public Task SaveChangesAsync(CancellationToken cancellationToken) { SaveCount++; return Task.CompletedTask; }
}

public sealed class FakeUserRepository : IUserRepository
{
    public List<MarketplaceUser> Users { get; } = [];

    public MarketplaceUser AddUser(string email, string role = Roles.Customer)
    {
        var user = MarketplaceUser.Create(email);
        if (role != Roles.Customer) user.ChangeRole(role);
        Users.Add(user);
        return user;
    }

    public Task<MarketplaceUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Users.SingleOrDefault(user => user.Id == userId));
    public Task<MarketplaceUser?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(Users.SingleOrDefault(user => string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)));
    public Task<bool> AddAsync(MarketplaceUser user, CancellationToken cancellationToken) { Users.Add(user); return Task.FromResult(true); }
    public Task<IReadOnlyList<MarketplaceUser>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<MarketplaceUser>>(Users.ToArray());
}

public sealed class FakeSellerRepository : ISellerRepository
{
    public List<Seller> Sellers { get; } = [];

    public Seller AddApproved(Guid userId, string shopName)
    {
        var seller = Seller.Apply(userId, shopName, "");
        seller.Approve(Guid.NewGuid());
        Sellers.Add(seller);
        return seller;
    }

    public Task<Seller?> FindByIdAsync(Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult(Sellers.SingleOrDefault(seller => seller.Id == sellerId));
    public Task<Seller?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Sellers.SingleOrDefault(seller => seller.UserId == userId));
    public Task<bool> ShopNameTakenAsync(string shopName, Guid? exceptSellerId, CancellationToken cancellationToken) =>
        Task.FromResult(Sellers.Any(seller => string.Equals(seller.ShopName, shopName, StringComparison.OrdinalIgnoreCase) && seller.Id != exceptSellerId));
    public Task<IReadOnlyList<SellerApplicationView>> ListAsync(SellerStatus? status, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SellerApplicationView>>([]);
    public void Add(Seller seller) => Sellers.Add(seller);
}

public sealed class FakeProductRepository : IProductRepository
{
    public List<Product> Products { get; } = [];
    public CatalogQuery? LastQuery { get; private set; }

    public Task<PagedResult<ProductListItem>> SearchCatalogAsync(CatalogQuery query, CancellationToken cancellationToken)
    {
        LastQuery = query;
        return Task.FromResult(new PagedResult<ProductListItem>([], query.Page, query.PageSize, 0));
    }
    public Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Product>>(Products.Where(product => product.SellerId == sellerId).ToArray());
    public Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult(Products.SingleOrDefault(product => product.Id == productId && product.SellerId == sellerId));
    public void Add(Product product) => Products.Add(product);
}

public sealed class FakeCategoryRepository : ICategoryRepository
{
    public static readonly Guid Ceramics = Guid.NewGuid();
    public Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken) => Task.FromResult(categoryId == Ceramics);
    public Task<IReadOnlyList<CategoryView>> ListWithCountsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CategoryView>>([new CategoryView(Ceramics, "Ceramics", "ceramics", 0)]);
}
