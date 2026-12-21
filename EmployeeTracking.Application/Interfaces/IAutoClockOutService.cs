using EmployeeTracking.Domain.Entities;

namespace EmployeeTracking.Application.Interfaces
{
    public interface IAutoClockOutService
    {
        Task CloseAllDueAsync(CancellationToken ct);
        Task<TimeEntry?> CloseIfDueAsync(Guid employeeId, CancellationToken ct);
    }
}
