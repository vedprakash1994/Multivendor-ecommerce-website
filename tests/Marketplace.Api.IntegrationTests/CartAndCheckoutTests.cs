using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;
using Marketplace.Contracts.Orders;

namespace Marketplace.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class CartAndCheckoutTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    private static Task<HttpResponseMessage> SetQuantity(HttpClient client, Guid productId, int quantity) =>
        client.PutAsJsonAsync($"/api/cart/items/{productId}", new { quantity });

    private static async Task<int> StockOf(HttpClient seller, Guid productId) =>
        (await seller.GetFromJsonAsync<SellerProduct>($"/api/seller/products/{productId}"))!.StockQuantity;

    [Fact]
    public async Task The_cart_uses_current_prices_and_rejects_bad_quantities()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var mug = await CreateProductAsync(seller, Unique("Cart mug"), price: 18m, stock: 3);
        var buyer = ClientWith((await RegisterAsync()).AccessToken);

        var added = await (await SetQuantity(buyer, mug.Id, 2)).Content.ReadFromJsonAsync<Cart>();
        var tooMany = await SetQuantity(buyer, mug.Id, 4);
        var zero = await SetQuantity(buyer, mug.Id, 0);
        var unknown = await SetQuantity(buyer, Guid.NewGuid(), 1);

        Assert.Equal(36m, added!.Total);
        Assert.True(added.CanCheckout);
        Assert.Equal(HttpStatusCode.Conflict, tooMany.StatusCode);      // only 3 in stock
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task A_seller_cannot_put_their_own_product_in_the_cart()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var mug = await CreateProductAsync(seller, Unique("Own mug"));

        Assert.Equal(HttpStatusCode.BadRequest, (await SetQuantity(seller, mug.Id, 1)).StatusCode);
    }

    [Fact]
    public async Task Checkout_splits_the_order_by_shop_reduces_stock_and_empties_the_cart()
    {
        var (clay, _, clayName) = await CreateApprovedSellerAsync();
        var (roastery, _, roasteryName) = await CreateApprovedSellerAsync();
        var mug = await CreateProductAsync(clay, Unique("Split mug"), price: 18m, stock: 5);
        var beans = await CreateProductAsync(roastery, Unique("Split beans"), price: 14.50m, stock: 10, categoryId: Coffee);
        var buyerAuth = await RegisterAsync();
        var buyer = ClientWith(buyerAuth.AccessToken);
        await SetQuantity(buyer, mug.Id, 2);
        await SetQuantity(buyer, beans.Id, 3);

        var response = await buyer.PostAsync("/api/orders", null);
        var order = await response.Content.ReadFromJsonAsync<OrderDto>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(79.50m, order!.Total);                    // 2*18 + 3*14.50
        Assert.Equal("Placed", order.Status);
        Assert.Equal(36m, order.Shops.Single(shop => shop.ShopName == clayName).Subtotal);
        Assert.Equal(43.50m, order.Shops.Single(shop => shop.ShopName == roasteryName).Subtotal);
        Assert.Equal(3, await StockOf(clay, mug.Id));
        Assert.Equal(7, await StockOf(roastery, beans.Id));
        Assert.Empty((await buyer.GetFromJsonAsync<Cart>("/api/cart"))!.Lines);
        Assert.Contains(Factory.Messages.Published, message => message is OrderPlaced placed && placed.OrderId == order.Id && placed.Sellers.Count == 2);
    }

    [Fact]
    public async Task An_empty_cart_cannot_be_checked_out()
    {
        var buyer = ClientWith((await RegisterAsync()).AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, (await buyer.PostAsync("/api/orders", null)).StatusCode);
    }

    [Fact]
    public async Task Price_changes_after_adding_to_the_cart_are_charged_at_checkout_price()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var mug = await CreateProductAsync(seller, Unique("Repriced mug"), price: 18m, stock: 5);
        var buyer = ClientWith((await RegisterAsync()).AccessToken);
        await SetQuantity(buyer, mug.Id, 1);
        await seller.PutAsJsonAsync($"/api/seller/products/{mug.Id}",
            new { categoryId = Ceramics, name = mug.Name, description = "", price = 21m, stockQuantity = 5 });

        var order = await (await buyer.PostAsync("/api/orders", null)).Content.ReadFromJsonAsync<OrderDto>();

        Assert.Equal(21m, order!.Total);
    }

    [Fact]
    public async Task Two_customers_racing_for_the_last_item_cannot_both_win()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var lastOne = await CreateProductAsync(seller, Unique("Last vase"), price: 50m, stock: 1);
        var alice = ClientWith((await RegisterAsync()).AccessToken);
        var bob = ClientWith((await RegisterAsync()).AccessToken);
        await SetQuantity(alice, lastOne.Id, 1);
        await SetQuantity(bob, lastOne.Id, 1);

        // Both press "Place order" at the same moment.
        var results = await Task.WhenAll(alice.PostAsync("/api/orders", null), bob.PostAsync("/api/orders", null));

        Assert.Single(results, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(0, await StockOf(seller, lastOne.Id));   // never -1: no overselling
    }

    [Fact]
    public async Task A_customer_cannot_see_someone_elses_order()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var mug = await CreateProductAsync(seller, Unique("Private mug"));
        var owner = ClientWith((await RegisterAsync()).AccessToken);
        await SetQuantity(owner, mug.Id, 1);
        var order = await (await owner.PostAsync("/api/orders", null)).Content.ReadFromJsonAsync<OrderDto>();
        var stranger = ClientWith((await RegisterAsync()).AccessToken);

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/orders/{order!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/orders/{order.Id}")).StatusCode);
        Assert.DoesNotContain(order.OrderNumber, await stranger.GetStringAsync("/api/orders"));
    }

    [Fact]
    public async Task Each_seller_sees_and_ships_only_their_own_part()
    {
        var (clay, _, clayName) = await CreateApprovedSellerAsync();
        var (roastery, _, _) = await CreateApprovedSellerAsync();
        var mug = await CreateProductAsync(clay, Unique("Ship mug"), price: 18m);
        var beans = await CreateProductAsync(roastery, Unique("Ship beans"), price: 14.50m, categoryId: Coffee);
        var buyer = ClientWith((await RegisterAsync()).AccessToken);
        await SetQuantity(buyer, mug.Id, 1);
        await SetQuantity(buyer, beans.Id, 1);
        var order = await (await buyer.PostAsync("/api/orders", null)).Content.ReadFromJsonAsync<OrderDto>();

        var clayIncoming = (await clay.GetFromJsonAsync<List<IncomingOrder>>("/api/seller/orders"))!.Single(item => item.OrderId == order!.Id);
        var roasteryIncoming = (await roastery.GetFromJsonAsync<List<IncomingOrder>>("/api/seller/orders"))!.Single(item => item.OrderId == order!.Id);

        // Each shop sees only its own lines.
        Assert.Equal(mug.Name, Assert.Single(clayIncoming.Lines).ProductName);
        Assert.Equal(beans.Name, Assert.Single(roasteryIncoming.Lines).ProductName);

        // A seller cannot ship another shop's part; shipping twice is a conflict.
        Assert.Equal(HttpStatusCode.NotFound, (await roastery.PostAsync($"/api/seller/orders/{clayIncoming.Id}/ship", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clay.PostAsync($"/api/seller/orders/{clayIncoming.Id}/ship", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await clay.PostAsync($"/api/seller/orders/{clayIncoming.Id}/ship", null)).StatusCode);

        var updated = await buyer.GetFromJsonAsync<OrderDto>($"/api/orders/{order!.Id}");
        Assert.Equal("Partially shipped", updated!.Status);
        Assert.Equal("Shipped", updated.Shops.Single(shop => shop.ShopName == clayName).Status);
    }

    [Fact]
    public async Task Cart_and_order_endpoints_need_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync("/api/cart")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.PostAsync("/api/orders", null)).StatusCode);
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/seller/orders")).StatusCode);
    }
}
