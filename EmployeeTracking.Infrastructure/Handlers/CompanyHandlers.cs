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
        private readonly AppDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public ListCompaniesHandler(
            IUnitOfWork uow,
            ITenantContext tenant,
            AppDbContext db,
            UserManager<ApplicationUser> userManager)
        {
            _uow = uow;
            _tenant = tenant;
            _db = db;
            _userManager = userManager;
        }

        public async Task<IReadOnlyList<CompanyDto>> Handle(ListCompaniesQuery request, CancellationToken ct)
        {
            CompanySupport.EnsureSuperAdmin(_tenant);
            using var bypass = _tenant.BeginBypass();
            var companies = await _uow.Companies.GetAllAsync(ct);
            var employees = await _db.Employees
                .GroupBy(e => e.CompanyId)
                .Select(g => new { CompanyId = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            var users = await _userManager.Users
                .Where(u => u.CompanyId != null)
                .Select(u => new { u.Id, CompanyId = u.CompanyId!.Value })
                .ToListAsync(ct);
            var adminIds = await CompanySupport.AdminUserIdsAsync(_db, ct);

            return companies.Select(company =>
            {
                var companyUsers = users.Where(u => u.CompanyId == company.Id).ToList();
                return new CompanyDto(
                    company.Id,
                    company.Name,
                    company.IsActive,
                    company.CreatedAt,
                    employees.FirstOrDefault(e => e.CompanyId == company.Id)?.Count ?? 0,
                    companyUsers.Count(u => adminIds.Contains(u.Id)),
                    companyUsers.Count);
            }).ToList();
        }
    }

    public class GetCompanyDetailHandler : IRequestHandler<GetCompanyDetailQuery, CompanyDetailDto>
    {
        private readonly IUnitOfWork _uow;
        private readonly ITenantContext _tenant;
        private readonly AppDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public GetCompanyDetailHandler(
            IUnitOfWork uow,
            ITenantContext tenant,
            AppDbContext db,
            UserManager<ApplicationUser> userManager)
        {
            _uow = uow;
            _tenant = tenant;
            _db = db;
            _userManager = userManager;
        }

        public async Task<CompanyDetailDto> Handle(GetCompanyDetailQuery request, CancellationToken ct)
        {
            CompanySupport.EnsureSuperAdmin(_tenant);
            using var bypass = _tenant.BeginBypass();
            var company = await _uow.Companies.GetByIdAsync(request.CompanyId, ct)
                ?? throw new NotFoundException(nameof(Company), request.CompanyId);

            var employees = await _db.Employees.Where(e => e.CompanyId == company.Id).ToListAsync(ct);
            var users = await _userManager.Users.Where(u => u.CompanyId == company.Id).OrderBy(u => u.Email).ToListAsync(ct);
            var people = new List<CompanyUserDto>();
            var admins = new List<CompanyAdminDto>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                if (roles.Contains("SuperAdmin"))
                    continue;

                var employee = employees.FirstOrDefault(e => e.Id == user.EmployeeId)
                    ?? employees.FirstOrDefault(e => string.Equals(e.Email, user.Email, StringComparison.OrdinalIgnoreCase));
                var role = roles.Contains("Admin") ? "Admin" : roles.Contains("Manager") ? "Manager" : "Employee";
                var status = user.AccountStatus.ToString();
                var fullName = employee?.FullName ?? user.Email ?? user.Id;
                people.Add(new CompanyUserDto(user.Id, company.Id, user.Email ?? "", fullName, role, status, user.EmployeeId));
                if (role == "Admin")
                    admins.Add(new CompanyAdminDto(user.Id, company.Id, user.Email ?? "", fullName, status));
            }

            var checks = await CompanySupport.CompanyChecksAsync(_db, company, employees, people, ct);
            return new CompanyDetailDto(
                company.Id,
                company.Name,
                company.IsActive,
                company.CreatedAt,
                employees.Count,
                employees.Count(e => e.AccountStatus == AccountStatus.Active),
                employees.Count(e => e.AccountStatus == AccountStatus.Suspended),
                admins.Count(a => a.AccountStatus != nameof(AccountStatus.Deleted)),
                people.Count,
                admins,
                people,
                checks);
        }
    }

    public class ListApplicationChecksHandler : IRequestHandler<ListApplicationChecksQuery, IReadOnlyList<ApplicationCheckDto>>
    {
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly UserManager<ApplicationUser> _userManager;

        public ListApplicationChecksHandler(
            AppDbContext db,
            ITenantContext tenant,
            UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _tenant = tenant;
            _userManager = userManager;
        }

        public async Task<IReadOnlyList<ApplicationCheckDto>> Handle(
            ListApplicationChecksQuery request, CancellationToken ct)
        {
            CompanySupport.EnsureSuperAdmin(_tenant);
            var checks = new List<ApplicationCheckDto>();

            var canConnect = await _db.Database.CanConnectAsync(ct);
            checks.Add(canConnect
                ? new ApplicationCheckDto("Database", "ok", "The API can reach the database.")
                : new ApplicationCheckDto("Database", "fail", "The API cannot reach the database."));

            if (canConnect && _db.Database.IsRelational())
            {
                var pending = (await _db.Database.GetPendingMigrationsAsync(ct)).Count();
                checks.Add(pending == 0
                    ? new ApplicationCheckDto("Schema", "ok", "The database schema is up to date.")
                    : new ApplicationCheckDto("Schema", "fail", $"{pending} database migration(s) still need to run."));
            }

            using var bypass = _tenant.BeginBypass();
            var superAdmins = await _userManager.GetUsersInRoleAsync("SuperAdmin");
            checks.Add(superAdmins.Count > 0
                ? new ApplicationCheckDto("Super admin", "ok", "A super admin account is present.")
                : new ApplicationCheckDto("Super admin", "fail", "No super admin account is present."));

            var demo = await _db.Companies.FirstOrDefaultAsync(c => c.Id == Company.DemoId, ct);
            checks.Add(demo is not null
                ? new ApplicationCheckDto("Demo company", "ok", "The demo company is present.")
                : new ApplicationCheckDto("Demo company", "warn", "The demo company is missing."));

            var companies = await _db.Companies.ToListAsync(ct);
            var adminIds = await CompanySupport.AdminUserIdsAsync(_db, ct);
            var users = await _userManager.Users.Where(u => u.CompanyId != null).ToListAsync(ct);
            var missingAdmins = companies.Count(company =>
                !users.Any(user => user.CompanyId == company.Id
                    && adminIds.Contains(user.Id)
                    && user.AccountStatus != AccountStatus.Deleted));
            checks.Add(missingAdmins == 0
                ? new ApplicationCheckDto("Company admins", "ok", "Every company has an admin.")
                : new ApplicationCheckDto("Company admins", "warn", $"{missingAdmins} company(ies) have no active admin."));

            var inactive = companies.Count(c => !c.IsActive);
            checks.Add(inactive == 0
                ? new ApplicationCheckDto("Company status", "ok", "Every company is active.")
                : new ApplicationCheckDto("Company status", "warn", $"{inactive} company(ies) are suspended."));

            return checks;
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
            CompanySupport.EnsureSuperAdmin(_tenant);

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

            return new CompanyDto(company.Id, company.Name, company.IsActive, company.CreatedAt, 0, 0, 0);
        }
    }

    public class SetCompanyStatusHandler : IRequestHandler<SetCompanyStatusCommand, CompanyDto>
    {
        private readonly IUnitOfWork _uow;
        private readonly ITenantContext _tenant;
        private readonly AppDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public SetCompanyStatusHandler(
            IUnitOfWork uow,
            ITenantContext tenant,
            AppDbContext db,
            UserManager<ApplicationUser> userManager)
        {
            _uow = uow;
            _tenant = tenant;
            _db = db;
            _userManager = userManager;
        }

        public async Task<CompanyDto> Handle(SetCompanyStatusCommand request, CancellationToken ct)
        {
            CompanySupport.EnsureSuperAdmin(_tenant);
            using var bypass = _tenant.BeginBypass();
            var company = await _uow.Companies.GetByIdAsync(request.CompanyId, ct)
                ?? throw new NotFoundException(nameof(Company), request.CompanyId);

            if (request.IsActive) company.Activate();
            else company.Deactivate();
            await _uow.SaveChangesAsync(ct);

            var employeeCount = await _db.Employees.CountAsync(e => e.CompanyId == company.Id, ct);
            var users = await _userManager.Users.Where(u => u.CompanyId == company.Id).Select(u => u.Id).ToListAsync(ct);
            var adminIds = await CompanySupport.AdminUserIdsAsync(_db, ct);
            return new CompanyDto(
                company.Id, company.Name, company.IsActive, company.CreatedAt,
                employeeCount, users.Count(adminIds.Contains), users.Count);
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
            CompanySupport.EnsureSuperAdmin(_tenant);

            Company company;
            ApplicationUser? existing;
            using (_tenant.BeginBypass())
            {
                company = await _uow.Companies.GetByIdAsync(request.CompanyId, ct)
                    ?? throw new NotFoundException(nameof(Company), request.CompanyId);
                existing = await _userManager.FindByEmailAsync(request.Email.Trim());
            }

            if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
                throw new DomainException("First and last name are required.");

            if (existing is not null)
                return await RestoreAdminAsync(existing, company, request, ct);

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

        private async Task<CompanyAdminDto> RestoreAdminAsync(
            ApplicationUser existing, Company company, AddCompanyAdminCommand request, CancellationToken ct)
        {
            if (existing.CompanyId != company.Id || existing.AccountStatus != AccountStatus.Deleted)
                throw new DomainException("An account with this email already exists.");
            if (await _userManager.IsInRoleAsync(existing, "SuperAdmin"))
                throw new DomainException("An account with this email already exists.");

            using var companyScope = _tenant.UseCompany(company.Id);
            existing.AccountStatus = AccountStatus.Active;
            existing.SuspendedUntil = null;
            var updated = await _userManager.UpdateAsync(existing);
            if (!updated.Succeeded)
                throw new DomainException(string.Join(", ", updated.Errors.Select(e => e.Description)));

            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(existing);
                var reset = await _userManager.ResetPasswordAsync(existing, token, request.Password);
                if (!reset.Succeeded)
                    throw new DomainException(string.Join(", ", reset.Errors.Select(e => e.Description)));
            }

            if (!await _userManager.IsInRoleAsync(existing, "Admin"))
            {
                if (!await _roleManager.RoleExistsAsync("Admin"))
                    await _roleManager.CreateAsync(new IdentityRole("Admin"));
                await _userManager.AddToRoleAsync(existing, "Admin");
            }

            var employee = existing.EmployeeId != Guid.Empty
                ? await _uow.Employees.GetByIdAsync(existing.EmployeeId, ct)
                : await _uow.Employees.GetByEmailAsync(existing.Email ?? "", ct);
            if (employee is not null)
            {
                employee.Activate();
                _uow.Employees.Update(employee);
                await _uow.SaveChangesAsync(ct);
            }

            return new CompanyAdminDto(
                existing.Id, company.Id, existing.Email ?? "",
                employee?.FullName ?? existing.Email ?? existing.Id,
                existing.AccountStatus.ToString());
        }
    }

    public class RemoveCompanyAdminHandler : IRequestHandler<RemoveCompanyAdminCommand, CompanyAdminDto>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUnitOfWork _uow;
        private readonly ITenantContext _tenant;

        public RemoveCompanyAdminHandler(
            UserManager<ApplicationUser> userManager,
            IUnitOfWork uow,
            ITenantContext tenant)
        {
            _userManager = userManager;
            _uow = uow;
            _tenant = tenant;
        }

        public async Task<CompanyAdminDto> Handle(RemoveCompanyAdminCommand request, CancellationToken ct)
        {
            CompanySupport.EnsureSuperAdmin(_tenant);
            using var bypass = _tenant.BeginBypass();
            var company = await _uow.Companies.GetByIdAsync(request.CompanyId, ct)
                ?? throw new NotFoundException(nameof(Company), request.CompanyId);
            var user = await _userManager.FindByIdAsync(request.UserId)
                ?? throw new NotFoundException("Admin", request.UserId);
            if (user.CompanyId != company.Id || !await _userManager.IsInRoleAsync(user, "Admin"))
                throw new DomainException("That admin was not found for this company.");

            user.AccountStatus = AccountStatus.Deleted;
            user.SuspendedUntil = null;
            var updated = await _userManager.UpdateAsync(user);
            if (!updated.Succeeded)
                throw new DomainException(string.Join(", ", updated.Errors.Select(e => e.Description)));

            var employee = user.EmployeeId != Guid.Empty
                ? await _uow.Employees.GetByIdAsync(user.EmployeeId, ct)
                : await _uow.Employees.GetByEmailAsync(user.Email ?? "", ct);
            if (employee is not null)
            {
                employee.SetAccountStatus(AccountStatus.Deleted);
                _uow.Employees.Update(employee);
                await _uow.SaveChangesAsync(ct);
            }

            return new CompanyAdminDto(
                user.Id, company.Id, user.Email ?? "",
                employee?.FullName ?? user.Email ?? user.Id,
                user.AccountStatus.ToString());
        }
    }

    public class StartImpersonationHandler : IRequestHandler<StartImpersonationCommand, ImpersonationSessionDto>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUnitOfWork _uow;
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;

        public StartImpersonationHandler(
            UserManager<ApplicationUser> userManager,
            IUnitOfWork uow,
            AppDbContext db,
            ITenantContext tenant)
        {
            _userManager = userManager;
            _uow = uow;
            _db = db;
            _tenant = tenant;
        }

        public async Task<ImpersonationSessionDto> Handle(StartImpersonationCommand request, CancellationToken ct)
        {
            CompanySupport.EnsureSuperAdmin(_tenant);
            using var bypass = _tenant.BeginBypass();
            var user = await _userManager.FindByIdAsync(request.UserId)
                ?? throw new NotFoundException("User", request.UserId);
            if (user.AccountStatus == AccountStatus.Deleted)
                throw new DomainException("A deleted account cannot be opened.");
            var roles = await _userManager.GetRolesAsync(user);
            if (roles.Contains("SuperAdmin"))
                throw new DomainException("A super admin account cannot be opened as a support session.");
            if (user.CompanyId is not Guid companyId)
                throw new DomainException("That account is not assigned to a company.");

            var company = await _uow.Companies.GetByIdAsync(companyId, ct)
                ?? throw new NotFoundException(nameof(Company), companyId);
            var employee = user.EmployeeId != Guid.Empty
                ? await _db.Employees.FirstOrDefaultAsync(e => e.Id == user.EmployeeId, ct)
                : await _db.Employees.FirstOrDefaultAsync(e => e.Email == user.Email, ct);

            return new ImpersonationSessionDto(
                user.Id,
                user.Email ?? "",
                employee?.FullName ?? user.Email ?? user.Id,
                user.EmployeeId,
                company.Id,
                company.Name,
                roles.ToList(),
                user.AccountStatus.ToString());
        }
    }

    internal static class CompanySupport
    {
        public static void EnsureSuperAdmin(ITenantContext tenant)
        {
            if (!tenant.IsSuperAdmin)
                throw new UnauthorizedAccessException("Only a super admin can manage companies.");
        }

        public static async Task<HashSet<string>> AdminUserIdsAsync(AppDbContext db, CancellationToken ct)
        {
            var adminRoleId = await db.Roles.Where(r => r.Name == "Admin").Select(r => r.Id).FirstOrDefaultAsync(ct);
            if (adminRoleId is null)
                return new HashSet<string>();
            var ids = await db.UserRoles.Where(ur => ur.RoleId == adminRoleId).Select(ur => ur.UserId).ToListAsync(ct);
            return ids.ToHashSet();
        }

        public static async Task<IReadOnlyList<CompanyCheckDto>> CompanyChecksAsync(
            AppDbContext db,
            Company company,
            IReadOnlyList<Employee> employees,
            IReadOnlyList<CompanyUserDto> users,
            CancellationToken ct)
        {
            var checks = new List<CompanyCheckDto>
            {
                company.IsActive
                    ? new CompanyCheckDto("Company status", "ok", "This company is active.")
                    : new CompanyCheckDto("Company status", "fail", "This company is suspended. People cannot sign in.")
            };

            var hasDepartment = await db.Departments.AnyAsync(d => d.CompanyId == company.Id, ct);
            checks.Add(hasDepartment
                ? new CompanyCheckDto("Department", "ok", "A department is set up.")
                : new CompanyCheckDto("Department", "fail", "This company is missing a department."));

            var hasPolicy = await db.AttendancePolicies.AnyAsync(p => p.CompanyId == company.Id, ct);
            checks.Add(hasPolicy
                ? new CompanyCheckDto("Attendance policy", "ok", "An attendance policy is set up.")
                : new CompanyCheckDto("Attendance policy", "fail", "This company is missing an attendance policy."));

            var hasPayPeriod = await db.PayPeriods.AnyAsync(p => p.CompanyId == company.Id, ct);
            checks.Add(hasPayPeriod
                ? new CompanyCheckDto("Pay period", "ok", "A pay period is set up.")
                : new CompanyCheckDto("Pay period", "warn", "This company has no pay period."));

            var hasCapture = await db.ScreenCaptureConfigs.AnyAsync(c => c.CompanyId == company.Id, ct);
            checks.Add(hasCapture
                ? new CompanyCheckDto("Screen capture", "ok", "Screen capture settings are present.")
                : new CompanyCheckDto("Screen capture", "warn", "Screen capture settings are missing."));

            var activeAdmins = users.Count(u => u.Role == "Admin" && u.AccountStatus != nameof(AccountStatus.Deleted));
            checks.Add(activeAdmins > 0
                ? new CompanyCheckDto("Admins", "ok", $"{activeAdmins} admin account(s) can manage this company.")
                : new CompanyCheckDto("Admins", "fail", "This company has no active admin."));

            var usersWithoutEmployee = users.Count(user =>
                employees.All(employee =>
                    employee.Id != user.EmployeeId
                    && !string.Equals(employee.Email, user.Email, StringComparison.OrdinalIgnoreCase)));
            checks.Add(usersWithoutEmployee == 0
                ? new CompanyCheckDto("Accounts", "ok", "Every account is linked to an employee record.")
                : new CompanyCheckDto("Accounts", "warn", $"{usersWithoutEmployee} account(s) have no employee record."));

            return checks;
        }
    }
}
