using System.ComponentModel.DataAnnotations;
using Marketplace.Api.Authorization;
using Marketplace.Api.Extensions;
using Marketplace.Application.Ai.Rag;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Marketplace.Api.Controllers;

public sealed record AskAssistantRequest(
    [Required, StringLength(ShoppingAssistant.MaxQuestionLength, MinimumLength = ShoppingAssistant.MinQuestionLength)] string Question);

/// <summary>Public shopping assistant (RAG). Shares the per-user / per-IP AI rate limit.</summary>
[ApiController]
[Route("api/assistant")]
public sealed class AssistantController(ShoppingAssistant assistant) : ControllerBase
{
    [HttpPost("ask")]
    [EnableRateLimiting(AiRateLimit.PolicyName)]
    public async Task<ActionResult> Ask(AskAssistantRequest request, CancellationToken cancellationToken) =>
        (await assistant.AskAsync(request.Question, cancellationToken)).ToActionResult(answer => Ok(answer));
}

/// <summary>Admin: rebuild the assistant's index now instead of waiting for the background timer.</summary>
[ApiController]
[Route("api/admin/knowledge")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AdminKnowledgeController(KnowledgeIndexer indexer, ILogger<AdminKnowledgeController> logger) : ControllerBase
{
    [HttpPost("reindex")]
    public async Task<ActionResult<IndexReport>> Reindex(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await indexer.SyncAsync(cancellationToken));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Manual knowledge reindex failed.");
            return Problem("The embedding model is not available. Start Ollama and try again.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
