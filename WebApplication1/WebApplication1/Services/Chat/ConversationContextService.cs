using LinguaBot.Data;
using LinguaBot.Models;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Services.Chat
{
    /// <summary>
    /// Реализация сервиса управления контекстом диалога и формирования запросов к LLM.
    /// </summary>
    public class ConversationContextService : IConversationContextService
    {
        private static readonly Dictionary<string, (string Code, string Name)> SupportedLanguages =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["en"] = ("en", "English"),
                ["english"] = ("en", "English"),
                ["ru"] = ("ru", "Русский"),
                ["russian"] = ("ru", "Русский"),
                ["es"] = ("es", "Español"),
                ["spanish"] = ("es", "Español"),
                ["pl"] = ("pl", "Polski"),
                ["polish"] = ("pl", "Polski"),
                ["de"] = ("de", "Deutsch"),
                ["german"] = ("de", "Deutsch"),
                ["fr"] = ("fr", "Français"),
                ["french"] = ("fr", "Français")
            };

        private static readonly HashSet<string> SupportedScenarios =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "introduction", "cafe", "shop", "shopping", "directions", "transport", "hotel", "trip", "trip_planning",
                "interview", "job_interview", "job-interview", "business-meeting", "business_meeting",
                "film", "movie_discussion", "airport", "doctor", "free_talk", "free-talk", "restaurant", "store"
            };

        private static readonly HashSet<string> SupportedLevels =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "A1", "A2", "A1-A2", "B1", "B2", "B1-B2", "C1", "C2"
            };

        public ContextValidationResult ValidateContextParameters(ChatRequest request, DialogueSession? session)
        {
            // 1. Валидация языка
            var rawLang = !string.IsNullOrWhiteSpace(request.Lang) ? request.Lang : (session?.LanguageCode ?? "en");
            if (!SupportedLanguages.TryGetValue(rawLang.Trim(), out var langInfo))
            {
                return new ContextValidationResult(
                    IsValid: false,
                    ErrorMessage: $"Неподдерживаемый язык '{rawLang}'. Поддерживаются только: en, ru, es, pl, de, fr.");
            }

            // 2. Валидация сценария
            var rawScenario = !string.IsNullOrWhiteSpace(request.Scenario) ? request.Scenario : (session?.Scenario ?? "cafe");
            var scenario = rawScenario.Trim().ToLowerInvariant();
            if (!SupportedScenarios.Contains(scenario))
            {
                return new ContextValidationResult(
                    IsValid: false,
                    ErrorMessage: $"Недопустимый сценарий. Допустимые сценарии: {string.Join(", ", SupportedScenarios)}.");
            }

            // 3. Валидация уровня
            var rawLevel = !string.IsNullOrWhiteSpace(request.Level) ? request.Level : (session?.Level ?? "A1-A2");
            var level = rawLevel.Trim().ToUpperInvariant();
            if (!SupportedLevels.Contains(level))
            {
                return new ContextValidationResult(
                    IsValid: false,
                    ErrorMessage: $"Недопустимый уровень. Допустимые уровни: {string.Join(", ", SupportedLevels)}.");
            }

            return new ContextValidationResult(
                IsValid: true,
                LanguageCode: langInfo.Code,
                LanguageName: langInfo.Name,
                Scenario: scenario,
                Level: level);
        }

        public string BuildSystemPrompt(string scenario, string languageName, string languageCode, string level)
        {
            return $"Ты языковой тренажер LinguaBot. Сценарий: {scenario}. " +
                   $"Язык общения: {languageName} ({languageCode}). Уровень ученика: {level}. " +
                   $"Отвечай кратко, естественно и поддерживай живой диалог по заданному сценарию. " +
                   $"Если ученик делает грубые языковые ошибки на языке {languageName}, мягко исправь их в скобках.";
        }

        public async Task<object> BuildGeminiPayloadAsync(
            ApplicationDbContext db,
            Guid? sessionId,
            string userMessage,
            string systemPrompt,
            CancellationToken cancellationToken = default)
        {
            var contents = new List<object>();

            if (sessionId.HasValue)
            {
                var history = await db.DialogueMessages
                    .Where(m => m.SessionId == sessionId.Value)
                    .OrderByDescending(m => m.CreatedAt)
                    .Take(10)
                    .OrderBy(m => m.CreatedAt)
                    .ToListAsync(cancellationToken);

                foreach (var msg in history)
                {
                    var role = msg.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
                    contents.Add(new
                    {
                        role = role,
                        parts = new[] { new { text = msg.Content } }
                    });
                }
            }

            // Добавляем текущую реплику ученика
            contents.Add(new
            {
                role = "user",
                parts = new[] { new { text = userMessage } }
            });

            return new
            {
                contents = contents,
                systemInstruction = new
                {
                    parts = new[] { new { text = systemPrompt } }
                }
            };
        }
    }
}
