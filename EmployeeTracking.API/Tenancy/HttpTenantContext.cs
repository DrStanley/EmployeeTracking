using System.Security.Claims;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Common;

namespace EmployeeTracking.API.Tenancy
{
    public class HttpTenantContext : ITenantContext
    {
        private readonly IHttpContextAccessor _http;
        private int _bypass;
        private Guid? _overrideCompanyId;

        public HttpTenantContext(IHttpContextAccessor http) => _http = http;

        public Guid? CompanyId
        {
            get
            {
                if (_overrideCompanyId is Guid overridden)
                    return overridden;

                var user = _http.HttpContext?.User;
                if (user?.Identity?.IsAuthenticated != true)
                    return null;

                return Guid.TryParse(user.FindFirstValue("companyId"), out var id) && id != Guid.Empty
                    ? id
                    : null;
            }
        }

        public bool IsSuperAdmin
            => _http.HttpContext?.User?.IsInRole("SuperAdmin") == true;

        public bool IsCompanyAdmin
            => _http.HttpContext?.User?.IsInRole("Admin") == true && !IsSuperAdmin;

        public bool IsReadOnly
            => _http.HttpContext?.User?.HasClaim("impersonating", "true") == true;

        public bool BypassFilters => _bypass > 0;

        public IDisposable BeginBypass()
        {
            _bypass++;
            return new Pop(() => _bypass--);
        }

        public IDisposable UseCompany(Guid companyId)
        {
            if (companyId == Guid.Empty)
                throw new DomainException("Company is required.");
            var previous = _overrideCompanyId;
            _overrideCompanyId = companyId;
            return new Pop(() => _overrideCompanyId = previous);
        }

        public Guid RequireCompanyId()
            => CompanyId ?? throw new DomainException("This account is not assigned to a company.");

        private sealed class Pop : IDisposable
        {
            private readonly Action _dispose;
            public Pop(Action dispose) => _dispose = dispose;
            public void Dispose() => _dispose();
        }
    }
}
