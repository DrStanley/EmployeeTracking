namespace EmployeeTracking.Application.Interfaces
{
    public interface ITenantContext
    {
        Guid? CompanyId { get; }
        bool IsSuperAdmin { get; }
        bool IsCompanyAdmin { get; }
        bool IsReadOnly { get; }
        bool BypassFilters { get; }
        IDisposable BeginBypass();
        IDisposable UseCompany(Guid companyId);
        Guid RequireCompanyId();
    }
}
