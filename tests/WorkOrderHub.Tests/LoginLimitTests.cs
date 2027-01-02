using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;

namespace WorkOrderHub.Tests;

// A separate class with its own API, so these many tries don't use up the limit of the other login tests.
public class LoginLimitTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Too_many_tries_from_one_address_are_stopped_but_other_addresses_are_not()
    {
        // In the cloud a proxy stands before the app and writes the caller's address into X-Forwarded-For.
        // This setting makes ASP.NET Core read it. In Azure it is an environment variable.
        using var api = factory.WithWebHostBuilder(
            builder => builder.UseSetting("FORWARDEDHEADERS_ENABLED", "true"));
        using var client = api.CreateClient();

        for (var i = 1; i <= LoginLimit.TriesPerMinute; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await TryAsync(client, "203.0.113.1")).StatusCode);

        var oneTooMany = await TryAsync(client, "203.0.113.1");
        Assert.Equal(HttpStatusCode.TooManyRequests, oneTooMany.StatusCode);
        Assert.Equal("application/problem+json", oneTooMany.Content.Headers.ContentType?.MediaType);

        // The attacker writes a false address in front. Only the last one, from the proxy, counts.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await TryAsync(client, "198.51.100.7, 203.0.113.1")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await TryAsync(client, "203.0.113.2")).StatusCode);
    }

    private static async Task<HttpResponseMessage> TryAsync(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/login")
        {
            Content = JsonContent.Create(new LoginRequest("nobody", "a-wrong-guess"))
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        return await client.SendAsync(request, Ct);
    }
}
