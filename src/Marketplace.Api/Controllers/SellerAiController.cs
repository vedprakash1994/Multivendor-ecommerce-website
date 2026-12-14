using System.ComponentModel.DataAnnotations;
using Marketplace.Api.Authorization;
using Marketplace.Api.Extensions;
using Marketplace.Application.Ai;
using Marketplace.Domain.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Marketplace.Api.Controllers;

public sealed record ProductDescriptionApiRequest(
    [Required, StringLength(Product.NameMaxLength, MinimumLength = Product.NameMinLength)] string ProductName,
    Guid CategoryId,
    [StringLength(ProductDescriptionWriter.MaxNotesLength)] string? Notes,
    [RegularExpression("^(warm|professional|playful)$")] string? Tone);

/// <summary>
/// AI helpers for sellers. Rate limited per user: LLM calls are slow and (in the cloud) cost money,
/// so one user must not be able to flood them.
/// </summary>
[ApiController]
[Route("api/seller/ai")]
[Authorize(Policy = Policies.SellerOnly)]
[EnableRateLimiting(AiRateLimit.PolicyName)]
public sealed class SellerAiController(ProductDescriptionWriter writer) : ControllerBase
{
    [HttpPost("product-description")]
    public async Task<ActionResult> WriteDescription(ProductDescriptionApiRequest request, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        var result = await writer.WriteAsync(userId,
            new ProductDescriptionRequest(request.ProductName, request.CategoryId, request.Notes, request.Tone ?? "warm"), cancellationToken);
        return result.ToActionResult(suggestion => Ok(suggestion));
    }
}
