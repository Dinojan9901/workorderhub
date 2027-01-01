using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Tests;

// "May you do this?" If not: 403.
public class RoleTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The body is empty on purpose. A role that is allowed gets past the login check and then a 400 or 404.
    [Theory]
    [InlineData("POST", "/api/customers", UserRole.Technician)]
    [InlineData("PUT", "/api/customers/999", UserRole.Technician)]
    [InlineData("POST", "/api/work-orders", UserRole.Technician)]
    [InlineData("POST", "/api/work-orders/999/assign", UserRole.Technician)]
    [InlineData("POST", "/api/work-orders/999/cancel", UserRole.Technician)]
    [InlineData("POST", "/api/technicians", UserRole.Technician, UserRole.Dispatcher)]
    [InlineData("PUT", "/api/technicians/999", UserRole.Technician, UserRole.Dispatcher)]
    [InlineData("POST", "/api/parts", UserRole.Technician, UserRole.Dispatcher)]
    [InlineData("PUT", "/api/parts/999", UserRole.Technician, UserRole.Dispatcher)]
    [InlineData("POST", "/api/parts/999/stock", UserRole.Technician, UserRole.Dispatcher)]
    public async Task Only_the_right_roles_get_in(string method, string url, params UserRole[] refused)
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), url)
            {
                Content = JsonContent.Create(new { })
            };
            var response = await factory.CreateClientAs(role).SendAsync(request, Ct);

            if (refused.Contains(role))
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            else
                Assert.True(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound,
                    $"{role} got {response.StatusCode}");
        }
    }

    [Fact]
    public async Task Technician_can_work_only_on_their_own_job()
    {
        var office = factory.CreateClientAs(UserRole.Manager);
        var technician = await PostAsync(office, "/api/technicians", new TechnicianRequest("Technician A", "0110000001"));
        var customer = await PostAsync(office, "/api/customers",
            new CustomerRequest("Test Customer", "0110000000", "1 Test Street"));
        var job = await PostAsync(office, "/api/work-orders",
            new CreateWorkOrderRequest(customer, "AC is not cooling", DateTimeOffset.UtcNow.AddDays(1)));
        await office.PostAsJsonAsync($"/api/work-orders/{job}/assign", new AssignTechnicianRequest(technician), Ct);

        var mine = factory.CreateClientAs(UserRole.Technician, technician);
        var other = factory.CreateClientAs(UserRole.Technician, technician + 1);

        var refused = await other.PostAsync($"/api/work-orders/{job}/start", null, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal($"Work order {job} is not assigned to you.", problem.GetProperty("detail").GetString());

        var noParts = await other.PostAsJsonAsync($"/api/work-orders/{job}/parts", new ReservePartRequest(1, 1), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, noParts.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await mine.PostAsync($"/api/work-orders/{job}/start", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mine.PostAsync($"/api/work-orders/{job}/complete", null, Ct)).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Technician, null)]   // a login without a technician, and a job without one: not a match
    [InlineData(UserRole.Technician, 7)]
    [InlineData(null, null)]                  // no role at all
    public void Job_without_a_technician_is_closed_to_technicians(UserRole? role, int? technicianId)
    {
        var job = new WorkOrder { Description = "AC is not cooling", TechnicianId = null };

        Assert.Throws<ForbiddenException>(() => JobAccess.Check(new TestUser(role, technicianId), job));
    }

    private static async Task<int> PostAsync(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt32();
    }
}
