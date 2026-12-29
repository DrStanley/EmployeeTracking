using EmployeeTracking.Application.Commands.Auth;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Identity;
using EmployeeTracking.Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class RefreshTokenCommandHandler
     : IRequestHandler<RefreshTokenCommand, AuthResponse>
    {
        private readonly IJwtTokenService _jwtTokenService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUnitOfWork _uow;
        private readonly ITenantContext _tenant;

        public RefreshTokenCommandHandler(
            IJwtTokenService jwtTokenService,
            UserManager<ApplicationUser> userManager,
            IUnitOfWork uow,
            ITenantContext tenant)
        {
            _jwtTokenService = jwtTokenService;
            _userManager = userManager;
            _uow = uow;
            _tenant = tenant;
        }

        public async Task<AuthResponse> Handle(
            RefreshTokenCommand request, CancellationToken ct)
        {
            ApplicationUser user;
            IList<string> roles;
            Domain.Entities.RefreshToken storedToken;

            using (_tenant.BeginBypass())
            {
                var principal = _jwtTokenService
                    .GetPrincipalFromExpiredToken(request.AccessToken)
                    ?? throw new UnauthorizedAccessException(
                        "Invalid access token.");

                var userId = principal.FindFirst(
                    System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? throw new UnauthorizedAccessException(
                        "Invalid access token — missing user ID claim.");

                storedToken = await _uow.RefreshTokens
                    .GetByTokenAsync(TokenHasher.Hash(request.RefreshToken), ct)
                    ?? await _uow.RefreshTokens.GetByTokenAsync(request.RefreshToken, ct)
                    ?? throw new UnauthorizedAccessException(
                        "Refresh token not found.");

                if (storedToken.UserId != userId)
                    throw new UnauthorizedAccessException(
                        "Refresh token does not match the access token.");

                if (storedToken.IsExpired)
                    throw new UnauthorizedAccessException(
                        "Refresh token has expired. Please log in again.");

                if (storedToken.IsRevoked)
                {
                    await _uow.RefreshTokens.RevokeAllForUserAsync(
                        userId, "Token reuse detected — possible theft", ct);
                    await _uow.SaveChangesAsync(ct);

                    throw new UnauthorizedAccessException(
                        "Refresh token has been revoked. " +
                        "All sessions have been terminated for security.");
                }

                user = await _userManager.FindByIdAsync(userId)
                    ?? throw new UnauthorizedAccessException("User not found.");

                if (await _userManager.IsLockedOutAsync(user))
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

            IDisposable scope = roles.Contains("SuperAdmin")
                ? _tenant.BeginBypass()
                : _tenant.UseCompany(user.CompanyId!.Value);
            using (scope)
            {
                var employee = user.EmployeeId != Guid.Empty
                    ? await _uow.Employees.GetByIdAsync(user.EmployeeId, ct)
                    : null;
                var status = await AccountSuspension.ResolveLiveAsync(user, employee, _userManager, _uow, ct);
                if (status == AccountStatus.Deleted)
                    throw new UnauthorizedAccessException(AccountStatusMessages.Deleted);

                var fullName = employee?.FullName ?? user.Email!;
                var newAccessToken = _jwtTokenService.GenerateAccessToken(
                    user.Id, user.Email!, fullName, user.EmployeeId, roles, user.CompanyId);
                var newRefreshToken = _jwtTokenService.GenerateRefreshToken(user.Id);
                var rawRefreshToken = newRefreshToken.Token;
                newRefreshToken.ReplaceStoredToken(TokenHasher.Hash(rawRefreshToken));
                if (user.CompanyId is Guid companyId)
                    newRefreshToken.AssignCompany(companyId);

                storedToken.Revoke(
                    reason: "Rotated on refresh",
                    replacedByToken: newRefreshToken.Token);

                _uow.RefreshTokens.Update(storedToken);
                await _uow.RefreshTokens.AddAsync(newRefreshToken, ct);
                await _uow.SaveChangesAsync(ct);

                var until = status == AccountStatus.Suspended
                    ? AccountSuspension.EffectiveUntil(
                        user.AccountStatus, user.SuspendedUntil,
                        employee?.AccountStatus, employee?.SuspendedUntil)
                    : null;

                return new AuthResponse(
                    AccessToken: newAccessToken,
                    RefreshToken: rawRefreshToken,
                    Email: user.Email!,
                    FullName: fullName,
                    Roles: roles,
                    AccessTokenExpiresAt: DateTime.UtcNow.AddMinutes(15),
                    AccountStatus: status.ToString(),
                    SuspendedUntil: until);
            }
        }
    }
}
