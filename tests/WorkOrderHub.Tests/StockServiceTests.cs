using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;
using WorkOrderHub.Api.Services;

namespace WorkOrderHub.Tests;

// One request at a time. Many requests at once are tested on the real SQL Server.
public sealed class StockServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly AppDbContext _db;
    private readonly StockService _stock;
    private readonly WorkOrderService _workOrders;
    private readonly Part _fan = new() { PartNumber = "FAN-100", Name = "Fan motor", UnitPrice = 4500m };
    private readonly WorkOrder _job = new()
    {
        Customer = new Customer { Name = "Test Customer", Phone = "0110000000", Address = "1 Test Street" },
        Description = "AC is not cooling"
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public StockServiceTests()
    {
        _db = _database.CreateContext();
        _db.AddRange(_fan, _job);
        _db.SaveChanges();
        var user = new TestUser(UserRole.Manager);
        _stock = new StockService(_db, user, TimeProvider.System);
        _workOrders = new WorkOrderService(_db, new WorkOrderStatusRules(), _stock, user, TimeProvider.System);
    }

    [Fact]
    public async Task New_part_has_no_stock()
    {
        var stock = await _stock.GetAsync(_fan.Id, Ct);

        Assert.Equal(0, stock.Available);
        Assert.Empty(stock.Movements);
    }

    [Fact]
    public async Task Stock_is_the_sum_of_all_movements()
    {
        await ReceiveAsync(10);
        await ReceiveAsync(5);
        await ReserveAsync(3);

        var stock = await _stock.GetAsync(_fan.Id, Ct);

        Assert.Equal(12, stock.Available);
        Assert.Equal([-3, 5, 10], stock.Movements.Select(m => m.Quantity));   // newest first
        Assert.Equal(_job.Id, stock.Movements[0].WorkOrderId);
    }

    [Fact]
    public async Task Job_shows_its_parts_and_their_cost()
    {
        await ReceiveAsync(10);
        await ReserveAsync(2);

        var parts = await ReserveAsync(1);

        Assert.Equal([new JobPartResponse(_fan.Id, "FAN-100", "Fan motor", 3, 13500m)], parts);
    }

    [Fact]
    public async Task Later_price_change_does_not_change_the_cost_of_the_job()
    {
        await ReceiveAsync(10);
        await ReserveAsync(2);

        _fan.UnitPrice = 9999m;
        await _db.SaveChangesAsync(Ct);

        Assert.Equal(9000m, (await _stock.ListForJobAsync(_job.Id, Ct)).Single().Cost);
    }

    [Fact]
    public async Task Cannot_reserve_more_than_there_is()
    {
        await ReceiveAsync(2);

        var error = await Assert.ThrowsAsync<ConflictException>(() => ReserveAsync(3));

        Assert.Equal("Not enough of part FAN-100: you asked for 3, 2 left.", error.Message);
        Assert.Equal(2, (await _stock.GetAsync(_fan.Id, Ct)).Available);
    }

    [Fact]
    public async Task Cancelled_job_gives_its_parts_back_and_keeps_the_history()
    {
        await ReceiveAsync(5);
        await ReserveAsync(2);
        await ReserveAsync(1);

        await _workOrders.CancelAsync(_job.Id, Ct);

        var stock = await _stock.GetAsync(_fan.Id, Ct);
        Assert.Equal(5, stock.Available);
        Assert.Equal(5, stock.Movements.Count);   // 1 received, 2 reserved, 2 released
        Assert.Empty(await _stock.ListForJobAsync(_job.Id, Ct));
    }

    [Fact]
    public async Task Completed_job_keeps_its_parts()
    {
        await ReceiveAsync(5);
        await ReserveAsync(2);
        await FinishJobAsync();

        Assert.Equal(3, (await _stock.GetAsync(_fan.Id, Ct)).Available);
    }

    [Fact]
    public async Task Finished_job_cannot_take_more_parts()
    {
        await ReceiveAsync(5);
        await FinishJobAsync();

        await Assert.ThrowsAsync<ConflictException>(() => ReserveAsync(1));
    }

    [Fact]
    public async Task Unknown_part_or_job_is_refused()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _stock.GetAsync(999, Ct));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _stock.ReserveAsync(999, new ReservePartRequest(_fan.Id, 1), Ct));

        var error = await Assert.ThrowsAsync<InvalidFieldException>(() =>
            _stock.ReserveAsync(_job.Id, new ReservePartRequest(999, 1), Ct));
        Assert.Equal("PartId", error.Field);
    }

    private Task ReceiveAsync(int quantity) => _stock.ReceiveAsync(_fan.Id, new ReceiveStockRequest(quantity), Ct);

    private Task<List<JobPartResponse>> ReserveAsync(int quantity) =>
        _stock.ReserveAsync(_job.Id, new ReservePartRequest(_fan.Id, quantity), Ct);

    private async Task FinishJobAsync()
    {
        var technician = new Technician { Name = "Technician A", Phone = "0110000001" };
        _db.Add(technician);
        await _db.SaveChangesAsync(Ct);
        await _workOrders.AssignAsync(_job.Id, new AssignTechnicianRequest(technician.Id), Ct);
        await _workOrders.StartAsync(_job.Id, Ct);
        await _workOrders.CompleteAsync(_job.Id, Ct);
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }
}
