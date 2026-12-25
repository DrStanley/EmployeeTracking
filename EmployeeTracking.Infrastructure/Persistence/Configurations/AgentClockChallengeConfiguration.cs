using EmployeeTracking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeTracking.Infrastructure.Persistence.Configurations
{
    public class AgentClockChallengeConfiguration : IEntityTypeConfiguration<AgentClockChallenge>
    {
        public void Configure(EntityTypeBuilder<AgentClockChallenge> builder)
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Nonce).HasMaxLength(64).IsRequired();
            builder.HasIndex(p => new { p.EmployeeId, p.ExpiresAt });
        }
    }
}
