using EmployeeTracking.Domain.Entities;

namespace EmployeeTracking.Domain.Interfaces.Repositories
{
    public interface IAgentPresenceRepository
    {
        Task<AgentPresence?> GetAsync(Guid employeeId, string deviceId, CancellationToken ct = default);
        Task AddAsync(AgentPresence presence, CancellationToken ct = default);
        Task<IReadOnlyList<AgentPresence>> GetRecentAsync(DateTimeOffset since, CancellationToken ct = default);
    }
}
