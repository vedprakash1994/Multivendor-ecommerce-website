using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;
using Microsoft.Extensions.AI;

namespace Marketplace.Api.IntegrationTests;

public sealed record ProposedActionDto(string Kind, Guid ProductId, string ProductName, string Before, string After, string? Reason, string? Warning);
public sealed record AgentStepDto(string Tool, string Arguments, string Outcome);
public sealed record SellerAgentReplyDto(string Message, List<ProposedActionDto> Proposals, List<AgentStepDto> Steps, List<string> Notes);

[Collection(ApiCollection.Name)]
public sealed class SellerAgentTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    private void Script(params ChatResponse[] responses)
    {
        lock (Factory.Ai.Script)
        {
            Factory.Ai.Script.Clear();
            foreach (var response in responses) Factory.Ai.Script.Enqueue(response);
        }
    }

    private static ChatResponse Call(string name, Dictionary<string, object?> arguments) =>
        new(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(Guid.NewGuid().ToString("N"), name, arguments)]));

    [Fact]
    public async Task Only_sellers_can_use_the_agent()
    {
        var customer = ClientWith((await RegisterAsync()).AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.PostAsJsonAsync("/api/seller/agent", new { message = "hi there" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync("/api/seller/agent", new { message = "hi there" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync("/api/seller/agent/apply",
            new { kind = "set_stock", productId = Guid.NewGuid(), before = "1", after = "2" })).StatusCode);
    }

    [Fact]
    public async Task A_proposal_changes_nothing_until_the_seller_approves_it_once()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var product = await CreateProductAsync(seller, Unique("Agent mug"), stock: 5);
        Script(Call("propose_stock_change", new() { ["product_id"] = product.Id.ToString(), ["new_stock"] = 12 }),
               new ChatResponse(new ChatMessage(ChatRole.Assistant, "I proposed a stock of 12.")));

        var response = await seller.PostAsJsonAsync("/api/seller/agent", new { message = "Set the agent mug stock to 12" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reply = (await response.Content.ReadFromJsonAsync<SellerAgentReplyDto>())!;
        var proposal = Assert.Single(reply.Proposals);
        Assert.Equal(("5", "12"), (proposal.Before, proposal.After));
        Assert.Equal(5, (await seller.GetFromJsonAsync<SellerProduct>($"/api/seller/products/{product.Id}"))!.StockQuantity);

        var body = new { proposal.Kind, proposal.ProductId, proposal.Before, proposal.After };
        var apply = await seller.PostAsJsonAsync("/api/seller/agent/apply", body);
        Assert.Equal(HttpStatusCode.OK, apply.StatusCode);
        Assert.Equal(12, (await apply.Content.ReadFromJsonAsync<SellerProduct>())!.StockQuantity);
        Assert.Equal(HttpStatusCode.Conflict, (await seller.PostAsJsonAsync("/api/seller/agent/apply", body)).StatusCode);   // already applied
    }

    [Fact]
    public async Task Another_seller_cannot_apply_a_change_to_my_product()
    {
        var (owner, _, _) = await CreateApprovedSellerAsync();
        var product = await CreateProductAsync(owner, Unique("Private bowl"), stock: 3);
        var (intruder, _, _) = await CreateApprovedSellerAsync();

        var apply = await intruder.PostAsJsonAsync("/api/seller/agent/apply", new { kind = "set_stock", productId = product.Id, before = "3", after = "0" });

        Assert.Equal(HttpStatusCode.NotFound, apply.StatusCode);
        Assert.Equal(3, (await owner.GetFromJsonAsync<SellerProduct>($"/api/seller/products/{product.Id}"))!.StockQuantity);
    }
}
