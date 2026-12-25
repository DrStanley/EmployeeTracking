using EmployeeTracking.API.Extensions;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.ScreenCapture;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeTracking.API.Controllers
{
    [ApiController]
    [Route("api/screen-capture")]
    [Authorize]
    public class ScreenCaptureController : ControllerBase
    {
        private readonly IMediator _mediator;

        public ScreenCaptureController(IMediator mediator) => _mediator = mediator;

        [HttpGet("config")]
        public async Task<IActionResult> Config(CancellationToken ct)
            => Ok(await _mediator.Send(new GetScreenCaptureConfigQuery(), ct));

        [HttpPut("config")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateConfig(
            [FromBody] UpdateScreenCaptureConfigRequest request, CancellationToken ct)
            => Ok(await _mediator.Send(
                new UpdateScreenCaptureConfigCommand(request.Enabled, request.IntervalMinutes, request.ProductiveApps), ct));

        [HttpPost("frames")]
        [RequestSizeLimit(15_000_000)]
        [Authorize(Roles = "Employee,Manager")]
        public async Task<IActionResult> UploadFrame(IFormFile image, [FromForm] string? capturedAt, CancellationToken ct)
        {
            if (image == null || image.Length == 0)
                return BadRequest(new ProblemDetails { Title = "Validation failed", Detail = "A screen image is required." });

            var when = DateTimeOffset.TryParse(capturedAt, out var parsed) ? parsed : DateTimeOffset.UtcNow;
            await using var content = image.OpenReadStream();
            var proof = ReadAgentProof();
            return Ok(await _mediator.Send(new UploadScreenFrameCommand(
                User.GetEmployeeId(),
                when,
                content,
                image.ContentType ?? "image/jpeg",
                proof.DeviceId,
                proof.SignedAt,
                proof.Signature), ct));
        }

        [HttpPost("frames/batch")]
        [RequestSizeLimit(100_000_000)]
        [Authorize(Roles = "Employee,Manager")]
        public async Task<IActionResult> UploadBatch(IFormFile archive, CancellationToken ct)
        {
            if (archive == null || archive.Length == 0)
                return BadRequest(new ProblemDetails { Title = "Validation failed", Detail = "A zip archive of screen images is required." });

            await using var content = archive.OpenReadStream();
            var proof = ReadAgentProof();
            return Ok(await _mediator.Send(new UploadScreenBatchCommand(
                User.GetEmployeeId(),
                content,
                proof.DeviceId,
                proof.SignedAt,
                proof.Signature), ct));
        }

        [HttpPost("heartbeat")]
        [Authorize(Roles = "Employee,Manager")]
        public async Task<IActionResult> Heartbeat([FromBody] HeartbeatRequest request, CancellationToken ct)
        {
            await _mediator.Send(new HeartbeatCommand(
                User.GetEmployeeId(),
                request.DeviceId,
                request.Hostname,
                request.Platform,
                request.CurrentApp,
                request.Idle,
                request.SignedAt,
                request.Signature), ct);
            return NoContent();
        }

        [HttpPost("reviews")]
        [Authorize(Roles = "Employee,Manager")]
        public async Task<IActionResult> Complete(
            [FromBody] CompleteScreenReviewRequest request, CancellationToken ct)
        {
            var proof = ReadAgentProof();
            return Ok(await _mediator.Send(new CompleteScreenReviewCommand(
                User.GetEmployeeId(),
                request.StartedAt,
                request.EndedAt,
                proof.DeviceId,
                proof.SignedAt,
                proof.Signature), ct));
        }

        [HttpGet("reviews")]
        public async Task<IActionResult> Reviews(CancellationToken ct)
            => Ok(await _mediator.Send(new GetScreenReviewsQuery(
                User.GetEmployeeId(),
                User.IsInRole("Admin"),
                User.IsInRole("Manager")), ct));

        private (string? DeviceId, DateTimeOffset? SignedAt, string? Signature) ReadAgentProof()
        {
            var deviceId = Request.Headers["X-EmpTrack-Device-Id"].FirstOrDefault();
            var signature = Request.Headers["X-EmpTrack-Signature"].FirstOrDefault();
            DateTimeOffset? signedAt = DateTimeOffset.TryParse(
                Request.Headers["X-EmpTrack-Signed-At"].FirstOrDefault(), out var parsed)
                ? parsed
                : null;
            return (deviceId, signedAt, signature);
        }
    }
}
