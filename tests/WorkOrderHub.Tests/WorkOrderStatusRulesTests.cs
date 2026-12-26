using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Tests;

public class WorkOrderStatusRulesTests
{
    private readonly WorkOrderStatusRules _rules = new();

    [Theory]
    [InlineData(WorkOrderStatus.New, WorkOrderStatus.Assigned)]
    [InlineData(WorkOrderStatus.New, WorkOrderStatus.Cancelled)]
    [InlineData(WorkOrderStatus.Assigned, WorkOrderStatus.InProgress)]
    [InlineData(WorkOrderStatus.Assigned, WorkOrderStatus.Cancelled)]
    [InlineData(WorkOrderStatus.InProgress, WorkOrderStatus.Completed)]
    [InlineData(WorkOrderStatus.InProgress, WorkOrderStatus.Cancelled)]
    public void Allowed_moves_return_true(WorkOrderStatus from, WorkOrderStatus to)
    {
        Assert.True(_rules.CanMove(from, to));
    }

    [Theory]
    [InlineData(WorkOrderStatus.New, WorkOrderStatus.Completed)]        // no skipping steps
    [InlineData(WorkOrderStatus.New, WorkOrderStatus.New)]              // not a move
    [InlineData(WorkOrderStatus.Assigned, WorkOrderStatus.New)]         // no going back
    [InlineData(WorkOrderStatus.Completed, WorkOrderStatus.Cancelled)]  // finished is finished
    [InlineData(WorkOrderStatus.Cancelled, WorkOrderStatus.New)]
    public void Forbidden_moves_return_false(WorkOrderStatus from, WorkOrderStatus to)
    {
        Assert.False(_rules.CanMove(from, to));
    }

    // 5 x 5 = 25 pairs. If someone adds a move by mistake, this count changes.
    [Fact]
    public void Exactly_6_of_the_25_pairs_are_allowed()
    {
        var all = Enum.GetValues<WorkOrderStatus>();
        var allowed = all.SelectMany(from => all, (from, to) => _rules.CanMove(from, to)).Count(ok => ok);

        Assert.Equal(25, all.Length * all.Length);
        Assert.Equal(6, allowed);
    }
}
