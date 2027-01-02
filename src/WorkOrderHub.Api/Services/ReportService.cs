using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Api.Services;

public interface IReportService
{
    Task<PagedResponse<LateJob>> LateJobsAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<List<MonthlyPartsCost>> PartsCostAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

// The work is done in SQL: a view and a stored procedure. This class only calls them.
public class ReportService(AppDbContext db) : IReportService
{
    public async Task<PagedResponse<LateJob>> LateJobsAsync(
        int page, int pageSize, CancellationToken cancellationToken)
    {
        var totalCount = await db.LateJobs.CountAsync(cancellationToken);
        var items = await db.LateJobs
            .OrderBy(j => j.DueAt).ThenBy(j => j.WorkOrderId)   // the latest job (longest waiting) first
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<LateJob>(items, page, pageSize, totalCount);
    }

    public Task<List<MonthlyPartsCost>> PartsCostAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (to <= from) throw new InvalidFieldException(nameof(to), "The end must be after the start.");

        // This looks like text, but EF Core sends {from} and {to} as parameters. So no SQL injection.
        return db.Database
            .SqlQuery<MonthlyPartsCost>($"EXEC dbo.MonthlyPartsCost @From = {from}, @To = {to}")
            .ToListAsync(cancellationToken);
    }
}
