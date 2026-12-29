using EmployeeTracking.Application.DTOs;
using MediatR;

namespace EmployeeTracking.Application.Agent
{
    public static class AgentPresenceWindow
    {
        public static readonly TimeSpan Recent = TimeSpan.FromMinutes(3);
        public static readonly TimeSpan SignatureSkew = TimeSpan.FromSeconds(90);
        public static readonly TimeSpan ChallengeTtl = TimeSpan.FromMinutes(2);
    }

    public record RegisterAgentCommand(
        Guid EmployeeId,
        string DeviceId,
        string? Hostname,
        string? Platform,
        string PublicKey,
        DateTimeOffset SignedAt,
        string Signature) : IRequest<AgentRegisterResult>;

    public record IssueClockInChallengeCommand(Guid EmployeeId) : IRequest<ClockInChallengeDto>;

    public record AgentRegisterResult(string DeviceId);

    public record ClockInChallengeDto(Guid ChallengeId, string Nonce, DateTimeOffset ExpiresAt);

    public record AgentProof(
        string? DeviceId,
        DateTimeOffset? SignedAt,
        string? Signature);
}
