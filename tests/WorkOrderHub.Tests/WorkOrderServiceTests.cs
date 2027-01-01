using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;
using WorkOrderHub.Api.Services;

namespace WorkOrderHub.Tests;

public sealed class WorkOrderServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 8, 0, 0, TimeSpan.Zero);

    private readonly TestDatabase _database = new();
    private readonly AppDbContext _db;
    private readonly WorkOrderService _service;
    private readonly Customer _customer = new() { Name = "Test Customer", Phone = "0110000000", Address = "1 Test Street" };
    private readonly Technician _first = new() { Name = "Technician A", Phone = "0110000001" };
    private readonly Technician _second = new() { Name = "Technician B", Phone = "0110000002" };
    private readonly Technician _inactive = new() { Name = "Technician C", Phone = "0110000003", IsActive = false };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public WorkOrderServiceTests()
    {
        _db = _database.CreateContext();
        _db.AddRange(_customer, _first, _second, _inactive);
        _db.SaveChanges();
        var clock = new FixedClock(Now);
        var user = new TestUser(UserRole.Manager);
        _service = new WorkOrderService(_db, new WorkOrderStatusRules(), new StockService(_db, user, clock), user, clock);
    }

    [Fact]
    public async Task New_job_starts_as_New_without_a_technician()
    {
        var job = await _service.CreateAsync(
            new CreateWorkOrderRequest(_customer.Id, "  AC is not cooling  ", Now.AddDays(1)), Ct);

        Assert.Equal(WorkOrderStatus.New, job.Status);
        Assert.Null(job.TechnicianId);
        Assert.Equal("AC is not cooling", job.Description);
        Assert.Equal("Test Customer", job.CustomerName);
        Assert.Equal(Now.UtcDateTime, job.CreatedAt);
    }

    [Fact]
    public async Task Due_date_from_another_time_zone_is_saved_as_UTC()
    {
        var dueInColombo = new DateTimeOffset(2027, 1, 5, 10, 0, 0, TimeSpan.FromHours(5.5));

        var job = await _service.CreateAsync(new CreateWorkOrderRequest(_customer.Id, "Leak", dueInColombo), Ct);

        Assert.Equal(new DateTime(2027, 1, 5, 4, 30, 0, DateTimeKind.Utc), job.DueAt);
    }

    [Fact]
    public async Task Due_date_must_be_after_now()
    {
        var error = await Assert.ThrowsAsync<InvalidFieldException>(() =>
            _service.CreateAsync(new CreateWorkOrderRequest(_customer.Id, "Too late", Now), Ct));

        Assert.Equal("DueAt", error.Field);
    }

    [Fact]
    public async Task Unknown_customer_is_refused()
    {
        var error = await Assert.ThrowsAsync<InvalidFieldException>(() =>
            _service.CreateAsync(new CreateWorkOrderRequest(999, "Nobody", Now.AddDays(1)), Ct));

        Assert.Equal("CustomerId", error.Field);
    }

    [Fact]
    public async Task Job_goes_from_New_to_Completed_and_saves_the_finish_time()
    {
        var id = await CreateJobAsync();

        var assigned = await _service.AssignAsync(id, new AssignTechnicianRequest(_first.Id), Ct);
        Assert.Equal(WorkOrderStatus.Assigned, assigned.Status);
        Assert.Equal("Technician A", assigned.TechnicianName);

        var started = await _service.StartAsync(id, Ct);
        Assert.Equal(WorkOrderStatus.InProgress, started.Status);
        Assert.Null(started.CompletedAt);

        var completed = await _service.CompleteAsync(id, Ct);
        Assert.Equal(WorkOrderStatus.Completed, completed.Status);
        Assert.Equal(Now.UtcDateTime, completed.CompletedAt);
    }

    [Fact]
    public async Task Technician_can_be_changed_before_the_job_starts_but_not_after()
    {
        var id = await CreateJobAsync();
        await _service.AssignAsync(id, new AssignTechnicianRequest(_first.Id), Ct);

        var changed = await _service.AssignAsync(id, new AssignTechnicianRequest(_second.Id), Ct);
        Assert.Equal(WorkOrderStatus.Assigned, changed.Status);
        Assert.Equal(_second.Id, changed.TechnicianId);

        await _service.StartAsync(id, Ct);
        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.AssignAsync(id, new AssignTechnicianRequest(_first.Id), Ct));
    }

    [Fact]
    public async Task Refused_assignment_changes_nothing_in_the_database()
    {
        var id = await CreateJobAsync();

        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.AssignAsync(id, new AssignTechnicianRequest(_inactive.Id), Ct));

        // A fresh context reads what is really saved.
        await using var fresh = _database.CreateContext();
        var saved = await fresh.WorkOrders.FindAsync([id], Ct);
        Assert.Equal(WorkOrderStatus.New, saved!.Status);
        Assert.Null(saved.TechnicianId);
    }

    [Fact]
    public async Task Unknown_technician_is_refused()
    {
        var id = await CreateJobAsync();

        var error = await Assert.ThrowsAsync<InvalidFieldException>(() =>
            _service.AssignAsync(id, new AssignTechnicianRequest(999), Ct));

        Assert.Equal("TechnicianId", error.Field);
    }

    [Fact]
    public async Task New_job_cannot_be_started_or_completed()
    {
        var id = await CreateJobAsync();

        await Assert.ThrowsAsync<ConflictException>(() => _service.StartAsync(id, Ct));
        await Assert.ThrowsAsync<ConflictException>(() => _service.CompleteAsync(id, Ct));
    }

    [Fact]
    public async Task Cancelled_job_stays_cancelled()
    {
        var id = await CreateJobAsync();

        var cancelled = await _service.CancelAsync(id, Ct);

        Assert.Equal(WorkOrderStatus.Cancelled, cancelled.Status);
        Assert.Null(cancelled.CompletedAt);
        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.AssignAsync(id, new AssignTechnicianRequest(_first.Id), Ct));
        await Assert.ThrowsAsync<ConflictException>(() => _service.CancelAsync(id, Ct));
    }

    [Fact]
    public async Task List_shows_the_most_urgent_first_and_filters_by_status()
    {
        var later = await CreateJobAsync(dueInDays: 5);
        var urgent = await CreateJobAsync(dueInDays: 1);
        var cancelled = await CreateJobAsync(dueInDays: 2);
        await _service.CancelAsync(cancelled, Ct);

        var firstPage = await _service.ListAsync(null, page: 1, pageSize: 2, Ct);
        var secondPage = await _service.ListAsync(null, page: 2, pageSize: 2, Ct);
        var onlyNew = await _service.ListAsync(WorkOrderStatus.New, page: 1, pageSize: 20, Ct);

        Assert.Equal([urgent, cancelled], firstPage.Items.Select(j => j.Id));
        Assert.Equal([later], secondPage.Items.Select(j => j.Id));
        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal([urgent, later], onlyNew.Items.Select(j => j.Id));
    }

    private async Task<int> CreateJobAsync(int dueInDays = 1) =>
        (await _service.CreateAsync(
            new CreateWorkOrderRequest(_customer.Id, "AC is not cooling", Now.AddDays(dueInDays)), Ct)).Id;

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
