using System.ComponentModel.DataAnnotations;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Contracts;

// DateTimeOffset keeps the caller's time zone, so 10:00+05:30 is saved as 04:30 UTC.
public record CreateWorkOrderRequest(
    [Range(1, int.MaxValue)] int CustomerId,
    [Required, StringLength(500)] string Description,
    DateTimeOffset DueAt);

public record AssignTechnicianRequest([Range(1, int.MaxValue)] int TechnicianId);

public record WorkOrderResponse(
    int Id,
    int CustomerId,
    string CustomerName,
    int? TechnicianId,
    string? TechnicianName,
    string Description,
    WorkOrderStatus Status,
    DateTime CreatedAt,
    DateTime DueAt,
    DateTime? CompletedAt);

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
