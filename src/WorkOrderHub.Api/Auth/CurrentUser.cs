using System.Security.Claims;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Auth;

// Who is calling? Services ask this, so they don't need to know about HTTP or tokens.
public interface ICurrentUser
{
    string Name { get; }
    UserRole? Role { get; }
    int? TechnicianId { get; }
}

// Reads the answer from the token of this request, like req.user in Express.
public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public string Name => Principal?.Identity?.Name ?? "system";   // no request, for example a seed command

    public UserRole? Role =>
        Enum.TryParse<UserRole>(Principal?.FindFirstValue(TokenClaims.Role), out var role) ? role : null;

    public int? TechnicianId =>
        int.TryParse(Principal?.FindFirstValue(TokenClaims.TechnicianId), out var id) ? id : null;
}
