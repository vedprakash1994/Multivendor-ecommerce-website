using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;

namespace Marketplace.Api.IntegrationTests;

/// <summary>IDOR / BOLA protection: a seller can never reach another seller's product.</summary>
[Collection(ApiCollection.Name)]
public sealed class SellerProductOwnershipTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Another_seller_gets_404_for_every_action()
    {
        var (owner, _, _) = await CreateApprovedSellerAsync();
        var (intruder, _, _) = await CreateApprovedSellerAsync();
        var product = await CreateProductAsync(owner, Unique("Owned mug"));
        var hijack = new { categoryId = Ceramics, name = "Hijacked", description = "", price = 1m, stockQuantity = 0 };

        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/seller/products/{product.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PutAsJsonAsync($"/api/seller/products/{product.Id}", hijack)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PostAsync($"/api/seller/products/{product.Id}/deactivate", null)).StatusCode);
        Assert.DoesNotContain(await intruder.GetFromJsonAsync<List<SellerProduct>>("/api/seller/products") ?? [], item => item.Id == product.Id);

        // And the product really is unchanged.
        var stillMine = await owner.GetFromJsonAsync<SellerProduct>($"/api/seller/products/{product.Id}");
        Assert.Equal(product.Name, stillMine!.Name);
        Assert.True(stillMine.IsActive);
    }

    [Fact]
    public async Task Owner_can_update_hide_and_show()
    {
        var (owner, _, _) = await CreateApprovedSellerAsync();
        var product = await CreateProductAsync(owner, Unique("Updatable mug"));

        var update = await owner.PutAsJsonAsync($"/api/seller/products/{product.Id}",
            new { categoryId = Ceramics, name = product.Name, description = "Updated", price = 21.25m, stockQuantity = 2 });
        var hidden = await (await owner.PostAsync($"/api/seller/products/{product.Id}/deactivate", null)).Content.ReadFromJsonAsync<SellerProduct>();
        var shown = await (await owner.PostAsync($"/api/seller/products/{product.Id}/activate", null)).Content.ReadFromJsonAsync<SellerProduct>();

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(21.25m, (await update.Content.ReadFromJsonAsync<SellerProduct>())!.Price);
        Assert.False(hidden!.IsActive);
        Assert.True(shown!.IsActive);
    }

    [Theory]
    [InlineData("0", 1)]        // price must be above 0
    [InlineData("1.999", 1)]    // max 2 decimals (string, so the value is exact)
    [InlineData("10", -1)]      // stock cannot be negative
    public async Task Invalid_products_are_rejected(string priceText, int stock)
    {
        var price = decimal.Parse(priceText, System.Globalization.CultureInfo.InvariantCulture);
        var (owner, _, _) = await CreateApprovedSellerAsync();
        var response = await owner.PostAsJsonAsync("/api/seller/products",
            new { categoryId = Ceramics, name = "Invalid", description = "", price, stockQuantity = stock });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_product_needs_a_real_category()
    {
        var (owner, _, _) = await CreateApprovedSellerAsync();
        var response = await owner.PostAsJsonAsync("/api/seller/products",
            new { categoryId = Guid.NewGuid(), name = "No category", description = "", price = 5m, stockQuantity = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
