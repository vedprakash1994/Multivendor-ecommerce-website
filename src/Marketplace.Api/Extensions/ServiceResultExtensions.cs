using Marketplace.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Extensions;

public static class ServiceResultExtensions
{
    /// <summary>Maps any use-case result to the right HTTP status code in one place.</summary>
    public static ActionResult ToActionResult<T>(this ServiceResult<T> result, Func<T, ActionResult> onSuccess) =>
        result.Error switch
        {
            ServiceError.None => onSuccess(result.Value!),
            ServiceError.Invalid => new BadRequestObjectResult(new { message = result.Message }),
            ServiceError.NotFound => new NotFoundObjectResult(new { message = result.Message }),
            ServiceError.Forbidden => new ObjectResult(new { message = result.Message }) { StatusCode = StatusCodes.Status403Forbidden },
            ServiceError.Conflict => new ConflictObjectResult(new { message = result.Message }),
            ServiceError.Unavailable => new ObjectResult(new { message = result.Message }) { StatusCode = StatusCodes.Status503ServiceUnavailable },
            _ => new StatusCodeResult(StatusCodes.Status500InternalServerError)
        };
}
