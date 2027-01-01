using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Api.Auth;

// For [Authorize(Roles = ...)] on the controllers. No label means: any logged-in user.
public static class Roles
{
    public const string Manager = nameof(UserRole.Manager);
    public const string Office = nameof(UserRole.Dispatcher) + "," + nameof(UserRole.Manager);
}

// A role alone cannot answer "is this YOUR job?", because that needs the job from the database.
public static class JobAccess
{
    public static void Check(ICurrentUser user, WorkOrder job)
    {
        var allowed = user.Role switch
        {
            UserRole.Dispatcher or UserRole.Manager => true,   // a technician may phone the office
            // "is not null" matters: without it, a login without a technician would match a job without one.
            UserRole.Technician => user.TechnicianId is not null && user.TechnicianId == job.TechnicianId,
            _ => false
        };
        if (!allowed) throw new ForbiddenException($"Work order {job.Id} is not assigned to you.");
    }
}
