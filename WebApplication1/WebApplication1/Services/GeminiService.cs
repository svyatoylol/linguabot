using System.Text.Json;
using LinguaBot.Models;

namespace LinguaBot.Services;

public class GeminiService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly IntelligentLanguageEngine _engine;
    private readonly IAiProviderService _aiProvider;

    public GeminiService(
        HttpClient httpClient,
        IConfiguration configuration,
        IntelligentLanguageEngine engine,
        IAiProviderService aiProvider)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _engine = engine;
        _aiProvider = aiProvider;
    }

    public Task<string> GenerateResponseAsync(
        string prompt,
        CancellationToken cancellationToken = default)
    {
        return GenerateResponseAsync(prompt, null, cancellationToken);
    }

    public async Task<string> GenerateResponseAsync(
        string prompt,
        User? user,
        CancellationToken cancellationToken = default)
    {
        var settings = _aiProvider.GetCurrentSettings();
        if (settings.Provider == "offline")
        {
            return GenerateLocalFallback(prompt);
        }

        string systemPrompt = "You are LinguaBot, a friendly and supportive language tutor. Help users practice foreign languages. Respond naturally, concisely (1-3 sentences), keep the conversation flowing, ask engaging follow-up questions, and adapt your language to the user's level. If the user makes an error, do not interrupt abruptly; maintain conversational flow, and place a gentle tip on a new line starting strictly with '💡 ' written strictly in Russian (explain the mistake and correct phrasing in Russian, keeping only short quoted examples in the target language), without any markdown asterisks (* or **).";

        try
        {
            var reply = await _aiProvider.GenerateReplyAsync(systemPrompt, prompt, user, cancellationToken);
            if (!string.IsNullOrWhiteSpace(reply))
            {
                return reply;
            }
        }
        catch
        {
            // fallback
        }

        return GenerateLocalFallback(prompt);
    }

    public async Task<List<DailyPlanItem>> GenerateDailyPlanAsync(
        User user,
        List<string>? recentScenarios,
        List<string>? recentErrors,
        CancellationToken cancellationToken = default,
        string? targetLangOverride = null,
        string uiLang = "ru")
    {
        string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        string lang = !string.IsNullOrWhiteSpace(targetLangOverride)
            ? targetLangOverride.Trim().ToLowerInvariant()
            : (user.Settings?.LearningLanguage ?? "en");
        string level = user.Settings?.Level ?? "A1-A2";
        string goal = user.Role ?? "travel";

        var settings = _aiProvider.GetCurrentSettings();
        if (settings.Provider != "offline")
        {
            var prompt = new System.Text.StringBuilder();
            prompt.AppendLine("You are an expert AI language curriculum designer.");
            prompt.AppendLine($"Create exactly 4 structured daily learning tasks for a student studying '{lang}' at CEFR level '{level}' with primary goal '{goal}'.");
            if (recentScenarios != null && recentScenarios.Count > 0)
            {
                prompt.AppendLine($"Recently practiced scenarios: {string.Join(", ", recentScenarios)}");
            }
            if (recentErrors != null && recentErrors.Count > 0)
            {
                prompt.AppendLine($"Recent errors to reinforce: {string.Join(", ", recentErrors)}");
            }
            bool isEnUi = string.Equals(uiLang, "en", StringComparison.OrdinalIgnoreCase);
            prompt.AppendLine("Return a strictly valid JSON array of 4 objects without markdown or commentary. Each object must have:");
            prompt.AppendLine("  stepIndex (integer 1-4),");
            prompt.AppendLine(isEnUi ? "  title (short English string)," : "  title (short Russian string),");
            prompt.AppendLine(isEnUi
                ? "  subtitle (concise English description with specific examples for the target language),"
                : "  subtitle (concise Russian description with specific examples for the target language),");
            prompt.AppendLine("  type ('repetition' for step 1, 'words' for step 2, 'grammar' for step 3, 'dialogue' for step 4),");
            prompt.AppendLine("  actionTarget (target identifier: 'dictionary' for step 1, 'practice:vocabulary' for step 2, 'practice:grammar' for step 3, scenario id e.g. 'cafe'/'hotel'/'interview'/'business-meeting'/'shop' for step 4).");

            try
            {
                string text = await _aiProvider.GeneratePlanJsonAsync(prompt.ToString(), user, cancellationToken);
                int start = text.IndexOf('[');
                int end = text.LastIndexOf(']');
                if (start >= 0 && end > start)
                {
                    string jsonArray = text.Substring(start, end - start + 1);
                    using var itemsDoc = JsonDocument.Parse(jsonArray);
                    var planItems = new List<DailyPlanItem>();
                    int idx = 1;
                    foreach (var el in itemsDoc.RootElement.EnumerateArray())
                    {
                        string title = el.TryGetProperty("title", out var t) ? t.GetString() ?? "" : $"Шаг {idx}";
                        string sub = el.TryGetProperty("subtitle", out var s) ? s.GetString() ?? "" : "";
                        string type = el.TryGetProperty("type", out var ty) ? ty.GetString() ?? "repetition" : (idx switch { 1 => "repetition", 2 => "words", 3 => "grammar", _ => "dialogue" });
                        string target = el.TryGetProperty("actionTarget", out var at) ? at.GetString() ?? "dictionary" : (type == "repetition" ? "dictionary" : "cafe");
                        if (type == "words") target = "practice:vocabulary";
                        else if (type == "grammar") target = "practice:grammar";
                        else if (type == "repetition") target = "dictionary";

                        planItems.Add(new DailyPlanItem
                        {
                            UserId = user.Id,
                            LanguageCode = lang,
                            StepIndex = idx++,
                            Title = title,
                            Subtitle = sub,
                            Type = type,
                            ActionTarget = target,
                            DayDate = today,
                            IsCompleted = false,
                            Source = $"{settings.Provider.ToUpperInvariant()} AI"
                        });
                    }

                    if (planItems.Count == 4)
                    {
                        return planItems;
                    }
                }
            }
            catch
            {
                // Fallback to local intelligent plan
            }
        }

        // Локальная интеллектуальная генерация плана дня
        var enginePlan = _engine.GenerateIntelligentDailyPlan(lang, level, goal, recentScenarios, recentErrors);
        return enginePlan.Select(p => new DailyPlanItem
        {
            UserId = user.Id,
            LanguageCode = lang,
            StepIndex = p.step,
            Title = p.title,
            Subtitle = p.sub,
            Type = p.type,
            ActionTarget = p.target,
            DayDate = today,
            IsCompleted = false,
            Source = "LinguaBot Engine (Local Fallback)"
        }).ToList();
    }

    public async Task<(string word, string translation, string transcription, string context)> TranslateAndExplainWordAsync(
        string word,
        string fromLang,
        string toLang,
        string? context,
        User? user = null,
        CancellationToken cancellationToken = default)
    {
        return await _aiProvider.TranslateWordAsync(word, fromLang, toLang, user, cancellationToken);
    }

    public string GenerateLocalFallback(string prompt)
    {
        string scenario = "introduction";
        string lang = "en";
        string level = "A1-A2";

        if (prompt.Contains("Dialogue scenario: "))
        {
            var match = System.Text.RegularExpressions.Regex.Match(prompt, @"Dialogue scenario:\s*([^\r\n]+)");
            if (match.Success) scenario = match.Groups[1].Value.Trim();
        }
        if (prompt.Contains("Learning language: "))
        {
            var match = System.Text.RegularExpressions.Regex.Match(prompt, @"Learning language:\s*([^\r\n]+)");
            if (match.Success) lang = match.Groups[1].Value.Trim();
        }
        if (prompt.Contains("User level: "))
        {
            var match = System.Text.RegularExpressions.Regex.Match(prompt, @"User level:\s*([^\r\n]+)");
            if (match.Success) level = match.Groups[1].Value.Trim();
        }

        string lastUserText = "";
        var userMatches = System.Text.RegularExpressions.Regex.Matches(prompt, @"User:\s*([^\r\n]+)");
        if (userMatches.Count > 0)
        {
            lastUserText = userMatches[^1].Groups[1].Value.Trim();
        }

        bool isNoCheatSheet = prompt.Contains("NoCheatSheet") || prompt.Contains("измененный вопрос");

        return _engine.GenerateDialogueReply(scenario, lang, level, lastUserText, userMatches.Count, isNoCheatSheet);
    }
}
