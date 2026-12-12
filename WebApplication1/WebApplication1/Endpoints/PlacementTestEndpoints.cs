using System.Text.Json;
using LinguaBot.Models;
using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class PlacementTestEndpoints
{
    public static void MapPlacementTestEndpoints(this WebApplication app)
    {
        // ==========================================
        // 1. CREATE OR RESUME PLACEMENT TEST
        // ==========================================
        var createTestHandler = async (
            CreatePlacementTestRequest? request,
            HttpContext context,
            LinguaDataStore store,
            PlacementTestGeneratorService generator,
            IntelligentLanguageEngine engine,
            CancellationToken cancellationToken) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(context, store);
            string lang = !string.IsNullOrWhiteSpace(request?.LanguageCode)
                ? request.LanguageCode.Trim().ToLowerInvariant()
                : user.Settings.LearningLanguage;

            UserLanguageProfile? profile;
            lock (store.SyncRoot)
            {
                profile = user.LanguageProfiles.FirstOrDefault(p => p.LanguageCode == lang);
                if (profile == null)
                {
                    var initialLevel = lang.Equals(user.Settings.LearningLanguage, StringComparison.OrdinalIgnoreCase)
                        ? user.Settings.Level
                        : (lang == "ru" ? "C1" : "A1-A2");
                    profile = new UserLanguageProfile
                    {
                        UserId = user.Id,
                        LanguageCode = lang,
                        SelectedLevel = initialLevel,
                        CurrentLevel = initialLevel
                    };
                    user.LanguageProfiles.Add(profile);
                }
            }

            // Возвращаем незавершённый тест именно для этого языка, если не запрошен принудительный старт
            if (request?.ForceNew != true)
            {
                var existingTest = store.PlacementTests.Values
                    .Where(t => t.UserId == user.Id && t.LanguageProfileId == profile.Id && t.Status == "InProgress")
                    .OrderByDescending(t => t.StartedAt)
                    .FirstOrDefault();

                if (existingTest != null && existingTest.Questions.Count > 0 && existingTest.Answers.Count < existingTest.TotalQuestions)
                {
                    return Results.Ok(BuildTestResponse(existingTest));
                }
            }

            var generatedQuestions = await generator.GenerateAsync(lang, profile.SelectedLevel, cancellationToken);
            if (generatedQuestions == null || generatedQuestions.Count == 0)
            {
                var fallbackQuestions = engine.GeneratePlacementQuestions(user.Id, lang);
                generatedQuestions = fallbackQuestions.Select(q =>
                {
                    List<string> options = new();
                    try { options = JsonSerializer.Deserialize<List<string>>(q.Options) ?? new(); } catch { }
                    return new GeneratedPlacementQuestion
                    {
                        Skill = q.Skill,
                        Type = q.Type,
                        Prompt = q.Prompt,
                        Options = options,
                        CorrectAnswer = q.CorrectAnswer,
                        Explanation = q.Explanation
                    };
                }).ToList();
            }

            var test = new PlacementTestSession
            {
                UserId = user.Id,
                LanguageProfileId = profile.Id,
                Status = "InProgress",
                TotalQuestions = generatedQuestions.Count,
                CorrectAnswers = 0,
                StartedAt = DateTime.UtcNow
            };

            int order = 1;
            foreach (var g in generatedQuestions)
            {
                test.Questions.Add(new PlacementTestQuestion
                {
                    PlacementTestSessionId = test.Id,
                    Order = order++,
                    Skill = g.Skill,
                    Type = g.Type,
                    Prompt = g.Prompt,
                    Options = JsonSerializer.Serialize(g.Options),
                    CorrectAnswer = g.CorrectAnswer,
                    Explanation = g.Explanation
                });
            }

            lock (store.SyncRoot)
            {
                store.PlacementTests[test.Id] = test;
                user.PlacementTests.Add(test);
                store.SaveToDisk();
            }

            return Results.Ok(BuildTestResponse(test));
        };

        app.MapPost("/api/placement-tests", createTestHandler);
        app.MapPost("/api/placement-test", createTestHandler);

        // ==========================================
        // 2. GET TEST STATUS / RESUME
        // ==========================================
        var getTestHandler = (
            Guid testId,
            HttpContext context,
            LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(context, store);
            if (!store.PlacementTests.TryGetValue(testId, out var test) ||
                (test.UserId != Guid.Empty && test.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Тест не найден." });
            }

            return Results.Ok(BuildTestResponse(test));
        };

        app.MapGet("/api/placement-tests/{testId:guid}", getTestHandler);
        app.MapGet("/api/placement-test/{testId:guid}", getTestHandler);

        // ==========================================
        // 3. SUBMIT ANSWER
        // ==========================================
        var submitAnswerHandler = (
            Guid testId,
            SubmitPlacementAnswerRequest request,
            HttpContext context,
            LinguaDataStore store) =>
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Answer))
            {
                return Results.BadRequest(new { error = "Ответ не может быть пустым." });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(context, store);
            if (!store.PlacementTests.TryGetValue(testId, out var test) ||
                (test.UserId != Guid.Empty && test.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Тест не найден." });
            }

            if (test.Status != "InProgress")
            {
                return Results.Conflict(new { error = "Этот тест уже завершён." });
            }

            var question = test.Questions.FirstOrDefault(q => q.Id == request.QuestionId);
            if (question == null)
            {
                return Results.NotFound(new { error = "Вопрос не найден." });
            }

            bool isCorrect = Normalize(question.CorrectAnswer) == Normalize(request.Answer);
            int answeredCount;

            lock (store.SyncRoot)
            {
                if (test.Answers.Any(a => a.PlacementTestQuestionId == question.Id))
                {
                    return Results.Conflict(new { error = "На этот вопрос уже дан ответ." });
                }

                var answer = new PlacementTestAnswer
                {
                    PlacementTestSessionId = test.Id,
                    PlacementTestQuestionId = question.Id,
                    UserAnswer = request.Answer.Trim(),
                    IsCorrect = isCorrect,
                    AnsweredAt = DateTime.UtcNow
                };

                test.Answers.Add(answer);
                if (isCorrect) test.CorrectAnswers++;

                store.SaveToDisk();
                answeredCount = test.Answers.Select(a => a.PlacementTestQuestionId).Distinct().Count();
            }

            return Results.Ok(new
            {
                message = "Ответ сохранён.",
                isCorrect,
                correctAnswer = question.CorrectAnswer,
                explanation = question.Explanation,
                answeredCount,
                totalQuestions = test.TotalQuestions,
                isComplete = answeredCount >= test.TotalQuestions
            });
        };

        app.MapPost("/api/placement-tests/{testId:guid}/answers", submitAnswerHandler);
        app.MapPost("/api/placement-test/{testId:guid}/answers", submitAnswerHandler);

        // ==========================================
        // 4. FINISH TEST & CALCULATE CEFR LEVEL & REGENERATE PLAN
        // ==========================================
        var finishTestHandler = (
            Guid testId,
            HttpContext context,
            LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(context, store);
            if (!store.PlacementTests.TryGetValue(testId, out var test) ||
                (test.UserId != Guid.Empty && test.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Тест не найден." });
            }

            string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            string lang = user.Settings.LearningLanguage;
            string resultLevel;
            string levelTitle;
            int correctAnswers;
            int basicCorrect;
            int intermediateCorrect;
            int advancedCorrect;

            lock (store.SyncRoot)
            {
                if (test.Status == "Completed")
                {
                    return Results.Ok(BuildResultResponse(test, user));
                }

                correctAnswers = test.Answers.Count(a => a.IsCorrect);
                test.CorrectAnswers = correctAnswers;

                var basicQuestions = test.Questions
                    .Where(q => q.Order >= 1 && q.Order <= 4)
                    .Select(q => q.Id)
                    .ToHashSet();

                var intermediateQuestions = test.Questions
                    .Where(q => q.Order >= 5 && q.Order <= 8)
                    .Select(q => q.Id)
                    .ToHashSet();

                var advancedQuestions = test.Questions
                    .Where(q => q.Order >= 9 && q.Order <= 12)
                    .Select(q => q.Id)
                    .ToHashSet();

                basicCorrect = test.Answers.Count(a => a.IsCorrect && basicQuestions.Contains(a.PlacementTestQuestionId));
                intermediateCorrect = test.Answers.Count(a => a.IsCorrect && intermediateQuestions.Contains(a.PlacementTestQuestionId));
                advancedCorrect = test.Answers.Count(a => a.IsCorrect && advancedQuestions.Contains(a.PlacementTestQuestionId));

                if (basicCorrect < 3)
                {
                    resultLevel = "A1-A2";
                    levelTitle = "Beginner (A1-A2)";
                }
                else if (intermediateCorrect < 3)
                {
                    resultLevel = "B1-B2";
                    levelTitle = "Intermediate (B1-B2)";
                }
                else if (advancedCorrect >= 2)
                {
                    resultLevel = "C1";
                    levelTitle = "Advanced (C1)";
                }
                else
                {
                    resultLevel = "B1-B2";
                    levelTitle = "Upper-Intermediate (B1-B2)";
                }

                test.ResultLevel = resultLevel;
                test.Status = "Completed";
                test.FinishedAt = DateTime.UtcNow;

                var incorrectAnswers = test.Answers.Where(a => !a.IsCorrect).ToList();
                foreach (var inc in incorrectAnswers)
                {
                    var q = test.Questions.FirstOrDefault(qu => qu.Id == inc.PlacementTestQuestionId);
                    if (q != null && !store.Errors.Values.Any(e =>
                            e.SessionId == test.Id &&
                            string.Equals(e.CorrectedText, q.CorrectAnswer, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(e.Explanation, q.Explanation, StringComparison.OrdinalIgnoreCase)))
                    {
                        var err = new DetectedError
                        {
                            SessionId = test.Id,
                            OriginalText = inc.UserAnswer,
                            CorrectedText = q.CorrectAnswer,
                            Explanation = q.Explanation,
                            Category = q.Skill ?? "Grammar",
                            Severity = 2,
                            CreatedAt = DateTime.UtcNow
                        };
                        store.Errors[err.Id] = err;
                    }
                }

                var profile = user.LanguageProfiles.FirstOrDefault(p => p.Id == test.LanguageProfileId)
                    ?? user.LanguageProfiles.FirstOrDefault(p => p.LanguageCode == user.Settings.LearningLanguage);

                if (profile != null && !string.IsNullOrWhiteSpace(profile.LanguageCode))
                {
                    lang = profile.LanguageCode;
                }

                if (string.Equals(lang, user.Settings.LearningLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    user.Settings.Level = resultLevel;
                }

                if (profile != null)
                {
                    profile.CurrentLevel = resultLevel;
                    profile.SelectedLevel = resultLevel;
                    profile.IsPlacementCompleted = true;
                    profile.LastTestedAt = DateTime.UtcNow;
                    if (resultLevel == "C1") { profile.GrammarScore = 75; profile.SpeakingScore = 70; profile.PhoneticsScore = 65; profile.VocabScore = 75; profile.WritingScore = 70; }
                    else if (resultLevel == "B1-B2" && intermediateCorrect >= 3) { profile.GrammarScore = 55; profile.SpeakingScore = 50; profile.PhoneticsScore = 45; profile.VocabScore = 55; profile.WritingScore = 50; }
                    else if (resultLevel == "B1-B2") { profile.GrammarScore = 45; profile.SpeakingScore = 40; profile.PhoneticsScore = 35; profile.VocabScore = 45; profile.WritingScore = 40; }
                    else { profile.GrammarScore = 20; profile.SpeakingScore = 15; profile.PhoneticsScore = 15; profile.VocabScore = 20; profile.WritingScore = 15; }
                }

                var oldPlans = store.DailyPlanItems.Values
                    .Where(p => p.UserId == user.Id && p.DayDate == today && (string.IsNullOrEmpty(p.LanguageCode) || p.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                foreach (var op in oldPlans)
                {
                    store.DailyPlanItems.TryRemove(op.Id, out _);
                }

                store.EnsureDailyPlan(user.Id, lang, resultLevel, user.Role);
                store.UpdateRecommendationsFromErrors(user.Id, lang);
                store.CheckAndAwardAchievements(user.Id);
                store.SaveToDisk();
            }

            var newDailyPlans = store.DailyPlanItems.Values
                .Where(p => p.UserId == user.Id && p.DayDate == today && (string.IsNullOrEmpty(p.LanguageCode) || p.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(p => p.StepIndex)
                .Select(p => new
                {
                    p.Id,
                    p.StepIndex,
                    p.Title,
                    p.Subtitle,
                    p.Type,
                    p.ActionTarget
                })
                .ToList();

            return Results.Ok(new
            {
                test.Id,
                test.Status,
                LanguageCode = lang,
                ResultLevel = resultLevel,
                LevelTitle = levelTitle,
                TotalQuestions = test.TotalQuestions,
                CorrectAnswers = test.CorrectAnswers,
                BasicCorrect = basicCorrect,
                IntermediateCorrect = intermediateCorrect,
                AdvancedCorrect = advancedCorrect,
                Score = Math.Round((double)correctAnswers / Math.Max(1, test.TotalQuestions) * 100),
                DailyPlanRegenerated = true,
                DailyPlan = newDailyPlans,
                Recommendation = $"Ваш уровень успешно определён как {levelTitle}. Персональный план дня перестроен: включены актуальная лексика, грамматический блок и диалоговый тренажёр."
            });
        };

        app.MapPost("/api/placement-tests/{testId:guid}/finish", finishTestHandler);
        app.MapPost("/api/placement-test/{testId:guid}/finish", finishTestHandler);

        // ==========================================
        // 5. GET TEST RESULT
        // ==========================================
        var getResultHandler = (
            Guid testId,
            HttpContext context,
            LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(context, store);
            if (!store.PlacementTests.TryGetValue(testId, out var test) ||
                (test.UserId != Guid.Empty && test.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Тест не найден." });
            }

            return Results.Ok(BuildResultResponse(test, user));
        };

        app.MapGet("/api/placement-tests/{testId:guid}/result", getResultHandler);
        app.MapGet("/api/placement-test/{testId:guid}/result", getResultHandler);
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        return string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim().ToLowerInvariant();
    }

    private static object BuildTestResponse(PlacementTestSession test)
    {
        var answeredMap = test.Answers.ToDictionary(a => a.PlacementTestQuestionId, a => a.UserAnswer);
        return new
        {
            test.Id,
            test.Status,
            test.TotalQuestions,
            test.CorrectAnswers,
            Questions = test.Questions.OrderBy(q => q.Order).Select(q => new
            {
                q.Id,
                q.Order,
                q.Skill,
                q.Type,
                q.Prompt,
                Options = DeserializeOptions(q.Options),
                IsAnswered = answeredMap.ContainsKey(q.Id),
                UserAnswer = answeredMap.TryGetValue(q.Id, out var ans) ? ans : null
            })
        };
    }

    private static List<string> DeserializeOptions(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    private static object BuildResultResponse(
        PlacementTestSession test,
        User user,
        int? basic = null,
        int? intermediate = null,
        int? advanced = null)
    {
        int total = Math.Max(1, test.TotalQuestions);
        int correct = test.CorrectAnswers;
        var profile = user.LanguageProfiles.FirstOrDefault(p => p.Id == test.LanguageProfileId);
        string lang = !string.IsNullOrWhiteSpace(profile?.LanguageCode)
            ? profile.LanguageCode
            : user.Settings.LearningLanguage;
        string level = test.ResultLevel
            ?? profile?.CurrentLevel
            ?? profile?.SelectedLevel
            ?? user.Settings.Level;

        return new
        {
            test.Id,
            test.Status,
            LanguageCode = lang,
            CurrentLevel = level,
            test.TotalQuestions,
            test.CorrectAnswers,
            BasicCorrect = basic ?? Math.Min(4, correct),
            IntermediateCorrect = intermediate ?? Math.Max(0, Math.Min(4, correct - 4)),
            AdvancedCorrect = advanced ?? Math.Max(0, correct - 8),
            Score = Math.Round((double)correct / total * 100),
            Recommendation = $"Ваш уровень владения языком определён как {level}. Рекомендуем начать со сценариев повседневного общения и оттачивать спонтанную речь в режиме «Без заготовки»."
        };
    }
}

public record CreatePlacementTestRequest(string? LanguageCode = null, bool? ForceNew = null);

public record SubmitPlacementAnswerRequest(
    Guid QuestionId,
    string Answer
);
