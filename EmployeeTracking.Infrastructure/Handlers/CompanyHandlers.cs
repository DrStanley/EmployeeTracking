using EmployeeTracking.Application.Commands.Companies;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Identity;
using EmployeeTracking.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class ListCompaniesHandler : IRequestHandler<ListCompaniesQuery, IReadOnlyList<CompanyDto>>
    {
        private readonly IUnitOfWork _uow;
        private readonly ITenantContext _tenant;

        public ListCompaniesHandler(IUnitOfWork uow, ITenantContext tenant)
        {
            _uow = uow;
            _tenant = tenant;
        }

        public async Task<IReadOnlyList<CompanyDto>> Handle(ListCompaniesQuery request, CancellationToken ct)
        {
            EnsureSuperAdmin();
            using var bypass = _tenant.BeginBypass();
            var companies = await _uow.Companies.GetAllAsync(ct);
            return companies.Select(c => new CompanyDto(c.Id, c.Name, c.IsActive, c.CreatedAt)).ToList();
        }

        private void EnsureSuperAdmin()
        {
            if (!_tenant.IsSuperAdmin)
                throw new UnauthorizedAccessException("Only a super admin can manage companies.");
        }
    }

    public class CreateCompanyHandler : IRequestHandler<CreateCompanyCommand, CompanyDto>
    {
        private readonly IUnitOfWork _uow;
        private readonly ITenantContext _tenant;
        private readonly AppDbContext _db;

        public CreateCompanyHandler(IUnitOfWork uow, ITenantContext tenant, AppDbContext db)
        {
            _uow = uow;
            _tenant = tenant;
            _db = db;
        }

        public async Task<CompanyDto> Handle(CreateCompanyCommand request, CancellationToken ct)
        {
            if (!_tenant.IsSuperAdmin)
                throw new UnauthorizedAccessException("Only a super admin can manage companies.");

            var company = Company.Create(request.Name);
            using (_tenant.BeginBypass())
            {
                if (await _uow.Companies.GetByNameAsync(company.Name, ct) is not null)
                    throw new DomainException("A company with this name already exists.");
                await _uow.Companies.AddAsync(company, ct);
                await _uow.SaveChangesAsync(ct);
            }

            using (_tenant.UseCompany(company.Id))
            {
                _db.Departments.Add(Department.Create("General", "Default department"));
                _db.AttendancePolicies.Add(AttendancePolicy.CreateDefault("Standard Policy"));
                var now = DateOnly.FromDateTime(DateTime.UtcNow);
                var start = new DateOnly(now.Year, now.Month, 1);
                var end = start.AddMonths(1).AddDays(-1);
                _db.PayPeriods.Add(PayPeriod.Create($"{start:MMMM yyyy}", start, end));
                _db.ScreenCaptureConfigs.Add(ScreenCaptureConfig.CreateDefault());
                await _db.SaveChangesAsync(ct);
            }

            return new CompanyDto(company.Id, company.Name, company.IsActive, company.CreatedAt);
        }
    }

    public class AddCompanyAdminHandler : IRequestHandler<AddCompanyAdminCommand, CompanyAdminDto>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IUnitOfWork _uow;
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;

        public AddCompanyAdminHandler(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IUnitOfWork uow,
            AppDbContext db,
            ITenantContext tenant)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _uow = uow;
            _db = db;
            _tenant = tenant;
        }

        public async Task<CompanyAdminDto> Handle(AddCompanyAdminCommand request, CancellationToken ct)
        {
            if (!_tenant.IsSuperAdmin)
                throw new UnauthorizedAccessException("Only a super admin can manage companies.");

            Company company;
            using (_tenant.BeginBypass())
            {
                company = await _uow.Companies.GetByIdAsync(request.CompanyId, ct)
                    ?? throw new NotFoundException(nameof(Company), request.CompanyId);
                if (await _userManager.FindByEmailAsync(request.Email.Trim()) is not null)
                    throw new DomainException("An account with this email already exists.");
            }

            if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
                throw new DomainException("First and last name are required.");

            using var companyScope = _tenant.UseCompany(company.Id);

            var department = await _db.Departments.OrderBy(d => d.Name).FirstOrDefaultAsync(ct)
                ?? throw new DomainException("This company is missing a department.");
            var policy = await _db.AttendancePolicies.OrderBy(p => p.Name).FirstOrDefaultAsync(ct)
                ?? throw new DomainException("This company is missing an attendance policy.");

            var email = request.Email.Trim();
            var employee = Employee.Create(
                $"ADM-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
                request.FirstName.Trim(),
                request.LastName.Trim(),
                email,
                "Company Admin",
                department.Id,
                Guid.Empty,
                policy.Id,
                EmploymentType.FullTime);
            employee.AssignCompany(company.Id);

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmployeeId = employee.Id,
                CompanyId = company.Id
            };
            var created = await _userManager.CreateAsync(user, request.Password);
            if (!created.Succeeded)
                throw new DomainException(string.Join(", ", created.Errors.Select(e => e.Description)));

            if (!await _roleManager.RoleExistsAsync("Admin"))
                await _roleManager.CreateAsync(new IdentityRole("Admin"));
            await _userManager.AddToRoleAsync(user, "Admin");

            await _uow.Employees.AddAsync(employee, ct);
            await PtoBalances.GetOrCreateAsync(_uow, employee, PtoBalances.Today, ct);
            await _uow.SaveChangesAsync(ct);

            return new CompanyAdminDto(user.Id, company.Id, email, employee.FullName, user.AccountStatus.ToString());
        }
    }
}
