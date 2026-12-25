using EmployeeTracking.Domain.Common;

namespace EmployeeTracking.Domain.Entities
{
    public class ScreenCaptureConfig : AuditableEntity
    {
        public static readonly Guid DefaultId = Guid.Parse("b7c1a2e4-6d5f-4a18-9c33-1e0f8a7b2d44");

        public Guid Id { get; private set; }
        public bool Enabled { get; private set; }
        public int IntervalMinutes { get; private set; }
        public string ProductiveApps { get; private set; } = "EmpTrack Desktop,EmpTrack,Excel,Word,Outlook,Visual Studio,Code,chrome";

        private ScreenCaptureConfig() { }

        public static ScreenCaptureConfig CreateDefault() => new()
        {
            Id = Guid.NewGuid(),
            Enabled = true,
            IntervalMinutes = 5,
            ProductiveApps = "EmpTrack Desktop,EmpTrack,Excel,Word,Outlook,Visual Studio,Code,chrome"
        };

        public void Update(bool enabled, int intervalMinutes, string? productiveApps = null)
        {
            if (intervalMinutes < 1 || intervalMinutes > 60)
                throw new DomainException("Capture interval must be between 1 and 60 minutes.");

            Enabled = enabled;
            IntervalMinutes = intervalMinutes;
            if (productiveApps != null)
            {
                var names = productiveApps
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                ProductiveApps = string.Join(',', names);
            }
        }

        public bool IsProductive(string appName)
        {
            if (string.IsNullOrWhiteSpace(appName) || string.Equals(appName, "Idle", StringComparison.OrdinalIgnoreCase))
                return false;
            return ProductiveApps
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(name => string.Equals(name, appName.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}
