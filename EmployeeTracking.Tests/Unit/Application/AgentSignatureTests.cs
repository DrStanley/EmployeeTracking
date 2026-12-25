using EmployeeTracking.Infrastructure.Services;
using FluentAssertions;
using Xunit;

namespace EmployeeTracking.Tests.Unit.Application
{
    public class AgentSignatureTests
    {
        [Fact]
        public void Verify_AcceptsMatchingSignature()
        {
            var secret = AgentSignature.CreateSecret();
            var employeeId = Guid.NewGuid();
            var signedAt = DateTimeOffset.Parse("2026-12-24T12:00:00.000Z");
            var payload = AgentSignature.ClockInPayload(
                employeeId, "electron-1", Guid.NewGuid(), "ABC", signedAt);
            var signature = AgentSignature.Sign(secret, payload);

            AgentSignature.Verify(secret, payload, signature).Should().BeTrue();
        }

        [Fact]
        public void Verify_RejectsTamperedPayload()
        {
            var secret = AgentSignature.CreateSecret();
            var employeeId = Guid.NewGuid();
            var challengeId = Guid.NewGuid();
            var signedAt = DateTimeOffset.UtcNow;
            var payload = AgentSignature.ClockInPayload(employeeId, "electron-1", challengeId, "ABC", signedAt);
            var signature = AgentSignature.Sign(secret, payload);
            var tampered = AgentSignature.ClockInPayload(employeeId, "electron-2", challengeId, "ABC", signedAt);

            AgentSignature.Verify(secret, tampered, signature).Should().BeFalse();
        }
    }
}
