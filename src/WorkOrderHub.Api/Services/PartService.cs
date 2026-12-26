using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Api.Services;

public class PartService(AppDbContext db) : IPartService
{
    public Task<List<PartResponse>> ListAsync(CancellationToken cancellationToken) =>
        db.Parts
            .AsNoTracking()
            .OrderBy(p => p.PartNumber)
            .Select(p => new PartResponse(p.Id, p.PartNumber, p.Name, p.UnitPrice))
            .ToListAsync(cancellationToken);

    public async Task<PartResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        ToResponse(await FindAsync(id, cancellationToken));

    public async Task<PartResponse> CreateAsync(PartRequest request, CancellationToken cancellationToken)
    {
        var part = new Part
        {
            PartNumber = CleanNumber(request.PartNumber),
            Name = request.Name.Trim(),
            UnitPrice = CleanPrice(request.UnitPrice)
        };
        db.Parts.Add(part);
        await SaveAsync(part, cancellationToken);
        return ToResponse(part);
    }

    public async Task<PartResponse> UpdateAsync(int id, PartRequest request, CancellationToken cancellationToken)
    {
        var part = await FindAsync(id, cancellationToken);
        part.PartNumber = CleanNumber(request.PartNumber);
        part.Name = request.Name.Trim();
        part.UnitPrice = CleanPrice(request.UnitPrice);
        await SaveAsync(part, cancellationToken);
        return ToResponse(part);
    }

    private async Task SaveAsync(Part part, CancellationToken cancellationToken)
    {
        var message = $"Part number {part.PartNumber} is already used.";

        // A friendly check first. Two requests at the same moment can both pass it...
        if (await db.Parts.AnyAsync(p => p.PartNumber == part.PartNumber && p.Id != part.Id, cancellationToken))
            throw new ConflictException(message);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        // ...so the unique index in the database makes the final decision (SQL Server errors 2601 and 2627).
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException(message);
        }
    }

    private async Task<Part> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Parts.FindAsync([id], cancellationToken)
        ?? throw new NotFoundException($"Part {id} does not exist.");

    // "fan-100 " and "FAN-100" are the same part.
    private static string CleanNumber(string partNumber) => partNumber.Trim().ToUpperInvariant();

    private static decimal CleanPrice(decimal price) => decimal.Round(price, 2, MidpointRounding.AwayFromZero);

    private static PartResponse ToResponse(Part p) => new(p.Id, p.PartNumber, p.Name, p.UnitPrice);
}
