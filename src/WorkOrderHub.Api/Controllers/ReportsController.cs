using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Services;

namespace WorkOrderHub.Api.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController(IReportService reports) : ControllerBase
{
    // Open jobs whose due date has passed, the longest waiting first.
    [HttpGet("late-jobs")]
    [Authorize(Roles = Roles.Office)]
    [ProducesResponseType<PagedResponse<LateJob>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<LateJob>>> LateJobs(
        CancellationToken cancellationToken,
        [Range(1, 100_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20) =>
        await reports.LateJobsAsync(page, pageSize, cancellationToken);

    // Cost of the parts used in completed jobs, one row for each month. "to" is not included:
    // the year 2026 is from=2026-01-01&to=2027-01-01.
    [HttpGet("parts-cost")]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<List<MonthlyPartsCost>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<MonthlyPartsCost>>> PartsCost(
        [Required] DateOnly? from, [Required] DateOnly? to, CancellationToken cancellationToken) =>
        await reports.PartsCostAsync(from!.Value, to!.Value, cancellationToken);
}
