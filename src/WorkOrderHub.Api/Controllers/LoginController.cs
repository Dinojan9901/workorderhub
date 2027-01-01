using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;

namespace WorkOrderHub.Api.Controllers;

[ApiController]
[Route("api/login")]
public class LoginController(ILoginService login) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]   // you cannot have a token before you log in
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(
        LoginRequest request, CancellationToken cancellationToken) =>
        await login.LoginAsync(request, cancellationToken);
}
