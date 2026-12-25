using MediatR;

namespace EmployeeTracking.Application.Commands.Companies
{
    public record CompanyDto(Guid Id, string Name, bool IsActive, DateTimeOffset CreatedAt);

    public record CompanyAdminDto(
        string UserId,
        Guid CompanyId,
        string Email,
        string FullName,
        string AccountStatus);

    public record ListCompaniesQuery : IRequest<IReadOnlyList<CompanyDto>>;

    public record CreateCompanyCommand(string Name) : IRequest<CompanyDto>;

    public record AddCompanyAdminCommand(
        Guid CompanyId,
        string FirstName,
        string LastName,
        string Email,
        string Password) : IRequest<CompanyAdminDto>;
}
