using System.Net;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Tests;

namespace WorkOrderHub.IntegrationTests;

// The question every interviewer asks: many people want the last part at the same moment. What happens?
public class LastPartTests(SqlServerApi api)
{
    private const int Requests = 20;

    private readonly HttpClient _client = api.CreateClientAs(UserRole.Manager);

    [Fact]
    public async Task Only_one_of_many_requests_gets_the_last_part()
    {
        var results = await RunRoundsAsync("LAST", rounds: 5, stock: 1);

        Assert.All(results, result => Assert.Equal((1, Requests - 1, 0), result));
    }

    [Fact]
    public async Task Ten_parts_are_never_given_to_more_than_ten_jobs()
    {
        var results = await RunRoundsAsync("TEN", rounds: 3, stock: 10);

        Assert.All(results, result =>
        {
            Assert.InRange(result.Ok, 1, 10);
            Assert.Equal(Requests, result.Ok + result.Refused);   // nobody gets a 500
            Assert.Equal(10 - result.Ok, result.Stock);           // the ledger agrees with the answers
        });
    }

    // One lucky round proves nothing, so there are several, each with a new part.
    private async Task<List<(int Ok, int Refused, int Stock)>> RunRoundsAsync(string name, int rounds, int stock)
    {
        var jobs = await _client.CreateJobsAsync(Requests);
        var results = new List<(int Ok, int Refused, int Stock)>();
        for (var round = 1; round <= rounds; round++)
        {
            var partId = await _client.CreatePartAsync($"{name}-{round}", stock);

            var answers = await Task.WhenAll(jobs.Select(job => _client.ReserveAsync(job, partId)));

            var ok = answers.Count(a => a.StatusCode == HttpStatusCode.OK);
            var refused = answers.Count(a => a.StatusCode == HttpStatusCode.Conflict);
            var left = await _client.GetStockAsync(partId);
            results.Add((ok, refused, left));
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"Round {round}, stock {stock}: {ok} got the part, {refused} got 409, {Requests - ok - refused} other, stock is now {left}");
        }
        return results;
    }
}
