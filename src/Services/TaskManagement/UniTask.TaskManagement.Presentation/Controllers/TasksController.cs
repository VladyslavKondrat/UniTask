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
[Route("api/v1/tasks")]
public sealed class TasksController(
    CreateTaskRequestHandler createTaskRequestHandler,
    PublishTaskHandler publishTaskHandler,
    ExploreTasksQueryHandler exploreTasksQueryHandler,
    IIdempotencyStore idempotencyStore) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TaskDto>), 200)]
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
    [ProducesResponseType(typeof(CreateTaskResponseDto), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(422)]
    public async Task<ActionResult<CreateTaskResponseDto>> CreateTaskRequest(
        [FromBody] CreateTaskRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!IdempotencyHelper.TryGetKey(Request.Headers, out var key, out var error))
        {
            return BadRequest(CreateProblemDetails(
                StatusCodes.Status400BadRequest,
                "Invalid request",
                error!,
                "request.idempotency_key_required"));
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
        var responseBody = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await idempotencyStore.SaveAsync(
            key.ToString(),
            requestHash,
            StatusCodes.Status201Created,
            responseBody,
            cancellationToken);

        return Created("/api/v1/tasks", response);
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
        if (!IdempotencyHelper.TryGetKey(Request.Headers, out var key, out var error))
        {
            return BadRequest(CreateProblemDetails(
                StatusCodes.Status400BadRequest,
                "Invalid request",
                error!,
                "request.idempotency_key_required"));
        }

        var requestHash = IdempotencyHelper.Hash(new { id });
        var existing = await idempotencyStore.GetAsync(key.ToString(), cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestHash != requestHash)
            {
                throw new IdempotencyKeyConflictException();
            }

            Response.Headers["Idempotent-Replayed"] = "true";
            return NoContent();
        }

        await publishTaskHandler.HandleAsync(new PublishTaskCommand(id), cancellationToken);
        await idempotencyStore.SaveAsync(
            key.ToString(),
            requestHash,
            StatusCodes.Status204NoContent,
            null,
            cancellationToken);
        return NoContent();
    }

    private ProblemDetails CreateProblemDetails(
        int status,
        string title,
        string detail,
        string errorCode)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Type = $"https://unitask.local/errors/{errorCode}",
            Instance = HttpContext.Request.Path
        };
        problem.Extensions["errorCode"] = errorCode;
        return problem;
    }
}
