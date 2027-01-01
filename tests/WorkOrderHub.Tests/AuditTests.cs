using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Tests;

// "Who changed this, and when?"
public class AuditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _dispatcher = factory.CreateClientAs(UserRole.Dispatcher);
    private readonly HttpClient _manager = factory.CreateClientAs(UserRole.Manager);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task History_shows_who_made_the_job_and_who_changed_what()
    {
        var technician = await PostAsync(_manager, "/api/technicians", new TechnicianRequest("Technician A", "0110000001"));
        var job = await CreateJobAsync();
        await _dispatcher.PostAsJsonAsync($"/api/work-orders/{job}/assign", new AssignTechnicianRequest(technician), Ct);
        await factory.CreateClientAs(UserRole.Technician, technician).PostAsync($"/api/work-orders/{job}/start", null, Ct);

        var history = await _dispatcher.GetFromJsonAsync<HistoryResponse>($"/api/work-orders/{job}/history", Ct);

        Assert.Equal("test-dispatcher", history!.CreatedBy);
        Assert.Equal(
            [
                ("test-dispatcher", "Status", "New", "Assigned"),
                ("test-dispatcher", "TechnicianId", null, technician.ToString()),
                ("test-technician", "Status", "Assigned", "InProgress")
            ],
            history.Changes.Select(c => (c.ChangedBy, c.Field, c.OldValue, c.NewValue)));
        Assert.All(history.Changes, c => Assert.Equal(DateTimeKind.Utc, c.ChangedAt.Kind));
    }

    [Fact]
    public async Task Refused_change_leaves_no_line()
    {
        var job = await CreateJobAsync();

        var response = await _dispatcher.PostAsync($"/api/work-orders/{job}/complete", null, Ct);   // New cannot become Completed

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var history = await _dispatcher.GetFromJsonAsync<HistoryResponse>($"/api/work-orders/{job}/history", Ct);
        Assert.Empty(history!.Changes);
    }

    [Fact]
    public async Task Price_change_is_written_and_saving_the_same_values_is_not()
    {
        var part = await PostAsync(_manager, "/api/parts", new PartRequest("AUD-1", "Fan motor", 4500m));

        await _manager.PutAsJsonAsync($"/api/parts/{part}", new PartRequest("AUD-1", "Fan motor", 4750.5m), Ct);
        await _manager.PutAsJsonAsync($"/api/parts/{part}", new PartRequest("AUD-1", "Fan motor", 4750.5m), Ct);

        using var scope = factory.Services.CreateScope();
        var line = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries
            .SingleAsync(a => a.Entity == "Part" && a.EntityId == part, Ct);   // Single: exactly one line
        Assert.Equal("UnitPrice", line.Field);
        Assert.Equal(4500m, decimal.Parse(line.OldValue!, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(4750.5m, decimal.Parse(line.NewValue!, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("test-manager", line.ChangedBy);
    }

    [Fact]
    public async Task Stock_line_shows_who_moved_the_part()
    {
        var part = await PostAsync(_manager, "/api/parts", new PartRequest("AUD-2", "Fan motor", 4500m));
        await _manager.PostAsJsonAsync($"/api/parts/{part}/stock", new ReceiveStockRequest(3), Ct);
        var job = await CreateJobAsync();
        await _dispatcher.PostAsJsonAsync($"/api/work-orders/{job}/parts", new ReservePartRequest(part, 1), Ct);

        var stock = await _dispatcher.GetFromJsonAsync<StockResponse>($"/api/parts/{part}/stock", Ct);

        Assert.Equal(["test-dispatcher", "test-manager"], stock!.Movements.Select(m => m.CreatedBy));
    }

    // The trail is opt-in. This test fails if somebody puts the label on User.
    [Fact]
    public void Password_hash_can_never_reach_the_audit_trail()
    {
        Assert.False(typeof(IAudited).IsAssignableFrom(typeof(User)));
    }

    [Fact]
    public async Task Technician_cannot_read_the_history()
    {
        var response = await factory.CreateClientAs(UserRole.Technician, 1).GetAsync("/api/work-orders/1/history", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<int> CreateJobAsync()
    {
        var customer = await PostAsync(_dispatcher, "/api/customers",
            new CustomerRequest("Test Customer", "0110000000", "1 Test Street"));
        return await PostAsync(_dispatcher, "/api/work-orders",
            new CreateWorkOrderRequest(customer, "AC is not cooling", DateTimeOffset.UtcNow.AddDays(1)));
    }

    private static async Task<int> PostAsync(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt32();
    }
}
