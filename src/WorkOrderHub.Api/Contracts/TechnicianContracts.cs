using System.ComponentModel.DataAnnotations;

namespace WorkOrderHub.Api.Contracts;

public record TechnicianRequest(
    [Required, StringLength(100)] string Name,
    [Required, Phone, StringLength(20)] string Phone,
    bool IsActive = true);

public record TechnicianResponse(int Id, string Name, string Phone, bool IsActive);
