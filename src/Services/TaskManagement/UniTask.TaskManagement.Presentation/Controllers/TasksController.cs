using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniTask.TaskManagement.Application.Features.Tasks.Commands.CreateTaskRequest;
using UniTask.TaskManagement.Application.Features.Tasks.Commands.PublishTask;
using UniTask.TaskManagement.Application.Features.Tasks.Queries;
using UniTask.TaskManagement.Application.Features.Tasks.Queries.ExploreTasks;

namespace UniTask.TaskManagement.Presentation.Controllers;

[ApiController]
[Route("api/v1/tasks")]
public sealed class TasksController(
    CreateTaskRequestHandler createTaskRequestHandler,
    PublishTaskHandler publishTaskHandler,
    ExploreTasksQueryHandler exploreTasksQueryHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TaskDto>), 200)]
    public async Task<ActionResult<IReadOnlyList<TaskDto>>> ExploreTasks(CancellationToken cancellationToken)
    {
        var tasks = await exploreTasksQueryHandler.HandleAsync(
            new ExploreTasksQuery(),
            cancellationToken);

        return Ok(tasks);
    }

    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(CreateTaskResponseDto), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(422)]
    public async Task<ActionResult<CreateTaskResponseDto>> CreateTaskRequest(
        [FromBody] CreateTaskRequestDto request,
        CancellationToken cancellationToken)
    {
        var taskId = await createTaskRequestHandler.HandleAsync(
            new CreateTaskRequestCommand(request.Title, request.Description, request.Cost),
            cancellationToken);

        return Created("/api/v1/tasks", new CreateTaskResponseDto(taskId));
    }

    [HttpPost("{id:guid}/publication")]
    [Authorize]
    [ProducesResponseType(204)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    [ProducesResponseType(422)]
    public async Task<IActionResult> PublishTask(Guid id, CancellationToken cancellationToken)
    {
        await publishTaskHandler.HandleAsync(new PublishTaskCommand(id), cancellationToken);
        return NoContent();
    }
}
