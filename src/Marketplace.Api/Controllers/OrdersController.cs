using Marketplace.Api.Extensions;
using Marketplace.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public sealed class OrdersController(CheckoutService checkout, OrderService orders) : ControllerBase
{
    /// <summary>Checkout: turns the whole cart into an order. The request has no body on purpose:
    /// items, quantities and prices are taken from the server-side cart and the database.</summary>
    [HttpPost]
    public async Task<ActionResult> PlaceOrder(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        var result = await checkout.PlaceOrderAsync(userId, cancellationToken);
        return result.ToActionResult(order => Created($"/api/orders/{order.Id}", order));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrderSummary>>> ListMine(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return Ok(await orders.ListMineAsync(userId, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await orders.GetMineAsync(userId, id, cancellationToken)).ToActionResult(order => Ok(order));
    }
}
