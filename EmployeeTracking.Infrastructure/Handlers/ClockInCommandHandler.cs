using EmployeeTracking.Application.Commands.ClockIn;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Application.Time;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.ValueObjects;
using EmployeeTracking.Infrastructure.Services;
using MediatR;

namespace EmployeeTracking.Infrastructure.Handlers
{

    public class ClockInCommandHandler : IRequestHandler<ClockInCommand, ClockInResponse>
    {
        private readonly IUnitOfWork _uow;
        private readonly ITimeEntryFactory _factory;
        private readonly IAutoClockOutService _autoClockOut;
        private readonly IAgentAttestationService _attestation;
        private readonly IAgentWatchdogService _watchdog;

        public ClockInCommandHandler(
            IUnitOfWork uow,
            ITimeEntryFactory factory,
            IAutoClockOutService autoClockOut,
            IAgentAttestationService attestation,
            IAgentWatchdogService watchdog)
        {
            _uow = uow;
            _factory = factory;
            _autoClockOut = autoClockOut;
            _attestation = attestation;
            _watchdog = watchdog;
        }

        public async Task<ClockInResponse> Handle(
            ClockInCommand request, CancellationToken ct)
        {
            // 1. Verify employee exists and is active
            var employee = await _uow.Employees.GetByIdAsync(request.EmployeeId, ct)
                ?? throw new NotFoundException(nameof(Employee), request.EmployeeId);

            if (!employee.IsActive)
                throw new DomainException("Inactive employees cannot clock in.");

            await _autoClockOut.CloseIfDueAsync(request.EmployeeId, ct);
            await _watchdog.CloseIfMissingAsync(request.EmployeeId, ct);

            await _attestation.VerifyClockInAsync(
                request.EmployeeId,
                request.DeviceId,
                request.ChallengeId,
                request.Nonce,
                request.Signature,
                request.SignedAt,
                ct);

            // 2. Prevent double punch
            var hasOpenPunch = await _uow.TimeEntries
                .HasOpenClockInAsync(request.EmployeeId, ct);

            if (hasOpenPunch)
                throw new DomainException(
                    "You already have an open clock-in. Please clock out first.");

            // 3. Build location metadata
            LocationMetadata? location = null;
            if (request.Latitude.HasValue && request.Longitude.HasValue)
            {
                location = new LocationMetadata(
                    request.Latitude,
                    request.Longitude,
                    request.DeviceId,
                    null);
            }

            var source = Domain.Enums.TimeEntrySource.WebApp;

            // 4. Create the time entry
            var now = DateTimeOffset.UtcNow;
            var dayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
            var today = await _uow.TimeEntries.GetByEmployeeAndDateRangeAsync(
                request.EmployeeId, dayStart, dayStart.AddDays(1), ct);
            var completed = DailyClockLimit.CompletedHours(today, now);
            if (completed >= DailyClockLimit.MaxHours)
                throw new DomainException("You have already worked 9 hours today.");

            var entry = _factory.CreateClockIn(
                request.EmployeeId,
                source,
                now,
                location);
            entry.SetExpectedClockOut(DailyClockLimit.ExpectedOut(now, completed));

            await _uow.TimeEntries.AddAsync(entry, ct);
            await _uow.SaveChangesAsync(ct);

            return new ClockInResponse(
                EntryId: entry.Id,
                EmployeeId: entry.EmployeeId,
                Timestamp: entry.Timestamp,
                Message: $"Clocked in successfully at {entry.Timestamp:HH:mm} UTC. Expected clock-out is {entry.ExpectedClockOutAt:HH:mm} UTC.",
                ExpectedClockOutAt: entry.ExpectedClockOutAt);
        }
    }
}
