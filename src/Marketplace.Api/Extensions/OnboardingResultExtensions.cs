using Marketplace.Application.Sellers;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Extensions;

public static class OnboardingResultExtensions
{
    /// <summary>Maps a use-case result to the right HTTP status code in one place.</summary>
    public static ActionResult ToActionResult(this OnboardingResult result, Func<SellerApplicationView, ActionResult> onSuccess) =>
        result.Error switch
        {
            OnboardingError.None => onSuccess(result.Application!),
            OnboardingError.Invalid => new BadRequestObjectResult(new { message = result.Message }),
            OnboardingError.NotFound => new NotFoundObjectResult(new { message = result.Message }),
            OnboardingError.Forbidden => new ObjectResult(new { message = result.Message }) { StatusCode = StatusCodes.Status403Forbidden },
            OnboardingError.Conflict => new ConflictObjectResult(new { message = result.Message }),
            _ => new StatusCodeResult(StatusCodes.Status500InternalServerError)
        };
}
