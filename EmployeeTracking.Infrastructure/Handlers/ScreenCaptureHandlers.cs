using EmployeeTracking.Application.Activity;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Application.ScreenCapture;
using EmployeeTracking.Domain.Common;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Infrastructure.Services;
using MediatR;

namespace EmployeeTracking.Infrastructure.Handlers
{
    public class GetScreenCaptureConfigHandler : IRequestHandler<GetScreenCaptureConfigQuery, ScreenCaptureConfigDto>
    {
        private readonly IUnitOfWork _uow;
        public GetScreenCaptureConfigHandler(IUnitOfWork uow) => _uow = uow;

        public async Task<ScreenCaptureConfigDto> Handle(GetScreenCaptureConfigQuery request, CancellationToken ct)
        {
            var config = await EnsureConfig(ct);
            return new ScreenCaptureConfigDto(config.Enabled, config.IntervalMinutes, config.ProductiveApps);
        }

        private async Task<ScreenCaptureConfig> EnsureConfig(CancellationToken ct)
        {
            var config = await _uow.ScreenCapture.GetConfigAsync(ct);
            if (config != null) return config;
            config = ScreenCaptureConfig.CreateDefault();
            await _uow.ScreenCapture.AddConfigAsync(config, ct);
            await _uow.SaveChangesAsync(ct);
            return config;
        }
    }

    public class UpdateScreenCaptureConfigHandler : IRequestHandler<UpdateScreenCaptureConfigCommand, ScreenCaptureConfigDto>
    {
        private readonly IUnitOfWork _uow;
        public UpdateScreenCaptureConfigHandler(IUnitOfWork uow) => _uow = uow;

        public async Task<ScreenCaptureConfigDto> Handle(UpdateScreenCaptureConfigCommand request, CancellationToken ct)
        {
            var config = await _uow.ScreenCapture.GetConfigAsync(ct);
            if (config == null)
            {
                config = ScreenCaptureConfig.CreateDefault();
                config.Update(request.Enabled, request.IntervalMinutes, request.ProductiveApps);
                await _uow.ScreenCapture.AddConfigAsync(config, ct);
            }
            else
            {
                config.Update(request.Enabled, request.IntervalMinutes, request.ProductiveApps);
            }

            await _uow.SaveChangesAsync(ct);
            return new ScreenCaptureConfigDto(config.Enabled, config.IntervalMinutes, config.ProductiveApps);
        }
    }

    public class UploadScreenFrameHandler : IRequestHandler<UploadScreenFrameCommand, ScreenFrameDto>
    {
        private readonly IUnitOfWork _uow;
        private readonly IScreenImageStorage _storage;
        private readonly IAgentAttestationService _attestation;

        public UploadScreenFrameHandler(
            IUnitOfWork uow, IScreenImageStorage storage, IAgentAttestationService attestation)
        {
            _uow = uow;
            _storage = storage;
            _attestation = attestation;
        }

        public async Task<ScreenFrameDto> Handle(UploadScreenFrameCommand request, CancellationToken ct)
        {
            await AgentScreenGuard.RequireAsync(_uow, _attestation, request.EmployeeId, request.DeviceId, request.SignedAt, request.Signature, ct);
            ScreenImageGuard.EnsureCapturedAt(request.CapturedAt);
            await using var image = await ScreenImageGuard.CopyJpegAsync(request.Content, ct);
            var key = await _storage.SaveAsync(request.EmployeeId, image, "image/jpeg", ct);
            var frame = ScreenCaptureFrame.Record(request.EmployeeId, request.CapturedAt, key);
            await _uow.ScreenCapture.AddFrameAsync(frame, ct);
            await _uow.SaveChangesAsync(ct);
            return new ScreenFrameDto(frame.Id, key);
        }
    }

    public class CompleteScreenReviewHandler : IRequestHandler<CompleteScreenReviewCommand, CompleteScreenReviewResult>
    {
        private readonly IUnitOfWork _uow;
        private readonly IAgentAttestationService _attestation;

        public CompleteScreenReviewHandler(IUnitOfWork uow, IAgentAttestationService attestation)
        {
            _uow = uow;
            _attestation = attestation;
        }

        public async Task<CompleteScreenReviewResult> Handle(CompleteScreenReviewCommand request, CancellationToken ct)
        {
            await AgentScreenGuard.RequireSignatureAsync(
                _attestation, request.EmployeeId, request.DeviceId, request.SignedAt, request.Signature, ct);
            var employee = await _uow.Employees.GetByIdAsync(request.EmployeeId, ct)
                ?? throw new NotFoundException(nameof(Employee), request.EmployeeId);

            var existing = await _uow.ScreenCapture.FindOpenJobAsync(employee.Id, request.StartedAt, ct);
            var frames = await _uow.ScreenCapture.GetFramesAsync(employee.Id, request.StartedAt, request.EndedAt, ct);
            if (existing != null)
                return new CompleteScreenReviewResult(existing.Id, frames.Count);

            var job = ScreenAnalysisJob.Schedule(
                employee.Id,
                employee.FullName,
                request.StartedAt,
                request.EndedAt,
                frames.Count);
            await _uow.ScreenCapture.AddJobAsync(job, ct);
            await _uow.SaveChangesAsync(ct);
            return new CompleteScreenReviewResult(job.Id, job.FrameCount);
        }
    }

    public class UploadScreenBatchHandler : IRequestHandler<UploadScreenBatchCommand, UploadScreenBatchResult>
    {
        private readonly IUnitOfWork _uow;
        private readonly IScreenImageStorage _storage;
        private readonly IAgentAttestationService _attestation;

        public UploadScreenBatchHandler(
            IUnitOfWork uow, IScreenImageStorage storage, IAgentAttestationService attestation)
        {
            _uow = uow;
            _storage = storage;
            _attestation = attestation;
        }

        public async Task<UploadScreenBatchResult> Handle(UploadScreenBatchCommand request, CancellationToken ct)
        {
            await AgentScreenGuard.RequireSignatureAsync(
                _attestation, request.EmployeeId, request.DeviceId, request.SignedAt, request.Signature, ct);
            using var zip = new System.IO.Compression.ZipArchive(request.Archive, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true);
            var manifest = ReadManifest(zip);
            var count = 0;

            if (zip.Entries.Count > ScreenImageGuard.MaxZipEntries)
                throw new DomainException("The screen archive contains too many files.");

            long decompressed = 0;
            foreach (var entry in zip.Entries.Where(item =>
                item.Name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                || item.Name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)))
            {
                if (entry.Length > ScreenImageGuard.MaxImageBytes)
                    throw new DomainException("A screen image in the archive is too large.");

                var capturedAt = manifest.TryGetValue(entry.Name, out var stamped)
                    ? stamped
                    : DateTimeOffset.UtcNow;
                ScreenImageGuard.EnsureCapturedAt(capturedAt);
                await using var stream = entry.Open();
                await using var copy = await ScreenImageGuard.CopyJpegAsync(stream, ct);
                decompressed += copy.Length;
                if (decompressed > ScreenImageGuard.MaxArchiveBytes)
                    throw new DomainException("The screen archive is too large after decompression.");
                var key = await _storage.SaveAsync(request.EmployeeId, copy, "image/jpeg", ct);
                await _uow.ScreenCapture.AddFrameAsync(
                    ScreenCaptureFrame.Record(request.EmployeeId, capturedAt, key), ct);
                count++;
            }

            if (count == 0)
                throw new DomainException("The archive did not contain any screen images.");

            await _uow.SaveChangesAsync(ct);
            return new UploadScreenBatchResult(count);
        }

        private static Dictionary<string, DateTimeOffset> ReadManifest(System.IO.Compression.ZipArchive zip)
        {
            var map = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
            var entry = zip.GetEntry("manifest.json");
            if (entry == null) return map;
            using var reader = new StreamReader(entry.Open());
            var json = reader.ReadToEnd();
            var items = System.Text.Json.JsonSerializer.Deserialize<List<ManifestItem>>(json,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (items == null) return map;
            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.File) && item.CapturedAt != default)
                    map[Path.GetFileName(item.File)] = item.CapturedAt;
            }
            return map;
        }

        private sealed class ManifestItem
        {
            public string File { get; set; } = string.Empty;
            public DateTimeOffset CapturedAt { get; set; }
        }
    }

    public class HeartbeatHandler : IRequestHandler<HeartbeatCommand>
    {
        private readonly IUnitOfWork _uow;

        private readonly IAgentAttestationService _attestation;

        public HeartbeatHandler(IUnitOfWork uow, IAgentAttestationService attestation)
        {
            _uow = uow;
            _attestation = attestation;
        }

        public async Task Handle(HeartbeatCommand request, CancellationToken ct)
        {
            if (request.SignedAt is null)
                throw new DomainException("Heartbeat must be signed by EmpTrack Desktop.");

            var payload = AgentSignature.HeartbeatPayload(
                request.EmployeeId,
                request.DeviceId,
                request.SignedAt.Value,
                request.CurrentApp,
                request.Idle);
            await _attestation.VerifySignedRequestAsync(
                request.EmployeeId,
                request.DeviceId,
                request.SignedAt,
                request.Signature,
                payload,
                ct);

            var presence = await _uow.AgentPresence.GetAsync(request.EmployeeId, request.DeviceId, ct)
                ?? throw new DomainException("This computer is not registered with EmpTrack Desktop.");

            presence.Touch(request.Hostname ?? string.Empty, request.Platform ?? string.Empty, request.CurrentApp, request.Idle);
            await _uow.SaveChangesAsync(ct);
        }
    }

    public class GetScreenReviewsHandler : IRequestHandler<GetScreenReviewsQuery, IReadOnlyList<ScreenReviewDto>>
    {
        private readonly IUnitOfWork _uow;
        public GetScreenReviewsHandler(IUnitOfWork uow) => _uow = uow;

        public async Task<IReadOnlyList<ScreenReviewDto>> Handle(GetScreenReviewsQuery request, CancellationToken ct)
        {
            var reviews = await _uow.ScreenCapture.GetRecentReviewsAsync(50, ct);
            var jobs = await _uow.ScreenCapture.GetVisibleJobsAsync(50, ct);
            if (!request.IsAdmin)
            {
                var allowed = new HashSet<Guid> { request.RequesterId };
                if (request.IsManager)
                {
                    foreach (var report in await _uow.Employees.GetByManagerAsync(request.RequesterId, ct))
                        allowed.Add(report.Id);
                }
                reviews = reviews.Where(item => allowed.Contains(item.EmployeeId)).ToList();
                jobs = jobs.Where(item => allowed.Contains(item.EmployeeId)).ToList();
            }
            var ready = new List<ScreenReviewDto>();
            foreach (var review in reviews)
            {
                ready.Add(new ScreenReviewDto(
                    review.Id,
                    review.EmployeeId,
                    review.EmployeeName,
                    review.StartedAt,
                    review.EndedAt,
                    review.FrameCount,
                    review.FindingLines(),
                    "Ready",
                    await AppsForAsync(review.EmployeeId, review.StartedAt, review.EndedAt, ct)));
            }

            var waiting = new List<ScreenReviewDto>();
            foreach (var job in jobs)
            {
                waiting.Add(new ScreenReviewDto(
                    job.Id,
                    job.EmployeeId,
                    job.EmployeeName,
                    job.StartedAt,
                    job.EndedAt,
                    job.FrameCount,
                    Array.Empty<string>(),
                    job.Status == ScreenAnalysisStatus.Failed ? "Failed" : "Running",
                    await AppsForAsync(job.EmployeeId, job.StartedAt, job.EndedAt, ct)));
            }

            return ready.Concat(waiting).OrderByDescending(item => item.EndedAt).Take(50).ToList();
        }

        private async Task<IReadOnlyList<string>> AppsForAsync(
            Guid employeeId,
            DateTimeOffset startedAt,
            DateTimeOffset endedAt,
            CancellationToken ct)
        {
            var to = endedAt <= startedAt ? startedAt.AddSeconds(1) : endedAt.AddSeconds(1);
            var sessions = await _uow.AppUsage.GetByEmployeeAndRangeAsync(employeeId, startedAt, to, ct);
            var (_, apps) = AppActivityCalculator.Summarize(sessions);
            return apps
                .Take(8)
                .Select(app => $"{app.AppName} · {FormatHours(app.Hours)}")
                .ToList();
        }

        private static string FormatHours(decimal hours)
        {
            if (hours <= 0) return "0h";
            if (hours < 0.1m)
            {
                var minutes = Math.Max(1, (int)Math.Round(hours * 60m, MidpointRounding.AwayFromZero));
                return $"{minutes}m";
            }

            var text = Math.Round(hours, 2, MidpointRounding.AwayFromZero)
                .ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            return $"{text}h";
        }
    }

    internal static class AgentScreenGuard
    {
        public static async Task RequireAsync(
            IUnitOfWork uow,
            IAgentAttestationService attestation,
            Guid employeeId,
            string? deviceId,
            DateTimeOffset? signedAt,
            string? signature,
            CancellationToken ct)
        {
            await RequireSignatureAsync(attestation, employeeId, deviceId, signedAt, signature, ct);
            if (!await uow.TimeEntries.HasOpenClockInAsync(employeeId, ct))
                throw new DomainException("Screen snapshots can only be uploaded while clocked in.");
        }

        public static Task RequireSignatureAsync(
            IAgentAttestationService attestation,
            Guid employeeId,
            string? deviceId,
            DateTimeOffset? signedAt,
            string? signature,
            CancellationToken ct)
        {
            if (signedAt is null || string.IsNullOrWhiteSpace(deviceId))
                throw new DomainException("Screen uploads must be signed by EmpTrack Desktop.");

            var payload = AgentSignature.ScreenPayload(employeeId, deviceId, signedAt.Value);
            return attestation.VerifySignedRequestAsync(
                employeeId, deviceId, signedAt, signature, payload, ct);
        }
    }

    internal static class ScreenImageGuard
    {
        public const int MaxZipEntries = 200;
        public const int MaxImageBytes = 8_000_000;
        public const int MaxArchiveBytes = 80_000_000;

        public static void EnsureCapturedAt(DateTimeOffset capturedAt)
        {
            var now = DateTimeOffset.UtcNow;
            if (capturedAt > now.AddMinutes(2))
                throw new DomainException("Screen capture time cannot be in the future.");
            if (capturedAt < now.AddHours(-16))
                throw new DomainException("Screen capture time is too old.");
        }

        public static async Task<MemoryStream> CopyJpegAsync(Stream content, CancellationToken ct)
        {
            var copy = new MemoryStream();
            await content.CopyToAsync(copy, ct);
            if (copy.Length == 0 || copy.Length > MaxImageBytes)
                throw new DomainException("A JPEG screen image is required.");
            copy.Position = 0;
            var header = new byte[3];
            if (copy.Read(header, 0, 3) < 3 || header[0] != 0xFF || header[1] != 0xD8 || header[2] != 0xFF)
                throw new DomainException("Screen images must be JPEG files.");
            copy.Position = 0;
            return copy;
        }
    }
}
