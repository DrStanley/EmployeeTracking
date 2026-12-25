using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeTracking.Infrastructure.BackgroundJobs
{
    internal static class TenantJob
    {
        public static async Task ForEachCompanyAsync(
            IServiceProvider services,
            Func<CancellationToken, Task> work,
            CancellationToken ct)
        {
            var tenant = services.GetRequiredService<ITenantContext>();
            var db = services.GetRequiredService<AppDbContext>();

            List<Guid> companyIds;
            using (tenant.BeginBypass())
            {
                companyIds = await db.Companies
                    .Where(c => c.IsActive)
                    .Select(c => c.Id)
                    .ToListAsync(ct);
            }

            if (companyIds.Count == 0)
                companyIds.Add(Company.DemoId);

            foreach (var companyId in companyIds)
            {
                using (tenant.UseCompany(companyId))
                    await work(ct);
            }
        }
    }
}
