using EmployeeTracking.Domain.Entities;

namespace EmployeeTracking.Application.Time
{
    public static class DailyClockLimit
    {
        public const decimal MaxHours = 9m;
        public const string AutoNotes = "Automatic clock-out at the 9 hour daily limit.";
        public const string AutoMessage = "You were clocked out automatically at the 9 hour limit.";

        public static decimal CompletedHours(IEnumerable<TimeEntry> entries, DateTimeOffset clockIn)
        {
            var day = DateOnly.FromDateTime(clockIn.UtcDateTime);
            return WorkedHoursCalculator.Pairs(entries)
                .Where(pair => DateOnly.FromDateTime(pair.Start.UtcDateTime) == day)
                .Sum(pair => pair.Hours);
        }

        public static DateTimeOffset ExpectedOut(DateTimeOffset clockIn, decimal completedHours)
        {
            var remaining = Math.Max(0m, MaxHours - completedHours);
            return clockIn.AddHours((double)remaining);
        }
    }
}
