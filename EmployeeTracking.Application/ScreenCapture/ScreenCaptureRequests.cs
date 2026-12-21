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
        string ContentType) : IRequest<ScreenFrameDto>;

    public record CompleteScreenReviewCommand(
        Guid EmployeeId,
        DateTimeOffset StartedAt,
        DateTimeOffset EndedAt) : IRequest<CompleteScreenReviewResult>;

    public record UploadScreenBatchCommand(
        Guid EmployeeId,
        Stream Archive) : IRequest<UploadScreenBatchResult>;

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
        bool Idle) : IRequest;
}
