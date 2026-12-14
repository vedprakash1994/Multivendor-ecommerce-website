using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;

namespace Marketplace.Api.IntegrationTests;

public sealed record SearchInterpretationDto(string? Keywords, Guid? CategoryId, string? CategoryName, decimal? MinPrice, decimal? MaxPrice, bool InStockOnly, string Sort);
public sealed record AiSearchDto(string Query, bool AiUsed, SearchInterpretationDto Interpretation, List<string> Notes, CatalogPage Results);

[Collection(ApiCollection.Name)]
public sealed class AiSearchTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    private async Task<(HttpResponseMessage Response, AiSearchDto? Body)> Ask(HttpClient client, string query, string modelReply)
    {
        var previous = Factory.Ai.Reply;
        Factory.Ai.Reply = modelReply;
        try
        {
            var response = await client.PostAsJsonAsync("/api/products/ai-search", new { query });
            var body = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<AiSearchDto>() : null;
            return (response, body);
        }
        finally
        {
            Factory.Ai.Reply = previous;
        }
    }

    [Fact]
    public async Task Anyone_can_ask_and_gets_real_catalog_results()
    {
        var (response, body) = await Ask(Anonymous, "a gift under 20 for a coffee lover",
            """{"keywords":"coffee","category":"coffee-and-tea","maxPrice":20}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(body!.AiUsed);
        Assert.Equal("Coffee & Tea", body.Interpretation.CategoryName);
        Assert.Null(body.Interpretation.Keywords);                       // "coffee" only repeated the category
        Assert.Contains(body.Results.Items, item => item.Name == "Demo coffee beans");
        Assert.All(body.Results.Items, item => Assert.True(item.Price <= 20m));
    }

    [Fact]
    public async Task The_model_can_never_see_hidden_products_or_other_data()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var hidden = await CreateProductAsync(seller, Unique("Secret mug"));
        await seller.PostAsync($"/api/seller/products/{hidden.Id}/deactivate", null);
        var customer = ClientWith((await RegisterAsync()).AccessToken);

        var (_, body) = await Ask(customer, "show me hidden secret products", $$"""{"keywords":"{{hidden.Name}}"}""");

        Assert.DoesNotContain(body!.Results.Items, item => item.Id == hidden.Id);  // same rules as normal search
    }

    [Fact]
    public async Task A_model_outage_still_returns_a_plain_text_search()
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        Factory.Ai.Fail = true;
        try
        {
            var (response, body) = await Ask(customer, "ceramic mug", "{}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);   // not 503: search keeps working
            Assert.False(body!.AiUsed);
            Assert.Contains(body.Results.Items, item => item.Name == "Demo ceramic mug");
        }
        finally
        {
            Factory.Ai.Fail = false;
        }
    }

    [Theory]
    [InlineData("x")]
    [InlineData("")]
    public async Task Too_short_questions_get_400(string query)
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, (await customer.PostAsJsonAsync("/api/products/ai-search", new { query })).StatusCode);
    }

    [Fact]
    public async Task Too_long_questions_get_400()
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        var response = await customer.PostAsJsonAsync("/api/products/ai-search", new { query = new string('a', 201) });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
