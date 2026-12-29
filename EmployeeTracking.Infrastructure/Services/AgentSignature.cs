using System.Security.Cryptography;
using System.Text;

namespace EmployeeTracking.Infrastructure.Services
{
    public static class AgentSignature
    {
        public static string FormatTimestamp(DateTimeOffset value)
            => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");

        public static string RegisterPayload(string deviceId, string publicKey, DateTimeOffset signedAt)
            => $"register|{deviceId.Trim()}|{publicKey.Trim()}|{FormatTimestamp(signedAt)}";

        public static string ClockInPayload(
            Guid employeeId, string deviceId, Guid challengeId, string nonce, DateTimeOffset signedAt)
            => $"clock-in|{employeeId:D}|{deviceId.Trim()}|{challengeId:D}|{nonce.Trim()}|{FormatTimestamp(signedAt)}";

        public static string ClockOutPayload(Guid employeeId, string deviceId, DateTimeOffset signedAt)
            => $"clock-out|{employeeId:D}|{deviceId.Trim()}|{FormatTimestamp(signedAt)}";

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

        public static bool IsPublicKey(string? publicKey)
        {
            if (string.IsNullOrWhiteSpace(publicKey)) return false;
            try
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey.Trim()), out _);
                return ecdsa.KeySize == 256;
            }
            catch
            {
                return false;
            }
        }

        public static bool Verify(string publicKey, string payload, string? signature)
        {
            if (!IsPublicKey(publicKey) || string.IsNullOrWhiteSpace(signature))
                return false;

            try
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey.Trim()), out _);
                var signatureBytes = Convert.FromBase64String(signature.Trim());
                return ecdsa.VerifyData(
                    Encoding.UTF8.GetBytes(payload),
                    signatureBytes,
                    HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
            }
            catch
            {
                return false;
            }
        }
    }
}
