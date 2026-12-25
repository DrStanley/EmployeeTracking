using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EmployeeTracking.Infrastructure.Persistence.Repositories
{
    public class AgentPresenceRepository : IAgentPresenceRepository
    {
        private readonly AppDbContext _context;
        public AgentPresenceRepository(AppDbContext context) => _context = context;

        public Task<AgentPresence?> GetAsync(Guid employeeId, string deviceId, CancellationToken ct = default)
            => _context.AgentPresences.FirstOrDefaultAsync(
                item => item.EmployeeId == employeeId && item.DeviceId == deviceId, ct);

        public Task<AgentPresence?> GetLatestForEmployeeAsync(Guid employeeId, CancellationToken ct = default)
            => _context.AgentPresences
                .Where(item => item.EmployeeId == employeeId)
                .OrderByDescending(item => item.LastSeenAt)
                .FirstOrDefaultAsync(ct);

        public async Task AddAsync(AgentPresence presence, CancellationToken ct = default)
            => await _context.AgentPresences.AddAsync(presence, ct);

        public async Task<IReadOnlyList<AgentPresence>> GetRecentAsync(DateTimeOffset since, CancellationToken ct = default)
            => await _context.AgentPresences
                .Where(item => item.LastSeenAt >= since)
                .ToListAsync(ct);

        public Task<AgentClockChallenge?> GetChallengeAsync(Guid challengeId, CancellationToken ct = default)
            => _context.AgentClockChallenges.FirstOrDefaultAsync(item => item.Id == challengeId, ct);

        public async Task AddChallengeAsync(AgentClockChallenge challenge, CancellationToken ct = default)
            => await _context.AgentClockChallenges.AddAsync(challenge, ct);
    }
}
