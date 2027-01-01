using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Tests;

public class WorkOrderApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClientAs(UserRole.Manager);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Whole_job_works_through_HTTP()
    {
        var job = await CreateJobAsync();
        var technician = await CreateTechnicianAsync();

        await PostOkAsync($"/api/work-orders/{job.Id}/assign", new AssignTechnicianRequest(technician));
        await PostOkAsync($"/api/work-orders/{job.Id}/start");
        var done = await PostOkAsync($"/api/work-orders/{job.Id}/complete");

        // Read the raw JSON: the status is text, and the time ends with Z (UTC).
        Assert.Equal("Completed", done.GetProperty("status").GetString());
        Assert.EndsWith("Z", done.GetProperty("completedAt").GetString());
        Assert.EndsWith("Z", done.GetProperty("dueAt").GetString());
    }

    [Fact]
    public async Task Wrong_move_returns_409_and_says_why()
    {
        var job = await CreateJobAsync();

        var response = await _client.PostAsync($"/api/work-orders/{job.Id}/complete", null, Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.Equal("Conflict", problem.GetProperty("title").GetString());
        Assert.Equal($"Work order {job.Id} is New and cannot become Completed.",
            problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Past_due_date_returns_400_for_that_field()
    {
        var customer = await CreateCustomerAsync();

        var response = await _client.PostAsJsonAsync("/api/work-orders",
            new CreateWorkOrderRequest(customer, "Too late", DateTimeOffset.UtcNow.AddDays(-1)), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.True(problem.GetProperty("errors").TryGetProperty("DueAt", out _));
    }

    [Theory]
    [InlineData("/api/work-orders/999/start")]
    [InlineData("/api/work-orders/999/cancel")]
    public async Task Unknown_job_returns_404(string url)
    {
        var response = await _client.PostAsync(url, null, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("status=Sleeping")]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    public async Task Wrong_list_options_return_400(string query)
    {
        var response = await _client.GetAsync($"/api/work-orders?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_can_be_filtered_by_status_text()
    {
        var job = await CreateJobAsync();
        await PostOkAsync($"/api/work-orders/{job.Id}/cancel");

        var list = await _client.GetFromJsonAsync<PagedResponse<WorkOrderResponse>>(
            "/api/work-orders?status=Cancelled&pageSize=100", Ct);

        Assert.Contains(list!.Items, w => w.Id == job.Id);
        Assert.All(list.Items, w => Assert.Equal(WorkOrderStatus.Cancelled, w.Status));
    }

    private async Task<int> CreateCustomerAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/customers",
            new CustomerRequest("Test Customer", "0110000000", "1 Test Street"), Ct);
        return (await response.Content.ReadFromJsonAsync<CustomerResponse>(Ct))!.Id;
    }

    private async Task<int> CreateTechnicianAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/technicians",
            new TechnicianRequest("Test Technician", "0110000001"), Ct);
        return (await response.Content.ReadFromJsonAsync<TechnicianResponse>(Ct))!.Id;
    }

    private async Task<WorkOrderResponse> CreateJobAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/work-orders",
            new CreateWorkOrderRequest(await CreateCustomerAsync(), "AC is not cooling", DateTimeOffset.UtcNow.AddDays(1)), Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<WorkOrderResponse>(Ct))!;
    }

    private async Task<JsonElement> PostOkAsync(string url, object? body = null)
    {
        var response = body is null
            ? await _client.PostAsync(url, null, Ct)
            : await _client.PostAsJsonAsync(url, body, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }
}
