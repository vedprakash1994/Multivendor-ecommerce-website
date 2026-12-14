using System.ComponentModel.DataAnnotations;
using Marketplace.Api.Authorization;
using Marketplace.Api.Extensions;
using Marketplace.Application.Authentication;
using Marketplace.Application.Sellers;
using Marketplace.Domain.Sellers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

public sealed record AdminUserListItem(Guid Id, string Email, string Role);
public sealed record RejectSellerRequest([Required, StringLength(Seller.RejectionReasonMaxLength, MinimumLength = 1)] string Reason);

[ApiController]
[Route("api/admin")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AdminController(IUserRepository users, SellerOnboardingService onboarding) : ControllerBase
{
    /// <summary>Lists all users. Only Admins can call this; others get 401 or 403.</summary>
    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserListItem>>> GetUsers(CancellationToken cancellationToken)
    {
        var all = await users.ListAsync(cancellationToken);
        return Ok(all.Select(user => new AdminUserListItem(user.Id, user.Email, user.Role)).ToArray());
    }

    /// <summary>Seller applications, optionally filtered: ?status=Pending|Approved|Rejected.</summary>
    [HttpGet("seller-applications")]
    public async Task<ActionResult<IReadOnlyList<SellerApplicationView>>> GetSellerApplications(
        [FromQuery] SellerStatus? status, CancellationToken cancellationToken) =>
        Ok(await onboarding.ListAsync(status, cancellationToken));

    /// <summary>Approves a pending application; the applicant's role becomes Seller.</summary>
    [HttpPost("seller-applications/{id:guid}/approve")]
    public async Task<ActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } adminId) return Unauthorized();
        var result = await onboarding.ApproveAsync(id, adminId, cancellationToken);
        return result.ToActionResult(application => Ok(application));
    }

    /// <summary>Rejects a pending application with a reason the applicant will see.</summary>
    [HttpPost("seller-applications/{id:guid}/reject")]
    public async Task<ActionResult> Reject(Guid id, RejectSellerRequest request, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } adminId) return Unauthorized();
        var result = await onboarding.RejectAsync(id, adminId, request.Reason, cancellationToken);
        return result.ToActionResult(application => Ok(application));
    }
}
