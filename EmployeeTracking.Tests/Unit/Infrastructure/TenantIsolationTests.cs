using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EmployeeTracking.Tests.Unit.Infrastructure
{
    public class TenantIsolationTests
    {
        [Fact]
        public async Task QueryFilter_HidesOtherCompanyEmployees()
        {
            var tenant = new FakeTenantContext();
            await using var db = CreateContext(tenant);
            var companyA = Guid.NewGuid();
            var companyB = Guid.NewGuid();

            using (tenant.BeginBypass())
            {
                db.Employees.Add(CreateEmployee("A-1", "a@test.com", companyA));
                db.Employees.Add(CreateEmployee("B-1", "b@test.com", companyB));
                await db.SaveChangesAsync();
            }

            tenant.CompanyId = companyA;
            var visible = await db.Employees.Select(e => e.Email).ToListAsync();

            visible.Should().Equal("a@test.com");
        }

        [Fact]
        public async Task SaveChanges_RejectsWritingAnotherCompanysRecord()
        {
            var tenant = new FakeTenantContext { CompanyId = Guid.NewGuid() };
            await using var db = CreateContext(tenant);
            var other = CreateEmployee("B-1", "b@test.com", Guid.NewGuid());
            db.Employees.Add(other);

            var act = async () => await db.SaveChangesAsync();

            await act.Should().ThrowAsync<DomainException>()
                .WithMessage("*your company*");
        }

        [Fact]
        public async Task SaveChanges_StampsCurrentCompanyOnInsert()
        {
            var companyId = Guid.NewGuid();
            var tenant = new FakeTenantContext { CompanyId = companyId };
            await using var db = CreateContext(tenant);
            var employee = Employee.Create(
                "EMP001", "Jane", "Doe", "jane@test.com",
                "Developer", Guid.NewGuid(), Guid.Empty, Guid.NewGuid(),
                EmploymentType.FullTime);

            db.Employees.Add(employee);
            await db.SaveChangesAsync();

            employee.CompanyId.Should().Be(companyId);
        }

        [Fact]
        public async Task ReadOnlySession_CannotSaveCompanyData()
        {
            var companyId = Guid.NewGuid();
            var tenant = new FakeTenantContext { CompanyId = companyId, IsReadOnly = true };
            await using var db = CreateContext(tenant);
            db.Employees.Add(CreateEmployee("A-1", "a@test.com", companyId));

            var act = async () => await db.SaveChangesAsync();

            await act.Should().ThrowAsync<DomainException>()
                .WithMessage("*read-only*");
        }

        [Fact]
        public async Task SuperAdmin_CannotReadCompanyOperationalData()
        {
            var tenant = new FakeTenantContext();
            await using var db = CreateContext(tenant);
            using (tenant.BeginBypass())
            {
                db.Employees.Add(CreateEmployee("A-1", "a@test.com", Guid.NewGuid()));
                await db.SaveChangesAsync();
            }

            tenant.IsSuperAdmin = true;
            tenant.CompanyId = null;

            var visible = await db.Employees.ToListAsync();
            visible.Should().BeEmpty();
        }

        [Fact]
        public async Task FindById_DoesNotReturnAnotherCompanysEmployee()
        {
            var tenant = new FakeTenantContext();
            await using var db = CreateContext(tenant);
            var companyA = Guid.NewGuid();
            var companyB = Guid.NewGuid();
            Employee other;

            using (tenant.BeginBypass())
            {
                db.Employees.Add(CreateEmployee("A-1", "a@test.com", companyA));
                other = CreateEmployee("B-1", "b@test.com", companyB);
                db.Employees.Add(other);
                await db.SaveChangesAsync();
            }

            tenant.CompanyId = companyA;
            var found = await db.Employees.FirstOrDefaultAsync(e => e.Id == other.Id);
            found.Should().BeNull();
        }

        private static AppDbContext CreateContext(FakeTenantContext tenant)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var db = new AppDbContext(options, tenant);
            db.Database.EnsureCreated();
            return db;
        }

        private static Employee CreateEmployee(string number, string email, Guid companyId)
        {
            var employee = Employee.Create(
                number, "Test", "User", email,
                "Developer", Guid.NewGuid(), Guid.Empty, Guid.NewGuid(),
                EmploymentType.FullTime);
            employee.AssignCompany(companyId);
            return employee;
        }
    }
}
