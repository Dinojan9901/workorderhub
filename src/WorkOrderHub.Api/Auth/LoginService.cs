using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Api.Auth;

public interface ILoginService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}

public class LoginService(AppDbContext db, IPasswordHasher<User> hasher, ITokenService tokens) : ILoginService
{
    // Used when the user name does not exist. The check then takes about as long as for a real user,
    // so nobody can find out which names exist by measuring the time.
    private static readonly User Nobody = new() { UserName = "", PasswordHash = "" };
    private static readonly string NobodysHash =
        new PasswordHasher<User>().HashPassword(Nobody, Guid.NewGuid().ToString());

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var userName = request.UserName.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking().Include(u => u.Technician)
            .SingleOrDefaultAsync(u => u.UserName == userName, cancellationToken);

        var result = hasher.VerifyHashedPassword(
            user ?? Nobody, user?.PasswordHash ?? NobodysHash, request.Password);

        // One message for every reason. "This user does not exist" would help an attacker.
        if (user is null
            || result == PasswordVerificationResult.Failed
            || user.Technician is { IsActive: false })   // left the company
            throw new LoginFailedException();

        return tokens.CreateFor(user);
    }
}
