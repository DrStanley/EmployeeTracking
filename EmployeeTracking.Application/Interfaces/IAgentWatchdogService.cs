namespace EmployeeTracking.Application.Interfaces
{
    public interface IAgentWatchdogService
    {
        Task CloseMissingAgentsAsync(CancellationToken ct);
        Task<bool> CloseIfMissingAsync(Guid employeeId, CancellationToken ct);
    }
}
