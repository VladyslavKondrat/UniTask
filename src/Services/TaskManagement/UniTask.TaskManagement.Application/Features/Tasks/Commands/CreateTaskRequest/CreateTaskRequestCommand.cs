namespace UniTask.TaskManagement.Application.Features.Tasks.Commands.CreateTaskRequest;

public sealed record CreateTaskRequestCommand(string Title, string Description, decimal Cost);
