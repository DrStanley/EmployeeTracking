using EmployeeTracking.Application.Time;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace EmployeeTracking.Tests.Unit.Application
{
    public class DailyClockLimitTests
    {
        [Fact]
        public void ExpectedOut_UsesRemainingHoursAfterEarlierPunches()
        {
            var employeeId = Guid.NewGuid();
            var day = new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero);
            var entries = new[]
            {
                TimeEntry.Create(employeeId, TimeEntryType.ClockIn, TimeEntrySource.WebApp, day.AddHours(8)),
                TimeEntry.Create(employeeId, TimeEntryType.ClockOut, TimeEntrySource.WebApp, day.AddHours(12))
            };

            var clockIn = day.AddHours(13);
            var completed = DailyClockLimit.CompletedHours(entries, clockIn);
            var expected = DailyClockLimit.ExpectedOut(clockIn, completed);

            completed.Should().Be(4m);
            expected.Should().Be(clockIn.AddHours(5));
        }

        [Fact]
        public void ExpectedOut_IsNineHoursWhenNothingElseWasWorked()
        {
            var clockIn = new DateTimeOffset(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
            DailyClockLimit.ExpectedOut(clockIn, 0m).Should().Be(clockIn.AddHours(9));
        }
    }
}
