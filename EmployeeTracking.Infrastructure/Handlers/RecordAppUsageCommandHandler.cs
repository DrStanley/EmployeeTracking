using EmployeeTracking.Application.Commands.Activity;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Services;
using MediatR;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class RecordAppUsageCommandHandler
        : IRequestHandler<RecordAppUsageCommand, RecordAppUsageResult>
    {
        private readonly IUnitOfWork _uow;
        private readonly IAgentAttestationService _attestation;

        public RecordAppUsageCommandHandler(IUnitOfWork uow, IAgentAttestationService attestation)
        {
            _uow = uow;
            _attestation = attestation;
        }

        public async Task<RecordAppUsageResult> Handle(
            RecordAppUsageCommand request, CancellationToken ct)
        {
            var employee = await _uow.Employees.GetByIdAsync(request.EmployeeId, ct)
                ?? throw new NotFoundException(nameof(Employee), request.EmployeeId);

            if (!employee.IsActive)
                throw new DomainException("Employee profile is inactive.");

            if (request.Source == AppUsageSource.System)
                await RequireSignedSystemSessionAsync(request, ct);
            else
                RequireManualSession(request);

            var existing = await _uow.AppUsage.FindDuplicateAsync(
                request.EmployeeId,
                request.AppName.Trim(),
                request.StartedAt,
                request.EndedAt,
                request.Source,
                ct);

            if (existing is not null)
                return new RecordAppUsageResult(existing.Id, existing.DurationHours);

            var session = AppUsageSession.Record(
                request.EmployeeId,
                request.AppName,
                request.StartedAt,
                request.EndedAt,
                request.Source);

            await _uow.AppUsage.AddAsync(session, ct);
            await _uow.SaveChangesAsync(ct);

            return new RecordAppUsageResult(session.Id, session.DurationHours);
        }

        private static void RequireManualSession(RecordAppUsageCommand request)
        {
            if (request.EndedAt - request.StartedAt > TimeSpan.FromHours(12))
                throw new DomainException("Manual activity cannot cover more than 12 hours.");
            if (request.EndedAt > DateTimeOffset.UtcNow.AddMinutes(2))
                throw new DomainException("Manual activity cannot end in the future.");
        }

        private async Task RequireSignedSystemSessionAsync(RecordAppUsageCommand request, CancellationToken ct)
        {
            if (request.SignedAt is null || string.IsNullOrWhiteSpace(request.DeviceId))
                throw new DomainException("System activity must be signed by EmpTrack Desktop.");

            var payload = AgentSignature.ActivityPayload(
                request.EmployeeId,
                request.DeviceId,
                request.SignedAt.Value,
                request.AppName,
                request.StartedAt,
                request.EndedAt);
            await _attestation.VerifySignedRequestAsync(
                request.EmployeeId,
                request.DeviceId,
                request.SignedAt,
                request.Signature,
                payload,
                ct);

            if (!await _uow.TimeEntries.HasOpenClockInAsync(request.EmployeeId, ct))
                throw new DomainException("System activity can only be recorded while clocked in.");

            var clockIn = await _uow.TimeEntries.GetLatestOpenClockInAsync(request.EmployeeId, ct);
            if (clockIn is not null && request.StartedAt < clockIn.Timestamp.AddMinutes(-1))
                throw new DomainException("System activity cannot start before the current clock-in.");

            if (request.EndedAt > DateTimeOffset.UtcNow.AddMinutes(2))
                throw new DomainException("System activity cannot end in the future.");
        }
    }
}
