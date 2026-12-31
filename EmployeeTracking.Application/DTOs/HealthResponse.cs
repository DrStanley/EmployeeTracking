namespace EmployeeTracking.Application.DTOs
{
    public class HealthResponse
    {
        public string Status { get; set; } = "ok";
        public string Api { get; set; } = "ok";
        public string Database { get; set; } = "ok";
        public int PendingMigrations { get; set; }
        public DateTimeOffset CheckedAt { get; set; }
    }
}
