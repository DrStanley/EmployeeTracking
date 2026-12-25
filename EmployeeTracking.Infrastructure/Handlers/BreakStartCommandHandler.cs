using EmployeeTracking.Application.Commands.ClockIn;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Services;
using MediatR;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class BreakStartCommandHandler
    : IRequestHandler<BreakStartCommand, BreakStartResponse>
    {
        private readonly IUnitOfWork _uow;
        private readonly ITimeEntryFactory _factory;
        private readonly IAutoClockOutService _autoClockOut;
        private readonly IAgentWatchdogService _watchdog;
        private readonly IAgentAttestationService _attestation;

        public BreakStartCommandHandler(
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

        public async Task<BreakStartResponse> Handle(
            BreakStartCommand request, CancellationToken ct)
        {
            if (await _autoClockOut.CloseIfDueAsync(request.EmployeeId, ct) is not null)
                throw new DomainException("You were clocked out automatically at the 9 hour limit.");
            if (await _watchdog.CloseIfMissingAsync(request.EmployeeId, ct))
                throw new DomainException("You were clocked out automatically because EmpTrack Desktop stopped running.");
            if (!await _attestation.HasRecentAgentAsync(request.EmployeeId, ct))
                throw new DomainException("EmpTrack Desktop must be running to start a break.");

            var hasOpenPunch = await _uow.TimeEntries
                .HasOpenClockInAsync(request.EmployeeId, ct);

            if (!hasOpenPunch)
                throw new DomainException(
                    "You must be clocked in before starting a break.");

            var employee = await _uow.Employees.GetByIdAsync(request.EmployeeId, ct)
                ?? throw new NotFoundException(nameof(Employee), request.EmployeeId);

            var entry = _factory.CreateBreakStart(
                request.EmployeeId,
                TimeEntrySource.WebApp,
                DateTimeOffset.UtcNow);

            await _uow.TimeEntries.AddAsync(entry, ct);
            await _uow.SaveChangesAsync(ct);

            return new BreakStartResponse(
                EntryId: entry.Id,
                EmployeeId: entry.EmployeeId,
                Timestamp: entry.Timestamp,
                Message: $"Break started at {entry.Timestamp:HH:mm} UTC.");
        }
    }
}
