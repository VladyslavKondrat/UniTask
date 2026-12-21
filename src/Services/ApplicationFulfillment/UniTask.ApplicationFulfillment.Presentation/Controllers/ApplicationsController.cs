using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CancelApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CreateApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.DeleteApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetApplicationById;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetOpenApplications;
using UniTask.ApplicationFulfillment.Application.Ports;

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
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CreateApplicationResponseDto>> CreateApplication(
        CancellationToken cancellationToken)
    {
        var requesterId = currentUser.GetRequiredUserId();
        var applicationId = await createApplicationHandler.HandleAsync(
            new CreateApplicationCommand(requesterId),
            cancellationToken);

        return CreatedAtAction(
            nameof(GetApplicationById),
            new { id = applicationId },
            new CreateApplicationResponseDto(applicationId));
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
