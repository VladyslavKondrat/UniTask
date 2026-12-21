using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using UniTask.TaskManagement.Application.Exceptions;
using TaskManagement.Domain.Exceptions;

namespace UniTask.TaskManagement.Presentation.ExceptionHandling;

internal sealed class DomainExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<DomainExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        (int statusCode, string title, string errorCode)? mapping = exception switch
        {
            IdempotencyKeyConflictException =>
                (StatusCodes.Status409Conflict, "Idempotency key conflict", IdempotencyKeyConflictException.ErrorCode),

            ForbiddenAccessException ex =>
                (StatusCodes.Status403Forbidden, "Access denied", ex.Code),

            UnauthorizedAccessException =>
                (StatusCodes.Status401Unauthorized, "Valid authentication required", "security.unauthorized"),

            TaskNotFoundException ex =>
                (StatusCodes.Status404NotFound, "Task not found", ex.Code),

            TaskAlreadyPublishedException ex =>
                (StatusCodes.Status409Conflict, "Task state conflict", ex.Code),

            InvalidOperationException =>
                (StatusCodes.Status409Conflict, "Task state conflict", "task.state_conflict"),

            ArgumentException =>
                (StatusCodes.Status400BadRequest, "Invalid request", "request.invalid"),

            DomainException ex =>
                (StatusCodes.Status422UnprocessableEntity, "Business rule violation", ex.Code),

            _ => null
        };

        if (mapping is null)
        {
            return false;
        }

        var (statusCode, title, errorCode) = mapping.Value;

        logger.LogWarning(
            "Domain or authorization failure handled as HTTP {StatusCode}. ErrorCode={ErrorCode}, Path={Path}, Detail={Detail}",
            statusCode,
            errorCode,
            httpContext.Request.Path,
            exception.Message);

        httpContext.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = exception.Message,
            Type = $"https://unitask.local/errors/{errorCode}"
        };
        problemDetails.Extensions["errorCode"] = errorCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception
        });
    }
}
