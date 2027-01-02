namespace WorkOrderHub.Api.Domain;

// One kind of spare part. There is no stock number here on purpose:
// the stock is the sum of its StockMovements, never a number that someone edits.
public class Part : IAudited
{
    public int Id { get; set; }
    public required string PartNumber { get; set; }
    public required string Name { get; set; }
    public decimal UnitPrice { get; set; }

    // SQL Server gives the row a new number at every change. We never set it.
    public byte[] RowVersion { get; set; } = [];
}
