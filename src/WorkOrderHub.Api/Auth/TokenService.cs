using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Auth;

public interface ITokenService
{
    LoginResponse CreateFor(User user);
}

// Makes the signed token, like jwt.sign(...) in Node.
public class TokenService(JwtSettings settings, TimeProvider clock) : ITokenService
{
    public LoginResponse CreateFor(User user)
    {
        // Anyone can read these facts, so nothing secret goes in. Nobody can change them without the key.
        var claims = new List<Claim>
        {
            new(TokenClaims.UserId, user.Id.ToString()),
            new(TokenClaims.Name, user.UserName),
            new(TokenClaims.Role, user.Role.ToString())
        };
        if (user.TechnicianId is not null)
            claims.Add(new Claim(TokenClaims.TechnicianId, user.TechnicianId.Value.ToString()));

        var now = clock.GetUtcNow().UtcDateTime;
        var expiresAt = now + JwtSettings.Lifetime;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtSettings.Issuer,
            Audience = JwtSettings.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256)
        });
        return new LoginResponse(token, expiresAt, user.UserName, user.Role);
    }
}
