using System;

namespace UniTask.TaskManagement.Application.Features.Tasks.Queries;

public sealed record TaskDto(
    Guid Id,
    string Title,
    string Description,
    decimal Cost,
    string Status,
    Guid? AssignedExecutorId,
    DateTime CreatedAt,
    DateTime? PublishedAt,
    DateTime? AssignedAt,
    DateTime? TimeSubmitted);
