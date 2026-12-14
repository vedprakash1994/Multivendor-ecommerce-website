using System.ComponentModel.DataAnnotations;
using Marketplace.Api.Extensions;
using Marketplace.Application.Sellers;
using Marketplace.Domain.Sellers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

public sealed record SellerApplicationRequest(
    [Required, StringLength(Seller.ShopNameMaxLength, MinimumLength = Seller.ShopNameMinLength)] string ShopName,
    [StringLength(Seller.DescriptionMaxLength)] string? Description);

[ApiController]
[Route("api/sellers")]
[Authorize]
public sealed class SellersController(SellerOnboardingService onboarding) : ControllerBase
{
    /// <summary>A signed-in customer applies to open a shop (or resubmits after a rejection).</summary>
    [HttpPost("applications")]
    public async Task<ActionResult> Apply(SellerApplicationRequest request, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        var result = await onboarding.ApplyAsync(userId, request.ShopName, request.Description ?? string.Empty, cancellationToken);
        return result.ToActionResult(application => Created("/api/sellers/applications/me", application));
    }

    /// <summary>The signed-in user's own application, if any.</summary>
    [HttpGet("applications/me")]
    public async Task<ActionResult<SellerApplicationView>> GetMine(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        var application = await onboarding.GetForUserAsync(userId, cancellationToken);
        return application is null ? NotFound(new { message = "You have not applied to open a shop yet." }) : Ok(application);
    }
}
