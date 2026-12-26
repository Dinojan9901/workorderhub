using System.ComponentModel.DataAnnotations;

namespace WorkOrderHub.Api.Contracts;

public record PartRequest(
    [Required, StringLength(50)] string PartNumber,
    [Required, StringLength(100)] string Name,
    [Range(0.01, 1_000_000)] decimal UnitPrice);

public record PartResponse(int Id, string PartNumber, string Name, decimal UnitPrice);
