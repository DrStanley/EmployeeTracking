using EmployeeTracking.Domain.Common;

namespace EmployeeTracking.Domain.Entities
{
    public class AgentClockChallenge : AuditableEntity
    {
        public Guid Id { get; private set; }
        public Guid EmployeeId { get; private set; }
        public string Nonce { get; private set; } = string.Empty;
        public DateTimeOffset ExpiresAt { get; private set; }
        public DateTimeOffset? ConsumedAt { get; private set; }

        private AgentClockChallenge() { }

        public static AgentClockChallenge Issue(Guid employeeId, TimeSpan ttl)
        {
            if (employeeId == Guid.Empty)
                throw new DomainException("Employee is required.");

            var now = DateTimeOffset.UtcNow;
            return new AgentClockChallenge
            {
                Id = Guid.NewGuid(),
                EmployeeId = employeeId,
                Nonce = Convert.ToHexString(Guid.NewGuid().ToByteArray())
                    + Convert.ToHexString(Guid.NewGuid().ToByteArray()),
                ExpiresAt = now.Add(ttl)
            };
        }

        public bool IsOpen(DateTimeOffset now) => ConsumedAt is null && ExpiresAt > now;

        public void Consume(DateTimeOffset now)
        {
            if (!IsOpen(now))
                throw new DomainException("This clock-in challenge is no longer valid. Request a new one.");
            ConsumedAt = now;
        }
    }
}
