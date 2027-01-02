using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WorkOrderHub.Api.Data;
using WorkOrderHub.IntegrationTests;
using WorkOrderHub.Tests;
using Xunit.Sdk;
using Xunit.v3;

// One API and one database for all tests in this project.
[assembly: AssemblyFixture(typeof(SqlServerApi))]

// One test after the other. They share one database, and a test about 20 requests at the same moment
// must not be mixed with the requests of another test.
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace WorkOrderHub.IntegrationTests;

// Starts the real API in memory and uses the real SQL Server, but a separate database.
// The tests never touch the data you see when you run the app.
public class SqlServerApi : WebApplicationFactory<Program>
{
    private const string TestDatabase = "WorkOrderHub_Tests";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Key", TestLogin.Key);
        builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>((provider, options) =>
                options.UseSqlServer(TestConnection(provider.GetRequiredService<IConfiguration>()))));
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        // Safety: this deletes a database, so make sure it is the test one.
        if (database.GetDbConnection().Database != TestDatabase)
            throw new InvalidOperationException("The tests are connected to the wrong database.");
        database.EnsureDeleted();
        database.Migrate();   // the same migrations as in production, so they are tested too
        return host;
    }

    private static string TestConnection(IConfiguration configuration) =>
        new SqlConnectionStringBuilder(configuration.GetConnectionString("Default"))
        {
            InitialCatalog = TestDatabase,
            ConnectTimeout = 60   // the default of 15 seconds is too short on a PC with little free memory
        }.ConnectionString;
}
