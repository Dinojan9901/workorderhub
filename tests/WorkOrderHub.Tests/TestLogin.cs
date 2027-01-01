using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Tests;

// Helps tests to call the API as a certain role.
public static class TestLogin
{
    // A new random key for every test run, so no key is saved in the repo.
    public static readonly string Key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    // The token is made by the real TokenService and checked by the real API. Only the login step is skipped.
    public static HttpClient CreateClientAs(
        this WebApplicationFactory<Program> factory, UserRole role, int? technicianId = null)
    {
        var user = new User
        {
            Id = 1,
            UserName = $"test-{role}".ToLowerInvariant(),
            PasswordHash = "",
            Role = role,
            TechnicianId = technicianId
        };
        var token = factory.Services.GetRequiredService<ITokenService>().CreateFor(user).AccessToken;
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

// For tests that call a service directly, without HTTP.
public record TestUser(UserRole? Role, int? TechnicianId = null, string Name = "test-user") : ICurrentUser;
