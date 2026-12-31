using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace EmployeeTracking.API.Controllers
{
    /// <summary>Public health check used by the app and hosting probes.</summary>
    [ApiController]
    [AllowAnonymous]
    [DisableRateLimiting]
    [Route("api/[controller]")]
    [Route("health")]
    public class HealthController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly ILogger<HealthController> _logger;

        public HealthController(AppDbContext db, ILogger<HealthController> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>Report whether the API is running and the database is reachable.</summary>
        /// <remarks>
        ///
        /// **Responses:**
        /// - `200` API and database are available
        /// - `503` API is running, but the database cannot be reached
        ///
        /// If the server process is down, this endpoint will not respond at all.
        /// </remarks>
        [HttpGet]
        [ProducesResponseType(typeof(HealthResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HealthResponse), StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> Get(CancellationToken ct)
        {
            var database = await CheckDatabaseAsync(ct);
            var body = new HealthResponse
            {
                Status = database.Ok ? "ok" : "degraded",
                Api = "ok",
                Database = database.Status,
                PendingMigrations = database.PendingMigrations,
                CheckedAt = DateTimeOffset.UtcNow
            };

            return database.Ok
                ? Ok(body)
                : StatusCode(StatusCodes.Status503ServiceUnavailable, body);
        }

        private async Task<(bool Ok, string Status, int PendingMigrations)> CheckDatabaseAsync(CancellationToken ct)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(8));

                if (!await _db.Database.CanConnectAsync(timeout.Token))
                    return (false, "unavailable", 0);

                var pending = 0;
                if (_db.Database.IsRelational())
                    pending = (await _db.Database.GetPendingMigrationsAsync(timeout.Token)).Count();

                if (pending > 0)
                    return (false, "schema_outdated", pending);

                // Login loads the full user row, including company tenancy columns.
                // Selecting only Id can succeed while sign-in still fails.
                _ = await _db.Users
                    .IgnoreQueryFilters()
                    .Select(user => new
                    {
                        user.Id,
                        user.CompanyId,
                        user.AccountStatus,
                        user.SuspendedUntil,
                        user.EmployeeId
                    })
                    .FirstOrDefaultAsync(timeout.Token);

                _ = await _db.Companies
                    .IgnoreQueryFilters()
                    .Select(company => new { company.Id, company.IsActive, company.CompanyId })
                    .FirstOrDefaultAsync(timeout.Token);

                return (true, "ok", 0);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Health check could not query the database.");
                return (false, "query_failed", 0);
            }
        }
    }
}
