namespace Task_4
{
    public static class GameRules
    {
        public static bool IsValidMovesCount(int count)
        {
            // Пример: разрешено нечетное количество >= 3
            return count >= 3 && count % 2 == 1;
        }

        public static string Compare(int playerIndex, int computerIndex, int movesCount)
        {
            // Примерная реализация
            if (playerIndex == computerIndex) return "draw";
            var half = movesCount / 2;
            if ((computerIndex > playerIndex && computerIndex - playerIndex <= half) ||
                (computerIndex < playerIndex && playerIndex - computerIndex > half))
                return "lose";
            return "win";
        }

        public static bool TryValidateMoves(string[] moves, out string error)
        {
            if (moves == null || !IsValidMovesCount(moves.Length))
            {
                error = "Количество ходов должно быть нечетным и не менее 3.";
                return false;
            }
            if (moves.Distinct(StringComparer.OrdinalIgnoreCase).Count() != moves.Length)
            {
                error = "Ходы не должны повторяться.";
                return false;
            }
            error = null;
            return true;
        }
    }
}