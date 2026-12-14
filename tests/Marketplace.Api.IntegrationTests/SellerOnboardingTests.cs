using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;

namespace Marketplace.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class SellerOnboardingTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Full_flow_apply_approve_and_sign_in_as_seller()
    {
        var (_, seller, shopName) = await CreateApprovedSellerAsync();

        var mine = await ClientWith(seller.AccessToken).GetFromJsonAsync<SellerApplication>("/api/sellers/applications/me");

        Assert.Equal("Approved", mine!.Status);
        Assert.Equal(shopName, mine.ShopName);
    }

    [Fact]
    public async Task Reject_then_resubmit()
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        var shopName = Unique("Rejected Shop");
        var applied = await (await customer.PostAsJsonAsync("/api/sellers/applications", new { shopName, description = "" }))
            .Content.ReadFromJsonAsync<SellerApplication>();
        var admin = ClientWith((await LoginAsAdminAsync()).AccessToken);

        var noReason = await admin.PostAsJsonAsync($"/api/admin/seller-applications/{applied!.Id}/reject", new { reason = "" });
        var rejected = await admin.PostAsJsonAsync($"/api/admin/seller-applications/{applied.Id}/reject", new { reason = "Add a description." });
        var mine = await customer.GetFromJsonAsync<SellerApplication>("/api/sellers/applications/me");
        var resubmit = await customer.PostAsJsonAsync("/api/sellers/applications", new { shopName, description = "Hand-thrown mugs." });

        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Equal("Add a description.", mine!.RejectionReason);
        Assert.Equal(HttpStatusCode.Created, resubmit.StatusCode);
    }

    [Fact]
    public async Task Shop_names_are_unique_ignoring_case()
    {
        var shopName = Unique("Unique Shop");
        var first = ClientWith((await RegisterAsync()).AccessToken);
        var second = ClientWith((await RegisterAsync()).AccessToken);

        var firstApply = await first.PostAsJsonAsync("/api/sellers/applications", new { shopName, description = "" });
        var secondApply = await second.PostAsJsonAsync("/api/sellers/applications", new { shopName = shopName.ToUpperInvariant(), description = "" });

        Assert.Equal(HttpStatusCode.Created, firstApply.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondApply.StatusCode);
    }

    [Fact]
    public async Task A_customer_cannot_approve_their_own_application()
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        var applied = await (await customer.PostAsJsonAsync("/api/sellers/applications", new { shopName = Unique("Sneaky Shop"), description = "" }))
            .Content.ReadFromJsonAsync<SellerApplication>();

        var response = await customer.PostAsync($"/api/admin/seller-applications/{applied!.Id}/approve", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
