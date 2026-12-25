using EmployeeTracking.Domain.Common;

namespace EmployeeTracking.Domain.Entities
{
    public class Company : AuditableEntity
    {
        public static readonly Guid DemoId = Guid.Parse("d3a0c0de-0000-4000-8000-000000000001");
        public const string DemoName = "demo";

        public Guid Id { get; private set; }
        public string Name { get; private set; } = string.Empty;
        public bool IsActive { get; private set; } = true;

        private Company() { }

        public static Company Create(string name)
        {
            name = name?.Trim() ?? string.Empty;
            if (name.Length is < 2 or > 120)
                throw new DomainException("Company name must be between 2 and 120 characters.");

            var company = new Company
            {
                Id = Guid.NewGuid(),
                Name = name,
                IsActive = true
            };
            company.AssignCompany(company.Id);
            return company;
        }

        public static Company CreateDemo()
        {
            var company = new Company
            {
                Id = DemoId,
                Name = DemoName,
                IsActive = true
            };
            company.AssignCompany(company.Id);
            return company;
        }

        public void Rename(string name)
        {
            name = name?.Trim() ?? string.Empty;
            if (name.Length is < 2 or > 120)
                throw new DomainException("Company name must be between 2 and 120 characters.");
            Name = name;
        }

        public void Deactivate() => IsActive = false;
        public void Activate() => IsActive = true;
    }
}
