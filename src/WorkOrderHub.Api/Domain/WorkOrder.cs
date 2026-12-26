namespace WorkOrderHub.Api.Domain;

// One repair job: the paper job card.
public class WorkOrder
{
    public int Id { get; set; }

    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    // Empty until a dispatcher assigns someone.
    public int? TechnicianId { get; set; }
    public Technician? Technician { get; set; }

    public required string Description { get; set; }
    public WorkOrderStatus Status { get; set; } = WorkOrderStatus.New;

    // All times are UTC.
    public DateTime CreatedAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
