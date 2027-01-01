using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Tests;

// ApiFactory starts the real API in memory, so no port and no browser are needed.
// It is the .NET version of Supertest(app), or @SpringBootTest with MockMvc.
public class ApiSmokeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_endpoint_returns_200()
    {
        var response = await _client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_url_returns_404_as_problem_details()
    {
        var client = factory.CreateClientAs(UserRole.Manager);

        var response = await client.GetAsync("/no-such-page", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task OpenApi_document_lists_the_endpoints_and_the_status_names()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>(
            "/openapi/v1.json", TestContext.Current.CancellationToken);

        var paths = document.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Contains("/api/customers", paths);
        Assert.Contains("/api/technicians", paths);
        Assert.Contains("/api/parts", paths);
        Assert.Contains("/api/work-orders/{id}/assign", paths);

        var statusNames = document.GetProperty("components").GetProperty("schemas")
            .GetProperty("WorkOrderStatus").GetProperty("enum").EnumerateArray().Select(e => e.GetString());
        Assert.Equal(["New", "Assigned", "InProgress", "Completed", "Cancelled"], statusNames);
    }

    [Fact]
    public async Task Api_page_opens_in_development()
    {
        var response = await _client.GetAsync("/scalar", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }
}
