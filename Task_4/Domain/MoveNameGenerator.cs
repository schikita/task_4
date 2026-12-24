using System.Data.SqlTypes;

namespace Task_4.Domain
{
    public static class MoveNameGenerator
    {
        private static readonly string[] DefaultThreeMoves =
            ["Rock", "Paper", "Scissors"];

        // incapsulates the default moves to avoid exposing the internal array directly
        public static string[] DefaultThreeMoves1 => DefaultThreeMoves;

        public static string Generate(IEnumerable<string> existingMoves)
            => UniqueNameGenerator.Generate(existingMoves);
    }
}
