using Marketplace.Application.Authentication;
using Marketplace.Application.Carts;
using Marketplace.Application.Messaging;
using Marketplace.Application.Orders;
using Marketplace.Application.Categories;
using Marketplace.Application.Persistence;
using Marketplace.Application.Products;
using Marketplace.Application.Products.Catalog;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Application.Sellers;
using Marketplace.Domain.Carts;
using Marketplace.Domain.Orders;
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
    /// <summary>Set to simulate another request saving the same rows first.</summary>
    public bool SimulateConcurrencyConflict { get; set; }
    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        if (SimulateConcurrencyConflict) throw new ConcurrencyConflictException("Simulated conflict.");
        SaveCount++;
        return Task.CompletedTask;
    }
}

public sealed class FakeMessagePublisher : IMessagePublisher
{
    public List<object> Published { get; } = [];
    public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken) where TMessage : class
    {
        Published.Add(message);
        return Task.CompletedTask;
    }
}

public sealed class FakeCartRepository : ICartRepository
{
    public List<CartItem> Items { get; } = [];
    public Task<IReadOnlyList<CartItem>> GetItemsAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CartItem>>(Items.Where(item => item.UserId == userId).ToArray());
    public Task<CartItem?> FindAsync(Guid userId, Guid productId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.SingleOrDefault(item => item.UserId == userId && item.ProductId == productId));
    public Task<IReadOnlyList<CartLineView>> GetLinesAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CartLineView>>([]);
    public void Add(CartItem item) => Items.Add(item);
    public void Remove(CartItem item) => Items.Remove(item);
}

public sealed class FakeOrderRepository : IOrderRepository
{
    public List<Order> Orders { get; } = [];
    public void Add(Order order) => Orders.Add(order);
    public Task<OrderView?> GetForCustomerAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken)
    {
        var order = Orders.SingleOrDefault(item => item.Id == orderId && item.CustomerId == customerId);
        return Task.FromResult(order is null ? null : new OrderView(order.Id, order.OrderNumber, order.CreatedAt, order.Total, "Placed",
            order.SellerOrders.Select(part => new SellerOrderView(part.Id, part.SellerId, "Shop", part.Status.ToString(), part.Subtotal, null, [])).ToArray()));
    }
    public Task<IReadOnlyList<OrderSummary>> ListForCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OrderSummary>>([]);
    /// <summary>What a seller sees on "Orders to ship" (used by the seller agent tests).</summary>
    public List<IncomingOrderView> SellerViews { get; } = [];
    public Task<IReadOnlyList<IncomingOrderView>> ListForSellerAsync(Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<IncomingOrderView>>(SellerViews.ToArray());
    public Task<SellerOrder?> FindSellerOrderAsync(Guid sellerOrderId, Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult(Orders.SelectMany(order => order.SellerOrders).SingleOrDefault(part => part.Id == sellerOrderId && part.SellerId == sellerId));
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

    public List<CatalogQuery> Queries { get; } = [];
    /// <summary>How many results the fake catalog "finds" for a query (default: none).</summary>
    public Func<CatalogQuery, int> TotalFor { get; set; } = _ => 0;

    public Task<PagedResult<ProductListItem>> SearchCatalogAsync(CatalogQuery query, CancellationToken cancellationToken)
    {
        LastQuery = query;
        Queries.Add(query);
        return Task.FromResult(new PagedResult<ProductListItem>([], query.Page, query.PageSize, TotalFor(query)));
    }
    public Task<IReadOnlyList<Product>> ListBySellerAsync(Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Product>>(Products.Where(product => product.SellerId == sellerId).ToArray());
    public Task<Product?> FindForSellerAsync(Guid productId, Guid sellerId, CancellationToken cancellationToken) =>
        Task.FromResult(Products.SingleOrDefault(product => product.Id == productId && product.SellerId == sellerId));
    public void Add(Product product) => Products.Add(product);

    /// <summary>What the public catalog shows (for the RAG assistant and indexer).</summary>
    public List<ProductListItem> PublicItems { get; } = [];
    public Task<IReadOnlyList<ProductListItem>> ListPublicAsync(IReadOnlyCollection<Guid>? productIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductListItem>>(PublicItems.Where(item => productIds is null || productIds.Contains(item.Id)).ToArray());

    /// <summary>Shops listed here are treated as not approved.</summary>
    public HashSet<Guid> UnapprovedShops { get; } = [];
    public Task<IReadOnlyList<ProductForPurchase>> GetForPurchaseAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductForPurchase>>(Products.Where(product => productIds.Contains(product.Id))
            .Select(product => new ProductForPurchase(product, "Shop", !UnapprovedShops.Contains(product.SellerId))).ToArray());
}

public sealed class FakeCategoryRepository : ICategoryRepository
{
    public static readonly Guid Ceramics = Guid.NewGuid();
    public static readonly Guid Other = Guid.NewGuid();
    public Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken) => Task.FromResult(categoryId == Ceramics);
    public Task<IReadOnlyList<CategoryView>> ListWithCountsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CategoryView>>([new CategoryView(Ceramics, "Ceramics", "ceramics", 0), new CategoryView(Other, "Other", "other", 0)]);
}
