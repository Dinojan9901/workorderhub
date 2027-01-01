using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Services;

namespace WorkOrderHub.Api.Controllers;

[ApiController]
[Route("api")]
public class StockController(IStockService stock) : ControllerBase
{
    [HttpGet("parts/{partId:int}/stock")]
    [ProducesResponseType<StockResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StockResponse>> Get(int partId, CancellationToken cancellationToken) =>
        await stock.GetAsync(partId, cancellationToken);

    // New parts arrive from a supplier.
    [HttpPost("parts/{partId:int}/stock")]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<StockResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StockResponse>> Receive(
        int partId, ReceiveStockRequest request, CancellationToken cancellationToken) =>
        await stock.ReceiveAsync(partId, request, cancellationToken);

    [HttpGet("work-orders/{workOrderId:int}/parts")]
    [ProducesResponseType<List<JobPartResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<JobPartResponse>>> ListForJob(
        int workOrderId, CancellationToken cancellationToken) =>
        await stock.ListForJobAsync(workOrderId, cancellationToken);

    // Takes parts out of stock for one job. The answer shows everything the job holds now.
    // Any role, but a technician only for their own job: the service checks that.
    [HttpPost("work-orders/{workOrderId:int}/parts")]
    [ProducesResponseType<List<JobPartResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<List<JobPartResponse>>> Reserve(
        int workOrderId, ReservePartRequest request, CancellationToken cancellationToken) =>
        await stock.ReserveAsync(workOrderId, request, cancellationToken);
}
