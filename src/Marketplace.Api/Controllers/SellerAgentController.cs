using System.ComponentModel.DataAnnotations;
using Marketplace.Api.Authorization;
using Marketplace.Api.Extensions;
using Marketplace.Application.Ai.Agents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Marketplace.Api.Controllers;

public sealed record SellerAgentRequest(
    [Required, StringLength(SellerAgent.MaxMessageLength, MinimumLength = SellerAgent.MinMessageLength)] string Message);

public sealed record ApplyActionBody(
    [Required, StringLength(20)] string Kind, Guid ProductId, [Required, StringLength(50)] string Before, [Required, StringLength(50)] string After);

/// <summary>Seller operations agent. The agent only proposes; "apply" is a separate, explicit seller action.</summary>
[ApiController]
[Route("api/seller/agent")]
[Authorize(Policy = Policies.SellerOnly)]
public sealed class SellerAgentController(SellerAgent agent, SellerAgentActions actions) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(AiRateLimit.PolicyName)]
    public async Task<ActionResult> Ask(SellerAgentRequest request, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await agent.RunAsync(userId, request.Message, cancellationToken)).ToActionResult(reply => Ok(reply));
    }

    [HttpPost("apply")]
    public async Task<ActionResult> Apply(ApplyActionBody body, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return (await actions.ApplyAsync(userId, new ApplyActionRequest(body.Kind, body.ProductId, body.Before, body.After), cancellationToken))
            .ToActionResult(product => Ok(product));
    }
}
