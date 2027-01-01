namespace WorkOrderHub.Api.Domain;

public class Technician : IAudited
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Phone { get; set; }

    // A technician who leaves is switched off, not deleted, because old jobs still point to them.
    public bool IsActive { get; set; } = true;
}
