namespace Task_4.Domain
{
    public static class GameRules
    {
        public static bool IsValidMovesCount(int count) => count >= 3 && count % 2 == 1;

        /// <summary>
        /// Возвращает "win" (победа игрока), "lose" (поражение) или "draw" (ничья).
        /// Ход i побеждает следующие k = N / 2 ходов по кругу и проигрывает предыдущим k.
        /// </summary>

        public static string Compare(int playerIndex, int computerIndex, int movesCount)
        {
            if (!IsValidMovesCount(movesCount))
                throw new ArgumentOutOfRangeException(nameof(movesCount), "Moves count must be an odd integer >= 3.");

            if (playerIndex < 0 || playerIndex >= movesCount)
                throw new ArgumentOutOfRangeException(nameof(playerIndex));

            if (computerIndex < 0 || computerIndex >= movesCount)
                throw new ArgumentOutOfRangeException(nameof(computerIndex));

            if (playerIndex == computerIndex)
                return "draw";

            var k = movesCount / 2;
            var diff = (computerIndex - playerIndex + movesCount) % movesCount;

            // Если компьютер попал в следующие k позиций после игрока — игрок победил
            return diff <= k ? "win" : "lose";
        }
    }
}
