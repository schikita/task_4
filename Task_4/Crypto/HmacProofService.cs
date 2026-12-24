using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static Task_4.Crypto.HmacProofServiceBase;

namespace Task_4.Crypto
{
    public static class HmacProofService
    {
        public static string ComputeMovesHash(IEnumerable<string> moves, JsonSerializerOptions canonicalJsonOptions)
        {
            var canonicalJson = JsonSerializer.Serialize(moves, canonicalJsonOptions);
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        public static string GenerateHex(int byteLength)
        {
            if (byteLength <= 0)
                throw new ArgumentOutOfRangeException(nameof(byteLength), "Byte length must be positive.");

            return Convert.ToHexString(RandomNumberGenerator.GetBytes(byteLength)).ToLowerInvariant();
        }

        public static string GenerateSecretHex(int byteLength = 32) => GenerateHex(byteLength);

        public static string GenerateNonceHex(int byteLength = 16) => GenerateHex(byteLength);

        public static string BuildMessage(
            string roundId,
            string movesHash,
            string nonce,
            int computerMoveIndex)
            => $"{roundId}|{movesHash}|{nonce}|{computerMoveIndex}";

        public static string ComputeHmacHex(
            string secretKeyHex,
            string roundId,
            string movesHash,
            string nonce,
            int computerMoveIndex)
        {
            var keyBytes = Convert.FromHexString(secretKeyHex);
            var message = BuildMessage(roundId, movesHash, nonce, computerMoveIndex);
            var messageBytes = Encoding.UTF8.GetBytes(message);

            var macBytes = HMACSHA256.HashData(keyBytes, messageBytes);
            return Convert.ToHexString(macBytes).ToLowerInvariant();
        }

        public static bool VerifyHmacHex(string expectedHex, string actualHex)
        {
            if (string.IsNullOrWhiteSpace(expectedHex) || string.IsNullOrWhiteSpace(actualHex))
                return false;

            try
            {
                var a = Convert.FromHexString(expectedHex.Trim());
                var b = Convert.FromHexString(actualHex.Trim());
                return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}

