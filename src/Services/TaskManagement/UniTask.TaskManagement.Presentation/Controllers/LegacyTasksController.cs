using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using UniTask.TaskManagement.Application.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniTask.TaskManagement.Application.Features.Tasks.Commands.CreateTaskRequest;
using UniTask.TaskManagement.Application.Features.Tasks.Commands.PublishTask;
using UniTask.TaskManagement.Application.Features.Tasks.Queries;
using UniTask.TaskManagement.Application.Features.Tasks.Queries.ExploreTasks;
using UniTask.TaskManagement.Application.Ports;

namespace UniTask.TaskManagement.Presentation.Controllers;

[ApiController]
[Route("api/tasks")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class LegacyTasksController(
    CreateTaskRequestHandler createTaskRequestHandler,
    PublishTaskHandler publishTaskHandler,
    ExploreTasksQueryHandler exploreTasksQueryHandler,
    IIdempotencyStore idempotencyStore) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TaskResponseDto>>> ExploreTasks(CancellationToken cancellationToken)
    {
        var tasks = await exploreTasksQueryHandler.HandleAsync(
            new ExploreTasksQuery(),
            cancellationToken);

        return Ok(tasks.Select(task => new TaskResponseDto(
            task.Id,
            task.Title,
            task.Description,
            task.Cost,
            Enum.Parse<TaskStatusResponse>(task.Status),
            task.AssignedExecutorId,
            task.CreatedAt,
            task.PublishedAt,
            task.AssignedAt,
            task.TimeSubmitted)).ToList());
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<CreateTaskResponseDto>> CreateTaskRequest(
        [FromBody] CreateTaskRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!IdempotencyHelper.TryGetKey(Request.Headers, out var key, out var error))
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid request",
                Detail = error,
                Type = "https://unitask.local/errors/request.idempotency_key_required",
                Instance = HttpContext.Request.Path
            };
            problem.Extensions["errorCode"] = "request.idempotency_key_required";
            return BadRequest(problem);
        }

        var requestHash = IdempotencyHelper.Hash(request);
        var existing = await idempotencyStore.GetAsync(key.ToString(), cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestHash != requestHash)
            {
                throw new IdempotencyKeyConflictException();
            }

            Response.Headers["Idempotent-Replayed"] = "true";
            var replayed = JsonSerializer.Deserialize<CreateTaskResponseDto>(
                existing.ResponseBody!,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return replayed is null
                ? StatusCode(StatusCodes.Status500InternalServerError)
                : new JsonResult(replayed) { StatusCode = StatusCodes.Status201Created };
        }

        var taskId = await createTaskRequestHandler.HandleAsync(
            new CreateTaskRequestCommand(request.Title, request.Description, request.Cost),
            cancellationToken);

        var response = new CreateTaskResponseDto(taskId);
        await idempotencyStore.SaveAsync(
            key.ToString(),
            requestHash,
            StatusCodes.Status201Created,
            JsonSerializer.Serialize(response, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            cancellationToken);
        return CreatedAtAction(nameof(ExploreTasks), new { id = taskId }, response);
    }

    [HttpPut("{id:guid}/publish")]
    [Authorize]
    public async Task<IActionResult> PublishTask(Guid id, CancellationToken cancellationToken)
    {
        await publishTaskHandler.HandleAsync(new PublishTaskCommand(id), cancellationToken);
        return Ok();
    }
}
