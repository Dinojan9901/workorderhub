using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Tests;

public sealed class AppDbContextTests : IDisposable
{
    private readonly TestDatabase _database = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Times_are_still_marked_as_UTC_after_reading_them_back()
    {
        var now = new DateTime(2027, 1, 4, 8, 0, 0, DateTimeKind.Utc);
        await using (var db = _database.CreateContext())
        {
            db.WorkOrders.Add(new WorkOrder
            {
                Customer = new Customer { Name = "Test Customer", Phone = "0110000000", Address = "1 Test Street" },
                Description = "AC is not cooling",
                CreatedAt = now,
                DueAt = now.AddDays(1),
                CompletedAt = now.AddHours(2)
            });
            await db.SaveChangesAsync(Ct);
        }

        await using var fresh = _database.CreateContext();
        var saved = await fresh.WorkOrders.SingleAsync(Ct);

        Assert.Equal(now, saved.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, saved.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, saved.CompletedAt!.Value.Kind);   // also for a nullable column
    }

    [Fact]
    public async Task Database_refuses_a_second_part_with_the_same_number()
    {
        await using var db = _database.CreateContext();
        db.Parts.Add(new Part { PartNumber = "FAN-100", Name = "Fan motor", UnitPrice = 4500m });
        db.Parts.Add(new Part { PartNumber = "FAN-100", Name = "Another motor", UnitPrice = 5000m });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Database_refuses_to_delete_a_customer_who_has_a_job()
    {
        await using (var db = _database.CreateContext())
        {
            db.WorkOrders.Add(new WorkOrder
            {
                Customer = new Customer { Name = "Test Customer", Phone = "0110000000", Address = "1 Test Street" },
                Description = "Water leak"
            });
            await db.SaveChangesAsync(Ct);
        }

        await using var fresh = _database.CreateContext();
        fresh.Customers.Remove(await fresh.Customers.SingleAsync(Ct));

        await Assert.ThrowsAsync<DbUpdateException>(() => fresh.SaveChangesAsync(Ct));
    }

    public void Dispose() => _database.Dispose();
}
