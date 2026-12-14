using System.ComponentModel.DataAnnotations;
using Marketplace.Api.Authorization;
using Marketplace.Api.Extensions;
using Marketplace.Application.Products.SellerProducts;
using Marketplace.Domain.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

public sealed record SellerProductRequest(
    Guid CategoryId,
    [Required, StringLength(Product.NameMaxLength, MinimumLength = Product.NameMinLength)] string Name,
    [StringLength(Product.DescriptionMaxLength)] string? Description,
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] decimal Price,
    [Range(0, Product.MaxStock)] int StockQuantity);

/// <summary>
/// The signed-in seller's own products. Two layers of protection:
/// the SellerOnly policy (right kind of user) and the service's ownership
/// check (right shop). Never accept a seller id from the client.
/// </summary>
[ApiController]
[Route("api/seller/products")]
[Authorize(Policy = Policies.SellerOnly)]
public sealed class SellerProductsController(SellerProductService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> List(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await service.ListAsync(userId, cancellationToken)).ToActionResult(items => Ok(items));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await service.GetAsync(userId, id, cancellationToken)).ToActionResult(product => Ok(product));
    }

    [HttpPost]
    public async Task<ActionResult> Create(SellerProductRequest request, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        var result = await service.CreateAsync(userId, ToInput(request), cancellationToken);
        return result.ToActionResult(product => Created($"/api/seller/products/{product.Id}", product));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult> Update(Guid id, SellerProductRequest request, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await service.UpdateAsync(userId, id, ToInput(request), cancellationToken)).ToActionResult(product => Ok(product));
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<ActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await service.SetActiveAsync(userId, id, false, cancellationToken)).ToActionResult(product => Ok(product));
    }

    [HttpPost("{id:guid}/activate")]
    public async Task<ActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await service.SetActiveAsync(userId, id, true, cancellationToken)).ToActionResult(product => Ok(product));
    }

    private static SellerProductInput ToInput(SellerProductRequest request) =>
        new(request.CategoryId, request.Name, request.Description, request.Price, request.StockQuantity);
}
