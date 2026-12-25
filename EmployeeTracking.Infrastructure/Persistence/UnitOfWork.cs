using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Interfaces.Repositories;
using EmployeeTracking.Infrastructure.Persistence.Repositories;

namespace EmployeeTracking.Infrastructure.Persistence
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly AppDbContext _context;

        public ICompanyRepository Companies { get; }
        public IEmployeeRepository Employees { get; }
        public ITimeEntryRepository TimeEntries { get; }
        public ITimesheetRepository Timesheets { get; }
        public IPTORepository PTORequests { get; }
        public IPTOBalanceRepository PTOBalances { get; }
        public IPayPeriodRepository PayPeriods { get; }
        public IPayrollReportRepository PayrollReports { get; }
        public INotificationRepository Notifications { get; }
        public IAttendancePolicyRepository AttendancePolicies { get; }
        public IShiftRepository Shifts { get; }
        public IHolidayRepository Holidays { get; }
        public IOvertimeRuleRepository OvertimeRules { get; }
        public IRefreshTokenRepository RefreshTokens { get; }
        public IAppUsageRepository AppUsage { get; }
        public IAuditLogRepository AuditLogs { get; }
        public IScreenCaptureRepository ScreenCapture { get; }
        public IAgentPresenceRepository AgentPresence { get; }

        public UnitOfWork(AppDbContext context)
        {
            _context = context;
            Companies = new CompanyRepository(context);
            Employees = new EmployeeRepository(context);
            TimeEntries = new TimeEntryRepository(context);
            Timesheets = new TimesheetRepository(context);
            PTORequests = new PTORepository(context);
            PTOBalances = new PTOBalanceRepository(context);
            PayPeriods = new PayPeriodRepository(context);
            PayrollReports = new PayrollReportRepository(context);
            Notifications = new NotificationRepository(context);
            AttendancePolicies = new AttendancePolicyRepository(context);
            Shifts = new ShiftRepository(context);
            Holidays = new HolidayRepository(context);
            OvertimeRules = new OvertimeRuleRepository(context);
            RefreshTokens = new RefreshTokenRepository(context);
            AppUsage = new AppUsageRepository(context);
            AuditLogs = new AuditLogRepository(context);
            ScreenCapture = new ScreenCaptureRepository(context);
            AgentPresence = new AgentPresenceRepository(context);
        }

        public async Task<int> SaveChangesAsync(CancellationToken ct = default)
            => await _context.SaveChangesAsync(ct);

        public void Dispose() => _context.Dispose();
    }
}
