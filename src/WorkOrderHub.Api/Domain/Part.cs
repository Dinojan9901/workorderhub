namespace WorkOrderHub.Api.Domain;

// One kind of spare part. There is no stock number here on purpose:
// stock will be the sum of a list of movements, never a number that someone edits.
public class Part
{
    public int Id { get; set; }
    public required string PartNumber { get; set; }
    public required string Name { get; set; }
    public decimal UnitPrice { get; set; }
}
