using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Application.Queries.Timesheets;
using EmployeeTracking.Application.Time;
using EmployeeTracking.Infrastructure.Services;
using MediatR;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class GetClockStatusHandler
    : IRequestHandler<GetClockStatus, ClockStatusDto>
    {
        private readonly IUnitOfWork _uow;
        private readonly IAutoClockOutService _autoClockOut;

        public GetClockStatusHandler(IUnitOfWork uow, IAutoClockOutService autoClockOut)
        {
            _uow = uow;
            _autoClockOut = autoClockOut;
        }

        public async Task<ClockStatusDto> Handle(
            GetClockStatus request, CancellationToken ct)
        {
            await _autoClockOut.CloseIfDueAsync(request.EmployeeId, ct);
            var entries = await _uow.TimeEntries.GetByEmployeeAsync(request.EmployeeId, ct);
            return ClockStateReader.Read(entries);
        }
    }
}
