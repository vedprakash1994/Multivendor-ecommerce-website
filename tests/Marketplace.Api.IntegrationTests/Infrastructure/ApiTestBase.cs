using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Marketplace.Api.IntegrationTests.Infrastructure;

public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, Guid UserId, string Email, string Role);
public sealed record SellerApplication(Guid Id, Guid UserId, string Email, string ShopName, string Description, string Status, string? RejectionReason);
public sealed record SellerProduct(Guid Id, Guid CategoryId, string Name, string Description, decimal Price, int StockQuantity, bool IsActive);
public sealed record CatalogItem(Guid Id, Guid SellerId, string ShopName, Guid CategoryId, string CategoryName, string Name, string Description, decimal Price, int StockQuantity);
public sealed record CatalogPage(List<CatalogItem> Items, int Page, int PageSize, int TotalCount, int TotalPages);
public sealed record CategoryItem(Guid Id, string Name, string Slug, int ProductCount);
public sealed record CartLine(Guid ProductId, string ProductName, Guid SellerId, string ShopName, decimal UnitPrice, int Quantity, int StockQuantity, bool Available, decimal LineTotal, string? Problem);
public sealed record Cart(List<CartLine> Lines, int ItemCount, decimal Total, bool CanCheckout);
public sealed record OrderLineDto(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);
public sealed record ShopOrder(Guid Id, Guid SellerId, string ShopName, string Status, decimal Subtotal, DateTimeOffset? ShippedAt, List<OrderLineDto> Lines);
public sealed record OrderDto(Guid Id, string OrderNumber, DateTimeOffset CreatedAt, decimal Total, string Status, List<ShopOrder> Shops);
public sealed record IncomingOrder(Guid Id, Guid OrderId, string OrderNumber, string CustomerEmail, string Status, decimal Subtotal, List<OrderLineDto> Lines);

/// <summary>Helpers that read like the user's journey: register, sign in, open a shop.</summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(MarketplaceApiFactory factory)
{
    protected static readonly Guid Ceramics = Guid.Parse("c0000000-0000-0000-0000-000000000002");
    protected static readonly Guid Coffee = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    protected const string Password = "Correct-Horse-Battery-9";

    protected MarketplaceApiFactory Factory { get; } = factory;
    protected HttpClient Anonymous { get; } = factory.CreateClient();

    protected static string UniqueEmail(string prefix = "user") => $"{prefix}-{Guid.NewGuid():N}@test.local";
    protected static string Unique(string text) => $"{text} {Guid.NewGuid().ToString("N")[..8]}";

    protected HttpClient ClientWith(string token)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected async Task<AuthResponse> RegisterAsync(string? email = null)
    {
        var response = await Anonymous.PostAsJsonAsync("/api/auth/register", new { email = email ?? UniqueEmail(), password = Password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    protected async Task<AuthResponse> LoginAsync(string email, string password = Password)
    {
        var response = await Anonymous.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    protected Task<AuthResponse> LoginAsAdminAsync() => LoginAsync(MarketplaceApiFactory.AdminEmail, MarketplaceApiFactory.AdminPassword);

    /// <summary>Registers a customer, applies for a shop, has the admin approve it, and signs in again as Seller.</summary>
    protected async Task<(HttpClient Client, AuthResponse Auth, string ShopName)> CreateApprovedSellerAsync()
    {
        var email = UniqueEmail("seller");
        var customer = await RegisterAsync(email);
        var shopName = Unique("Test Shop");
        var apply = await ClientWith(customer.AccessToken).PostAsJsonAsync("/api/sellers/applications", new { shopName, description = "Test" });
        Assert.Equal(HttpStatusCode.Created, apply.StatusCode);
        var application = (await apply.Content.ReadFromJsonAsync<SellerApplication>())!;

        var admin = ClientWith((await LoginAsAdminAsync()).AccessToken);
        var approve = await admin.PostAsync($"/api/admin/seller-applications/{application.Id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);

        var seller = await LoginAsync(email); // new token carries role "Seller"
        Assert.Equal("Seller", seller.Role);
        return (ClientWith(seller.AccessToken), seller, shopName);
    }

    protected static async Task<SellerProduct> CreateProductAsync(HttpClient seller, string name, decimal price = 18m, int stock = 5, Guid? categoryId = null)
    {
        var response = await seller.PostAsJsonAsync("/api/seller/products",
            new { categoryId = categoryId ?? Ceramics, name, description = "Integration test product", price, stockQuantity = stock });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SellerProduct>())!;
    }
}
