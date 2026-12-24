using System.Text.Json.Serialization;

namespace Task_4.Rounds
{
    public class RoundContracts
    {
        public sealed record RoundStartRequest(
            IReadOnlyList<string> Moves
            );

        public sealed record RoundsStartResponse(
            string RoundId,
            int MovesCount,
            int MovesHash,
            string Nonce,
            string Hmac,
            DateTimeOffset ExpiresAt
            );
    
        public sealed record RoundPlayRequest(
            string RoundId,
            int PlayerMoveIndex,
            IReadOnlyList<string> Moves
            );

        public sealed record RoundProof(
            string Algorithm,
            string MessageFormat,
            string MoveHash,
            string Nonce,
            string SecretKey,
            string Hmac
            );
        
        public sealed record RoundPlayResponce(
            string RoundId,
            string OutCome, // "win", "lose", "draw"
            int PlayerMoveIndex,
            string PrayerMove,
            int ComputerMoveIndex,
            string ComputerMove,
            RoundProof Proof
            );

        public sealed record ApiErrorResponce(
            string Error,
            string Meesage,
            [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            IReadOnlyDictionary<string, string>? Details = null
            );
    }
}
