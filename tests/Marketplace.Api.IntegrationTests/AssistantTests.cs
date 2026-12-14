using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;

namespace Marketplace.Api.IntegrationTests;

public sealed record IndexReportDto(int Total, int Embedded, int Removed, int Unchanged);
public sealed record AssistantSourceDto(int Number, string Type, string Id, string Title, string Excerpt, decimal? Price, int? StockQuantity, string? ShopName, double Score);
public sealed record AssistantAnswerDto(string Question, string Kind, string Answer, List<AssistantSourceDto> Sources, List<string> Notes);

[Collection(ApiCollection.Name)]
public sealed class AssistantTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    private async Task<IndexReportDto> ReindexAsync()
    {
        var admin = ClientWith((await LoginAsAdminAsync()).AccessToken);
        var response = await admin.PostAsync("/api/admin/knowledge/reindex", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IndexReportDto>())!;
    }

    private async Task<AssistantAnswerDto> AskAsync(string question, string modelReply)
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);   // fresh user: own rate-limit window
        var previous = Factory.Ai.Reply;
        Factory.Ai.Reply = modelReply;
        try
        {
            var response = await customer.PostAsJsonAsync("/api/assistant/ask", new { question });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<AssistantAnswerDto>())!;
        }
        finally
        {
            Factory.Ai.Reply = previous;
        }
    }

    private static async Task<SellerProduct> CreateDescribedProductAsync(HttpClient seller, string name, string description, decimal price)
    {
        var response = await seller.PostAsJsonAsync("/api/seller/products",
            new { categoryId = Ceramics, name, description, price, stockQuantity = 4 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SellerProduct>())!;
    }

    [Fact]
    public async Task Only_admins_can_reindex()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.PostAsync("/api/admin/knowledge/reindex", null)).StatusCode);
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsync("/api/admin/knowledge/reindex", null)).StatusCode);
    }

    [Fact]
    public async Task The_index_holds_products_and_help_pages_and_only_changes_are_embedded()
    {
        var first = await ReindexAsync();
        var second = await ReindexAsync();

        Assert.True(first.Total >= 2 + 15, $"expected the demo products and the help sections, got {first.Total}");
        Assert.Equal(0, second.Embedded);
    }

    [Fact]
    public async Task A_product_question_is_answered_with_live_data_and_a_cited_source()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var token = Guid.NewGuid().ToString("N")[..10];
        var teapot = await CreateDescribedProductAsync(seller, $"Glacier teapot {token}", $"Blue glaze teapot {token}, 900 ml.", 31m);
        await ReindexAsync();

        var answer = await AskAsync($"glacier teapot {token} size", "The Glacier teapot holds 900 ml [1] and costs 31.00 [1].");

        Assert.Equal("answered", answer.Kind);
        var source = Assert.Single(answer.Sources);
        Assert.Equal(teapot.Id.ToString(), source.Id);
        Assert.Equal(31m, source.Price);
        Assert.Equal(4, source.StockQuantity);
    }

    [Fact]
    public async Task A_policy_question_is_answered_from_a_help_page()
    {
        await ReindexAsync();

        var answer = await AskAsync("return refund returned items days delivery", "Returns are explained here [1].");

        Assert.Equal("answered", answer.Kind);
        Assert.Equal(("help", "returns"), (answer.Sources[0].Type, answer.Sources[0].Id));
    }

    [Fact]
    public async Task Hidden_products_are_never_used_even_before_the_next_reindex()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var token = Guid.NewGuid().ToString("N")[..10];
        var hidden = await CreateDescribedProductAsync(seller, $"Secret vase {token}", $"Secret vase {token}.", 12m);
        await ReindexAsync();
        await seller.PostAsync($"/api/seller/products/{hidden.Id}/deactivate", null);

        var answer = await AskAsync($"secret vase {token}", "It is a secret vase [1].");

        Assert.DoesNotContain(answer.Sources, source => source.Id == hidden.Id.ToString());
    }

    [Fact]
    public async Task A_model_outage_still_returns_the_sources()
    {
        await ReindexAsync();
        Factory.Ai.Fail = true;
        try
        {
            var answer = await AskAsync("return refund returned items days delivery", "");
            Assert.Equal("sources_only", answer.Kind);
            Assert.NotEmpty(answer.Sources);
        }
        finally
        {
            Factory.Ai.Fail = false;
        }
    }

    [Fact]
    public async Task Questions_are_validated()
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        var response = await customer.PostAsJsonAsync("/api/assistant/ask", new { question = "hi" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
