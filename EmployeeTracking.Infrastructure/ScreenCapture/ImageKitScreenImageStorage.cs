using EmployeeTracking.Application.ScreenCapture;
using EmployeeTracking.Domain.Common;
using Imagekit;
using Imagekit.Exceptions;
using Imagekit.Models;
using Imagekit.Models.Assets;
using Imagekit.Models.Files;
using Microsoft.Extensions.Options;

namespace EmployeeTracking.Infrastructure.ScreenCapture
{
    public class ImageKitScreenImageStorage : IScreenImageStorage
    {
        private readonly ImageKitStorageOptions _options;
        private readonly ImageKitClient _client;
        private readonly HttpClient _http;

        public ImageKitScreenImageStorage(
            IOptions<ScreenCaptureOptions> options,
            ImageKitClient client,
            HttpClient http)
        {
            _options = options.Value.ImageKit;
            _client = client;
            _http = http;
        }

        public async Task<string> SaveAsync(Guid employeeId, Stream content, string contentType, CancellationToken ct = default)
        {
            EnsureConfigured();
            await using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, ct);
            buffer.Position = 0;

            var fileName = $"{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}.jpg";
            try
            {
                var uploaded = await _client.Files.Upload(new FileUploadParams
                {
                    File = buffer,
                    FileName = fileName,
                    Folder = $"/emptrack/{employeeId:N}",
                    UseUniqueFileName = true
                }, ct);

                if (!string.IsNullOrWhiteSpace(uploaded.FileID))
                    return uploaded.FileID;
                if (string.IsNullOrWhiteSpace(uploaded.FilePath))
                    throw new DomainException("ImageKit did not return a storage path.");
                return uploaded.FilePath;
            }
            catch (ImageKitException)
            {
                throw new DomainException("ImageKit did not accept the screen snapshot.");
            }
        }

        public async Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct = default)
        {
            EnsureConfigured();
            var deliveryUrl = await ResolveDeliveryUrl(storageKey, ct);
            if (string.IsNullOrWhiteSpace(deliveryUrl))
                return null;

            using var signed = await _http.GetAsync(Sign(deliveryUrl), ct);
            if (signed.IsSuccessStatusCode)
                return await signed.Content.ReadAsByteArrayAsync(ct);

            using var unsigned = await _http.GetAsync(deliveryUrl, ct);
            if (!unsigned.IsSuccessStatusCode) return null;
            return await unsigned.Content.ReadAsByteArrayAsync(ct);
        }

        private async Task<string?> ResolveDeliveryUrl(string storageKey, CancellationToken ct)
        {
            if (storageKey.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || storageKey.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return storageKey;

            if (!storageKey.Contains('/'))
            {
                try
                {
                    var details = await _client.Files.Get(storageKey, new FileGetParams(), ct);
                    return string.IsNullOrWhiteSpace(details.Url) ? null : details.Url;
                }
                catch (ImageKitException)
                {
                    return null;
                }
            }

            var path = storageKey.StartsWith('/') ? storageKey : "/" + storageKey;
            var mediaEndpoint = MediaUrlEndpoint();
            if (mediaEndpoint is not null)
            {
                return _client.Helper.BuildUrl(new SrcOptions
                {
                    UrlEndpoint = mediaEndpoint,
                    Src = path
                });
            }

            var folder = path.Contains('/') ? path[..path.LastIndexOf('/')] : "/";
            if (string.IsNullOrWhiteSpace(folder))
                folder = "/";
            var name = path[(path.LastIndexOf('/') + 1)..];

            try
            {
                for (var attempt = 0; attempt < 5; attempt++)
                {
                    var found = await FindListedUrl(folder, path, name, ct);
                    if (!string.IsNullOrWhiteSpace(found))
                        return found;
                    await System.Threading.Tasks.Task.Delay(500, ct);
                }
            }
            catch (ImageKitException)
            {
                return null;
            }

            return null;
        }

        private async Task<string?> FindListedUrl(string folder, string path, string name, CancellationToken ct)
        {
            const int pageSize = 100;
            for (var skip = 0; skip < 1000; skip += pageSize)
            {
                var assets = await _client.Assets.List(new AssetListParams
                {
                    Path = folder,
                    Limit = pageSize,
                    Skip = skip
                }, ct);

                foreach (var asset in assets)
                {
                    if (!asset.TryPickFile(out var file) || string.IsNullOrWhiteSpace(file.Url))
                        continue;
                    if (PathsEqual(file.FilePath, path) || FileNameEquals(file.FilePath, name) || FileNameEquals(file.Name, name))
                        return file.Url;
                }

                if (assets.Count < pageSize)
                    break;
            }

            return null;
        }

        private string Sign(string deliveryUrl)
        {
            var endpoint = MediaUrlEndpoint() ?? EndpointFromUrl(deliveryUrl) ?? deliveryUrl;
            return _client.Helper.BuildUrl(new SrcOptions
            {
                UrlEndpoint = endpoint,
                Src = deliveryUrl,
                Signed = true,
                ExpiresIn = 3600
            });
        }

        private string? MediaUrlEndpoint()
        {
            var endpoint = _options.UrlEndpoint?.Trim().TrimEnd('/');
            if (string.IsNullOrWhiteSpace(endpoint))
                return null;
            return endpoint.Contains("ik.imagekit.io", StringComparison.OrdinalIgnoreCase)
                ? endpoint
                : null;
        }

        private static string? EndpointFromUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return null;
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0)
                return $"{uri.Scheme}://{uri.Host}";
            return $"{uri.Scheme}://{uri.Host}/{segments[0]}";
        }

        private static bool PathsEqual(string? left, string right)
        {
            if (string.IsNullOrWhiteSpace(left)) return false;
            var a = left.StartsWith('/') ? left : "/" + left;
            var b = right.StartsWith('/') ? right : "/" + right;
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static bool FileNameEquals(string? value, string name)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var fileName = value.Contains('/') ? value[(value.LastIndexOf('/') + 1)..] : value;
            return string.Equals(fileName, name, StringComparison.OrdinalIgnoreCase);
        }

        private void EnsureConfigured()
        {
            if (string.IsNullOrWhiteSpace(_options.PrivateKey))
                throw new DomainException("ImageKit screen storage is not configured.");
        }
    }
}
