using System.ComponentModel.DataAnnotations;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Contracts;

public record ReceiveStockRequest([Range(1, 100_000)] int Quantity);

public record ReservePartRequest(
    [Range(1, int.MaxValue)] int PartId,
    [Range(1, 100_000)] int Quantity);

// Available is the sum of all movements. Movements shows only the newest ones.
public record StockResponse(
    int PartId, string PartNumber, int Available, IReadOnlyList<StockMovementResponse> Movements);

public record StockMovementResponse(
    int Id, StockMovementType Type, int Quantity, int? WorkOrderId, DateTime CreatedAt, string CreatedBy);

public record JobPartResponse(int PartId, string PartNumber, string Name, int Quantity, decimal Cost);
