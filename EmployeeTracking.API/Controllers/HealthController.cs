using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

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
            var databaseOk = await DatabaseIsReachableAsync(ct);
            var body = new HealthResponse
            {
                Status = databaseOk ? "ok" : "degraded",
                Api = "ok",
                Database = databaseOk ? "ok" : "unavailable",
                CheckedAt = DateTimeOffset.UtcNow
            };

            return databaseOk
                ? Ok(body)
                : StatusCode(StatusCodes.Status503ServiceUnavailable, body);
        }

        private async Task<bool> DatabaseIsReachableAsync(CancellationToken ct)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                return await _db.Database.CanConnectAsync(timeout.Token);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Health check could not reach the database.");
                return false;
            }
        }
    }
}
