using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Marketplace.Api.Extensions;

public static class AiRateLimit
{
    public const string PolicyName = "ai";

    /// <summary>A fixed window per signed-in user: N AI requests per minute, then 429 Too Many Requests.</summary>
    public static IServiceCollection AddAiRateLimit(this IServiceCollection services, int requestsPerMinute) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: context.User.GetUserId()?.ToString() ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, requestsPerMinute),
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });
}
