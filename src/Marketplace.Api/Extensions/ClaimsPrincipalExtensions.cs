using System.Security.Claims;

namespace Marketplace.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's id from the JWT "sub" claim. Never trust a user id sent in the request body.</summary>
    public static Guid? GetUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst("sub")?.Value, out var id) ? id : null;
}
