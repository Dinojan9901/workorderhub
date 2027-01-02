namespace WorkOrderHub.Api.Domain;

// One row of the database view dbo.LateJobs. It is only read, never saved, so it has no key.
public class LateJob
{
    public int WorkOrderId { get; init; }
    public required string CustomerName { get; init; }
    public string? TechnicianName { get; init; }
    public required string Description { get; init; }
    public WorkOrderStatus Status { get; init; }
    public DateTime DueAt { get; init; }
    public int DaysLate { get; init; }
}
