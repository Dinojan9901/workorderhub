using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;

namespace WorkOrderHub.Api.Controllers;

[ApiController]
[Route("api/login")]
public class LoginController(ILoginService login) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]   // you cannot have a token before you log in
    [EnableRateLimiting(LoginLimit.Policy)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Login(
        LoginRequest request, CancellationToken cancellationToken) =>
        await login.LoginAsync(request, cancellationToken);
}
