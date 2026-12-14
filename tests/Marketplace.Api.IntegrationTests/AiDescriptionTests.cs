using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;

namespace Marketplace.Api.IntegrationTests;

public sealed record DescriptionSuggestion(string Description, List<string> Highlights);

[Collection(ApiCollection.Name)]
public sealed class AiDescriptionTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    private static object Request(string name = "Stoneware mug", string? notes = "350 ml", string tone = "warm") =>
        new { productName = name, categoryId = Ceramics, notes, tone };

    [Fact]
    public async Task A_seller_gets_a_suggestion()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();

        var response = await seller.PostAsJsonAsync("/api/seller/ai/product-description", Request());
        var suggestion = await response.Content.ReadFromJsonAsync<DescriptionSuggestion>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("A sturdy everyday mug.", suggestion!.Description);
        Assert.Equal(2, suggestion.Highlights.Count);
    }

    [Fact]
    public async Task Customers_and_anonymous_users_cannot_use_it()
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync("/api/seller/ai/product-description", Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.PostAsJsonAsync("/api/seller/ai/product-description", Request())).StatusCode);
    }

    [Theory]
    [InlineData("A", "notes", "warm")]
    [InlineData("Mug", "notes", "rude")]
    public async Task Invalid_requests_get_400(string name, string notes, string tone)
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await seller.PostAsJsonAsync("/api/seller/ai/product-description", Request(name, notes, tone))).StatusCode);
    }

    [Fact]
    public async Task Too_long_notes_get_400()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var response = await seller.PostAsJsonAsync("/api/seller/ai/product-description", Request(notes: new string('x', 501)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_model_outage_returns_503_with_a_friendly_message()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        Factory.Ai.Fail = true;
        try
        {
            var response = await seller.PostAsJsonAsync("/api/seller/ai/product-description", Request());
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains("not available", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            Factory.Ai.Fail = false;
        }
    }

    [Fact]
    public async Task Each_seller_is_rate_limited_to_ten_requests_a_minute()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var (other, _, _) = await CreateApprovedSellerAsync();

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
            codes.Add((await seller.PostAsJsonAsync("/api/seller/ai/product-description", Request())).StatusCode);
        var otherSeller = await other.PostAsJsonAsync("/api/seller/ai/product-description", Request());

        Assert.Equal(10, codes.Count(code => code == HttpStatusCode.OK));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes.Last());
        Assert.Equal(HttpStatusCode.OK, otherSeller.StatusCode);   // limits are per user
    }
}
