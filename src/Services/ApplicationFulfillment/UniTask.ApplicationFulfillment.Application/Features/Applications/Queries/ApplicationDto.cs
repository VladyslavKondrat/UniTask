namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;

public sealed record ApplicationTaskDto(
    Guid Id,
    string Title,
    string Description,
    decimal Price,
    string Status);

public sealed record ApplicationDto(
    Guid Id,
    string Status,
    decimal TotalPrice,
    IReadOnlyList<ApplicationTaskDto> Tasks);
