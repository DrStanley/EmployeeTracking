using EmployeeTracking.Application.Commands.Auth;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class RevokeAllTokensCommandHandler
        : IRequestHandler<RevokeAllTokensCommand, Unit>
    {
        private readonly IUnitOfWork _uow;
        private readonly UserManager<ApplicationUser> _users;
        private readonly ITenantContext _tenant;

        public RevokeAllTokensCommandHandler(
            IUnitOfWork uow,
            UserManager<ApplicationUser> users,
            ITenantContext tenant)
        {
            _uow = uow;
            _users = users;
            _tenant = tenant;
        }

        public async Task<Unit> Handle(
            RevokeAllTokensCommand request, CancellationToken ct)
        {
            var companyId = _tenant.RequireCompanyId();
            var user = await _users.FindByIdAsync(request.UserId)
                ?? throw new NotFoundException("User", request.UserId);
            if (user.CompanyId != companyId)
                throw new NotFoundException("User", request.UserId);

            await _uow.RefreshTokens.RevokeAllForUserAsync(
                request.UserId,
                "Admin revoked all sessions",
                ct);

            await _uow.SaveChangesAsync(ct);
            return Unit.Value;
        }
    }
}
