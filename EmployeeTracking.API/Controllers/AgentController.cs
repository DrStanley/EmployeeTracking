using EmployeeTracking.API.Extensions;
using EmployeeTracking.Application.Agent;
using EmployeeTracking.Application.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeTracking.API.Controllers
{
    [ApiController]
    [Route("api/agent")]
    [Authorize(Roles = "Employee,Manager")]
    public class AgentController : ControllerBase
    {
        private readonly IMediator _mediator;

        public AgentController(IMediator mediator) => _mediator = mediator;

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] AgentRegisterRequest request, CancellationToken ct)
        {
            var result = await _mediator.Send(new RegisterAgentCommand(
                User.GetEmployeeId(),
                request.DeviceId,
                request.Hostname,
                request.Platform,
                request.PublicKey,
                request.SignedAt,
                request.Signature), ct);
            return Ok(new AgentRegisterResponse(result.DeviceId));
        }
    }
}
