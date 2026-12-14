using System.ComponentModel.DataAnnotations;
using Marketplace.Api.Extensions;
using Marketplace.Application.Carts;
using Marketplace.Domain.Carts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

public sealed record CartQuantityRequest([Range(1, CartItem.MaxQuantity)] int Quantity);

/// <summary>The signed-in user's cart. There is no user id in any URL: it comes from the token.</summary>
[ApiController]
[Route("api/cart")]
[Authorize]
public sealed class CartController(CartService cart) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CartView>> Get(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return Ok(await cart.GetAsync(userId, cancellationToken));
    }

    /// <summary>Adds a product or sets its quantity.</summary>
    [HttpPut("items/{productId:guid}")]
    public async Task<ActionResult> SetQuantity(Guid productId, CartQuantityRequest request, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await cart.SetQuantityAsync(userId, productId, request.Quantity, cancellationToken)).ToActionResult(view => Ok(view));
    }

    [HttpDelete("items/{productId:guid}")]
    public async Task<ActionResult> Remove(Guid productId, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await cart.RemoveAsync(userId, productId, cancellationToken)).ToActionResult(view => Ok(view));
    }
}
