namespace EmployeeTracking.Application.DTOs
{
    public record AgentRegisterRequest(string DeviceId, string? Hostname, string? Platform);

    public record AgentRegisterResponse(string DeviceId, string DeviceSecret);
}
