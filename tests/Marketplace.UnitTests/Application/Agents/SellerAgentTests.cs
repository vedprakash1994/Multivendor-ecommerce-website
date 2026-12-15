using Marketplace.Application.Ai.Agents;
using Marketplace.Application.Common;
using Marketplace.Application.Orders;
using Marketplace.Application.Products.SellerProducts;
using Marketplace.Domain.Products;
using Marketplace.UnitTests.Fakes;
using Microsoft.Extensions.AI;
using static Marketplace.UnitTests.Fakes.SequenceChatClient;

namespace Marketplace.UnitTests.Application.Agents;

public sealed class SellerAgentTests
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakeSellerRepository _sellers = new();
    private readonly FakeProductRepository _products = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly SequenceChatClient _chat = new();
    private readonly Product _mug;
    private readonly Product _bowl;

    public SellerAgentTests()
    {
        var shop = _sellers.AddApproved(_userId, "Clay Studio");
        _mug = Product.Create(shop.Id, FakeCategoryRepository.Ceramics, "Stoneware mug", "350 ml", 18m, 2);
        _bowl = Product.Create(shop.Id, FakeCategoryRepository.Ceramics, "Serving bowl", "24 cm", 42m, 9);
        _products.Products.AddRange([_mug, _bowl]);
    }

    private SellerProductService ProductService => new(_sellers, _products, new FakeCategoryRepository(), _unitOfWork);
    private SellerAgent Agent => new(_chat, ProductService, new OrderService(_orders, _sellers, _unitOfWork));
    private Task<ServiceResult<SellerAgentReply>> Run(string message) => Agent.RunAsync(_userId, message, None);
    private string ToolResult(int request) => string.Join("\n", _chat.Requests[request]
        .Where(message => message.Role == ChatRole.Tool).SelectMany(message => message.Contents).OfType<FunctionResultContent>()
        .Select(content => content.Result?.ToString()));

    [Fact]
    public async Task Tool_results_go_back_to_the_model_and_its_answer_is_returned()
    {
        _chat.Then(Call("list_my_products", new() { ["low_stock_threshold"] = 5 })).Then(Text("Stoneware mug is low: 2 left."));

        var reply = (await Run("What is running low?")).Value!;

        Assert.Equal("Stoneware mug is low: 2 left.", reply.Message);
        var step = Assert.Single(reply.Steps);
        Assert.Equal(("list_my_products", "1 product(s)"), (step.Tool, step.Outcome));
        Assert.Contains("name=Stoneware mug", ToolResult(1));
        Assert.Contains("stock=2", ToolResult(1));
        Assert.DoesNotContain("Serving bowl", ToolResult(1));
        Assert.Equal(6, _chat.Options[0]!.Tools!.Count);
        Assert.Empty(reply.Proposals);
    }

    [Fact]
    public async Task A_stock_change_is_only_proposed_never_saved()
    {
        _chat.Then(Call("propose_stock_change", new() { ["product_id"] = _mug.Id.ToString(), ["new_stock"] = 30, ["reason"] = "Restock" }))
             .Then(Text("I proposed raising the mug to 30."));

        var reply = (await Run("Set the mug stock to 30")).Value!;

        var proposal = Assert.Single(reply.Proposals);
        Assert.Equal((ActionKinds.SetStock, _mug.Id, "2", "30", "Restock"), (proposal.Kind, proposal.ProductId, proposal.Before, proposal.After, proposal.Reason));
        Assert.Equal(2, _mug.StockQuantity);
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Contains("not applied yet", ToolResult(1));
    }

    [Fact]
    public async Task Products_can_be_named_and_numbers_can_arrive_as_text()
    {
        _chat.Then(Call("propose_price_change", new() { ["product_id"] = "stoneware MUG", ["new_price"] = "20.00" })).Then(Text("Proposed."));

        var proposal = Assert.Single((await Run("Make the mug 20")).Value!.Proposals);

        Assert.Equal(("18.00", "20.00"), (proposal.Before, proposal.After));
        Assert.Null(proposal.Warning);
    }

    [Fact]
    public async Task A_shortened_product_name_still_finds_the_product()
    {
        _chat.Then(Call("propose_visibility_change", new() { ["product_id"] = "bowl, serving", ["visible"] = false })).Then(Text("Proposed."));
        var first = Assert.Single((await Run("Hide the bowl")).Value!.Proposals);
        Assert.Equal(_bowl.Id, first.ProductId);
    }

    [Fact]
    public async Task A_message_about_a_proposal_that_does_not_exist_is_replaced()
    {
        _chat.Then(Text("The bracelet has been proposed for deletion."));

        var reply = (await Run("Delete the bracelet")).Value!;

        Assert.Empty(reply.Proposals);
        Assert.DoesNotContain("deletion", reply.Message);
        Assert.Contains(reply.Notes, note => note.Contains("no change was proposed"));
    }

    [Fact]
    public async Task Another_shops_product_can_never_be_proposed()
    {
        var otherShop = _sellers.AddApproved(Guid.NewGuid(), "Other shop");
        var theirs = Product.Create(otherShop.Id, FakeCategoryRepository.Ceramics, "Their vase", "", 30m, 4);
        _products.Products.Add(theirs);
        _chat.Then(Call("propose_stock_change", new() { ["product_id"] = theirs.Id.ToString(), ["new_stock"] = 0 })).Then(Text("Done."));

        var reply = (await Run("Set their vase to 0")).Value!;

        Assert.Empty(reply.Proposals);
        Assert.Contains("no product of this shop", ToolResult(1));
    }

    [Theory]
    [InlineData("propose_price_change", "new_price", 0, "invalid price")]
    [InlineData("propose_price_change", "new_price", -5, "invalid price")]
    [InlineData("propose_stock_change", "new_stock", -1, "invalid stock")]
    public async Task Invalid_values_are_refused(string tool, string argument, int value, string outcome)
    {
        _chat.Then(Call(tool, new() { ["product_id"] = _mug.Id.ToString(), [argument] = value })).Then(Text("Sorry."));

        var reply = (await Run("Change it")).Value!;

        Assert.Empty(reply.Proposals);
        Assert.Equal(outcome, reply.Steps.Single().Outcome);
    }

    [Fact]
    public async Task A_large_price_change_carries_a_warning()
    {
        _chat.Then(Call("propose_price_change", new() { ["product_id"] = _mug.Id.ToString(), ["new_price"] = 50 })).Then(Text("Proposed."));

        var proposal = Assert.Single((await Run("Price the mug at 50")).Value!.Proposals);

        Assert.Contains("Large change", proposal.Warning);
    }

    [Fact]
    public async Task Hiding_is_proposed_as_a_visibility_change()
    {
        _chat.Then(Call("propose_visibility_change", new() { ["product_id"] = _bowl.Id.ToString(), ["visible"] = false })).Then(Text("Proposed hiding it."));

        var proposal = Assert.Single((await Run("Hide the bowl")).Value!.Proposals);

        Assert.Equal((ActionKinds.Hide, "visible", "hidden"), (proposal.Kind, proposal.Before, proposal.After));
        Assert.True(_bowl.IsActive);
    }

    [Fact]
    public async Task Unknown_tools_do_nothing()
    {
        _chat.Then(Call("delete_product", new() { ["product_id"] = _mug.Id.ToString() })).Then(Text("I cannot delete products here."));

        var reply = (await Run("Delete the mug")).Value!;

        Assert.Empty(reply.Proposals);
        Assert.Contains("there is no tool called 'delete_product'", ToolResult(1));
        Assert.Contains(_mug, _products.Products);
    }

    [Fact]
    public async Task A_model_that_never_stops_calling_tools_is_stopped()
    {
        _chat.Fallback = Call("list_my_products", new());

        var reply = (await Run("Loop forever")).Value!;

        Assert.Equal(SellerAgent.MaxSteps, _chat.Requests.Count);
        Assert.Equal(SellerAgent.MaxSteps, reply.Steps.Count);
        Assert.Contains(reply.Notes, note => note.Contains("limit"));
    }

    [Fact]
    public async Task Customer_email_addresses_are_never_sent_to_the_model()
    {
        _orders.SellerViews.Add(new IncomingOrderView(Guid.NewGuid(), Guid.NewGuid(), "ML-1001", DateTimeOffset.UtcNow, "buyer@example.com", "Placed", 36m, null,
            [new OrderLineView(_mug.Id, "Stoneware mug", 18m, 2, 36m)]));
        _orders.SellerViews.Add(new IncomingOrderView(Guid.NewGuid(), Guid.NewGuid(), "ML-1000", DateTimeOffset.UtcNow, "old@example.com", "Shipped", 18m, DateTimeOffset.UtcNow,
            [new OrderLineView(_mug.Id, "Stoneware mug", 18m, 1, 18m)]));
        _chat.Then(Call("list_orders_to_ship", new())).Then(Text("Order ML-1001 needs 2 mugs."));

        var reply = (await Run("What do I need to ship?")).Value!;

        Assert.Contains("order=ML-1001", ToolResult(1));
        Assert.Contains("2 x Stoneware mug", ToolResult(1));
        Assert.DoesNotContain("ML-1000", ToolResult(1));     // already shipped
        Assert.DoesNotContain("@", ToolResult(1));
        Assert.Equal("Order ML-1001 needs 2 mugs.", reply.Message);
    }

    [Fact]
    public async Task Sales_summary_adds_up_units_and_revenue()
    {
        _orders.SellerViews.Add(new IncomingOrderView(Guid.NewGuid(), Guid.NewGuid(), "ML-1", DateTimeOffset.UtcNow, "a@example.com", "Shipped", 54m, null,
            [new OrderLineView(_mug.Id, "Stoneware mug", 18m, 3, 54m)]));
        _chat.Then(Call("sales_summary", new() { ["days"] = 30 })).Then(Text("You sold 3 mugs for 54.00."));

        var reply = (await Run("How did I do this month?")).Value!;

        Assert.Contains("name=Stoneware mug; units=3; revenue=54.00", ToolResult(1));
        Assert.Equal("You sold 3 mugs for 54.00.", reply.Message);
    }

    [Fact]
    public async Task A_message_with_numbers_that_are_not_in_the_data_is_replaced()
    {
        _chat.Then(Call("list_my_products", new())).Then(Text("You have 500 mugs in stock."));

        var reply = (await Run("How many mugs?")).Value!;

        Assert.DoesNotContain("500", reply.Message);
        Assert.Contains(reply.Notes, note => note.Contains("500"));
    }

    [Fact]
    public async Task A_model_outage_is_a_friendly_503()
    {
        _chat.Failure = new HttpRequestException("offline");
        Assert.Equal(ServiceError.Unavailable, (await Run("Anything low?")).Error);
    }

    [Fact]
    public async Task Only_approved_sellers_can_use_the_agent()
    {
        var result = await Agent.RunAsync(Guid.NewGuid(), "What is low?", None);

        Assert.Equal(ServiceError.Forbidden, result.Error);
        Assert.Empty(_chat.Requests);
    }

    // ---------- Approval: plain code, no model ----------

    private SellerAgentActions Actions => new(ProductService);

    [Fact]
    public async Task Approving_a_proposal_applies_it()
    {
        var result = await Actions.ApplyAsync(_userId, new ApplyActionRequest(ActionKinds.SetStock, _mug.Id, "2", "30"), None);

        Assert.True(result.Succeeded);
        Assert.Equal(30, _mug.StockQuantity);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task An_outdated_proposal_is_refused()
    {
        var result = await Actions.ApplyAsync(_userId, new ApplyActionRequest(ActionKinds.SetPrice, _mug.Id, "15.00", "20.00"), None);

        Assert.Equal(ServiceError.Conflict, result.Error);
        Assert.Equal(18m, _mug.Price);
    }

    [Fact]
    public async Task Approving_works_only_for_your_own_products()
    {
        var result = await Actions.ApplyAsync(Guid.NewGuid(), new ApplyActionRequest(ActionKinds.Hide, _mug.Id, "visible", "hidden"), None);

        Assert.NotEqual(ServiceError.None, result.Error);
        Assert.True(_mug.IsActive);
    }

    [Fact]
    public async Task Approving_a_hide_hides_the_product()
    {
        var result = await Actions.ApplyAsync(_userId, new ApplyActionRequest(ActionKinds.Hide, _bowl.Id, "visible", "hidden"), None);

        Assert.True(result.Succeeded);
        Assert.False(_bowl.IsActive);
    }
}
