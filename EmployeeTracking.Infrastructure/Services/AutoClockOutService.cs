using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Application.Time;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;

namespace EmployeeTracking.Infrastructure.Services
{
    public class AutoClockOutService : IAutoClockOutService
    {
        private readonly IUnitOfWork _uow;
        private readonly ITimeEntryFactory _factory;
        private readonly ITimesheetCalculationService _calculator;
        private readonly INotificationService _notifications;

        public AutoClockOutService(
            IUnitOfWork uow,
            ITimeEntryFactory factory,
            ITimesheetCalculationService calculator,
            INotificationService notifications)
        {
            _uow = uow;
            _factory = factory;
            _calculator = calculator;
            _notifications = notifications;
        }

        public async Task CloseAllDueAsync(CancellationToken ct)
        {
            var open = await _uow.TimeEntries.GetOpenClockInsAsync(ct);
            foreach (var clockIn in open)
                await CloseIfDueAsync(clockIn.EmployeeId, ct);
        }

        public async Task<TimeEntry?> CloseIfDueAsync(Guid employeeId, CancellationToken ct)
        {
            if (!await _uow.TimeEntries.HasOpenClockInAsync(employeeId, ct))
                return null;

            var clockIn = await _uow.TimeEntries.GetLatestOpenClockInAsync(employeeId, ct);
            if (clockIn is null || clockIn.EntryType != TimeEntryType.ClockIn)
                return null;

            var now = DateTimeOffset.UtcNow;
            var expected = await EnsureExpectedAsync(clockIn, ct);
            if (now < expected)
                return null;

            if (!await _uow.TimeEntries.HasOpenClockInAsync(employeeId, ct))
                return null;

            var entries = await _uow.TimeEntries.GetByEmployeeAsync(employeeId, ct);
            var openBreak = entries
                .Where(e => e.EntryType == TimeEntryType.BreakStart && e.Timestamp > clockIn.Timestamp && e.Timestamp < expected)
                .OrderByDescending(e => e.Timestamp)
                .FirstOrDefault();
            if (openBreak is not null && !entries.Any(e => e.EntryType == TimeEntryType.BreakEnd && e.Timestamp > openBreak.Timestamp))
            {
                await _uow.TimeEntries.AddAsync(
                    _factory.CreateBreakEnd(employeeId, TimeEntrySource.SystemCorrection, expected), ct);
            }

            var clockOut = TimeEntry.Create(
                employeeId,
                TimeEntryType.ClockOut,
                TimeEntrySource.SystemCorrection,
                expected,
                notes: DailyClockLimit.AutoNotes);
            await _uow.TimeEntries.AddAsync(clockOut, ct);
            await _uow.SaveChangesAsync(ct);
            await RecalculateTimesheetAsync(employeeId, ct);
            await QueueReviewAsync(employeeId, clockIn.Timestamp, expected, ct);
            await _notifications.SendAsync(new NotificationPayload(
                employeeId,
                NotificationType.MissedPunch,
                $"You were clocked out automatically at {expected:HH:mm} UTC. A day is limited to 9 hours."), ct);

            return clockOut;
        }

        private async Task<DateTimeOffset> EnsureExpectedAsync(TimeEntry clockIn, CancellationToken ct)
        {
            if (clockIn.ExpectedClockOutAt is DateTimeOffset stored)
                return stored;

            var dayStart = new DateTimeOffset(clockIn.Timestamp.UtcDateTime.Date, TimeSpan.Zero);
            var entries = await _uow.TimeEntries.GetByEmployeeAndDateRangeAsync(
                clockIn.EmployeeId, dayStart, dayStart.AddDays(1), ct);
            var completed = DailyClockLimit.CompletedHours(entries, clockIn.Timestamp);
            var expected = DailyClockLimit.ExpectedOut(clockIn.Timestamp, completed);
            clockIn.SetExpectedClockOut(expected);
            _uow.TimeEntries.Update(clockIn);
            await _uow.SaveChangesAsync(ct);
            return expected;
        }

        private async Task QueueReviewAsync(
            Guid employeeId, DateTimeOffset startedAt, DateTimeOffset endedAt, CancellationToken ct)
        {
            var employee = await _uow.Employees.GetByIdAsync(employeeId, ct);
            if (employee is null)
                return;
            if (await _uow.ScreenCapture.FindOpenJobAsync(employeeId, startedAt, ct) is not null)
                return;

            var frames = await _uow.ScreenCapture.GetFramesAsync(employeeId, startedAt, endedAt, ct);
            var job = ScreenAnalysisJob.Schedule(employeeId, employee.FullName, startedAt, endedAt, frames.Count);
            await _uow.ScreenCapture.AddJobAsync(job, ct);
            await _uow.SaveChangesAsync(ct);
        }

        private async Task RecalculateTimesheetAsync(Guid employeeId, CancellationToken ct)
        {
            var period = await _uow.PayPeriods.GetCurrentAsync(ct);
            if (period is null)
                return;

            var timesheet = await _uow.Timesheets.GetByEmployeeAndPeriodAsync(employeeId, period.Id, ct);
            if (timesheet is null)
            {
                timesheet = Timesheet.CreateForPeriod(employeeId, period.Id);
                await _uow.Timesheets.AddAsync(timesheet, ct);
            }

            if (timesheet.Status is TimesheetStatus.Locked or TimesheetStatus.Approved)
                return;

            var (regular, overtime, pto, unpaid) = await _calculator.CalculateTotalsAsync(employeeId, period, ct);
            timesheet.CalculateTotals(regular, overtime, pto, unpaid);
            _uow.Timesheets.Update(timesheet);
            await _uow.SaveChangesAsync(ct);
        }
    }
}
