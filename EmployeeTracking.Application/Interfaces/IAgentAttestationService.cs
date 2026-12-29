using EmployeeTracking.Application.Agent;
using EmployeeTracking.Application.DTOs;

namespace EmployeeTracking.Application.Interfaces
{
    public interface IAgentAttestationService
    {
        Task<AgentRegisterResult> RegisterAsync(
            Guid employeeId,
            string deviceId,
            string? hostname,
            string? platform,
            string publicKey,
            DateTimeOffset signedAt,
            string signature,
            CancellationToken ct);

        Task<ClockInChallengeDto> IssueChallengeAsync(Guid employeeId, CancellationToken ct);

        Task VerifyClockInAsync(
            Guid employeeId,
            string? deviceId,
            Guid? challengeId,
            string? nonce,
            string? signature,
            DateTimeOffset? signedAt,
            CancellationToken ct);

        Task VerifySignedRequestAsync(
            Guid employeeId,
            string? deviceId,
            DateTimeOffset? signedAt,
            string? signature,
            string payload,
            CancellationToken ct);

        Task<bool> HasRecentAgentAsync(Guid employeeId, CancellationToken ct);
    }
}
