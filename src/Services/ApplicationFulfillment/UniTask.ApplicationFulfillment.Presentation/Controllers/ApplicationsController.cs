using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Application.Exceptions;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CancelApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CreateApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.DeleteApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetApplicationById;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetOpenApplications;

namespace UniTask.ApplicationFulfillment.Presentation.Controllers;

public sealed record CreateApplicationResponseDto(Guid Id);

[ApiController]
[Route("api/v1/applications")]
public sealed class ApplicationsController(
    GetOpenApplicationsQueryHandler getOpenApplicationsQueryHandler,
    GetApplicationByIdQueryHandler getApplicationByIdQueryHandler,
    CreateApplicationHandler createApplicationHandler,
    CancelApplicationHandler cancelApplicationHandler,
    DeleteApplicationHandler deleteApplicationHandler,
    IIdempotencyStore idempotencyStore,
    ICurrentUserContext currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ApplicationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ApplicationDto>>> GetOpenApplications(
        CancellationToken cancellationToken)
    {
        var applications = await getOpenApplicationsQueryHandler.HandleAsync(
            new GetOpenApplicationsQuery(),
            cancellationToken);

        return Ok(applications);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApplicationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApplicationDto>> GetApplicationById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var application = await getApplicationByIdQueryHandler.HandleAsync(
            new GetApplicationByIdQuery(id),
            cancellationToken);

        return Ok(application);
    }

    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(CreateApplicationResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateApplicationResponseDto>> CreateApplication(
        [FromBody] JsonElement request,
        CancellationToken cancellationToken)
    {
        if (!IdempotencyHelper.TryGetKey(Request.Headers, out var key, out var error))
        {
            throw new ArgumentException(error);
        }

        var requestHash = IdempotencyHelper.Hash(request);
        var existing = await idempotencyStore.GetAsync(key.ToString(), cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestHash != requestHash)
            {
                throw new IdempotencyKeyConflictException();
            }

            var replayed = JsonSerializer.Deserialize<CreateApplicationResponseDto>(
                existing.ResponseBody!,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if (replayed is null)
            {
                throw new InvalidOperationException("Stored idempotency response is invalid.");
            }

            Response.Headers["Idempotent-Replayed"] = "true";
            return new JsonResult(replayed) { StatusCode = StatusCodes.Status201Created };
        }

        var requesterId = currentUser.GetRequiredUserId();
        var applicationId = await createApplicationHandler.HandleAsync(
            new CreateApplicationCommand(requesterId),
            cancellationToken);

        var response = new CreateApplicationResponseDto(applicationId);
        var responseBody = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await idempotencyStore.SaveAsync(
            key.ToString(),
            requestHash,
            StatusCodes.Status201Created,
            responseBody,
            cancellationToken);

        return CreatedAtAction(
            nameof(GetApplicationById),
            new { id = applicationId },
            response);
    }

    [HttpPost("{id:guid}/cancellation")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelApplication(
        Guid id,
        CancellationToken cancellationToken)
    {
        await cancelApplicationHandler.HandleAsync(new CancelApplicationCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteApplication(
        Guid id,
        CancellationToken cancellationToken)
    {
        await deleteApplicationHandler.HandleAsync(new DeleteApplicationCommand(id), cancellationToken);
        return NoContent();
    }
}
