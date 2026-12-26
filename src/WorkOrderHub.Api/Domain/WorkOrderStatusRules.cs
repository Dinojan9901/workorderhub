namespace WorkOrderHub.Api.Domain;

// The only place that knows which status can follow which.
public class WorkOrderStatusRules : IWorkOrderStatusRules
{
    // Like Record<Status, Status[]> in TypeScript.
    private static readonly Dictionary<WorkOrderStatus, WorkOrderStatus[]> AllowedMoves = new()
    {
        [WorkOrderStatus.New] = [WorkOrderStatus.Assigned, WorkOrderStatus.Cancelled],
        [WorkOrderStatus.Assigned] = [WorkOrderStatus.InProgress, WorkOrderStatus.Cancelled],
        [WorkOrderStatus.InProgress] = [WorkOrderStatus.Completed, WorkOrderStatus.Cancelled],
        [WorkOrderStatus.Completed] = [],
        [WorkOrderStatus.Cancelled] = []
    };

    public bool CanMove(WorkOrderStatus from, WorkOrderStatus to) =>
        AllowedMoves.TryGetValue(from, out var next) && next.Contains(to);
}
