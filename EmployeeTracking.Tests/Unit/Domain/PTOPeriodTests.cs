using EmployeeTracking.Domain.Time;
using FluentAssertions;
using Xunit;

namespace EmployeeTracking.Tests.Unit.Domain
{
    public class PTOPeriodTests
    {
        [Fact]
        public void YearFor_BeforeAnniversary_UsesPreviousYear()
        {
            var hireDate = new DateOnly(2024, 3, 15);
            PTOPeriod.YearFor(hireDate, new DateOnly(2026, 3, 14)).Should().Be(2025);
            PTOPeriod.Start(hireDate, new DateOnly(2026, 3, 14)).Should().Be(new DateOnly(2025, 3, 15));
            PTOPeriod.End(hireDate, new DateOnly(2026, 3, 14)).Should().Be(new DateOnly(2026, 3, 14));
        }

        [Fact]
        public void YearFor_OnAnniversary_StartsNewPeriod()
        {
            var hireDate = new DateOnly(2024, 3, 15);
            PTOPeriod.YearFor(hireDate, new DateOnly(2026, 3, 15)).Should().Be(2026);
            PTOPeriod.Start(hireDate, new DateOnly(2026, 3, 15)).Should().Be(new DateOnly(2026, 3, 15));
            PTOPeriod.End(hireDate, new DateOnly(2026, 3, 15)).Should().Be(new DateOnly(2027, 3, 14));
        }

        [Fact]
        public void YearFor_JanuaryHire_MatchesCalendarYearAfterAnniversary()
        {
            var hireDate = new DateOnly(2024, 1, 1);
            PTOPeriod.YearFor(hireDate, new DateOnly(2026, 12, 31)).Should().Be(2026);
            PTOPeriod.YearFor(hireDate, new DateOnly(2027, 1, 1)).Should().Be(2027);
        }

        [Fact]
        public void AnniversaryInYear_LeapDay_UsesFebruary28InCommonYears()
        {
            var hireDate = new DateOnly(2024, 2, 29);
            PTOPeriod.AnniversaryInYear(hireDate, 2025).Should().Be(new DateOnly(2025, 2, 28));
            PTOPeriod.YearFor(hireDate, new DateOnly(2025, 2, 28)).Should().Be(2025);
        }
    }
}
