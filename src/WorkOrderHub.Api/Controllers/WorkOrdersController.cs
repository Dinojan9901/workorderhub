using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Services;

namespace WorkOrderHub.Api.Controllers;

[ApiController]
[Route("api/work-orders")]
public class WorkOrdersController(IWorkOrderService workOrders) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<WorkOrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<WorkOrderResponse>>> List(
        CancellationToken cancellationToken,
        WorkOrderStatus? status = null,
        [Range(1, 100_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20) =>
        await workOrders.ListAsync(status, page, pageSize, cancellationToken);

    [HttpGet("{id:int}")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkOrderResponse>> Get(int id, CancellationToken cancellationToken) =>
        await workOrders.GetAsync(id, cancellationToken);

    // Who made this job, and who changed what.
    [HttpGet("{id:int}/history")]
    [Authorize(Roles = Roles.Office)]
    [ProducesResponseType<HistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HistoryResponse>> History(int id, CancellationToken cancellationToken) =>
        await workOrders.GetHistoryAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = Roles.Office)]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WorkOrderResponse>> Create(
        CreateWorkOrderRequest request, CancellationToken cancellationToken)
    {
        var workOrder = await workOrders.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = workOrder.Id }, workOrder);
    }

    // Each status move has its own URL. A client cannot send any status it likes.
    [HttpPost("{id:int}/assign")]
    [Authorize(Roles = Roles.Office)]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Assign(
        int id, AssignTechnicianRequest request, CancellationToken cancellationToken) =>
        await workOrders.AssignAsync(id, request, cancellationToken);

    // Start and complete: any role, but a technician only for their own job. The service checks that.
    [HttpPost("{id:int}/start")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Start(int id, CancellationToken cancellationToken) =>
        await workOrders.StartAsync(id, cancellationToken);

    [HttpPost("{id:int}/complete")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Complete(int id, CancellationToken cancellationToken) =>
        await workOrders.CompleteAsync(id, cancellationToken);

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = Roles.Office)]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Cancel(int id, CancellationToken cancellationToken) =>
        await workOrders.CancelAsync(id, cancellationToken);
}
