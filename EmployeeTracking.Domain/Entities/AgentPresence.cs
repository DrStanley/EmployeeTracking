using EmployeeTracking.Domain.Common;

namespace EmployeeTracking.Domain.Entities
{
    public class AgentPresence : AuditableEntity
    {
        public Guid Id { get; private set; }
        public Guid EmployeeId { get; private set; }
        public string DeviceId { get; private set; } = string.Empty;
        public string DeviceSecret { get; private set; } = string.Empty;
        public string Hostname { get; private set; } = string.Empty;
        public string Platform { get; private set; } = string.Empty;
        public string? CurrentApp { get; private set; }
        public bool Idle { get; private set; }
        public DateTimeOffset LastSeenAt { get; private set; }

        private AgentPresence() { }

        public static AgentPresence Register(Guid employeeId, string deviceId, string hostname, string platform)
        {
            if (employeeId == Guid.Empty)
                throw new DomainException("Employee is required.");
            if (string.IsNullOrWhiteSpace(deviceId))
                throw new DomainException("Device id is required.");

            return new AgentPresence
            {
                Id = Guid.NewGuid(),
                EmployeeId = employeeId,
                DeviceId = deviceId.Trim(),
                Hostname = hostname?.Trim() ?? string.Empty,
                Platform = platform?.Trim() ?? string.Empty,
                LastSeenAt = DateTimeOffset.UtcNow
            };
        }

        public void BindSecret(string publicKey)
        {
            if (string.IsNullOrWhiteSpace(publicKey) || publicKey.Trim().Length < 80)
                throw new DomainException("Device public key is required.");
            DeviceSecret = publicKey.Trim();
        }

        public bool HasSecret => !string.IsNullOrWhiteSpace(DeviceSecret) && DeviceSecret.Length >= 80;

        public void Touch(string hostname, string platform, string? currentApp, bool idle)
        {
            Hostname = hostname?.Trim() ?? Hostname;
            Platform = platform?.Trim() ?? Platform;
            CurrentApp = string.IsNullOrWhiteSpace(currentApp) ? null : currentApp.Trim();
            Idle = idle;
            LastSeenAt = DateTimeOffset.UtcNow;
        }
    }
}
