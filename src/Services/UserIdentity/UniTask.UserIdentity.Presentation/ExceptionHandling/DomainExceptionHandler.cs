using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using UniTask.UserIdentity.Domain.Exceptions;

namespace UniTask.UserIdentity.Presentation.ExceptionHandling;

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
            InvalidCredentialsException ex =>
                (StatusCodes.Status401Unauthorized, "Authentication failed", ex.Code),

            InvalidRefreshTokenException ex =>
                (StatusCodes.Status401Unauthorized, "Invalid refresh token", ex.Code),

            RefreshTokenReuseDetectedException ex =>
                (StatusCodes.Status401Unauthorized, "Refresh token reuse detected", ex.Code),

            UnauthorizedAccessException =>
                (StatusCodes.Status401Unauthorized, "Valid authentication required", "security.unauthorized"),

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
            "Authentication or domain failure handled as HTTP {StatusCode}. ErrorCode={ErrorCode}, Path={Path}, Detail={Detail}",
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
