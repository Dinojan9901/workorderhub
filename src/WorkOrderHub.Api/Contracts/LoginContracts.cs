using System.ComponentModel.DataAnnotations;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Contracts;

public record LoginRequest(
    [Required, StringLength(50)] string UserName,
    [Required, StringLength(100)] string Password);

public record LoginResponse(string AccessToken, DateTime ExpiresAt, string UserName, UserRole Role);
