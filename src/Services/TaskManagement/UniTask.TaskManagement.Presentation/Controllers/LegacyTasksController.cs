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
[Route("api/tasks")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class LegacyTasksController(
    CreateTaskRequestHandler createTaskRequestHandler,
    PublishTaskHandler publishTaskHandler,
    ExploreTasksQueryHandler exploreTasksQueryHandler) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TaskDto>>> ExploreTasks(CancellationToken cancellationToken)
    {
        var tasks = await exploreTasksQueryHandler.HandleAsync(
            new ExploreTasksQuery(),
            cancellationToken);

        return Ok(tasks);
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<CreateTaskResponseDto>> CreateTaskRequest(
        [FromBody] CreateTaskRequestDto request,
        CancellationToken cancellationToken)
    {
        var taskId = await createTaskRequestHandler.HandleAsync(
            new CreateTaskRequestCommand(request.Title, request.Description, request.Cost),
            cancellationToken);

        return CreatedAtAction(nameof(ExploreTasks), new { id = taskId }, new CreateTaskResponseDto(taskId));
    }

    [HttpPut("{id:guid}/publish")]
    [Authorize]
    public async Task<IActionResult> PublishTask(Guid id, CancellationToken cancellationToken)
    {
        await publishTaskHandler.HandleAsync(new PublishTaskCommand(id), cancellationToken);
        return Ok();
    }
}
