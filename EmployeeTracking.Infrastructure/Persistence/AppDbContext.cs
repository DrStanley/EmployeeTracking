using System.Reflection;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EmployeeTracking.Infrastructure.Persistence
{
    public class AppDbContext : IdentityDbContext<ApplicationUser>
    {
        private readonly ITenantContext? _tenant;

        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant)
            : base(options)
        {
            _tenant = tenant;
        }

        public DbSet<Company> Companies => Set<Company>();
        public DbSet<Employee> Employees => Set<Employee>();
        public DbSet<Department> Departments => Set<Department>();
        public DbSet<Shift> Shifts => Set<Shift>();
        public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();
        public DbSet<BreakEntry> BreakEntries => Set<BreakEntry>();
        public DbSet<Timesheet> Timesheets => Set<Timesheet>();
        public DbSet<TimesheetLine> TimesheetLines => Set<TimesheetLine>();
        public DbSet<ApprovalAction> ApprovalActions => Set<ApprovalAction>();
        public DbSet<PTORequest> PTORequests => Set<PTORequest>();
        public DbSet<PTOBalance> PTOBalances => Set<PTOBalance>();
        public DbSet<OvertimeRule> OvertimeRules => Set<OvertimeRule>();
        public DbSet<AttendancePolicy> AttendancePolicies => Set<AttendancePolicy>();
        public DbSet<PayPeriod> PayPeriods => Set<PayPeriod>();
        public DbSet<PayrollReport> PayrollReports => Set<PayrollReport>();
        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        public DbSet<Holiday> Holidays => Set<Holiday>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
        public DbSet<AppUsageSession> AppUsageSessions => Set<AppUsageSession>();
        public DbSet<ScreenCaptureConfig> ScreenCaptureConfigs => Set<ScreenCaptureConfig>();
        public DbSet<ScreenReview> ScreenReviews => Set<ScreenReview>();
        public DbSet<ScreenCaptureFrame> ScreenCaptureFrames => Set<ScreenCaptureFrame>();
        public DbSet<ScreenAnalysisJob> ScreenAnalysisJobs => Set<ScreenAnalysisJob>();
        public DbSet<AgentPresence> AgentPresences => Set<AgentPresence>();
        public DbSet<AgentClockChallenge> AgentClockChallenges => Set<AgentClockChallenge>();

        private bool TenantBypass => _tenant is null || _tenant.BypassFilters;
        private Guid? TenantCompanyId => _tenant?.CompanyId;
        private bool TenantIsSuperAdmin => _tenant?.IsSuperAdmin == true;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
            modelBuilder.Entity<ApplicationUser>(user =>
            {
                user.Property(u => u.AccountStatus)
                    .HasConversion<string>()
                    .HasMaxLength(20)
                    .HasDefaultValue(AccountStatus.Active);
                user.Property(u => u.SuspendedUntil);
                user.Property(u => u.CompanyId);
                user.HasIndex(u => u.CompanyId);
                user.HasQueryFilter(u =>
                    TenantBypass
                    || TenantIsSuperAdmin
                    || (TenantCompanyId != null && u.CompanyId == TenantCompanyId));
            });

            modelBuilder.Entity<Company>().HasQueryFilter(c =>
                TenantBypass
                || TenantIsSuperAdmin
                || (TenantCompanyId != null && c.Id == TenantCompanyId));

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var clr = entityType.ClrType;
                if (entityType.IsOwned() || clr == typeof(Company) || !typeof(AuditableEntity).IsAssignableFrom(clr))
                    continue;

                modelBuilder.Entity(clr).HasIndex(nameof(AuditableEntity.CompanyId));
                var method = typeof(AppDbContext)
                    .GetMethod(nameof(ApplyTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!
                    .MakeGenericMethod(clr);
                method.Invoke(this, new object[] { modelBuilder });
            }
        }

        private void ApplyTenantFilter<TEntity>(ModelBuilder modelBuilder)
            where TEntity : AuditableEntity
        {
            modelBuilder.Entity<TEntity>().HasQueryFilter(entity =>
                TenantBypass
                || (TenantCompanyId != null && entity.CompanyId == TenantCompanyId));
        }

        public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            EnforceTenantWrites();

            foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
            {
                if (entry.State == EntityState.Added)
                    entry.Entity.CreatedAt = DateTimeOffset.UtcNow;
                if (entry.State is EntityState.Added or EntityState.Modified)
                    entry.Entity.UpdatedAt = DateTimeOffset.UtcNow;
            }
            return await base.SaveChangesAsync(ct);
        }

        public override int SaveChanges()
        {
            EnforceTenantWrites();
            foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
            {
                if (entry.State == EntityState.Added)
                    entry.Entity.CreatedAt = DateTimeOffset.UtcNow;
                if (entry.State is EntityState.Added or EntityState.Modified)
                    entry.Entity.UpdatedAt = DateTimeOffset.UtcNow;
            }
            return base.SaveChanges();
        }

        private void EnforceTenantWrites()
        {
            if (_tenant?.IsReadOnly == true)
            {
                var writing = ChangeTracker.Entries().Any(entry =>
                    entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);
                if (writing)
                    throw new DomainException("This support session is read-only. Changes cannot be saved.");
            }

            foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                    continue;

                var entity = entry.Entity;
                if (entity is Company company && company.CompanyId == Guid.Empty)
                    company.AssignCompany(company.Id);

                if (TenantBypass)
                    continue;

                if (TenantCompanyId is Guid companyId)
                {
                    if (entry.State == EntityState.Added && entity.CompanyId == Guid.Empty)
                        entity.AssignCompany(companyId);

                    if (entity.CompanyId != companyId)
                        throw new DomainException("You can only access data for your company.");
                    continue;
                }

                if (TenantIsSuperAdmin)
                {
                    if (entity is not Company)
                        throw new DomainException("Super admin accounts manage companies, not company records.");
                    continue;
                }

                throw new DomainException("This account is not assigned to a company.");
            }

            foreach (var entry in ChangeTracker.Entries<ApplicationUser>())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                    continue;

                var user = entry.Entity;
                if (TenantBypass)
                    continue;

                if (TenantCompanyId is Guid companyId)
                {
                    if (entry.State == EntityState.Added && user.CompanyId is null)
                        user.CompanyId = companyId;
                    if (user.CompanyId != companyId)
                        throw new DomainException("You can only access accounts for your company.");
                    continue;
                }

                if (TenantIsSuperAdmin)
                    continue;

                throw new DomainException("This account is not assigned to a company.");
            }
        }
    }
}
