using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Task_4.Domain;
using static Task_4.Asistant.AssistantContracts;


namespace Task_4.Assistant
{
    public sealed class AssistantService
    {
        private readonly AssistantOptions _options;
        private readonly HttpClient _httpClient;
    

    public AssistantService(HttpClient httpClient, IOptions<AssistantOptions> options) {

            _httpClient = httpClient;
            _options = options.Value;


        }
        public async Task<AssistantAskResponse> AskAsync(
            AssistantAskRequest request,
            CancellationToken cancellationToken = default)
        {
            var moves = request.Moves;
            if (((IReadOnlyCollection<string>)moves).Count < 3 || ((IReadOnlyCollection<string>)moves).Count % 2 == 0) {

                return new AssistantAskResponse(
               "Список ходов должен содержать нечётное количество элементов >= 3.", "fallback", moves);
            }

            var contextSummary = BuildRulesContext(moves);
            var fallbackAnswer = BuildRuleBasedAnswer(
                request.Question, moves);

            if (string.IsNullOrWhiteSpace(_options.ApiKey))
            {
                return new AssistantAskResponse(fallbackAnswer, "fallback", moves);
            }

            try
            {
                var payload = new
                {
                    model = _options.Model,
                    temperature = 0.2,
                    messages = new[]
                {
                    new
                    {
                        role = "system",
                        content =
                            "Ты помощник по игре с нетранзитивными правилами. " +
                            "Отвечай строго на основе переданного контекста правил. " +
                            "Не придумывай отношения побед/поражений. Будь краток."
                    },
                    new
                    {
                        role = "user",
                        content = $"{contextSummary}\n\nВопрос игрока: {request.Question}"
                    }
                }
                };

                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _options.BaseUrl);
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
                httpRequest.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                using var httpResponse = await _httpClient.SendAsync(httpRequest, cancellationToken);
                if (!httpResponse.IsSuccessStatusCode)
                {
                    return new AssistantAskResponse(fallbackAnswer, "fallback", moves);
                }

                using var doc = JsonDocument.Parse(await httpResponse.Content.ReadAsStringAsync(cancellationToken));
                var content = doc.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString();

                return string.IsNullOrWhiteSpace
                    (content)
                    ? new AssistantAskResponse(fallbackAnswer, "fallback", moves)
                    : new AssistantAskResponse(content, "ai", moves);
            }
            catch (Exception)
            {
                return new AssistantAskResponse(fallbackAnswer, "fallback", moves);
            }
        }
        public static string BuildRulesContext(IReadOnlyList<string> moves)
        {
            var n = moves.Count;
            var k = n / 2;
            var sb = new StringBuilder();
            sb.AppendLine($"Текущий порядок ходов (N={n}, k={k}): {string.Join(" -> ", moves)}");
            sb.AppendLine("Правило: ход i побеждает следующие k ходов по кругу и проигрывает предыдущим k.");

            for (var i = 0; i < n; i++)
            {
                var beats = new List<string>();
                var losesTo = new List<string>();

                for (var j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    var outcome = GameRules.Compare(i, j, n);
                    if (outcome == "win") beats.Add(moves[j]);
                    else if (outcome == "lose") losesTo.Add(moves[j]);
                }

                sb.AppendLine($"- {moves[i]}: бьёт [{string.Join(", ", beats)}]; проигрывает [{string.Join(", ", losesTo)}]");
            }

            return sb.ToString();
        }

        private static string BuildRuleBasedAnswer(string question, IReadOnlyList<string> moves)
        {
            var q = question.ToLowerInvariant();
            var n = moves.Count;

            // Поиск упомянутых ходов в вопросе
            var mentioned = moves
                .Select((name, idx) => (name, idx))
                .Where(x => q.Contains(x.name.ToLowerInvariant()))
                .ToList();

            if (mentioned.Count >= 2 && (q.Contains("beat") || q.Contains("бьёт") || q.Contains("бьет")))
            {
                var a = mentioned[0];
                var b = mentioned[1];
                var res = GameRules.Compare(a.idx, b.idx, n);
                return res switch
                {
                    "win" => $"Да, {a.name} побеждает {b.name}.",
                    "lose" => $"Нет, {a.name} проигрывает {b.name}.",
                    _ => $"Ничья: {a.name} и {b.name} — это один и тот же ход."
                };
            }

            if (mentioned.Count == 1 && (q.Contains("wins against") || q.Contains("побеждает") || q.Contains("контрит")))
            {
                var target = mentioned[0];
                var counters = new List<string>();
                for (var i = 0; i < n; i++)
                {
                    if (i != target.idx && GameRules.Compare(i, target.idx, n) == "win")
                        counters.Add(moves[i]);
                }

                return $"Против {target.name} побеждают: {string.Join(", ", counters)}.";
            }

            if (q.Contains("strategy") || q.Contains("стратег"))
            {
                return "При симметричном цикле и честном случайном выборе компьютера доминирующей чистой стратегии нет: " +
                       "оптимально выбирать ходы равномерно случайно, чтобы не давать повода для эксплуатации.";
            }

            return $"Текущие ходы ({n}): {string.Join(", ", moves)}. " +
                   "Спросите, например: «Какой ход побеждает Osiris?», «Бьёт ли Paper Rock?» или «Какая стратегия лучшая?»";
        }
    }
}