using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Api.Services;

public class StockService(AppDbContext db, ICurrentUser user, TimeProvider clock) : IStockService
{
    private const int NewestMovements = 50;
    private const int MaxAttempts = 5;

    public async Task<StockResponse> GetAsync(int partId, CancellationToken cancellationToken)
    {
        var part = await FindPartAsync(partId, cancellationToken);
        var available = await AvailableAsync(partId, cancellationToken);
        var movements = await db.StockMovements.AsNoTracking()
            .Where(m => m.PartId == partId)
            .OrderByDescending(m => m.Id)
            .Take(NewestMovements)
            .Select(m => new StockMovementResponse(m.Id, m.Type, m.Quantity, m.WorkOrderId, m.CreatedAt, m.CreatedBy))
            .ToListAsync(cancellationToken);

        return new StockResponse(part.Id, part.PartNumber, available, movements);
    }

    public async Task<StockResponse> ReceiveAsync(
        int partId, ReceiveStockRequest request, CancellationToken cancellationToken)
    {
        var part = await FindPartAsync(partId, cancellationToken);
        AddMovement(part.Id, null, StockMovementType.Received, request.Quantity, part.UnitPrice);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(partId, cancellationToken);
    }

    public async Task<List<JobPartResponse>> ListForJobAsync(int workOrderId, CancellationToken cancellationToken)
    {
        await FindJobAsync(workOrderId, cancellationToken);

        // Reserved lines are minus and released lines are plus, so the job holds the opposite of the sum.
        return await db.StockMovements.AsNoTracking()
            .Where(m => m.WorkOrderId == workOrderId)
            .GroupBy(m => new { m.PartId, m.Part!.PartNumber, m.Part.Name })
            .Where(g => g.Sum(m => m.Quantity) != 0)   // all given back: nothing to show
            .OrderBy(g => g.Key.PartNumber)
            .Select(g => new JobPartResponse(
                g.Key.PartId, g.Key.PartNumber, g.Key.Name,
                -g.Sum(m => m.Quantity),
                -g.Sum(m => m.Quantity * m.UnitPrice)))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<JobPartResponse>> ReserveAsync(
        int workOrderId, ReservePartRequest request, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await TryReserveAsync(workOrderId, request, cancellationToken);
                return await ListForJobAsync(workOrderId, cancellationToken);
            }
            // Somebody changed this part or this job between our read and our save, so nothing was saved.
            // Forget what we read and start again with fresh numbers. After the last attempt the client gets a 409.
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task TryReserveAsync(
        int workOrderId, ReservePartRequest request, CancellationToken cancellationToken)
    {
        // The order matters: first read the rows with their versions, then count the stock.
        // If somebody takes a part after our count, the version we hold is old and our save is refused.
        var workOrder = await FindJobAsync(workOrderId, cancellationToken);
        JobAccess.Check(user, workOrder);
        if (workOrder.Status is WorkOrderStatus.Completed or WorkOrderStatus.Cancelled)
            throw new ConflictException($"Work order {workOrderId} is {workOrder.Status}. It cannot take parts.");

        var part = await db.Parts.FindAsync([request.PartId], cancellationToken)
            ?? throw new InvalidFieldException(nameof(request.PartId), $"Part {request.PartId} does not exist.");

        var available = await AvailableAsync(part.Id, cancellationToken);
        if (available < request.Quantity)
            throw new ConflictException(
                $"Not enough of part {part.PartNumber}: you asked for {request.Quantity}, {available} left.");

        AddMovement(part.Id, workOrderId, StockMovementType.Reserved, -request.Quantity, part.UnitPrice);

        // A new stock line does not change the part or the job, so their versions would stay the same.
        // Saving the same value again makes SQL Server check the old version and give a new one.
        db.Entry(part).Property(p => p.Name).IsModified = true;
        db.Entry(workOrder).Property(w => w.Status).IsModified = true;   // it may be cancelled right now
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ReleaseForJobAsync(int workOrderId, CancellationToken cancellationToken)
    {
        var reserved = await db.StockMovements.AsNoTracking()
            .Where(m => m.WorkOrderId == workOrderId && m.Type == StockMovementType.Reserved)
            .ToListAsync(cancellationToken);

        // One plus line for each minus line. The old lines stay, so the history is complete.
        foreach (var line in reserved)
            AddMovement(line.PartId, workOrderId, StockMovementType.Released, -line.Quantity, line.UnitPrice);
    }

    private Task<int> AvailableAsync(int partId, CancellationToken cancellationToken) =>
        db.StockMovements.Where(m => m.PartId == partId).SumAsync(m => m.Quantity, cancellationToken);

    private void AddMovement(int partId, int? workOrderId, StockMovementType type, int quantity, decimal unitPrice) =>
        db.StockMovements.Add(new StockMovement
        {
            PartId = partId,
            WorkOrderId = workOrderId,
            Type = type,
            Quantity = quantity,
            UnitPrice = unitPrice,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
            CreatedBy = user.Name
        });

    private async Task<Part> FindPartAsync(int id, CancellationToken cancellationToken) =>
        await db.Parts.FindAsync([id], cancellationToken)
        ?? throw new NotFoundException($"Part {id} does not exist.");

    private async Task<WorkOrder> FindJobAsync(int id, CancellationToken cancellationToken) =>
        await db.WorkOrders.FindAsync([id], cancellationToken)
        ?? throw new NotFoundException($"Work order {id} does not exist.");
}
