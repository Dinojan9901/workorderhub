using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Services;

namespace WorkOrderHub.Api.Controllers;

[ApiController]
[Route("api/parts")]
public class PartsController(IPartService parts) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<PartResponse>>> List(CancellationToken cancellationToken) =>
        await parts.ListAsync(cancellationToken);

    [HttpGet("{id:int}")]
    [ProducesResponseType<PartResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PartResponse>> Get(int id, CancellationToken cancellationToken) =>
        await parts.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<PartResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PartResponse>> Create(
        PartRequest request, CancellationToken cancellationToken)
    {
        var part = await parts.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = part.Id }, part);   // 201 + Location header
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<PartResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PartResponse>> Update(
        int id, PartRequest request, CancellationToken cancellationToken) =>
        await parts.UpdateAsync(id, request, cancellationToken);
}
