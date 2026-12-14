using Marketplace.Application.Common;
using Marketplace.Application.Orders;
using Marketplace.Contracts.Orders;
using Marketplace.Domain.Carts;
using Marketplace.Domain.Products;
using Marketplace.UnitTests.Fakes;

namespace Marketplace.UnitTests.Application;

public sealed class CheckoutServiceTests
{
    private readonly FakeCartRepository _carts = new();
    private readonly FakeProductRepository _products = new();
    private readonly FakeSellerRepository _sellers = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeMessagePublisher _publisher = new();
    private readonly CheckoutService _service;
    private static readonly Guid Buyer = Guid.NewGuid();
    private static readonly CancellationToken None = CancellationToken.None;

    public CheckoutServiceTests() =>
        _service = new CheckoutService(_carts, _products, _sellers, _orders, _unitOfWork, _publisher);

    private Product AddProduct(Guid shopId, decimal price, int stock, string name = "Mug")
    {
        var product = Product.Create(shopId, FakeCategoryRepository.Ceramics, name, "", price, stock);
        _products.Add(product);
        return product;
    }

    [Fact]
    public async Task An_empty_cart_cannot_be_checked_out()
    {
        var result = await _service.PlaceOrderAsync(Buyer, None);
        Assert.Equal(ServiceError.Invalid, result.Error);
    }

    [Fact]
    public async Task Checkout_reduces_stock_creates_the_order_empties_the_cart_and_publishes_once()
    {
        var shop = _sellers.AddApproved(Guid.NewGuid(), "Clay Studio");
        var mug = AddProduct(shop.Id, 18m, stock: 5);
        _carts.Add(CartItem.Create(Buyer, mug.Id, 2));

        var result = await _service.PlaceOrderAsync(Buyer, None);

        Assert.True(result.Succeeded);
        Assert.Equal(3, mug.StockQuantity);
        Assert.Equal(36m, _orders.Orders.Single().Total);
        Assert.Empty(_carts.Items);
        Assert.Equal(1, _unitOfWork.SaveCount);   // everything in ONE transaction
        var placed = Assert.IsType<OrderPlaced>(Assert.Single(_publisher.Published));
        Assert.Equal(36m, placed.Total);
    }

    [Fact]
    public async Task The_price_comes_from_the_product_at_checkout_time()
    {
        var shop = _sellers.AddApproved(Guid.NewGuid(), "Clay Studio");
        var mug = AddProduct(shop.Id, 18m, stock: 5);
        _carts.Add(CartItem.Create(Buyer, mug.Id, 1));
        mug.ChangePrice(20m); // the seller changed the price after it was added to the cart

        await _service.PlaceOrderAsync(Buyer, None);

        Assert.Equal(20m, _orders.Orders.Single().Total);
    }

    [Fact]
    public async Task Not_enough_stock_is_a_conflict_and_changes_nothing()
    {
        var shop = _sellers.AddApproved(Guid.NewGuid(), "Clay Studio");
        var mug = AddProduct(shop.Id, 18m, stock: 1);
        _carts.Add(CartItem.Create(Buyer, mug.Id, 2));

        var result = await _service.PlaceOrderAsync(Buyer, None);

        Assert.Equal(ServiceError.Conflict, result.Error);
        Assert.Contains("Only 1", result.Message);
        Assert.Equal(1, mug.StockQuantity);
        Assert.Empty(_orders.Orders);
        Assert.Single(_carts.Items);
    }

    [Fact]
    public async Task A_seller_cannot_buy_from_their_own_shop()
    {
        var shop = _sellers.AddApproved(Buyer, "My Own Shop");
        var mug = AddProduct(shop.Id, 18m, stock: 5);
        _carts.Add(CartItem.Create(Buyer, mug.Id, 1));

        var result = await _service.PlaceOrderAsync(Buyer, None);

        Assert.Equal(ServiceError.Conflict, result.Error);
        Assert.Contains("own shop", result.Message);
    }

    [Fact]
    public async Task Hidden_products_cannot_be_bought()
    {
        var shop = _sellers.AddApproved(Guid.NewGuid(), "Clay Studio");
        var mug = AddProduct(shop.Id, 18m, stock: 5);
        _carts.Add(CartItem.Create(Buyer, mug.Id, 1));
        mug.Deactivate();

        Assert.Equal(ServiceError.Conflict, (await _service.PlaceOrderAsync(Buyer, None)).Error);
    }

    [Fact]
    public async Task A_concurrency_conflict_is_reported_and_nothing_is_published()
    {
        var shop = _sellers.AddApproved(Guid.NewGuid(), "Clay Studio");
        var mug = AddProduct(shop.Id, 18m, stock: 1);
        _carts.Add(CartItem.Create(Buyer, mug.Id, 1));
        _unitOfWork.SimulateConcurrencyConflict = true; // someone else bought it a moment earlier

        var result = await _service.PlaceOrderAsync(Buyer, None);

        Assert.Equal(ServiceError.Conflict, result.Error);
        Assert.Equal(CheckoutService.StockChangedMessage, result.Message);
        Assert.Empty(_publisher.Published);
    }

    [Fact]
    public async Task Items_from_two_shops_become_two_shop_orders()
    {
        var clay = _sellers.AddApproved(Guid.NewGuid(), "Clay Studio");
        var roastery = _sellers.AddApproved(Guid.NewGuid(), "Roastery");
        var mug = AddProduct(clay.Id, 18m, stock: 5, name: "Mug");
        var coffee = AddProduct(roastery.Id, 14.50m, stock: 5, name: "Coffee");
        _carts.Add(CartItem.Create(Buyer, mug.Id, 1));
        _carts.Add(CartItem.Create(Buyer, coffee.Id, 2));

        await _service.PlaceOrderAsync(Buyer, None);

        var order = _orders.Orders.Single();
        Assert.Equal(2, order.SellerOrders.Count);
        Assert.Equal(47m, order.Total);
    }
}
