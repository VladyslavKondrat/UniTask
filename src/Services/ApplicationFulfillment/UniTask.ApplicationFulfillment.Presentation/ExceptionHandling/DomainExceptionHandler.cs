using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using UniTask.ApplicationFulfillment.Application.Exceptions;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Presentation.ExceptionHandling;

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

            ArgumentException =>
                (StatusCodes.Status400BadRequest, "Invalid request", "request.invalid"),

            ForbiddenAccessException ex =>
                (StatusCodes.Status403Forbidden, "Access denied", ex.Code),

            UnauthorizedAccessException =>
                (StatusCodes.Status401Unauthorized, "Valid authentication required", "security.unauthorized"),

            ApplicationNotFoundException ex =>
                (StatusCodes.Status404NotFound, "Application not found", ex.Code),

            ApplicationStateConflictException ex =>
                (StatusCodes.Status409Conflict, "Application state conflict", ex.Code),

            ApplicationCancellationForbiddenException ex =>
                (StatusCodes.Status409Conflict, "Application state conflict", ex.Code),

            ApplicationDeletionForbiddenException ex =>
                (StatusCodes.Status409Conflict, "Application state conflict", ex.Code),

            ApplicationModificationForbiddenException ex =>
                (StatusCodes.Status409Conflict, "Application state conflict", ex.Code),

            DomainException ex =>
                (StatusCodes.Status422UnprocessableEntity, "Domain rule violation", ex.Code),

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
