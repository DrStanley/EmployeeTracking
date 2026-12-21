using EmployeeTracking.Application.ScreenCapture;

namespace EmployeeTracking.Infrastructure.ScreenCapture
{
    public class LocalDiskScreenImageStorage : IScreenImageStorage
    {
        private readonly string _root;

        public LocalDiskScreenImageStorage()
        {
            _root = Path.Combine(AppContext.BaseDirectory, "screen-captures");
            Directory.CreateDirectory(_root);
        }

        public async Task<string> SaveAsync(Guid employeeId, Stream content, string contentType, CancellationToken ct = default)
        {
            var key = $"{employeeId:N}/{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}.jpg";
            var path = Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var file = File.Create(path);
            await content.CopyToAsync(file, ct);
            return key;
        }

        public async Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct = default)
        {
            var path = Path.Combine(_root, storageKey.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path)) return null;
            return await File.ReadAllBytesAsync(path, ct);
        }
    }
}
