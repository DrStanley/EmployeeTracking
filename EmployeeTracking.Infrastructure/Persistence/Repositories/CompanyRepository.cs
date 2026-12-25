using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EmployeeTracking.Infrastructure.Persistence.Repositories
{
    public class CompanyRepository : ICompanyRepository
    {
        private readonly AppDbContext _context;
        public CompanyRepository(AppDbContext context) => _context = context;

        public Task<Company?> GetByIdAsync(Guid id, CancellationToken ct = default)
            => _context.Companies.FirstOrDefaultAsync(c => c.Id == id, ct);

        public Task<Company?> GetByNameAsync(string name, CancellationToken ct = default)
            => _context.Companies.FirstOrDefaultAsync(
                c => c.Name == name.Trim(), ct);

        public async Task<IReadOnlyList<Company>> GetAllAsync(CancellationToken ct = default)
            => await _context.Companies.OrderBy(c => c.Name).ToListAsync(ct);

        public async Task AddAsync(Company company, CancellationToken ct = default)
            => await _context.Companies.AddAsync(company, ct);
    }
}
