using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Tests;

namespace WorkOrderHub.IntegrationTests;

// The view and the stored procedure exist only in SQL Server, so they are tested there.
public class ReportTests(SqlServerApi api)
{
    private readonly HttpClient _manager = api.CreateClientAs(UserRole.Manager);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Late_jobs_shows_only_open_jobs_after_their_due_date()
    {
        var now = DateTime.UtcNow;
        var late = Job("late and open", WorkOrderStatus.New, dueAt: now.AddDays(-3));
        var later = Job("late and in progress", WorkOrderStatus.InProgress, dueAt: now.AddDays(-5));
        later.Technician = new Technician { Name = "Technician A", Phone = "0110000001" };
        await SaveAsync(late, later,
            Job("not late yet", WorkOrderStatus.New, dueAt: now.AddDays(1)),
            Job("finished", WorkOrderStatus.Completed, dueAt: now.AddDays(-3)),
            Job("cancelled", WorkOrderStatus.Cancelled, dueAt: now.AddDays(-3)));

        var report = await _manager.GetFromJsonAsync<PagedResponse<LateJob>>("/api/reports/late-jobs", Ct);

        Assert.Equal([later.Id, late.Id], report!.Items.Select(j => j.WorkOrderId));   // longest waiting first
        Assert.Equal([5, 3], report.Items.Select(j => j.DaysLate));
        Assert.Equal(["Technician A", null], report.Items.Select(j => j.TechnicianName));
        Assert.Equal(2, report.TotalCount);
    }

    [Fact]
    public async Task Parts_cost_counts_completed_jobs_in_the_month_they_were_finished()
    {
        var part = new Part { PartNumber = "REPORT-1", Name = "Fan motor", UnitPrice = 999m };   // today's price: not used
        await SaveAsync(
            JobWithPart(part, "last second of January", new DateTime(2020, 1, 31, 23, 59, 59, DateTimeKind.Utc), 2, 100m),
            JobWithPart(part, "first second of February", new DateTime(2020, 2, 1, 0, 0, 0, DateTimeKind.Utc), 1, 110m),
            JobWithPart(part, "also February", new DateTime(2020, 2, 20, 9, 0, 0, DateTimeKind.Utc), 3, 110.50m),
            JobWithPart(part, "March is not asked for", new DateTime(2020, 3, 1, 0, 0, 0, DateTimeKind.Utc), 5, 100m),
            JobWithPart(part, "still open", completedAt: null, 7, 100m));

        var report = await _manager.GetFromJsonAsync<List<MonthlyPartsCost>>(
            "/api/reports/parts-cost?from=2020-01-01&to=2020-03-01", Ct);

        Assert.Equal(
            [
                new MonthlyPartsCost(new DateOnly(2020, 1, 1), Jobs: 1, Parts: 2, Cost: 200m),
                new MonthlyPartsCost(new DateOnly(2020, 2, 1), Jobs: 2, Parts: 4, Cost: 441.50m)
            ],
            report);
    }

    [Theory]
    [InlineData("from=2020-01-01&to=2020-01-01")]   // the end is not after the start
    [InlineData("from=2020-01-01")]
    [InlineData("from=yesterday&to=2020-01-01")]
    public async Task Wrong_dates_return_400(string query)
    {
        var response = await _manager.GetAsync($"/api/reports/parts-cost?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/reports/late-jobs", UserRole.Dispatcher, HttpStatusCode.OK)]
    [InlineData("/api/reports/late-jobs", UserRole.Technician, HttpStatusCode.Forbidden)]
    [InlineData("/api/reports/parts-cost?from=2020-01-01&to=2020-02-01", UserRole.Dispatcher, HttpStatusCode.Forbidden)]
    [InlineData("/api/reports/parts-cost?from=2020-01-01&to=2020-02-01", UserRole.Technician, HttpStatusCode.Forbidden)]
    public async Task Reports_are_open_only_to_the_right_roles(string url, UserRole role, HttpStatusCode expected)
    {
        var response = await api.CreateClientAs(role).GetAsync(url, Ct);

        Assert.Equal(expected, response.StatusCode);
    }

    private static WorkOrder Job(string description, WorkOrderStatus status, DateTime dueAt) => new()
    {
        Customer = new Customer { Name = "Test Customer", Phone = "0110000000", Address = "1 Test Street" },
        Description = description,
        Status = status,
        CreatedAt = dueAt.AddDays(-1),
        DueAt = dueAt
    };

    private static StockMovement JobWithPart(
        Part part, string description, DateTime? completedAt, int quantity, decimal price)
    {
        // The open job is due in the future, so it does not appear in the late-jobs test.
        var job = Job(description, completedAt is null ? WorkOrderStatus.InProgress : WorkOrderStatus.Completed,
            dueAt: completedAt ?? DateTime.UtcNow.AddDays(1));
        job.CompletedAt = completedAt;
        return new StockMovement
        {
            Part = part,
            WorkOrder = job,
            Type = StockMovementType.Reserved,
            Quantity = -quantity,
            UnitPrice = price,
            CreatedAt = job.CreatedAt,
            CreatedBy = "test"
        };
    }

    // Saved directly: the API does not accept a due date in the past.
    private async Task SaveAsync(params object[] rows)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
    }
}
