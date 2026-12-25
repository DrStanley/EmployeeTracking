using EmployeeTracking.Domain.Interfaces;
using System.ComponentModel.DataAnnotations.Schema;

namespace EmployeeTracking.Domain.Common
{
    public abstract class AuditableEntity
    {
        public Guid CompanyId { get; private set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }

        private readonly List<IDomainEvent> _domainEvents = new();

        [NotMapped]
        public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

        public void AssignCompany(Guid companyId)
        {
            if (companyId == Guid.Empty)
                throw new DomainException("Company is required.");
            if (CompanyId != Guid.Empty && CompanyId != companyId)
                throw new DomainException("A record cannot be moved to another company.");
            CompanyId = companyId;
        }

        protected void AddDomainEvent(IDomainEvent domainEvent)
            => _domainEvents.Add(domainEvent);

        public void ClearDomainEvents()
            => _domainEvents.Clear();
    }
}
