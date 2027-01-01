namespace WorkOrderHub.Api.Domain;

// Only classes with this label are written to the audit trail.
// User does not have it, so a password hash is never copied there.
public interface IAudited
{
    int Id { get; }
}

// One changed value: who changed what, when, from what, to what.
public class AuditEntry
{
    public int Id { get; init; }
    public required string Entity { get; init; }     // for example "WorkOrder"
    public int EntityId { get; init; }
    public required string Field { get; init; }      // for example "Status"
    public string? OldValue { get; init; }
    public string? NewValue { get; init; }
    public required string ChangedBy { get; init; }
    public DateTime ChangedAt { get; init; }
}
