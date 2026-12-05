using System;

namespace UniTask.TaskManagement.Application.Features.Tasks.Commands.PublishTask;

public sealed record PublishTaskCommand(Guid TaskId);
