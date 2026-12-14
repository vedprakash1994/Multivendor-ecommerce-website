using Marketplace.Api.Authorization;
using Marketplace.Api.Extensions;
using Marketplace.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

/// <summary>Orders a seller must ship: only their own shop's part of each order.</summary>
[ApiController]
[Route("api/seller/orders")]
[Authorize(Policy = Policies.SellerOnly)]
public sealed class SellerOrdersController(OrderService orders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> List(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await orders.ListForSellerAsync(userId, cancellationToken)).ToActionResult(items => Ok(items));
    }

    [HttpPost("{id:guid}/ship")]
    public async Task<ActionResult> Ship(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await orders.ShipAsync(userId, id, cancellationToken)).ToActionResult(status => Ok(new { status }));
    }
}
