using LinguaBot.Models;
using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class OnboardingEndpoints
{
    public static void MapOnboardingEndpoints(this WebApplication app)
    {
        // Создание гостевой обучающей сессии (контракт POST /api/guest/sessions)
        app.MapPost("/api/guest/sessions", (CreateGuestSessionRequest req, HttpContext ctx, LinguaDataStore store, ScenarioCatalog catalog) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);

            lock (store.SyncRoot)
            {
                if (!string.IsNullOrWhiteSpace(req.TargetLanguage))
                {
                    var lang = req.TargetLanguage.Trim().ToLowerInvariant();
                    user.Settings.LearningLanguage = lang;
                    var p = user.LanguageProfiles.FirstOrDefault(x => x.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase));
                    if (p == null)
                    {
                        p = new UserLanguageProfile
                        {
                            UserId = user.Id,
                            LanguageCode = lang,
                            SelectedLevel = user.Settings.Level,
                            IsSelected = true
                        };
                        user.LanguageProfiles.Add(p);
                    }
                    foreach (var lp in user.LanguageProfiles) lp.IsSelected = false;
                    p.IsSelected = true;
                }
                if (!string.IsNullOrWhiteSpace(req.Goal))
                {
                    var g = req.Goal.Trim().ToLowerInvariant();
                    if (g is "travel" or "work" or "study") user.Role = g;
                }
                if (!string.IsNullOrWhiteSpace(req.Level))
                    user.Settings.Level = req.Level.Trim();

                var scenario = catalog.GetById(req.ScenarioId ?? "introduction") ?? catalog.GetAll().First();

                var session = new DialogueSession
                {
                    UserId = user.Id,
                    Scenario = scenario.Id,
                    ScenarioTitle = scenario.Title,
                    LanguageCode = user.Settings.LearningLanguage,
                    Level = user.Settings.Level,
                    Status = "Active",
                    StartedAt = DateTime.UtcNow
                };

                // Стартовая реплика бота
                var welcomeMessage = new DialogueMessage
                {
                    SessionId = session.Id,
                    Role = "assistant",
                    Content = OnboardingEndpointsExtension.MapOnboardingEndpointsExtensionGetWelcome(scenario.Id, session.LanguageCode)
                };

                session.Messages.Add(welcomeMessage);
                user.Sessions.Add(session);
                store.Sessions[session.Id] = session;
                store.Messages[welcomeMessage.Id] = welcomeMessage;
                store.SaveToDisk();

                return Results.Ok(new
                {
                    message = "Гостевой диалог создан.",
                    sessionId = session.Id,
                    dialogueId = session.Id,
                    scenario = new
                    {
                        scenario.Id,
                        scenario.Title,
                        scenario.Description,
                        scenario.BotRole,
                        scenario.UserGoal
                    },
                    welcomeMessage = welcomeMessage.Content
                });
            }
        });

        // Сохранение промежуточного ответа теста (контракт POST /api/onboarding/assessment/answer)
        app.MapPost("/api/onboarding/assessment/answer", (AssessmentAnswerRequest req, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!string.IsNullOrWhiteSpace(req.TargetLanguage))
                user.Settings.LearningLanguage = req.TargetLanguage.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(req.Goal))
            {
                var g = req.Goal.Trim().ToLowerInvariant();
                if (g is "travel" or "work" or "study") user.Role = g;
            }

            store.SaveToDisk();
            return Results.Ok(new { message = "Ответ сохранён.", step = req.Step });
        });

        // Расчет и завершение вводного теста (контракт POST /api/onboarding/assessment/complete)
        app.MapPost("/api/onboarding/assessment/complete", (AssessmentCompleteRequest req, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);

            if (!string.IsNullOrWhiteSpace(req.TargetLanguage))
                user.Settings.LearningLanguage = req.TargetLanguage.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(req.Goal))
            {
                var g = req.Goal.Trim().ToLowerInvariant();
                if (g is "travel" or "work" or "study") user.Role = g;
            }

            // Оценка по ответам (beginner -> A1-A2, basic -> B1-B2, confident -> C1)
            var answers = (req?.Answers ?? new List<string>()).Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
            int confidentCount = answers.Count(a => a.Contains("confident", StringComparison.OrdinalIgnoreCase) || a.Contains("advanced", StringComparison.OrdinalIgnoreCase));
            int basicCount = answers.Count(a => a.Contains("basic", StringComparison.OrdinalIgnoreCase) || a.Contains("intermediate", StringComparison.OrdinalIgnoreCase));

            string calculatedLevel = "A1-A2";
            if (confidentCount >= 2) calculatedLevel = "C1";
            else if (confidentCount >= 1 || basicCount >= 2) calculatedLevel = "B1-B2";

            user.Settings.Level = calculatedLevel;

            var profile = user.LanguageProfiles.FirstOrDefault(p => p.LanguageCode == user.Settings.LearningLanguage);
            if (profile != null)
            {
                profile.SelectedLevel = calculatedLevel;
                profile.CurrentLevel = calculatedLevel;
                profile.IsPlacementCompleted = true;
                profile.LastTestedAt = DateTime.UtcNow;
                if (profile.GrammarScore == 0 && profile.SpeakingScore == 0 && profile.PhoneticsScore == 0 && profile.VocabScore == 0 && profile.WritingScore == 0)
                {
                    int baseScore = calculatedLevel == "C1" ? 65 : (calculatedLevel == "B1-B2" ? 40 : 15);
                    profile.GrammarScore = baseScore;
                    profile.SpeakingScore = baseScore;
                    profile.PhoneticsScore = baseScore;
                    profile.VocabScore = baseScore;
                    profile.WritingScore = baseScore;
                }
            }

            // Автоматическая регенерация плана дня под выявленный уровень
            string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            string lang = user.Settings.LearningLanguage;
            var oldPlans = store.DailyPlanItems.Values
                .Where(p => p.UserId == user.Id && p.DayDate == today && (string.IsNullOrEmpty(p.LanguageCode) || p.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            foreach (var op in oldPlans)
            {
                store.DailyPlanItems.TryRemove(op.Id, out _);
            }
            store.EnsureDailyPlan(user.Id, lang, calculatedLevel, user.Role);
            store.UpdateRecommendationsFromErrors(user.Id, lang);

            store.SaveToDisk();

            return Results.Ok(new
            {
                level = calculatedLevel,
                message = $"Ваш ориентировочный уровень: {calculatedLevel}. Мы настроили подходящую сложность диалогов."
            });
        });

        // Отложить тест (контракт POST /api/onboarding/skip)
        app.MapPost("/api/onboarding/skip", (SkipAssessmentRequest req, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!string.IsNullOrWhiteSpace(req.TargetLanguage))
                user.Settings.LearningLanguage = req.TargetLanguage.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(req.Goal))
            {
                var g = req.Goal.Trim().ToLowerInvariant();
                if (g is "travel" or "work" or "study") user.Role = g;
            }

            store.SaveToDisk();
            return Results.Ok(new { message = "Тест отложен. Уровень можно изменить в любое время в профиле." });
        });
    }
}

public record CreateGuestSessionRequest(string? ScenarioId, string? TargetLanguage, string? Goal, string? Level);
public record AssessmentAnswerRequest(string QuestionId, string Answer, int Step, string? TargetLanguage, string? Goal);
public record AssessmentCompleteRequest(List<string> Answers, string? TargetLanguage, string? Goal);
public record SkipAssessmentRequest(string? TargetLanguage, string? Goal);
