using System.ComponentModel.DataAnnotations;
using Marketplace.Api.Extensions;
using Marketplace.Application.Ai;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Marketplace.Api.Controllers;

public sealed record AiSearchRequest(
    [Required, StringLength(CatalogSearchAssistant.MaxQueryLength, MinimumLength = CatalogSearchAssistant.MinQueryLength)] string Query);

/// <summary>
/// Public natural-language search. Anyone may use it, so it shares the per-user (or per-IP when signed out)
/// AI rate limit: model time is the scarce resource here.
/// </summary>
[ApiController]
[Route("api/products/ai-search")]
[EnableRateLimiting(AiRateLimit.PolicyName)]
public sealed class AiSearchController(CatalogSearchAssistant assistant) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult> Search(AiSearchRequest request, CancellationToken cancellationToken) =>
        (await assistant.SearchAsync(request.Query, cancellationToken)).ToActionResult(result => Ok(result));
}
