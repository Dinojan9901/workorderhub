using System.Text.Json.Serialization;

namespace WorkOrderHub.Api.Domain;

[JsonConverter(typeof(JsonStringEnumConverter<UserRole>))]
public enum UserRole
{
    Dispatcher,   // answers the phone, creates and assigns jobs
    Technician,   // repairs things, works only on their own jobs
    Manager       // everything a dispatcher can do, plus prices, stock and staff
}

// Someone who can log in.
public class User
{
    public int Id { get; set; }

    // Always small letters, so "Manager" and "manager" are the same login.
    public required string UserName { get; set; }

    // Never the password itself. A hash cannot be turned back into the password.
    public required string PasswordHash { get; set; }

    public UserRole Role { get; set; }

    // Only for technicians: which technician is this login?
    public int? TechnicianId { get; set; }
    public Technician? Technician { get; set; }
}
