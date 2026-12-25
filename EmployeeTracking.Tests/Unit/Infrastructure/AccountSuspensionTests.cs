using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Identity;
using FluentAssertions;
using Xunit;

namespace EmployeeTracking.Tests.Unit.Infrastructure
{
    public class AccountSuspensionTests
    {
        [Fact]
        public void RequireUntil_RejectsMissingOrPastEnd()
        {
            var now = DateTimeOffset.UtcNow;
            var missing = () => AccountSuspension.RequireUntil(null, now);
            var past = () => AccountSuspension.RequireUntil(now.AddMinutes(-1), now);

            missing.Should().Throw<EmployeeTracking.Domain.Common.DomainException>();
            past.Should().Throw<EmployeeTracking.Domain.Common.DomainException>();
        }

        [Fact]
        public void ShouldRestore_WhenPeriodHasEnded()
        {
            var now = DateTimeOffset.UtcNow;
            AccountSuspension.ShouldRestore(
                AccountStatus.Suspended, now.AddMinutes(-1),
                AccountStatus.Suspended, now.AddMinutes(-1),
                now).Should().BeTrue();
        }

        [Fact]
        public void ShouldRestore_KeepsIndefiniteSuspension()
        {
            var now = DateTimeOffset.UtcNow;
            AccountSuspension.ShouldRestore(
                AccountStatus.Suspended, null,
                AccountStatus.Suspended, null,
                now).Should().BeFalse();
        }

        [Fact]
        public void ShouldRestore_WaitsUntilTheLaterEnd()
        {
            var now = DateTimeOffset.UtcNow;
            AccountSuspension.ShouldRestore(
                AccountStatus.Suspended, now.AddMinutes(-5),
                AccountStatus.Suspended, now.AddHours(2),
                now).Should().BeFalse();
        }
    }
}
