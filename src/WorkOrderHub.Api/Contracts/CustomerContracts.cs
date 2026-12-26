using System.ComponentModel.DataAnnotations;

namespace WorkOrderHub.Api.Contracts;

// [ApiController] checks these rules before the controller method runs and answers 400 by itself.
public record CustomerRequest(
    [Required, StringLength(100)] string Name,
    [Required, Phone, StringLength(20)] string Phone,
    [Required, StringLength(200)] string Address);

public record CustomerResponse(int Id, string Name, string Phone, string Address);
