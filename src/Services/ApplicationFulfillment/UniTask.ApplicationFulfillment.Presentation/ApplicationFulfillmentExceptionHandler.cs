using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Presentation;

internal sealed class ApplicationFulfillmentExceptionHandler(
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not DomainException domainException)
            return false;

        var status = domainException switch
        {
            ApplicationNotFoundException => StatusCodes.Status404NotFound,
            ApplicationStateConflictException or
                ApplicationCancellationForbiddenException or
                ApplicationDeletionForbiddenException or
                ApplicationModificationForbiddenException => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status422UnprocessableEntity
        };
        var problemDetails = new ProblemDetails
        {
            Type = "about:blank",
            Title = status switch
            {
                StatusCodes.Status404NotFound => "Resource not found",
                StatusCodes.Status409Conflict => "State conflict",
                _ => "Business rule violation"
            },
            Status = status,
            Detail = domainException.Message,
            Instance = httpContext.Request.Path
        };

        problemDetails.Extensions["errorCode"] = domainException.Code;
        problemDetails.Extensions["traceId"] =
            Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
        httpContext.Response.StatusCode = status;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        });
    }
}
