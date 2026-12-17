using EmployeeTracking.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace EmployeeTracking.API.Middleware
{
    public class ExceptionHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware> _logger;

        public ExceptionHandlingMiddleware(
            RequestDelegate next,
            ILogger<ExceptionHandlingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext ctx)
        {
            try
            {
                await _next(ctx);
            }
            catch (Exception ex)
            {
                await HandleAsync(ctx, ex);
            }
        }

        private async Task HandleAsync(HttpContext ctx, Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}",
                ctx.Request.Method, ctx.Request.Path);

            var databaseFailure = IsDatabaseFailure(ex);
            var (status, title) = databaseFailure
                ? (StatusCodes.Status503ServiceUnavailable, "Database unavailable")
                : ex switch
                {
                    NotFoundException => (404, "Resource not found"),
                    DomainException => (422, "Business rule violation"),
                    UnauthorizedAccessException => (401, "Unauthorized"),
                    FluentValidation.ValidationException
                                                => (400, "Validation failed"),
                    _ => (500, "An unexpected error occurred")
                };

            var problem = new ProblemDetails
            {
                Status = status,
                Title = title,
                // Database failures are identified without connection strings or SQL text.
                // Other 500s stay generic. Known domain exceptions can show their message.
                Detail = databaseFailure
                    ? "The service is running, but it cannot connect to the database."
                    : status == 500
                        ? "An internal error occurred. Please contact support."
                        : ex.Message
            };

            if (databaseFailure)
                problem.Extensions["code"] = "database_unavailable";

            if (ex is FluentValidation.ValidationException ve)
            {
                problem.Extensions["errors"] = ve.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(e => e.ErrorMessage).ToArray());
            }

            // Add a correlation ID so support can trace the error in logs
            var correlationId = ctx.TraceIdentifier;
            problem.Extensions["correlationId"] = correlationId;

            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/problem+json";

            await ctx.Response.WriteAsync(JsonSerializer.Serialize(problem));
        }

        private static bool IsDatabaseFailure(Exception ex)
        {
            for (var current = ex; current is not null; current = current.InnerException)
            {
                var name = current.GetType().Name;
                if (name is "SqlException" or "RetryLimitExceededException")
                    return true;

                var message = current.Message;
                if (message.Contains("SQL Server", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("Cannot open database", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("establishing a connection", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("network-related or instance-specific", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("pre-login handshake", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("transient failure", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("ConnectionString", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
