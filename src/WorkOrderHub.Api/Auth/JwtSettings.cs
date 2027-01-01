using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace WorkOrderHub.Api.Auth;

// What we need to make a token and to check it. The key is a secret, so it is never in appsettings.json.
public class JwtSettings
{
    public const string Issuer = "WorkOrderHub";          // who made the token
    public const string Audience = "WorkOrderHub.Api";    // who the token is for
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    public SymmetricSecurityKey Key { get; }

    public JwtSettings(IConfiguration configuration)
    {
        var text = configuration["Jwt:Key"];
        if (text is null || text.Length < 32)   // HMAC-SHA256 needs at least 32 bytes
            throw new InvalidOperationException(
                "Jwt:Key is missing or too short. Run scripts/setup-local-db.ps1 first.");
        Key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(text));
    }

    // Every token must pass all of these checks.
    public TokenValidationParameters ValidationRules => new()
    {
        ValidateIssuerSigningKey = true,                        // nobody changed the token
        IssuerSigningKey = Key,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateLifetime = true,                                // not too old
        ClockSkew = TimeSpan.FromMinutes(1),                    // the default adds 5 extra minutes
        NameClaimType = TokenClaims.Name,
        RoleClaimType = TokenClaims.Role                        // what [Authorize(Roles = ...)] looks at
    };
}

// The names of the facts inside the token.
public static class TokenClaims
{
    public const string UserId = "sub";
    public const string Name = "name";
    public const string Role = "role";
    public const string TechnicianId = "technician_id";
}
