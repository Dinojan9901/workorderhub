namespace WorkOrderHub.Api.Domain;

// One repair job: the paper job card.
public class WorkOrder : IAudited
{
    public int Id { get; set; }

    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    // Empty until a dispatcher assigns someone.
    public int? TechnicianId { get; set; }
    public Technician? Technician { get; set; }

    public required string Description { get; set; }
    public WorkOrderStatus Status { get; set; } = WorkOrderStatus.New;

    // The user name from the login. Later changes are in the audit trail.
    public string CreatedBy { get; set; } = "unknown";

    // All times are UTC.
    public DateTime CreatedAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    // SQL Server gives the row a new number at every change. We never set it.
    public byte[] RowVersion { get; set; } = [];
}
