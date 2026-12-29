using EmployeeTracking.Application.Agent;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;

namespace EmployeeTracking.Infrastructure.Services
{
    public class AgentAttestationService : IAgentAttestationService
    {
        private readonly IUnitOfWork _uow;

        public AgentAttestationService(IUnitOfWork uow) => _uow = uow;

        public async Task<AgentRegisterResult> RegisterAsync(
            Guid employeeId,
            string deviceId,
            string? hostname,
            string? platform,
            string publicKey,
            DateTimeOffset signedAt,
            string signature,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(deviceId))
                throw new DomainException("Device id is required.");
            if (!AgentSignature.IsPublicKey(publicKey))
                throw new DomainException("A desktop device public key is required.");

            EnsureFresh(signedAt);
            var payload = AgentSignature.RegisterPayload(deviceId, publicKey, signedAt);
            if (!AgentSignature.Verify(publicKey, payload, signature))
                throw new DomainException("Desktop agent signature is invalid. Start EmpTrack Desktop and try again.");

            var presence = await _uow.AgentPresence.GetAsync(employeeId, deviceId.Trim(), ct);
            if (presence == null)
            {
                presence = AgentPresence.Register(
                    employeeId,
                    deviceId,
                    hostname ?? string.Empty,
                    platform ?? string.Empty);
                await _uow.AgentPresence.AddAsync(presence, ct);
            }

            presence.BindSecret(publicKey);
            presence.Touch(hostname ?? string.Empty, platform ?? string.Empty, presence.CurrentApp, presence.Idle);
            await _uow.SaveChangesAsync(ct);
            return new AgentRegisterResult(presence.DeviceId);
        }

        public async Task<ClockInChallengeDto> IssueChallengeAsync(Guid employeeId, CancellationToken ct)
        {
            var challenge = AgentClockChallenge.Issue(employeeId, AgentPresenceWindow.ChallengeTtl);
            await _uow.AgentPresence.AddChallengeAsync(challenge, ct);
            await _uow.SaveChangesAsync(ct);
            return new ClockInChallengeDto(challenge.Id, challenge.Nonce, challenge.ExpiresAt);
        }

        public async Task VerifyClockInAsync(
            Guid employeeId,
            string? deviceId,
            Guid? challengeId,
            string? nonce,
            string? signature,
            DateTimeOffset? signedAt,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(deviceId)
                || challengeId is null
                || string.IsNullOrWhiteSpace(nonce)
                || string.IsNullOrWhiteSpace(signature)
                || signedAt is null)
            {
                throw new DomainException(
                    "Clock in requires the EmpTrack desktop agent to be running on this computer.");
            }

            EnsureFresh(signedAt.Value);

            var challenge = await _uow.AgentPresence.GetChallengeAsync(challengeId.Value, ct)
                ?? throw new DomainException("Clock-in challenge was not found. Request a new one.");

            if (challenge.EmployeeId != employeeId)
                throw new DomainException("Clock-in challenge does not belong to this account.");

            if (!string.Equals(challenge.Nonce, nonce.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new DomainException("Clock-in challenge nonce does not match.");

            var presence = await RequireDeviceAsync(employeeId, deviceId, ct);
            var payload = AgentSignature.ClockInPayload(
                employeeId, presence.DeviceId, challenge.Id, challenge.Nonce, signedAt.Value);

            if (!AgentSignature.Verify(presence.DeviceSecret, payload, signature))
                throw new DomainException("Desktop agent signature is invalid. Start EmpTrack Desktop and try again.");

            challenge.Consume(DateTimeOffset.UtcNow);
            presence.Touch(presence.Hostname, presence.Platform, presence.CurrentApp, presence.Idle);
            await _uow.SaveChangesAsync(ct);
        }

        public async Task VerifySignedRequestAsync(
            Guid employeeId,
            string? deviceId,
            DateTimeOffset? signedAt,
            string? signature,
            string payload,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(deviceId) || signedAt is null || string.IsNullOrWhiteSpace(signature))
                throw new DomainException("This request must be signed by the EmpTrack desktop agent.");

            EnsureFresh(signedAt.Value);
            var presence = await RequireDeviceAsync(employeeId, deviceId, ct);
            if (!AgentSignature.Verify(presence.DeviceSecret, payload, signature))
                throw new DomainException("Desktop agent signature is invalid.");
        }

        public async Task<bool> HasRecentAgentAsync(Guid employeeId, CancellationToken ct)
        {
            var latest = await _uow.AgentPresence.GetLatestForEmployeeAsync(employeeId, ct);
            return latest is not null
                && latest.HasSecret
                && latest.LastSeenAt >= DateTimeOffset.UtcNow.Subtract(AgentPresenceWindow.Recent);
        }

        private async Task<AgentPresence> RequireDeviceAsync(Guid employeeId, string deviceId, CancellationToken ct)
        {
            var presence = await _uow.AgentPresence.GetAsync(employeeId, deviceId.Trim(), ct)
                ?? throw new DomainException("This computer is not registered with EmpTrack Desktop.");

            if (!presence.HasSecret)
                throw new DomainException("EmpTrack Desktop must register this computer before clocking in.");

            return presence;
        }

        private static void EnsureFresh(DateTimeOffset signedAt)
        {
            var delta = (DateTimeOffset.UtcNow - signedAt.ToUniversalTime()).Duration();
            if (delta > AgentPresenceWindow.SignatureSkew)
                throw new DomainException("Desktop agent signature expired. Try again.");
        }
    }
}
