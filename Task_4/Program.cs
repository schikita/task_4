using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Task_4.Crypto;
using Task_4.Domain;

namespace Task_4
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            var aiBaseUrl = builder.Configuration["AI:BaseUrl"];

            builder.Services.AddRazorPages();
            builder.Services.AddHttpClient();
            builder.Services.AddSingleton<RoundStore>();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            var runningInContainer = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";
            if (!app.Environment.IsDevelopment() && !runningInContainer)
            {
                app.UseHttpsRedirection();
            }

            app.UseRouting();
            app.UseAuthorization();

            app.MapStaticAssets();
            app.MapRazorPages()
               .WithStaticAssets();

            // Minimal API: старт раунда (commit)
            app.MapPost("/api/round/start", (RoundStartRequest req, RoundStore store) =>
            {
                var moves = req.Moves ?? Array.Empty<string>();
                if (!GameRules.TryValidateMoves(moves, out var error))
                {
                    return Results.BadRequest(new { message = error });
                }

                var roundId = Guid.NewGuid().ToString("N");
                var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
                var secretKeyBytes = RandomNumberGenerator.GetBytes(32);
                var secretKeyHex = Convert.ToHexString(secretKeyBytes).ToLowerInvariant();
                var computerMoveIndex = RandomNumberGenerator.GetInt32(moves.Length);

                var canonicalJsonOptions = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                    WriteIndented = false
                };

                var movesHash = HmacProofService.ComputeMovesHash(moves, canonicalJsonOptions);
                var hmac = HmacProofService.ComputeHmacHex(secretKeyHex, roundId, movesHash, nonce, computerMoveIndex);

                store.Save(new StoredRound(
                    RoundId: roundId,
                    Moves: moves,
                    MovesHash: movesHash,
                    Nonce: nonce,
                    SecretKeyHex: secretKeyHex,
                    SecretKeyBytes: secretKeyBytes,
                    ComputerMoveIndex: computerMoveIndex,
                    HmacHex: hmac,
                    CreatedAtUtc: DateTimeOffset.UtcNow
                ));

                return Results.Ok(new
                {
                    roundId,
                    nonce,
                    movesHash,
                    hmac
                });
            });

            // Minimal API: ход игрока и раскрытие ключа (reveal)
            app.MapPost("/api/round/play", (RoundPlayRequest req, RoundStore store) =>
            {
                var moves = req.Moves ?? Array.Empty<string>();
                if (!GameRules.TryValidateMoves(moves, out var error))
                {
                    return Results.BadRequest(new { message = error });
                }

                if (string.IsNullOrWhiteSpace(req.RoundId) || !store.TryTake(req.RoundId, out var round))
                {
                    return Results.NotFound(new { message = "Раунд не найден или уже завершён." });
                }

                var canonicalJsonOptions = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                    WriteIndented = false
                };

                var currentMovesHash = HmacProofService.ComputeMovesHash(moves, canonicalJsonOptions);
                if (!string.Equals(currentMovesHash, round.MovesHash, StringComparison.OrdinalIgnoreCase))
                {
                    return Results.BadRequest(new { message = "Набор ходов изменился после коммита. Запустите новый раунд." });
                }

                if (req.PlayerMoveIndex < 0 || req.PlayerMoveIndex >= moves.Length)
                {
                    return Results.BadRequest(new { message = "Некорректный индекс хода игрока." });
                }

                var outcome = GameRules.Compare(req.PlayerMoveIndex, round.ComputerMoveIndex, moves.Length);

                return Results.Ok(new
                {
                    roundId = round.RoundId,
                    playerMoveIndex = req.PlayerMoveIndex,
                    playerMove = moves[req.PlayerMoveIndex],
                    computerMoveIndex = round.ComputerMoveIndex,
                    computerMove = moves[round.ComputerMoveIndex],
                    outcome,
                    proof = new
                    {
                        secretKey = round.SecretKeyHex,
                        nonce = round.Nonce,
                        movesHash = round.MovesHash,
                        hmac = round.HmacHex
                    }
                });
            });

            // Minimal API: AI-помощник с fallback
            app.MapPost("/api/assistant/ask", async (
                AssistantAskRequest req,
                IConfiguration config,
                IHttpClientFactory httpClientFactory,
                CancellationToken ct) =>
            {
                var moves = req.Moves is { Length: >= 3 } ? req.Moves : ["Rock", "Paper", "Scissors"];
                var question = (req.Question ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(question))
                {
                    return Results.BadRequest(new { message = "Введите вопрос." });
                }

                var apiKey = config["AI:ApiKey"];
                var baseUrl = config["AI:BaseUrl"];
                var model = config["AI:Model"];

                if (!string.IsNullOrWhiteSpace(apiKey) && !string.IsNullOrWhiteSpace(baseUrl) && !string.IsNullOrWhiteSpace(model))
                {
                    try
                    {
                        var client = httpClientFactory.CreateClient();
                        client.DefaultRequestHeaders.Authorization =
                            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

                        var circleDescription = AssistantRulesHelper.DescribeCircle(moves);
                        var payload = new
                        {
                            model,
                            messages = new[]
                            {
                                new { role = "system", content = $"Правила круга (N={moves.Length}): {circleDescription}. Отвечай кратко на языке запроса." },
                                new { role = "user", content = question }
                            }
                        };

                        var endpoint = baseUrl.TrimEnd('/') + "/chat/completions";
                        using var response = await client.PostAsJsonAsync(endpoint, payload, ct);
                        if (response.IsSuccessStatusCode)
                        {
                            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                            var content = doc.RootElement
                                .GetProperty("choices")[0]
                                .GetProperty("message")
                                .GetProperty("content")
                                .GetString();

                            if (!string.IsNullOrWhiteSpace(content))
                            {
                                return Results.Ok(new { mode = "llm", answer = content.Trim() });
                            }
                        }
                    }
                    catch
                    {
                        // Переходим к rule-based fallback
                    }
                }

                var fallbackAnswer = AssistantRulesHelper.BuildFallbackAnswer(question, moves);
                return Results.Ok(new { mode = "fallback", answer = fallbackAnswer });
            });

            app.Run();
        }
    }

    public sealed class RoundStore
    {
        private readonly ConcurrentDictionary<string, StoredRound> _rounds = new();
        private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(30);

        public void Save(StoredRound round)
        {
            CleanupExpired();
            _rounds[round.RoundId] = round;
        }

        public bool TryTake(string roundId, out StoredRound round)
        {
            CleanupExpired();
            return _rounds.TryRemove(roundId, out round!);
        }

        private void CleanupExpired()
        {
            var cutoff = DateTimeOffset.UtcNow - Ttl;
            foreach (var pair in _rounds)
            {
                if (pair.Value.CreatedAtUtc < cutoff)
                {
                    _rounds.TryRemove(pair.Key, out _);
                }
            }
        }
    }

    internal static class AssistantRulesHelper
    {
        public static string DescribeCircle(string[] moves)
        {
            var half = moves.Length / 2;
            var pairs = new List<string>(moves.Length);
            for (var i = 0; i < moves.Length; i++)
            {
                var beaten = new List<string>(half);
                for (var step = 1; step <= half; step++)
                {
                    beaten.Add(moves[(i + step) % moves.Length]);
                }
                pairs.Add($"{moves[i]} бьёт {string.Join(", ", beaten)}");
            }
            return string.Join("; ", pairs);
        }

        public static string BuildFallbackAnswer(string question, string[] moves)
        {
            var lower = question.ToLowerInvariant();
            var half = moves.Length / 2;

            for (var i = 0; i < moves.Length; i++)
            {
                if (lower.Contains(moves[i].ToLowerInvariant()))
                {
                    var winners = new List<string>(half);
                    for (var step = 1; step <= half; step++)
                    {
                        var candidate = (i - step + moves.Length) % moves.Length;
                        winners.Add(moves[candidate]);
                    }
                    return $"Ход {moves[i]} побеждают: {string.Join(", ", winners)}.";
                }
            }

            return $"В текущем круге {moves.Length} ходов ({string.Join(" → ", moves)}). Каждый ход побеждает {half} следующих по кругу и проигрывает {half} предыдущим; для честности выбирайте ход случайно.";
        }
    }

    public sealed record RoundStartRequest(string[]? Moves);
    public sealed record RoundPlayRequest(string? RoundId, int PlayerMoveIndex, string[]? Moves);
    public sealed record AssistantAskRequest(string? Question, string[]? Moves);

    public sealed record StoredRound(
        string RoundId,
        string[] Moves,
        string MovesHash,
        string Nonce,
        string SecretKeyHex,
        byte[] SecretKeyBytes,
        int ComputerMoveIndex,
        string HmacHex,
        DateTimeOffset CreatedAtUtc);
}
