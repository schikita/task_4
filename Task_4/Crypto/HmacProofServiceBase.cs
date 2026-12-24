using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Task_4.Crypto
{
    public class HmacProofServiceBase
    {
        private static readonly JsonSerializerOptions CanonicalJsonOptions = new()
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static string ComputeHmac(string message, string secretKey)
        {
            var keyBytes = Encoding.UTF8.GetBytes(secretKey);
            var messageBytes = Encoding.UTF8.GetBytes(message);
            using var hmac = new HMACSHA256(keyBytes);
            var hashBytes = hmac.ComputeHash(messageBytes);
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }

        public static string ComputeMoveHash(IEnumerable<string> moves, string secretKey)
        {
            var canonicalJson = JsonSerializer.Serialize(moves, CanonicalJsonOptions);
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}