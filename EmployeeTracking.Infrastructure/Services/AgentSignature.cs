using System.Security.Cryptography;
using System.Text;

namespace EmployeeTracking.Infrastructure.Services
{
    public static class AgentSignature
    {
        public static string CreateSecret()
            => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

        public static string FormatTimestamp(DateTimeOffset value)
            => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");

        public static string ClockInPayload(
            Guid employeeId, string deviceId, Guid challengeId, string nonce, DateTimeOffset signedAt)
            => $"clock-in|{employeeId:D}|{deviceId.Trim()}|{challengeId:D}|{nonce.Trim()}|{FormatTimestamp(signedAt)}";

        public static string HeartbeatPayload(
            Guid employeeId, string deviceId, DateTimeOffset signedAt, string? currentApp, bool idle)
            => $"heartbeat|{employeeId:D}|{deviceId.Trim()}|{FormatTimestamp(signedAt)}|{currentApp?.Trim() ?? string.Empty}|{(idle ? "1" : "0")}";

        public static string ActivityPayload(
            Guid employeeId,
            string deviceId,
            DateTimeOffset signedAt,
            string appName,
            DateTimeOffset startedAt,
            DateTimeOffset endedAt)
            => $"activity|{employeeId:D}|{deviceId.Trim()}|{FormatTimestamp(signedAt)}|{appName.Trim()}|{FormatTimestamp(startedAt)}|{FormatTimestamp(endedAt)}";

        public static string ScreenPayload(Guid employeeId, string deviceId, DateTimeOffset signedAt)
            => $"screen|{employeeId:D}|{deviceId.Trim()}|{FormatTimestamp(signedAt)}";

        public static string Sign(string secret, string payload)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        }

        public static bool Verify(string secret, string payload, string? signature)
        {
            if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signature))
                return false;

            var expected = Sign(secret, payload);
            var actual = signature.Trim().ToLowerInvariant();
            if (expected.Length != actual.Length)
                return false;

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected),
                Encoding.UTF8.GetBytes(actual));
        }
    }
}
