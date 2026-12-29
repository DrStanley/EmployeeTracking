using EmployeeTracking.Application.Agent;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using MediatR;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class RegisterAgentHandler : IRequestHandler<RegisterAgentCommand, AgentRegisterResult>
    {
        private readonly IAgentAttestationService _attestation;
        public RegisterAgentHandler(IAgentAttestationService attestation) => _attestation = attestation;

        public Task<AgentRegisterResult> Handle(RegisterAgentCommand request, CancellationToken ct)
            => _attestation.RegisterAsync(
                request.EmployeeId,
                request.DeviceId,
                request.Hostname,
                request.Platform,
                request.PublicKey,
                request.SignedAt,
                request.Signature,
                ct);
    }

    public class IssueClockInChallengeHandler : IRequestHandler<IssueClockInChallengeCommand, ClockInChallengeDto>
    {
        private readonly IAgentAttestationService _attestation;
        public IssueClockInChallengeHandler(IAgentAttestationService attestation) => _attestation = attestation;

        public Task<ClockInChallengeDto> Handle(IssueClockInChallengeCommand request, CancellationToken ct)
            => _attestation.IssueChallengeAsync(request.EmployeeId, ct);
    }
}
