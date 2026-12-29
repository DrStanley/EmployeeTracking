using MediatR;

namespace EmployeeTracking.Application.Commands.Auth
{
    public record RevokeTokenCommand(
        string RefreshToken,
        string UserId
    ) : IRequest<Unit>;
}
