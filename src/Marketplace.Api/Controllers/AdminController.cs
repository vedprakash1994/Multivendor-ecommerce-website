using Marketplace.Api.Authorization;
using Marketplace.Application.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

public sealed record AdminUserListItem(Guid Id, string Email, string Role);

[ApiController]
[Route("api/admin")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AdminController(IUserRepository users) : ControllerBase
{
    /// <summary>Lists all users. Only Admins can call this; others get 401 or 403.</summary>
    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserListItem>>> GetUsers(CancellationToken cancellationToken)
    {
        var all = await users.ListAsync(cancellationToken);
        return Ok(all.Select(user => new AdminUserListItem(user.Id, user.Email, user.Role)).ToArray());
    }
}
