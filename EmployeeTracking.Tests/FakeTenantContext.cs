using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;

namespace EmployeeTracking.Tests
{
    public sealed class FakeTenantContext : ITenantContext
    {
        private int _bypass;
        private Guid? _overrideCompanyId;

        public Guid? CompanyId { get; set; }
        public bool IsSuperAdmin { get; set; }
        public bool IsCompanyAdmin { get; set; }
        public bool IsReadOnly { get; set; }
        public bool BypassFilters => _bypass > 0;

        Guid? ITenantContext.CompanyId => _overrideCompanyId ?? CompanyId;

        public IDisposable BeginBypass()
        {
            _bypass++;
            return new Pop(() => _bypass--);
        }

        public IDisposable UseCompany(Guid companyId)
        {
            var previous = _overrideCompanyId;
            _overrideCompanyId = companyId;
            return new Pop(() => _overrideCompanyId = previous);
        }

        public Guid RequireCompanyId()
            => ((ITenantContext)this).CompanyId ?? throw new DomainException("This account is not assigned to a company.");

        private sealed class Pop : IDisposable
        {
            private readonly Action _dispose;
            public Pop(Action dispose) => _dispose = dispose;
            public void Dispose() => _dispose();
        }
    }
}
