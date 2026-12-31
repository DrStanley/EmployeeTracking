using MediatR;

namespace EmployeeTracking.Application.Commands.Companies
{
    public record CompanyDto(
        Guid Id,
        string Name,
        bool IsActive,
        DateTimeOffset CreatedAt,
        int EmployeeCount,
        int AdminCount,
        int UserCount);

    public record CompanyAdminDto(
        string UserId,
        Guid CompanyId,
        string Email,
        string FullName,
        string AccountStatus);

    public record CompanyUserDto(
        string UserId,
        Guid CompanyId,
        string Email,
        string FullName,
        string Role,
        string AccountStatus,
        Guid EmployeeId);

    public record CompanyCheckDto(
        string Name,
        string Status,
        string Detail);

    public record CompanyDetailDto(
        Guid Id,
        string Name,
        bool IsActive,
        DateTimeOffset CreatedAt,
        int EmployeeCount,
        int ActiveEmployeeCount,
        int SuspendedEmployeeCount,
        int AdminCount,
        int UserCount,
        IReadOnlyList<CompanyAdminDto> Admins,
        IReadOnlyList<CompanyUserDto> Users,
        IReadOnlyList<CompanyCheckDto> Checks);

    public record ApplicationCheckDto(
        string Name,
        string Status,
        string Detail);

    public record ImpersonationSessionDto(
        string UserId,
        string Email,
        string FullName,
        Guid EmployeeId,
        Guid CompanyId,
        string CompanyName,
        IReadOnlyList<string> Roles,
        string AccountStatus);

    public record ListCompaniesQuery : IRequest<IReadOnlyList<CompanyDto>>;

    public record GetCompanyDetailQuery(Guid CompanyId) : IRequest<CompanyDetailDto>;

    public record ListApplicationChecksQuery : IRequest<IReadOnlyList<ApplicationCheckDto>>;

    public record CreateCompanyCommand(string Name) : IRequest<CompanyDto>;

    public record SetCompanyStatusCommand(Guid CompanyId, bool IsActive) : IRequest<CompanyDto>;

    public record AddCompanyAdminCommand(
        Guid CompanyId,
        string FirstName,
        string LastName,
        string Email,
        string Password) : IRequest<CompanyAdminDto>;

    public record RemoveCompanyAdminCommand(Guid CompanyId, string UserId) : IRequest<CompanyAdminDto>;

    public record StartImpersonationCommand(string UserId) : IRequest<ImpersonationSessionDto>;
}
