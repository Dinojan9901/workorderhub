using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Auth;

// Makes three logins to try the API with: dispatcher, technician and manager. Run it once:
//   dotnet run --project src/WorkOrderHub.Api --launch-profile http -- seed-users
public static class DemoUsers
{
    public static async Task CreateAsync(IServiceProvider services, string? password)
    {
        if (string.IsNullOrEmpty(password))
            throw new InvalidOperationException(
                "DemoUsers:Password is missing. Run scripts/setup-local-db.ps1 first.");

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        foreach (var role in Enum.GetValues<UserRole>())
        {
            var userName = role.ToString().ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.UserName == userName)) continue;

            var user = new User { UserName = userName, PasswordHash = "", Role = role };
            user.PasswordHash = hasher.HashPassword(user, password);
            if (role == UserRole.Technician)
                user.Technician = new Technician { Name = "Demo Technician", Phone = "0110000000" };
            db.Users.Add(user);
        }

        var saved = await db.SaveChangesAsync();
        Console.WriteLine(saved == 0 ? "The demo users already exist." : "Demo users created.");
    }
}
