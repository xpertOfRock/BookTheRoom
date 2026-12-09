using Application.Exceptions;
using FluentValidation;
using Infrastructure.Exceptions;
using Microsoft.AspNetCore.Diagnostics;

namespace Api.Exceptions.ExceptionHandler
{
    public class CustomExceptionHandler(
        ILogger<CustomExceptionHandler> logger,
        IHostEnvironment environment) : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
        {
            // Handlers wrap errors into InvalidOperationException, so look for a known
            // exception anywhere in the InnerException chain.
            var known = FindKnownException(exception);

            var statusCode = known switch
            {
                EntityNotFoundException => StatusCodes.Status404NotFound,
                ValidationException => StatusCodes.Status400BadRequest,
                ConcurrencyConflictException => StatusCodes.Status409Conflict,
                GeocodingUnavailableException or AiUnavailableException or TranslationUnavailableException => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status500InternalServerError
            };

            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
            }
            else
            {
                logger.LogWarning("Request {Method} {Path} failed with {StatusCode}: {Message}",
                    context.Request.Method, context.Request.Path, statusCode, known!.Message);
            }

            // Internal error details are shown only in Development; clients get a generic message otherwise.
            var detail = known is not null
                ? known.Message
                : environment.IsDevelopment() ? exception.ToString() : "An unexpected error occurred.";

            var problemDetails = new ProblemDetails
            {
                Title = known?.GetType().Name ?? "InternalServerError",
                Detail = detail,
                Status = statusCode,
                Instance = context.Request.Path
            };

            problemDetails.Extensions.Add("traceId", context.TraceIdentifier);

            if (known is ValidationException validationException)
            {
                problemDetails.Extensions.Add("ValidationErrors", validationException.Message);
            }

            context.Response.StatusCode = statusCode;

            await context.Response.WriteAsJsonAsync(problemDetails, cancellationToken: cancellationToken);
            return true;
        }

        private static Exception? FindKnownException(Exception exception)
        {
            for (var current = exception; current is not null; current = current.InnerException)
            {
                if (current is EntityNotFoundException or ValidationException or ConcurrencyConflictException
                    or GeocodingUnavailableException or AiUnavailableException or TranslationUnavailableException)
                    return current;
            }

            return null;
        }
    }
}
