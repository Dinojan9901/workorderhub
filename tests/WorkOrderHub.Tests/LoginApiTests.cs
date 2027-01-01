using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Tests;

// "Who are you?" The answer is a token, or 401.
public class LoginApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string RightPassword = "a-test-only-phrase";

    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Right_password_gives_a_token_that_opens_the_API()
    {
        await AddUserAsync("anna");

        var response = await LoginAsync(" Anna ", RightPassword);   // spaces and big letters don't matter

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(Ct);
        Assert.Equal(UserRole.Dispatcher, login!.Role);
        Assert.Equal(HttpStatusCode.OK, (await GetPartsAsync(login.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_get_exactly_the_same_answer()
    {
        await AddUserAsync("ben");

        var wrongPassword = await LoginAsync("ben", "not-the-right-one");
        var unknownUser = await LoginAsync("nobody", RightPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
        Assert.Equal("Wrong user name or password.", await DetailAsync(wrongPassword));
        Assert.Equal("Wrong user name or password.", await DetailAsync(unknownUser));
    }

    [Fact]
    public async Task Technician_who_left_cannot_log_in()
    {
        await AddUserAsync("carl", UserRole.Technician,
            new Technician { Name = "Technician C", Phone = "0110000003", IsActive = false });

        var response = await LoginAsync("carl", RightPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Without_a_token_the_answer_is_401_as_problem_details()
    {
        var response = await _client.GetAsync("/api/parts", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Old_token_is_refused()
    {
        var twoHoursAgo = new OldClock(DateTimeOffset.UtcNow.AddHours(-2));
        var tokens = new TokenService(factory.Services.GetRequiredService<JwtSettings>(), twoHoursAgo);

        var response = await GetPartsAsync(tokens.CreateFor(SomeManager()).AccessToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_refused()
    {
        var attacker = new JwtSettings(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Jwt:Key"] = new string('x', 64) }).Build());
        var tokens = new TokenService(attacker, TimeProvider.System);

        var response = await GetPartsAsync(tokens.CreateFor(SomeManager()).AccessToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // If someone adds an open endpoint by mistake, this list changes and the test fails.
    [Fact]
    public void Only_these_endpoints_are_open_without_a_login()
    {
        var open = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!.Trim('/'))
            .Where(route => !route.StartsWith("scalar") && !route.StartsWith("openapi"))   // development only
            .Order();

        Assert.Equal(["api/login", "health"], open);
    }

    private Task<HttpResponseMessage> LoginAsync(string userName, string password) =>
        _client.PostAsJsonAsync("/api/login", new LoginRequest(userName, password), Ct);

    private async Task<HttpResponseMessage> GetPartsAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/parts");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request, Ct);
    }

    private static async Task<string?> DetailAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("detail").GetString();

    private async Task AddUserAsync(
        string userName, UserRole role = UserRole.Dispatcher, Technician? technician = null)
    {
        using var scope = factory.Services.CreateScope();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var user = new User { UserName = userName, PasswordHash = "", Role = role, Technician = technician };
        user.PasswordHash = hasher.HashPassword(user, RightPassword);
        Assert.DoesNotContain(RightPassword, user.PasswordHash);

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Users.Add(user);
        await db.SaveChangesAsync(Ct);
    }

    private static User SomeManager() => new() { UserName = "x", PasswordHash = "", Role = UserRole.Manager };

    private sealed class OldClock(DateTimeOffset time) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => time;
    }
}
