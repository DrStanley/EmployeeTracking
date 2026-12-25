using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace EmployeeTracking.Infrastructure.Identity
{
    public static class AccountSuspension
    {
        public static readonly TimeSpan MaxPeriod = TimeSpan.FromDays(365);

        public static DateTimeOffset RequireUntil(DateTimeOffset? until, DateTimeOffset now)
        {
            if (until is not DateTimeOffset end)
                throw new DomainException("Choose how long the suspension lasts.");
            if (end <= now)
                throw new DomainException("The suspension must end in the future.");
            if (end > now.Add(MaxPeriod))
                throw new DomainException("A suspension can last at most 365 days.");
            return end;
        }

        public static DateTimeOffset? EffectiveUntil(
            AccountStatus userStatus,
            DateTimeOffset? userUntil,
            AccountStatus? employeeStatus,
            DateTimeOffset? employeeUntil)
        {
            DateTimeOffset? until = null;
            var indefinite = false;

            if (userStatus == AccountStatus.Suspended)
            {
                if (userUntil is null) indefinite = true;
                else until = userUntil;
            }

            if (employeeStatus == AccountStatus.Suspended)
            {
                if (employeeUntil is null) indefinite = true;
                else until = until is null || employeeUntil > until ? employeeUntil : until;
            }

            return indefinite ? null : until;
        }

        public static bool ShouldRestore(
            AccountStatus userStatus,
            DateTimeOffset? userUntil,
            AccountStatus? employeeStatus,
            DateTimeOffset? employeeUntil,
            DateTimeOffset now)
        {
            if (AccountAccess.Resolve(userStatus, employeeStatus) != AccountStatus.Suspended)
                return false;

            var until = EffectiveUntil(userStatus, userUntil, employeeStatus, employeeUntil);
            return until is DateTimeOffset end && end <= now;
        }

        public static async Task<AccountStatus> ResolveLiveAsync(
            ApplicationUser user,
            Employee? employee,
            UserManager<ApplicationUser> users,
            IUnitOfWork uow,
            CancellationToken ct)
        {
            var now = DateTimeOffset.UtcNow;
            if (ShouldRestore(user.AccountStatus, user.SuspendedUntil, employee?.AccountStatus, employee?.SuspendedUntil, now))
            {
                if (user.AccountStatus != AccountStatus.Deleted)
                {
                    user.AccountStatus = AccountStatus.Active;
                    user.SuspendedUntil = null;
                    await users.UpdateAsync(user);
                }

                if (employee is not null && employee.AccountStatus != AccountStatus.Deleted)
                {
                    employee.Activate();
                    uow.Employees.Update(employee);
                }

                await uow.SaveChangesAsync(ct);
            }

            return AccountAccess.Resolve(user.AccountStatus, employee?.AccountStatus);
        }
    }
}
