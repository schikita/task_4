using System.Security.Cryptography;

namespace Task_4.Domain
{
    public static class UniqueNameGenerator
    {
        private static readonly string[] NiceNames =
        [
            "Osiris", "Fire", "Borg", "Frost", "Volt", "Hydra", "Chronos",
            "Nova", "Eclipse", "Titan", "Mirage", "Venom", "Aether", "Golem",
            "Phoenix", "Quasar", "Vortex", "Siren", "Obsidian", "Zephyr"
        ];

        public static string Generate(IEnumerable<string> existingMoves)
        {
            var used = new HashSet<string>(
                existingMoves.Where(m => !string.IsNullOrWhiteSpace(m)),
                StringComparer.OrdinalIgnoreCase);

            var shuffled = NiceNames.OrderBy(
                _ => RandomNumberGenerator.GetInt32(int.MaxValue));

            foreach (var candidate in shuffled)
            {
                if (!used.Contains(candidate))
                    return candidate;
            }

            var suffix = 2;

            while (true)
            {
                var baseName = NiceNames[
                    RandomNumberGenerator.GetInt32(NiceNames.Length)];

                var candidate = $"{baseName} {suffix}";

                if (!used.Contains(candidate))
                    return candidate;

                suffix++;
            }
        }
    }
}
