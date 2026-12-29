using EmployeeTracking.Application.DTOs;
using MediatR;

namespace EmployeeTracking.Application.Queries.Timesheets
{
    public record GetTimesheetQuery(
     Guid EmployeeId,
     Guid PayPeriodId,
     Guid RequesterId,
     bool IsAdmin,
     bool IsManager
 ) : IRequest<TimesheetDto>;
}
