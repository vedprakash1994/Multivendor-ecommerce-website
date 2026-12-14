using System.Net;
using Marketplace.Api.IntegrationTests.Infrastructure;

namespace Marketplace.Api.IntegrationTests;

/// <summary>401 = who are you? 403 = I know you, but you may not do this.</summary>
[Collection(ApiCollection.Name)]
public sealed class AuthorizationTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    [Theory]
    [InlineData("/api/admin/users")]
    [InlineData("/api/admin/seller-applications")]
    [InlineData("/api/seller/products")]
    [InlineData("/api/sellers/applications/me")]
    public async Task Protected_endpoints_need_a_token(string url) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync(url)).StatusCode);

    [Theory]
    [InlineData("/api/admin/users")]
    [InlineData("/api/admin/seller-applications")]
    [InlineData("/api/seller/products")]
    public async Task A_customer_cannot_use_admin_or_seller_endpoints(string url)
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task An_admin_can_list_users()
    {
        var admin = ClientWith((await LoginAsAdminAsync()).AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task An_admin_is_not_a_seller()
    {
        var admin = ClientWith((await LoginAsAdminAsync()).AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/seller/products")).StatusCode);
    }
}
