using EmployeeTracking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeTracking.Infrastructure.Persistence.Configurations
{
    public class AgentPresenceConfiguration : IEntityTypeConfiguration<AgentPresence>
    {
        public void Configure(EntityTypeBuilder<AgentPresence> builder)
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.DeviceId).HasMaxLength(100).IsRequired();
            builder.Property(p => p.DeviceSecret).HasMaxLength(512).IsRequired();
            builder.Property(p => p.Hostname).HasMaxLength(200);
            builder.Property(p => p.Platform).HasMaxLength(50);
            builder.Property(p => p.CurrentApp).HasMaxLength(100);
            builder.HasIndex(p => new { p.EmployeeId, p.DeviceId }).IsUnique();
        }
    }
}
