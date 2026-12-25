using EmployeeTracking.Application.Commands.Auth;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class LoginCommandHandler : IRequestHandler<LoginCommand, AuthResponse>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly IUnitOfWork _uow;
        private readonly ITenantContext _tenant;

        public LoginCommandHandler(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IJwtTokenService jwtTokenService,
            IUnitOfWork uow,
            ITenantContext tenant)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _jwtTokenService = jwtTokenService;
            _uow = uow;
            _tenant = tenant;
        }

        public async Task<AuthResponse> Handle(
            LoginCommand request, CancellationToken ct)
        {
            ApplicationUser user;
            IList<string> roles;
            using (_tenant.BeginBypass())
            {
                user = await _userManager.FindByEmailAsync(request.Email)
                    ?? throw new UnauthorizedAccessException("Invalid email or password.");

                var result = await _signInManager.CheckPasswordSignInAsync(
                    user, request.Password, lockoutOnFailure: true);

                if (result.IsLockedOut)
                    throw new UnauthorizedAccessException(
                        "Account is locked due to multiple failed attempts. " +
                        "Try again in 5 minutes.");

                if (!result.Succeeded)
                    throw new UnauthorizedAccessException("Invalid email or password.");

                roles = await _userManager.GetRolesAsync(user);
                if (!roles.Contains("SuperAdmin"))
                {
                    if (user.CompanyId is not Guid companyId)
                        throw new UnauthorizedAccessException("This account is not assigned to a company.");
                    var company = await _uow.Companies.GetByIdAsync(companyId, ct);
                    if (company is null || !company.IsActive)
                        throw new UnauthorizedAccessException("This company is not available.");
                }
            }

            if (roles.Contains("SuperAdmin"))
            {
                using var bypass = _tenant.BeginBypass();
                return await IssueAsync(user, roles, ct);
            }

            using var companyScope = _tenant.UseCompany(user.CompanyId!.Value);
            return await IssueAsync(user, roles, ct);
        }

        private async Task<AuthResponse> IssueAsync(
            ApplicationUser user, IList<string> roles, CancellationToken ct)
        {
            var employee = user.EmployeeId != Guid.Empty
                ? await _uow.Employees.GetByIdAsync(user.EmployeeId, ct)
                : await _uow.Employees.GetByEmailAsync(user.Email!, ct);
            var status = await AccountSuspension.ResolveLiveAsync(user, employee, _userManager, _uow, ct);
            if (status == AccountStatus.Deleted)
                throw new UnauthorizedAccessException(AccountStatusMessages.Deleted);

            var fullName = employee?.FullName ?? user.Email!;
            var accessToken = _jwtTokenService.GenerateAccessToken(
                user.Id, user.Email!, fullName, user.EmployeeId, roles, user.CompanyId);
            var refreshToken = _jwtTokenService.GenerateRefreshToken(user.Id);
            if (user.CompanyId is Guid companyId)
                refreshToken.AssignCompany(companyId);

            await _uow.RefreshTokens.RevokeAllForUserAsync(
                user.Id, "New login", ct);

            await _uow.RefreshTokens.AddAsync(refreshToken, ct);
            await _uow.SaveChangesAsync(ct);

            var until = status == AccountStatus.Suspended
                ? AccountSuspension.EffectiveUntil(
                    user.AccountStatus, user.SuspendedUntil,
                    employee?.AccountStatus, employee?.SuspendedUntil)
                : null;

            return new AuthResponse(
                AccessToken: accessToken,
                RefreshToken: refreshToken.Token,
                Email: user.Email!,
                FullName: fullName!,
                Roles: roles,
                AccessTokenExpiresAt: DateTime.UtcNow.AddMinutes(15),
                AccountStatus: status.ToString(),
                SuspendedUntil: until);
        }
    }
}
