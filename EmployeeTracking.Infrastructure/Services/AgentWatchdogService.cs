using EmployeeTracking.Application.Agent;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;

namespace EmployeeTracking.Infrastructure.Services
{
    public class AgentWatchdogService : IAgentWatchdogService
    {
        public const string AutoNotes = "Automatic clock-out because EmpTrack Desktop stopped reporting.";
        public const string AutoMessage = "You were clocked out automatically because EmpTrack Desktop stopped running.";

        private readonly IUnitOfWork _uow;
        private readonly ITimeEntryFactory _factory;
        private readonly ITimesheetCalculationService _calculator;
        private readonly INotificationService _notifications;
        private readonly IAgentAttestationService _attestation;

        public AgentWatchdogService(
            IUnitOfWork uow,
            ITimeEntryFactory factory,
            ITimesheetCalculationService calculator,
            INotificationService notifications,
            IAgentAttestationService attestation)
        {
            _uow = uow;
            _factory = factory;
            _calculator = calculator;
            _notifications = notifications;
            _attestation = attestation;
        }

        public async Task CloseMissingAgentsAsync(CancellationToken ct)
        {
            var open = await _uow.TimeEntries.GetOpenClockInsAsync(ct);
            foreach (var clockIn in open)
                await CloseIfMissingAsync(clockIn.EmployeeId, ct);
        }

        public async Task<bool> CloseIfMissingAsync(Guid employeeId, CancellationToken ct)
        {
            if (!await _uow.TimeEntries.HasOpenClockInAsync(employeeId, ct))
                return false;

            var clockIn = await _uow.TimeEntries.GetLatestOpenClockInAsync(employeeId, ct);
            if (clockIn is null || clockIn.EntryType != TimeEntryType.ClockIn)
                return false;

            var now = DateTimeOffset.UtcNow;
            if (clockIn.Timestamp > now.Subtract(AgentPresenceWindow.Recent))
                return false;

            if (await _attestation.HasRecentAgentAsync(employeeId, ct))
                return false;

            if (!await _uow.TimeEntries.HasOpenClockInAsync(employeeId, ct))
                return false;

            var entries = await _uow.TimeEntries.GetByEmployeeAsync(employeeId, ct);
            var openBreak = entries
                .Where(e => e.EntryType == TimeEntryType.BreakStart && e.Timestamp > clockIn.Timestamp)
                .OrderByDescending(e => e.Timestamp)
                .FirstOrDefault();
            if (openBreak is not null && !entries.Any(e => e.EntryType == TimeEntryType.BreakEnd && e.Timestamp > openBreak.Timestamp))
            {
                await _uow.TimeEntries.AddAsync(
                    _factory.CreateBreakEnd(employeeId, TimeEntrySource.SystemCorrection, now), ct);
            }

            var clockOut = TimeEntry.Create(
                employeeId,
                TimeEntryType.ClockOut,
                TimeEntrySource.SystemCorrection,
                now,
                notes: AutoNotes);
            await _uow.TimeEntries.AddAsync(clockOut, ct);
            await _uow.SaveChangesAsync(ct);
            await RecalculateTimesheetAsync(employeeId, ct);
            await QueueReviewAsync(employeeId, clockIn.Timestamp, now, ct);
            await _notifications.SendAsync(new NotificationPayload(
                employeeId,
                NotificationType.MissedPunch,
                AutoMessage), ct);
            return true;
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
