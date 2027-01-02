using MediatR;

namespace EmployeeTracking.Application.Commands.People
{
    public record PersonAccountDto(
        string UserId,
        Guid EmployeeId,
        string Email,
        string FullName,
        string JobTitle,
        string Role,
        bool IsAdmin,
        string AccountStatus,
        DateTimeOffset? SuspendedUntil,
        DateOnly? HireDate,
        Guid? ManagerId = null,
        string? ManagerName = null);

    public record ListPeopleQuery : IRequest<IReadOnlyList<PersonAccountDto>>;

    public record SetPersonRoleRequest(string Role);

    public record SetPersonRoleCommand(string UserId, string Role) : IRequest<PersonAccountDto>;

    public record SetPersonStatusRequest(string AccountStatus, DateTimeOffset? SuspendedUntil = null);

    public record SetPersonStatusCommand(string UserId, string AccountStatus, DateTimeOffset? SuspendedUntil = null) : IRequest<PersonAccountDto>;

    public record AddPersonCommand(
        string FirstName,
        string LastName,
        string Email,
        string Password,
        string EmployeeNumber,
        string JobTitle,
        string Role,
        DateOnly? HireDate = null,
        Guid? ManagerId = null) : IRequest<PersonAccountDto>;

    public record SetPersonHireDateRequest(DateOnly HireDate);

    public record SetPersonHireDateCommand(string UserId, DateOnly HireDate) : IRequest<PersonAccountDto>;

    public record SetPersonManagerRequest(Guid? ManagerId);

    public record SetPersonManagerCommand(string UserId, Guid? ManagerId) : IRequest<PersonAccountDto>;
}
