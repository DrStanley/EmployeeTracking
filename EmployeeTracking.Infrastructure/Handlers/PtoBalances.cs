using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Time;

namespace EmployeeTracking.Infrastructure.Handlers
{
    internal static class PtoBalances
    {
        public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

        public static async Task<PTOBalance> GetOrCreateAsync(
            IUnitOfWork uow,
            Employee employee,
            DateOnly asOf,
            CancellationToken ct)
        {
            var year = PTOPeriod.YearFor(employee.EffectiveHireDate, asOf);
            var balance = await uow.PTOBalances.GetByEmployeeAndYearAsync(employee.Id, year, ct);
            if (balance is not null)
                return balance;

            balance = PTOBalance.CreateForYear(employee.Id, year);
            await uow.PTOBalances.AddAsync(balance, ct);
            return balance;
        }
    }
}
