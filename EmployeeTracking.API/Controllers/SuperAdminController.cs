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

        [HttpPost("companies")]
        public async Task<IActionResult> CreateCompany(
            [FromBody] CreateCompanyRequest request, CancellationToken ct)
        {
            var result = await _mediator.Send(new CreateCompanyCommand(request.Name), ct);
            return CreatedAtAction(nameof(Companies), result);
        }

        [HttpPost("companies/{companyId:guid}/admins")]
        public async Task<IActionResult> AddAdmin(
            Guid companyId, [FromBody] AddCompanyAdminRequest request, CancellationToken ct)
        {
            var result = await _mediator.Send(new AddCompanyAdminCommand(
                companyId, request.FirstName, request.LastName, request.Email, request.Password), ct);
            return Ok(result);
        }
    }

    public record CreateCompanyRequest(string Name);

    public record AddCompanyAdminRequest(
        string FirstName,
        string LastName,
        string Email,
        string Password);
}
