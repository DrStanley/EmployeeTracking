using EmployeeTracking.Application.Commands.Auth;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Domain.Common;
using MediatR;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class RegisterCommandHandler : IRequestHandler<RegisterCommand, AuthResponse>
    {
        public Task<AuthResponse> Handle(RegisterCommand request, CancellationToken ct)
            => throw new DomainException("A company admin must add your account.");
    }
}
