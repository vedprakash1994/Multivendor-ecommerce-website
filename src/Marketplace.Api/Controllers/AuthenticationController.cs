using System.ComponentModel.DataAnnotations;
using Marketplace.Application.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

public sealed record RegisterRequest([Required, EmailAddress] string Email, [Required, MinLength(12)] string Password);
public sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);
public sealed record AuthTokenResponse(string AccessToken, DateTimeOffset ExpiresAt, Guid UserId, string Email, string Role);

[ApiController]
[Route("api/auth")]
public sealed class AuthenticationController(AuthenticationService authenticationService) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AuthTokenResponse>> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var user = await authenticationService.RegisterAsync(request.Email, request.Password, cancellationToken);
        if (user is null)
            return Conflict(new { message = "The account could not be created. Check the password requirements or use another email." });

        var response = ToResponse(user);
        return Created("/api/auth/me", response);
    }

    [HttpPost("login")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthTokenResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await authenticationService.LoginAsync(request.Email, request.Password, cancellationToken);
        return user is null ? Unauthorized(new { message = "Email or password is invalid." }) : Ok(ToResponse(user));
    }

    [Authorize]
    [HttpGet("me")]
    public ActionResult<object> Me() => Ok(new
    {
        UserId = User.FindFirst("sub")?.Value,
        Email = User.FindFirst("email")?.Value,
        Role = User.FindFirst("role")?.Value
    });

    private static AuthTokenResponse ToResponse(AuthenticatedUser user) =>
        new(user.Token.Value, user.Token.ExpiresAt, user.UserId, user.Email, user.Role);
}
