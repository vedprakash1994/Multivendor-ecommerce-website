using Marketplace.Domain.Users;
using Microsoft.AspNetCore.Authorization;

namespace Marketplace.Api.Authorization;

/// <summary>
/// Named authorization policies. Controllers use these names
/// ([Authorize(Policy = Policies.SellerOnly)]) instead of hard-coding role strings,
/// so the rule for "who is a seller" lives in exactly one place.
/// </summary>
public static class Policies
{
    public const string SellerOnly = nameof(SellerOnly);
    public const string AdminOnly = nameof(AdminOnly);

    public static AuthorizationBuilder AddMarketplacePolicies(this AuthorizationBuilder builder) => builder
        .AddPolicy(SellerOnly, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Seller))
        .AddPolicy(AdminOnly, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Admin));
}
