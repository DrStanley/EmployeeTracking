namespace EmployeeTracking.Application.DTOs
{
    public record AgentRegisterRequest(
        string DeviceId,
        string? Hostname,
        string? Platform,
        string PublicKey,
        DateTimeOffset SignedAt,
        string Signature);

    public record AgentRegisterResponse(string DeviceId);
}
