using EmployeeTracking.Application.Commands.People;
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
    public class ListPeopleHandler : IRequestHandler<ListPeopleQuery, IReadOnlyList<PersonAccountDto>>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;

        public ListPeopleHandler(UserManager<ApplicationUser> userManager, AppDbContext db, ITenantContext tenant)
        {
            _userManager = userManager;
            _db = db;
            _tenant = tenant;
        }

        public async Task<IReadOnlyList<PersonAccountDto>> Handle(ListPeopleQuery request, CancellationToken ct)
        {
            CompanyPeople.RequireCompanyAdmin(_tenant);
            var companyId = _tenant.RequireCompanyId();
            await ManagerAssignments.AssignDefaultsAsync(_db, _userManager, companyId, ct);
            var users = await _userManager.Users
                .Where(u => u.CompanyId == companyId)
                .OrderBy(u => u.Email)
                .ToListAsync(ct);
            var employees = await _db.Employees.ToListAsync(ct);
            var people = new List<PersonAccountDto>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                if (roles.Contains("SuperAdmin"))
                    continue;
                var employee = employees.FirstOrDefault(e => e.Id == user.EmployeeId)
                    ?? employees.FirstOrDefault(e => string.Equals(e.Email, user.Email, StringComparison.OrdinalIgnoreCase));
                await RestoreIfDue(user, employee);
                people.Add(PersonMapper.From(user, roles, employees));
            }
            await _db.SaveChangesAsync(ct);
            return people;
        }

        private async Task RestoreIfDue(ApplicationUser user, Employee? employee)
        {
            if (!AccountSuspension.ShouldRestore(
                    user.AccountStatus, user.SuspendedUntil,
                    employee?.AccountStatus, employee?.SuspendedUntil,
                    DateTimeOffset.UtcNow))
                return;

            if (user.AccountStatus != AccountStatus.Deleted)
            {
                user.AccountStatus = AccountStatus.Active;
                user.SuspendedUntil = null;
                await _userManager.UpdateAsync(user);
            }

            if (employee is not null && employee.AccountStatus != AccountStatus.Deleted)
                employee.Activate();
        }
    }

    public class SetPersonRoleHandler : IRequestHandler<SetPersonRoleCommand, PersonAccountDto>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;

        public SetPersonRoleHandler(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            AppDbContext db,
            ITenantContext tenant)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _db = db;
            _tenant = tenant;
        }

        public async Task<PersonAccountDto> Handle(SetPersonRoleCommand request, CancellationToken ct)
        {
            CompanyPeople.RequireCompanyAdmin(_tenant);
            var user = await CompanyPeople.RequireCompanyUser(_userManager, _tenant, request.UserId);
            await PersonRoles.Assign(_userManager, _roleManager, user, request.Role);
            if (string.Equals(request.Role, "Employee", StringComparison.OrdinalIgnoreCase)
                && user.EmployeeId != Guid.Empty)
            {
                var reports = await _db.Employees
                    .Where(e => e.ManagerId == user.EmployeeId)
                    .ToListAsync(ct);
                foreach (var report in reports)
                    report.AssignManager(Guid.Empty);
                if (reports.Count > 0)
                    await _db.SaveChangesAsync(ct);
            }
            await ManagerAssignments.AssignDefaultsAsync(_db, _userManager, _tenant.RequireCompanyId(), ct);
            var roles = await _userManager.GetRolesAsync(user);
            var employees = await _db.Employees.AsNoTracking().ToListAsync(ct);
            return PersonMapper.From(user, roles, employees);
        }
    }

    public class AddPersonHandler : IRequestHandler<AddPersonCommand, PersonAccountDto>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IUnitOfWork _uow;
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;

        public AddPersonHandler(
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

        public async Task<PersonAccountDto> Handle(AddPersonCommand request, CancellationToken ct)
        {
            CompanyPeople.RequireCompanyAdmin(_tenant);
            var companyId = _tenant.RequireCompanyId();
            var role = PersonRoles.RequireAssignable(request.Role);
            if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName)
                || string.IsNullOrWhiteSpace(request.JobTitle) || string.IsNullOrWhiteSpace(request.EmployeeNumber))
                throw new DomainException("Name, job title, and employee number are required.");
            var email = request.Email.Trim();

            using (_tenant.BeginBypass())
            {
                if (await _userManager.FindByEmailAsync(email) is not null)
                    throw new DomainException("An account with this email already exists. Change their role instead.");
            }

            if (await _uow.Employees.GetByEmailAsync(email, ct) is not null)
                throw new DomainException("An employee with this email already exists.");

            var number = request.EmployeeNumber.Trim();
            var numberTaken = await _db.Employees.AnyAsync(
                e => e.EmployeeNumber == number, ct);
            if (numberTaken)
                throw new DomainException($"Employee number '{number}' is already in use.");

            var department = await _db.Departments.OrderBy(d => d.Name).FirstOrDefaultAsync(ct)
                ?? throw new DomainException("Add a department before creating an employee.");
            var policy = await _db.AttendancePolicies.OrderBy(p => p.Name).FirstOrDefaultAsync(ct)
                ?? throw new DomainException("Add an attendance policy before creating an employee.");

            var managerId = await ManagerAssignments.ResolveForNewPersonAsync(
                _db, _userManager, companyId, role, request.ManagerId, ct);

            var employee = Employee.Create(
                number,
                request.FirstName.Trim(),
                request.LastName.Trim(),
                email,
                request.JobTitle.Trim(),
                department.Id,
                managerId,
                policy.Id,
                EmploymentType.FullTime,
                hireDate: request.HireDate);
            employee.AssignCompany(companyId);

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmployeeId = employee.Id,
                CompanyId = companyId
            };
            var created = await _userManager.CreateAsync(user, request.Password);
            if (!created.Succeeded)
            {
                var errors = string.Join(", ", created.Errors.Select(e => e.Description));
                throw new DomainException(errors);
            }

            await PersonRoles.Assign(_userManager, _roleManager, user, role);
            await _uow.Employees.AddAsync(employee, ct);
            await PtoBalances.GetOrCreateAsync(_uow, employee, PtoBalances.Today, ct);
            await _uow.SaveChangesAsync(ct);
            await ManagerAssignments.AssignDefaultsAsync(_db, _userManager, companyId, ct);

            var roles = await _userManager.GetRolesAsync(user);
            var employees = await _db.Employees.AsNoTracking().ToListAsync(ct);
            return PersonMapper.From(user, roles, employees);
        }
    }

    internal static class CompanyPeople
    {
        public static void RequireCompanyAdmin(ITenantContext tenant)
        {
            if (!tenant.IsCompanyAdmin)
                throw new UnauthorizedAccessException("Only a company admin can add, suspend, or delete people.");
        }

        public static async Task<ApplicationUser> RequireCompanyUser(
            UserManager<ApplicationUser> users,
            ITenantContext tenant,
            string userId)
        {
            var companyId = tenant.RequireCompanyId();
            var user = await users.FindByIdAsync(userId)
                ?? throw new DomainException("That account was not found.");
            if (user.CompanyId != companyId)
                throw new DomainException("That account was not found.");
            if (await users.IsInRoleAsync(user, "SuperAdmin"))
                throw new DomainException("That account was not found.");
            return user;
        }
    }

    internal static class PersonRoles
    {
        public static string RequireAssignable(string? role)
        {
            var value = role?.Trim() ?? "";
            if (value is not ("Employee" or "Manager"))
                throw new DomainException("Role must be Employee or Manager.");
            return value;
        }

        public static async Task Assign(
            UserManager<ApplicationUser> users,
            RoleManager<IdentityRole> roles,
            ApplicationUser user,
            string role)
        {
            var value = RequireAssignable(role);
            if (await users.IsInRoleAsync(user, "Admin") || await users.IsInRoleAsync(user, "SuperAdmin"))
                throw new DomainException("An admin account cannot be changed here.");

            foreach (var existing in new[] { "Employee", "Manager" })
            {
                if (await users.IsInRoleAsync(user, existing))
                    await users.RemoveFromRoleAsync(user, existing);
            }

            if (!await roles.RoleExistsAsync(value))
                await roles.CreateAsync(new IdentityRole(value));
            await users.AddToRoleAsync(user, value);
        }
    }

    internal static class PersonMapper
    {
        public static PersonAccountDto From(
            ApplicationUser user,
            IList<string> roles,
            IEnumerable<Employee> employees)
        {
            var employee = employees.FirstOrDefault(e => e.Id == user.EmployeeId)
                ?? employees.FirstOrDefault(e => string.Equals(e.Email, user.Email, StringComparison.OrdinalIgnoreCase));
            var isAdmin = roles.Contains("Admin");
            var role = isAdmin ? "Admin" : roles.Contains("Manager") ? "Manager" : "Employee";
            var status = AccountAccess.Resolve(user.AccountStatus, employee?.AccountStatus);
            var until = status == AccountStatus.Suspended
                ? AccountSuspension.EffectiveUntil(
                    user.AccountStatus, user.SuspendedUntil,
                    employee?.AccountStatus, employee?.SuspendedUntil)
                : null;
            var manager = employee?.ManagerId is Guid assigned
                ? employees.FirstOrDefault(e => e.Id == assigned)
                : null;
            return new PersonAccountDto(
                user.Id,
                employee?.Id ?? Guid.Empty,
                user.Email ?? "",
                employee?.FullName ?? user.Email ?? "",
                employee?.JobTitle ?? "",
                role,
                isAdmin,
                status.ToString(),
                until,
                employee?.EffectiveHireDate,
                employee?.ManagerId,
                manager?.FullName);
        }
    }

    public class SetPersonManagerHandler : IRequestHandler<SetPersonManagerCommand, PersonAccountDto>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUnitOfWork _uow;
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;

        public SetPersonManagerHandler(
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

        public async Task<PersonAccountDto> Handle(SetPersonManagerCommand request, CancellationToken ct)
        {
            CompanyPeople.RequireCompanyAdmin(_tenant);
            var user = await CompanyPeople.RequireCompanyUser(_userManager, _tenant, request.UserId);
            if (await _userManager.IsInRoleAsync(user, "Admin"))
                throw new DomainException("An admin account cannot be changed here.");

            var employee = user.EmployeeId != Guid.Empty
                ? await _uow.Employees.GetByIdAsync(user.EmployeeId, ct)
                : await _uow.Employees.GetByEmailAsync(user.Email ?? "", ct);
            if (employee is null)
                throw new DomainException("That employee record was not found.");

            var managerId = request.ManagerId ?? Guid.Empty;
            if (managerId != Guid.Empty)
            {
                if (managerId == employee.Id)
                    throw new DomainException("A person cannot manage themselves.");
                if (!await ManagerAssignments.IsCompanyManagerAsync(_db, _userManager, _tenant.RequireCompanyId(), managerId, ct))
                    throw new DomainException("Choose a manager in this company.");
            }

            employee.AssignManager(managerId);
            _uow.Employees.Update(employee);
            await _uow.SaveChangesAsync(ct);

            var roles = await _userManager.GetRolesAsync(user);
            var employees = await _db.Employees.AsNoTracking().ToListAsync(ct);
            return PersonMapper.From(user, roles, employees);
        }
    }

    public static class ManagerAssignments
    {
        public static async Task AssignDefaultsAsync(
            AppDbContext db,
            UserManager<ApplicationUser> users,
            Guid? companyId = null,
            CancellationToken ct = default)
        {
            var companyIds = companyId is Guid assigned
                ? new List<Guid> { assigned }
                : await db.Companies.Select(c => c.Id).ToListAsync(ct);

            var changed = false;
            foreach (var id in companyIds)
            {
                var managerIds = await CompanyManagerIdsAsync(db, users, id, ct);
                if (managerIds.Count != 1)
                    continue;

                var managerId = managerIds[0];
                var employees = await db.Employees
                    .Where(e => e.CompanyId == id && e.IsActive && e.ManagerId == null && e.Id != managerId)
                    .ToListAsync(ct);
                foreach (var employee in employees)
                {
                    employee.AssignManager(managerId);
                    changed = true;
                }
            }

            if (changed)
                await db.SaveChangesAsync(ct);
        }

        public static async Task<Guid> ResolveForNewPersonAsync(
            AppDbContext db,
            UserManager<ApplicationUser> users,
            Guid companyId,
            string role,
            Guid? requestedManagerId,
            CancellationToken ct)
        {
            if (requestedManagerId is Guid requested && requested != Guid.Empty)
            {
                if (!await IsCompanyManagerAsync(db, users, companyId, requested, ct))
                    throw new DomainException("Choose a manager in this company.");
                return requested;
            }

            if (!string.Equals(role, "Employee", StringComparison.OrdinalIgnoreCase))
                return Guid.Empty;

            var managerIds = await CompanyManagerIdsAsync(db, users, companyId, ct);
            return managerIds.Count == 1 ? managerIds[0] : Guid.Empty;
        }

        public static async Task<bool> IsCompanyManagerAsync(
            AppDbContext db,
            UserManager<ApplicationUser> users,
            Guid companyId,
            Guid managerEmployeeId,
            CancellationToken ct)
        {
            var managerIds = await CompanyManagerIdsAsync(db, users, companyId, ct);
            return managerIds.Contains(managerEmployeeId);
        }

        private static async Task<List<Guid>> CompanyManagerIdsAsync(
            AppDbContext db,
            UserManager<ApplicationUser> users,
            Guid companyId,
            CancellationToken ct)
        {
            var companyUsers = await users.Users
                .Where(u => u.CompanyId == companyId && u.EmployeeId != Guid.Empty)
                .ToListAsync(ct);
            var managerIds = new List<Guid>();
            foreach (var user in companyUsers)
            {
                if (!await users.IsInRoleAsync(user, "Manager"))
                    continue;
                var employee = await db.Employees.FirstOrDefaultAsync(
                    e => e.Id == user.EmployeeId && e.CompanyId == companyId && e.IsActive, ct);
                if (employee is not null)
                    managerIds.Add(employee.Id);
            }
            return managerIds.Distinct().ToList();
        }
    }

    public class SetPersonHireDateHandler : IRequestHandler<SetPersonHireDateCommand, PersonAccountDto>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUnitOfWork _uow;
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;

        public SetPersonHireDateHandler(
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

        public async Task<PersonAccountDto> Handle(SetPersonHireDateCommand request, CancellationToken ct)
        {
            CompanyPeople.RequireCompanyAdmin(_tenant);
            var user = await CompanyPeople.RequireCompanyUser(_userManager, _tenant, request.UserId);
            var employee = user.EmployeeId != Guid.Empty
                ? await _uow.Employees.GetByIdAsync(user.EmployeeId, ct)
                : await _uow.Employees.GetByEmailAsync(user.Email ?? "", ct);
            if (employee is null)
                throw new DomainException("That employee record was not found.");

            employee.SetHireDate(request.HireDate);
            _uow.Employees.Update(employee);
            await PtoBalances.GetOrCreateAsync(_uow, employee, PtoBalances.Today, ct);
            await _uow.SaveChangesAsync(ct);

            var roles = await _userManager.GetRolesAsync(user);
            var employees = await _db.Employees.AsNoTracking().ToListAsync(ct);
            return PersonMapper.From(user, roles, employees);
        }
    }

    public class SetPersonStatusHandler : IRequestHandler<SetPersonStatusCommand, PersonAccountDto>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUnitOfWork _uow;
        private readonly AppDbContext _db;
        private readonly ITenantContext _tenant;

        public SetPersonStatusHandler(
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

        public async Task<PersonAccountDto> Handle(SetPersonStatusCommand request, CancellationToken ct)
        {
            CompanyPeople.RequireCompanyAdmin(_tenant);
            if (!Enum.TryParse<AccountStatus>(request.AccountStatus, true, out var status)
                || !Enum.IsDefined(status))
                throw new DomainException("Status must be Active, Suspended, or Deleted.");

            DateTimeOffset? suspendedUntil = null;
            if (status == AccountStatus.Suspended)
                suspendedUntil = AccountSuspension.RequireUntil(request.SuspendedUntil, DateTimeOffset.UtcNow);

            var user = await CompanyPeople.RequireCompanyUser(_userManager, _tenant, request.UserId);
            if (await _userManager.IsInRoleAsync(user, "Admin"))
                throw new DomainException("An admin account cannot be changed here.");

            user.AccountStatus = status;
            user.SuspendedUntil = suspendedUntil;
            var updated = await _userManager.UpdateAsync(user);
            if (!updated.Succeeded)
                throw new DomainException(string.Join(", ", updated.Errors.Select(e => e.Description)));

            var employee = user.EmployeeId != Guid.Empty
                ? await _uow.Employees.GetByIdAsync(user.EmployeeId, ct)
                : await _uow.Employees.GetByEmailAsync(user.Email ?? "", ct);
            if (employee is not null)
            {
                employee.SetAccountStatus(status, suspendedUntil);
                _uow.Employees.Update(employee);
            }

            if (status != AccountStatus.Active)
                await _uow.RefreshTokens.RevokeAllForUserAsync(user.Id, status.ToString(), ct);

            await _uow.SaveChangesAsync(ct);

            var roles = await _userManager.GetRolesAsync(user);
            var employees = await _db.Employees.AsNoTracking().ToListAsync(ct);
            return PersonMapper.From(user, roles, employees);
        }
    }
}
