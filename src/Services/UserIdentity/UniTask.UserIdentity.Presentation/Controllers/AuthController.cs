using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniTask.UserIdentity.Application.Features.Auth;
using UniTask.UserIdentity.Application.Ports;

namespace UniTask.UserIdentity.Presentation.Controllers;

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record RefreshRequest(
    [Required] string RefreshToken);

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(AuthService authService) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenPair), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenPair>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var tokenPair = await authService.LoginAsync(
            new LoginCommand(request.Email, request.Password),
            cancellationToken);

        return Ok(tokenPair);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenPair), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenPair>> Refresh(
        [FromBody] RefreshRequest request,
        CancellationToken cancellationToken)
    {
        var tokenPair = await authService.RefreshAsync(
            new RefreshTokenCommand(request.RefreshToken),
            cancellationToken);

        return Ok(tokenPair);
    }
}
