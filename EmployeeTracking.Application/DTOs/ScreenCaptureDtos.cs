namespace EmployeeTracking.Application.DTOs
{
    public record ScreenCaptureConfigDto(bool Enabled, int IntervalMinutes, string ProductiveApps);

    public record UpdateScreenCaptureConfigRequest(bool Enabled, int IntervalMinutes, string? ProductiveApps);

    public record CompleteScreenReviewRequest(DateTimeOffset StartedAt, DateTimeOffset EndedAt);

    public record ScreenFrameDto(Guid Id, string StorageKey);

    public record CompleteScreenReviewResult(Guid Id, int FrameCount);

    public record UploadScreenBatchResult(int FrameCount);

    public record HeartbeatRequest(
        string DeviceId,
        string? Hostname,
        string? Platform,
        string? CurrentApp,
        bool Idle,
        DateTimeOffset? SignedAt = null,
        string? Signature = null);

    public record ScreenReviewDto(
        Guid Id,
        Guid EmployeeId,
        string EmployeeName,
        DateTimeOffset StartedAt,
        DateTimeOffset EndedAt,
        int FrameCount,
        IReadOnlyList<string> Findings,
        string Status,
        IReadOnlyList<string> Apps);
}
