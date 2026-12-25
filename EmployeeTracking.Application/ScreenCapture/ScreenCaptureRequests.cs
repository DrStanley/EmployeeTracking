using EmployeeTracking.Application.DTOs;
using MediatR;

namespace EmployeeTracking.Application.ScreenCapture
{
    public record GetScreenCaptureConfigQuery() : IRequest<ScreenCaptureConfigDto>;

    public record UpdateScreenCaptureConfigCommand(bool Enabled, int IntervalMinutes, string? ProductiveApps) : IRequest<ScreenCaptureConfigDto>;

    public record UploadScreenFrameCommand(
        Guid EmployeeId,
        DateTimeOffset CapturedAt,
        Stream Content,
        string ContentType,
        string? DeviceId = null,
        DateTimeOffset? SignedAt = null,
        string? Signature = null) : IRequest<ScreenFrameDto>;

    public record CompleteScreenReviewCommand(
        Guid EmployeeId,
        DateTimeOffset StartedAt,
        DateTimeOffset EndedAt,
        string? DeviceId = null,
        DateTimeOffset? SignedAt = null,
        string? Signature = null) : IRequest<CompleteScreenReviewResult>;

    public record UploadScreenBatchCommand(
        Guid EmployeeId,
        Stream Archive,
        string? DeviceId = null,
        DateTimeOffset? SignedAt = null,
        string? Signature = null) : IRequest<UploadScreenBatchResult>;

    public record GetScreenReviewsQuery(
        Guid RequesterId,
        bool IsAdmin,
        bool IsManager) : IRequest<IReadOnlyList<ScreenReviewDto>>;

    public record HeartbeatCommand(
        Guid EmployeeId,
        string DeviceId,
        string? Hostname,
        string? Platform,
        string? CurrentApp,
        bool Idle,
        DateTimeOffset? SignedAt = null,
        string? Signature = null) : IRequest;
}
