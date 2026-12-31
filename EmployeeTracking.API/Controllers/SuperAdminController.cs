using EmployeeTracking.Application.Commands.Companies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeTracking.API.Controllers
{
    [ApiController]
    [Route("api/super-admin")]
    [Authorize(Roles = "SuperAdmin")]
    public class SuperAdminController : ControllerBase
    {
        private readonly IMediator _mediator;

        public SuperAdminController(IMediator mediator) => _mediator = mediator;

        [HttpGet("companies")]
        public async Task<IActionResult> Companies(CancellationToken ct)
            => Ok(await _mediator.Send(new ListCompaniesQuery(), ct));

        [HttpGet("companies/{companyId:guid}")]
        public async Task<IActionResult> Company(Guid companyId, CancellationToken ct)
            => Ok(await _mediator.Send(new GetCompanyDetailQuery(companyId), ct));

        [HttpGet("checks")]
        public async Task<IActionResult> Checks(CancellationToken ct)
            => Ok(await _mediator.Send(new ListApplicationChecksQuery(), ct));

        [HttpPost("companies")]
        public async Task<IActionResult> CreateCompany(
            [FromBody] CreateCompanyRequest request, CancellationToken ct)
        {
            var result = await _mediator.Send(new CreateCompanyCommand(request.Name), ct);
            return CreatedAtAction(nameof(Company), new { companyId = result.Id }, result);
        }

        [HttpPost("companies/{companyId:guid}/status")]
        public async Task<IActionResult> SetStatus(
            Guid companyId, [FromBody] SetCompanyStatusRequest request, CancellationToken ct)
            => Ok(await _mediator.Send(new SetCompanyStatusCommand(companyId, request.IsActive), ct));

        [HttpPost("companies/{companyId:guid}/admins")]
        public async Task<IActionResult> AddAdmin(
            Guid companyId, [FromBody] AddCompanyAdminRequest request, CancellationToken ct)
        {
            var result = await _mediator.Send(new AddCompanyAdminCommand(
                companyId, request.FirstName, request.LastName, request.Email, request.Password), ct);
            return Ok(result);
        }

        [HttpDelete("companies/{companyId:guid}/admins/{userId}")]
        public async Task<IActionResult> RemoveAdmin(Guid companyId, string userId, CancellationToken ct)
            => Ok(await _mediator.Send(new RemoveCompanyAdminCommand(companyId, userId), ct));

        [HttpPost("impersonate")]
        public async Task<IActionResult> Impersonate(
            [FromBody] ImpersonateRequest request, CancellationToken ct)
            => Ok(await _mediator.Send(new StartImpersonationCommand(request.UserId), ct));
    }

    public record CreateCompanyRequest(string Name);

    public record SetCompanyStatusRequest(bool IsActive);

    public record AddCompanyAdminRequest(
        string FirstName,
        string LastName,
        string Email,
        string Password);

    public record ImpersonateRequest(string UserId);
}
