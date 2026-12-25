using EmployeeTracking.Application.Commands.ClockIn;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Services;
using MediatR;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class BreakEndCommandHandler
    : IRequestHandler<BreakEndCommand, BreakEndResponse>
    {
        private readonly IUnitOfWork _uow;
        private readonly ITimeEntryFactory _factory;
        private readonly IAutoClockOutService _autoClockOut;
        private readonly IAgentWatchdogService _watchdog;
        private readonly IAgentAttestationService _attestation;

        public BreakEndCommandHandler(
            IUnitOfWork uow,
            ITimeEntryFactory factory,
            IAutoClockOutService autoClockOut,
            IAgentWatchdogService watchdog,
            IAgentAttestationService attestation)
        {
            _uow = uow;
            _factory = factory;
            _autoClockOut = autoClockOut;
            _watchdog = watchdog;
            _attestation = attestation;
        }

        public async Task<BreakEndResponse> Handle(
            BreakEndCommand request, CancellationToken ct)
        {
            if (await _autoClockOut.CloseIfDueAsync(request.EmployeeId, ct) is not null)
                throw new DomainException("You were clocked out automatically at the 9 hour limit.");
            if (await _watchdog.CloseIfMissingAsync(request.EmployeeId, ct))
                throw new DomainException("You were clocked out automatically because EmpTrack Desktop stopped running.");
            if (!await _attestation.HasRecentAgentAsync(request.EmployeeId, ct))
                throw new DomainException("EmpTrack Desktop must be running to end a break.");

            var entries = await _uow.TimeEntries
                .GetByEmployeeAsync(request.EmployeeId, ct);

            var openBreak = entries
                .Where(e => e.EntryType == TimeEntryType.BreakStart)
                .OrderByDescending(e => e.Timestamp)
                .FirstOrDefault();

            // Make sure there is no matching break-end after it
            if (openBreak is not null)
            {
                var hasMatchingEnd = entries.Any(e =>
                    e.EntryType == TimeEntryType.BreakEnd &&
                    e.Timestamp > openBreak.Timestamp);

                if (hasMatchingEnd)
                    openBreak = null;
            }

            if (openBreak is null)
                throw new DomainException(
                    "No open break found. Start a break first.");

            var now = DateTimeOffset.UtcNow;
            var entry = _factory.CreateBreakEnd(
                request.EmployeeId,
                TimeEntrySource.WebApp,
                now);

            var breakDuration = (decimal)(now - openBreak.Timestamp).TotalHours;

            await _uow.TimeEntries.AddAsync(entry, ct);
            await _uow.SaveChangesAsync(ct);

            return new BreakEndResponse(
                EntryId: entry.Id,
                EmployeeId: entry.EmployeeId,
                Timestamp: entry.Timestamp,
                BreakDurationHours: Math.Round(breakDuration, 2),
                Message: $"Break ended. Duration: {Math.Round(breakDuration * 60, 0)} minutes.");
        }
    }
}
