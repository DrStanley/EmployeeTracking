using System.Security.Cryptography;
using System.Text;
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
            using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var publicKey = Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());
            var employeeId = Guid.NewGuid();
            var signedAt = DateTimeOffset.Parse("2026-12-24T12:00:00.000Z");
            var payload = AgentSignature.ClockInPayload(
                employeeId, "electron-1", Guid.NewGuid(), "ABC", signedAt);
            var signature = Convert.ToBase64String(ecdsa.SignData(
                Encoding.UTF8.GetBytes(payload),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation));

            AgentSignature.Verify(publicKey, payload, signature).Should().BeTrue();
        }

        [Fact]
        public void Verify_RejectsTamperedPayload()
        {
            using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var publicKey = Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());
            var employeeId = Guid.NewGuid();
            var challengeId = Guid.NewGuid();
            var signedAt = DateTimeOffset.UtcNow;
            var payload = AgentSignature.ClockInPayload(employeeId, "electron-1", challengeId, "ABC", signedAt);
            var signature = Convert.ToBase64String(ecdsa.SignData(
                Encoding.UTF8.GetBytes(payload),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
            var tampered = AgentSignature.ClockInPayload(employeeId, "electron-2", challengeId, "ABC", signedAt);

            AgentSignature.Verify(publicKey, tampered, signature).Should().BeFalse();
        }
    }
}
