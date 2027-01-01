using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Api.Services;

// The clock comes from outside (TimeProvider), so a test can choose the time.
public class WorkOrderService(
    AppDbContext db, IWorkOrderStatusRules rules, IStockService stock, ICurrentUser user, TimeProvider clock)
    : IWorkOrderService
{
    // An expression, not a normal method: EF Core reads it and builds the SQL joins from it.
    private static readonly Expression<Func<WorkOrder, WorkOrderResponse>> ToResponse = w => new WorkOrderResponse(
        w.Id,
        w.CustomerId,
        w.Customer!.Name,
        w.TechnicianId,
        w.Technician == null ? null : w.Technician.Name,
        w.Description,
        w.Status,
        w.CreatedAt,
        w.DueAt,
        w.CompletedAt);

    private DateTime UtcNow => clock.GetUtcNow().UtcDateTime;

    public async Task<PagedResponse<WorkOrderResponse>> ListAsync(
        WorkOrderStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.WorkOrders.AsNoTracking();
        if (status is not null) query = query.Where(w => w.Status == status);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(w => w.DueAt).ThenBy(w => w.Id)   // most urgent first; Id keeps the pages stable
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);

        return new PagedResponse<WorkOrderResponse>(items, page, pageSize, totalCount);
    }

    public async Task<WorkOrderResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        await db.WorkOrders.AsNoTracking().Where(w => w.Id == id).Select(ToResponse)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw NotFound(id);

    public async Task<HistoryResponse> GetHistoryAsync(int id, CancellationToken cancellationToken)
    {
        var workOrder = await FindAsync(id, cancellationToken);
        var changes = await db.AuditEntries.AsNoTracking()
            .Where(a => a.Entity == nameof(WorkOrder) && a.EntityId == id)
            .OrderBy(a => a.Id)
            .Select(a => new ChangeResponse(a.ChangedAt, a.ChangedBy, a.Field, a.OldValue, a.NewValue))
            .ToListAsync(cancellationToken);

        return new HistoryResponse(workOrder.CreatedAt, workOrder.CreatedBy, changes);
    }

    public async Task<WorkOrderResponse> CreateAsync(
        CreateWorkOrderRequest request, CancellationToken cancellationToken)
    {
        var now = UtcNow;
        var dueAt = request.DueAt.UtcDateTime;
        if (dueAt <= now)
            throw new InvalidFieldException(nameof(request.DueAt), "The due date must be in the future.");

        if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
            throw new InvalidFieldException(
                nameof(request.CustomerId), $"Customer {request.CustomerId} does not exist.");

        var workOrder = new WorkOrder
        {
            CustomerId = request.CustomerId,
            Description = request.Description.Trim(),
            CreatedAt = now,
            CreatedBy = user.Name,
            DueAt = dueAt
        };
        db.WorkOrders.Add(workOrder);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(workOrder.Id, cancellationToken);
    }

    public async Task<WorkOrderResponse> AssignAsync(
        int id, AssignTechnicianRequest request, CancellationToken cancellationToken)
    {
        var workOrder = await FindAsync(id, cancellationToken);

        var technician = await db.Technicians.FindAsync([request.TechnicianId], cancellationToken)
            ?? throw new InvalidFieldException(
                nameof(request.TechnicianId), $"Technician {request.TechnicianId} does not exist.");
        if (!technician.IsActive)
            throw new ConflictException($"Technician {technician.Id} is not active.");

        // Already assigned: only the technician changes, so it is not a status move.
        if (workOrder.Status != WorkOrderStatus.Assigned) Move(workOrder, WorkOrderStatus.Assigned);
        workOrder.TechnicianId = technician.Id;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public Task<WorkOrderResponse> StartAsync(int id, CancellationToken cancellationToken) =>
        MoveAndSaveAsync(id, WorkOrderStatus.InProgress, cancellationToken);

    public Task<WorkOrderResponse> CompleteAsync(int id, CancellationToken cancellationToken) =>
        MoveAndSaveAsync(id, WorkOrderStatus.Completed, cancellationToken);

    public Task<WorkOrderResponse> CancelAsync(int id, CancellationToken cancellationToken) =>
        MoveAndSaveAsync(id, WorkOrderStatus.Cancelled, cancellationToken);

    private async Task<WorkOrderResponse> MoveAndSaveAsync(
        int id, WorkOrderStatus to, CancellationToken cancellationToken)
    {
        var workOrder = await FindAsync(id, cancellationToken);
        JobAccess.Check(user, workOrder);
        Move(workOrder, to);
        if (to == WorkOrderStatus.Completed) workOrder.CompletedAt = UtcNow;
        if (to == WorkOrderStatus.Cancelled) await stock.ReleaseForJobAsync(id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);   // one transaction: the status and the stock lines, or nothing
        return await GetAsync(id, cancellationToken);
    }

    // Every status change goes through here, so no path can skip the rules.
    private void Move(WorkOrder workOrder, WorkOrderStatus to)
    {
        if (!rules.CanMove(workOrder.Status, to))
            throw new ConflictException($"Work order {workOrder.Id} is {workOrder.Status} and cannot become {to}.");
        workOrder.Status = to;
    }

    private async Task<WorkOrder> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.WorkOrders.FindAsync([id], cancellationToken) ?? throw NotFound(id);

    private static NotFoundException NotFound(int id) => new($"Work order {id} does not exist.");
}
