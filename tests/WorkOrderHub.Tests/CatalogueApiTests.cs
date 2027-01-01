using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Tests;

// Customers, technicians and parts, called through real HTTP like a client would.
public class CatalogueApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClientAs(UserRole.Manager);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_customer_returns_201_with_its_address_and_trims_the_text()
    {
        var response = await _client.PostAsJsonAsync("/api/customers",
            new CustomerRequest("  Test Customer  ", "0110000000", "1 Test Street"), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CustomerResponse>(Ct);
        Assert.Equal("Test Customer", created!.Name);

        // The Location header must really work.
        var read = await _client.GetFromJsonAsync<CustomerResponse>(response.Headers.Location, Ct);
        Assert.Equal(created, read);
    }

    [Fact]
    public async Task Empty_customer_returns_400_and_names_every_wrong_field()
    {
        var response = await _client.PostAsJsonAsync("/api/customers", new { name = "   " }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var fields = problem.GetProperty("errors").EnumerateObject().Select(e => e.Name).Order();
        Assert.Equal(["Address", "Name", "Phone"], fields);
    }

    [Theory]
    [InlineData("/api/customers/999")]
    [InlineData("/api/technicians/999")]
    [InlineData("/api/parts/999")]
    public async Task Unknown_id_returns_404_with_a_clear_message(string url)
    {
        var response = await _client.GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Contains("999 does not exist", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Technician_is_active_by_default_and_can_be_switched_off()
    {
        var response = await _client.PostAsJsonAsync("/api/technicians",
            new { name = "Test Technician", phone = "0110000001" }, Ct);
        var created = await response.Content.ReadFromJsonAsync<TechnicianResponse>(Ct);
        Assert.True(created!.IsActive);

        await _client.PutAsJsonAsync($"/api/technicians/{created.Id}",
            new TechnicianRequest(created.Name, created.Phone, IsActive: false), Ct);

        var read = await _client.GetFromJsonAsync<TechnicianResponse>($"/api/technicians/{created.Id}", Ct);
        Assert.False(read!.IsActive);
    }

    [Fact]
    public async Task Same_part_number_returns_409_even_with_small_letters_and_spaces()
    {
        var first = await _client.PostAsJsonAsync("/api/parts", new PartRequest("FAN-100", "Fan motor", 4500m), Ct);
        var second = await _client.PostAsJsonAsync("/api/parts", new PartRequest(" fan-100 ", "Copy", 1m), Ct);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("application/problem+json", second.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Part_can_be_updated_and_keep_its_own_number()
    {
        var response = await _client.PostAsJsonAsync("/api/parts", new PartRequest("GAS-32", "Gas", 100m), Ct);
        var part = await response.Content.ReadFromJsonAsync<PartResponse>(Ct);

        var update = await _client.PutAsJsonAsync($"/api/parts/{part!.Id}", new PartRequest("GAS-32", "Gas R32", 120.505m), Ct);

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<PartResponse>(Ct);
        Assert.Equal(new PartResponse(part.Id, "GAS-32", "Gas R32", 120.51m), updated);
    }

    [Fact]
    public async Task Part_without_a_price_returns_400()
    {
        var response = await _client.PostAsJsonAsync("/api/parts", new { partNumber = "X-1", name = "No price" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
