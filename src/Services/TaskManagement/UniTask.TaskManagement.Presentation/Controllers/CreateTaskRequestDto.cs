using System.ComponentModel.DataAnnotations;

namespace UniTask.TaskManagement.Presentation.Controllers;

public sealed record CreateTaskRequestDto
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Title { get; init; } = string.Empty;

    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Description { get; init; } = string.Empty;

    [Range(typeof(decimal), "0.01", "100000")]
    public decimal Cost { get; init; }
}

public sealed record CreateTaskResponseDto(Guid Id);

public sealed record TaskResponseDto(
    Guid Id,
    string Title,
    string Description,
    decimal Cost,
    TaskStatusResponse Status,
    Guid? AssignedExecutorId,
    DateTime CreatedAt,
    DateTime? PublishedAt,
    DateTime? AssignedAt,
    DateTime? TimeSubmitted);

public enum TaskStatusResponse
{
    Draft,
    Published,
    Assigned,
    Completed,
    Cancelled
}
