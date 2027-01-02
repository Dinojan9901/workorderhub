using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Tests;

namespace WorkOrderHub.IntegrationTests;

// Two people change the same job at the same moment.
public class SameJobTests(SqlServerApi api)
{
    private const int Rounds = 10;

    private readonly HttpClient _client = api.CreateClientAs(UserRole.Manager);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // No luck needed here: both really read the job before either of them saves.
    [Fact]
    public async Task First_save_wins_and_the_second_person_is_told()
    {
        var job = (await _client.CreateJobsAsync(1)).Single();
        using var scopeA = api.Services.CreateScope();
        using var scopeB = api.Services.CreateScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<AppDbContext>();
        var readByA = await dbA.WorkOrders.SingleAsync(w => w.Id == job, Ct);
        var readByB = await dbB.WorkOrders.SingleAsync(w => w.Id == job, Ct);

        readByA.Description = "Changed by A";
        await dbA.SaveChangesAsync(Ct);
        readByB.Description = "Changed by B";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync(Ct));
        var saved = await _client.GetFromJsonAsync<WorkOrderResponse>($"/api/work-orders/{job}", Ct);
        Assert.Equal("Changed by A", saved!.Description);
    }

    [Fact]
    public async Task Two_cancels_at_once_give_the_parts_back_only_once()
    {
        var jobs = await _client.CreateJobsAsync(Rounds);
        var part = await _client.CreatePartAsync("CANCEL-TWICE", stock: Rounds);
        foreach (var job in jobs) (await _client.ReserveAsync(job, part)).EnsureSuccessStatusCode();

        var bothOk = 0;
        foreach (var job in jobs)
        {
            var answers = await Task.WhenAll(_client.CancelAsync(job), _client.CancelAsync(job));
            if (answers.All(a => a.StatusCode == HttpStatusCode.OK)) bothOk++;
            Assert.All(answers, a => Assert.True(a.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, $"{a.StatusCode}"));
        }

        var stock = await _client.GetStockAsync(part);
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Rounds {Rounds}: both cancels got 200 in {bothOk}, stock is now {stock} (should be {Rounds})");
        Assert.Equal((0, Rounds), (bothOk, stock));
    }

    [Fact]
    public async Task Cancelled_job_never_keeps_a_part_that_was_reserved_at_the_same_moment()
    {
        var jobs = await _client.CreateJobsAsync(Rounds);
        var part = await _client.CreatePartAsync("CANCEL-RESERVE", stock: Rounds);

        var lost = 0;
        foreach (var job in jobs)
        {
            var answers = await Task.WhenAll(_client.ReserveAsync(job, part), _client.CancelAsync(job));
            Assert.All(answers, a => Assert.True(a.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, $"{a.StatusCode}"));

            var status = (await _client.GetFromJsonAsync<WorkOrderResponse>($"/api/work-orders/{job}", Ct))!.Status;
            var held = (await _client.GetFromJsonAsync<List<JobPartResponse>>($"/api/work-orders/{job}/parts", Ct))!.Sum(p => p.Quantity);
            if (status == WorkOrderStatus.Cancelled) lost += held;
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"Rounds {Rounds}: {lost} parts stuck on a cancelled job");
        Assert.Equal(0, lost);
    }
}
