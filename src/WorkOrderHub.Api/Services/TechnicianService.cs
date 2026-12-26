using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Api.Services;

public class TechnicianService(AppDbContext db) : ITechnicianService
{
    public Task<List<TechnicianResponse>> ListAsync(CancellationToken cancellationToken) =>
        db.Technicians
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TechnicianResponse(t.Id, t.Name, t.Phone, t.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<TechnicianResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        ToResponse(await FindAsync(id, cancellationToken));

    public async Task<TechnicianResponse> CreateAsync(
        TechnicianRequest request, CancellationToken cancellationToken)
    {
        var technician = new Technician
        {
            Name = request.Name.Trim(),
            Phone = request.Phone.Trim(),
            IsActive = request.IsActive
        };
        db.Technicians.Add(technician);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(technician);
    }

    public async Task<TechnicianResponse> UpdateAsync(
        int id, TechnicianRequest request, CancellationToken cancellationToken)
    {
        var technician = await FindAsync(id, cancellationToken);
        technician.Name = request.Name.Trim();
        technician.Phone = request.Phone.Trim();
        technician.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(technician);
    }

    private async Task<Technician> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Technicians.FindAsync([id], cancellationToken)
        ?? throw new NotFoundException($"Technician {id} does not exist.");

    private static TechnicianResponse ToResponse(Technician t) => new(t.Id, t.Name, t.Phone, t.IsActive);
}
