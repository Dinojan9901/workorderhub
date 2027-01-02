using System.Net.Http.Json;
using WorkOrderHub.Api.Contracts;

namespace WorkOrderHub.IntegrationTests;

// Makes the rows that a test needs, through the real API.
public static class TestData
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<int> CreatePartAsync(this HttpClient client, string number, int stock)
    {
        var part = await client.PostOkAsync<PartResponse>("/api/parts", new PartRequest(number, "Fan motor", 4500m));
        await client.PostOkAsync<StockResponse>($"/api/parts/{part.Id}/stock", new ReceiveStockRequest(stock));
        return part.Id;
    }

    public static async Task<List<int>> CreateJobsAsync(this HttpClient client, int count)
    {
        var customer = await client.PostOkAsync<CustomerResponse>("/api/customers",
            new CustomerRequest("Test Customer", "0110000000", "1 Test Street"));
        var jobs = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var job = await client.PostOkAsync<WorkOrderResponse>("/api/work-orders",
                new CreateWorkOrderRequest(customer.Id, "AC is not cooling", DateTimeOffset.UtcNow.AddDays(1)));
            jobs.Add(job.Id);
        }
        return jobs;
    }

    public static async Task<int> GetStockAsync(this HttpClient client, int partId) =>
        (await client.GetFromJsonAsync<StockResponse>($"/api/parts/{partId}/stock", Ct))!.Available;

    public static Task<HttpResponseMessage> ReserveAsync(this HttpClient client, int jobId, int partId, int quantity = 1) =>
        client.PostAsJsonAsync($"/api/work-orders/{jobId}/parts", new ReservePartRequest(partId, quantity), Ct);

    public static Task<HttpResponseMessage> CancelAsync(this HttpClient client, int jobId) =>
        client.PostAsync($"/api/work-orders/{jobId}/cancel", null, Ct);

    private static async Task<T> PostOkAsync<T>(this HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(Ct))!;
    }
}
