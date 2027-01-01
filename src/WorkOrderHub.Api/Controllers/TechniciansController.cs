using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Services;

namespace WorkOrderHub.Api.Controllers;

[ApiController]
[Route("api/technicians")]
public class TechniciansController(ITechnicianService technicians) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<TechnicianResponse>>> List(CancellationToken cancellationToken) =>
        await technicians.ListAsync(cancellationToken);

    [HttpGet("{id:int}")]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianResponse>> Get(int id, CancellationToken cancellationToken) =>
        await technicians.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TechnicianResponse>> Create(
        TechnicianRequest request, CancellationToken cancellationToken)
    {
        var technician = await technicians.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = technician.Id }, technician);   // 201 + Location header
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianResponse>> Update(
        int id, TechnicianRequest request, CancellationToken cancellationToken) =>
        await technicians.UpdateAsync(id, request, cancellationToken);
}
