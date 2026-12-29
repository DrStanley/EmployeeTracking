using EmployeeTracking.Application.Commands.Auth;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class ForgotPasswordCommandHandler : IRequestHandler<ForgotPasswordCommand, Unit>
    {
        private readonly UserManager<ApplicationUser> _users;
        private readonly IEmailService _email;
        private readonly IConfiguration _config;
        private readonly ILogger<ForgotPasswordCommandHandler> _logger;
        private readonly ITenantContext _tenant;

        public ForgotPasswordCommandHandler(
            UserManager<ApplicationUser> users,
            IEmailService email,
            IConfiguration config,
            ILogger<ForgotPasswordCommandHandler> logger,
            ITenantContext tenant)
        {
            _users = users;
            _email = email;
            _config = config;
            _logger = logger;
            _tenant = tenant;
        }

        public async Task<Unit> Handle(ForgotPasswordCommand request, CancellationToken ct)
        {
            using var bypass = _tenant.BeginBypass();
            var user = await _users.FindByEmailAsync(request.Email);
            if (user is null || string.IsNullOrWhiteSpace(user.Email) || user.AccountStatus == AccountStatus.Deleted)
                return Unit.Value;

            var token = await _users.GeneratePasswordResetTokenAsync(user);
            var frontend = _config["App:FrontendUrl"] ?? "http://localhost:4200";
            var link = $"{frontend.TrimEnd('/')}/reset-password?email={Uri.EscapeDataString(user.Email)}&token={Uri.EscapeDataString(token)}";
            var result = await _email.SendAsync(new EmailMessages(
                user.Email,
                "Reset your EmpTrack password",
                $"<p>Use this link to choose a new password. It expires with your account's reset token.</p><p><a href=\"{link}\">Reset password</a></p>",
                $"Reset your password: {link}"), ct);

            if (!result.Success)
                _logger.LogWarning("Password reset email failed for {Email}: {Error}", user.Email, result.Error);

            return Unit.Value;
        }
    }

    public class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, Unit>
    {
        private readonly UserManager<ApplicationUser> _users;
        private readonly ITenantContext _tenant;
        private readonly IUnitOfWork _uow;

        public ResetPasswordCommandHandler(
            UserManager<ApplicationUser> users, ITenantContext tenant, IUnitOfWork uow)
        {
            _users = users;
            _tenant = tenant;
            _uow = uow;
        }

        public async Task<Unit> Handle(ResetPasswordCommand request, CancellationToken ct)
        {
            using var bypass = _tenant.BeginBypass();
            var user = await _users.FindByEmailAsync(request.Email);
            if (user is null || user.AccountStatus == AccountStatus.Deleted)
                throw new DomainException("This reset link is invalid or has expired.");
            var result = await _users.ResetPasswordAsync(user, request.Token, request.NewPassword);
            if (!result.Succeeded)
                throw new DomainException(string.Join(" ", result.Errors.Select(error => error.Description)));
            await _uow.RefreshTokens.RevokeAllForUserAsync(user.Id, "Password reset", ct);
            await _uow.SaveChangesAsync(ct);
            return Unit.Value;
        }
    }
}
