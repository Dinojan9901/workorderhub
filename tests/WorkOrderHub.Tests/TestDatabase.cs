using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using WorkOrderHub.Api.Data;

namespace WorkOrderHub.Tests;

// A real SQLite database that lives in memory for one test. It is fast and needs no Docker.
// It is not SQL Server: tests on the real SQL Server come with parts reservation.
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public TestDatabase()
    {
        _connection.Open();   // the database exists only while this connection is open
        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    // Use a new context to check what was really saved, not what an old context remembers.
    public AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection)
            .ReplaceService<IModelCustomizer, SqliteRowVersion>().Options);

    public void Dispose() => _connection.Dispose();
}
