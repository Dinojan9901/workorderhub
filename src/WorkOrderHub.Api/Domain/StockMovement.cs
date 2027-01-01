using System.Text.Json.Serialization;

namespace WorkOrderHub.Api.Domain;

[JsonConverter(typeof(JsonStringEnumConverter<StockMovementType>))]
public enum StockMovementType
{
    Received,   // new parts arrived: plus
    Reserved,   // taken for a job: minus
    Released    // the job was cancelled, so the parts go back: plus
}

// One line in the stock ledger, like one line on a bank statement.
// "init" means a value can be set only when the line is made. Lines are added, never changed.
public class StockMovement
{
    public int Id { get; init; }

    public int PartId { get; init; }
    public Part? Part { get; init; }

    // Empty for parts that arrive from a supplier.
    public int? WorkOrderId { get; init; }
    public WorkOrder? WorkOrder { get; init; }

    public StockMovementType Type { get; init; }

    // Plus goes into stock, minus goes out. The stock of a part is the sum of this column.
    public int Quantity { get; init; }

    // The price at that moment. A later price change must not change the cost of an old job.
    public decimal UnitPrice { get; init; }

    public DateTime CreatedAt { get; init; }
    public required string CreatedBy { get; init; }
}
