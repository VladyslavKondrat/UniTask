using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TaskManagement.Domain.Exceptions;

namespace UniTask.TaskManagement.Presentation;

internal sealed class TaskManagementExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<TaskManagementExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title, errorCode) = exception switch
        {
            TaskNotFoundException notFound => (404, "Task not found", notFound.Code),
            DomainException domainException => (422, "Business rule violation", domainException.Code),
            InvalidOperationException => (409, "Task state conflict", "task.state_conflict"),
            ArgumentException => (400, "Invalid request", "request.invalid"),
            _ => (0, string.Empty, string.Empty)
        };

        if (status == 0)
        {
            return false;
        }

        logger.LogInformation(exception, "Request failed with {StatusCode} and {ErrorCode}.", status, errorCode);

        var problemDetails = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = exception.Message,
            Instance = httpContext.Request.Path
        };
        problemDetails.Extensions["errorCode"] = errorCode;
        problemDetails.Extensions["traceId"] =
            Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = status;
        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        });

        return true;
    }
}
