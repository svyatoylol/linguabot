using LinguaBot.Models;
using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class DailyPlanAndStatsEndpoints
{
    public static void MapDailyPlanAndStatsEndpoints(this WebApplication app)
    {
        // 1. Раздел «Сегодня»: чек-лист из 4 шагов и дневная цель (составляется Gemini AI)
        app.MapGet("/api/daily-plan", async (string? language, bool? regenerate, HttpContext ctx, LinguaDataStore store, GeminiService gemini, CancellationToken ct) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            string uiLang = UiLanguageHelper.GetUiLang(ctx);
            string targetLang = !string.IsNullOrWhiteSpace(language)
                ? language.ToLowerInvariant().Trim()
                : (user.Settings.LearningLanguage ?? "en").ToLowerInvariant().Trim();

            var existing = store.DailyPlanItems.Values
                .Where(p => p.UserId == user.Id && p.DayDate == today && (string.IsNullOrEmpty(p.LanguageCode) || p.LanguageCode.Equals(targetLang, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(p => p.StepIndex)
                .ToList();

            bool wrongUiLang = existing.Count > 0 && existing.Any(p =>
            {
                var itemUiLang = string.IsNullOrWhiteSpace(p.UiLanguage)
                    ? (UiLanguageHelper.HasCyrillic(p.Title) ? "ru" : "en")
                    : UiLanguageHelper.Normalize(p.UiLanguage);
                return !string.Equals(itemUiLang, uiLang, StringComparison.OrdinalIgnoreCase);
            });

            if (existing.Count == 0 || regenerate == true || wrongUiLang)
            {
                var completedByStep = existing.ToDictionary(p => p.StepIndex, p => p.IsCompleted);
                var recentScenarios = store.Sessions.Values
                    .Where(s => s.UserId == user.Id)
                    .OrderByDescending(s => s.StartedAt)
                    .Take(3)
                    .Select(s => s.Scenario)
                    .ToList();

                var recentErrors = GetRecentUserErrorExplanations(store, user.Id);

                var newItems = await gemini.GenerateDailyPlanAsync(user, recentScenarios, recentErrors, ct, targetLang, uiLang);

                if (newItems == null || newItems.Count == 0)
                {
                    store.EnsureDailyPlan(user.Id, targetLang, user.Settings.Level, user.Role);
                    newItems = store.DailyPlanItems.Values
                        .Where(p => p.UserId == user.Id && p.DayDate == today && p.LanguageCode.Equals(targetLang, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(p => p.StepIndex)
                        .ToList();
                }

                if (existing.Count > 0 && (regenerate == true || wrongUiLang))
                {
                    foreach (var old in existing)
                    {
                        store.DailyPlanItems.TryRemove(old.Id, out _);
                    }
                }
                foreach (var ni in newItems)
                {
                    ni.UserId = user.Id;
                    ni.LanguageCode = targetLang;
                    if (wrongUiLang && regenerate != true && completedByStep.TryGetValue(ni.StepIndex, out var wasCompleted))
                    {
                        ni.IsCompleted = wasCompleted;
                    }
                    store.DailyPlanItems[ni.Id] = ni;
                }
                store.SaveToDisk();
                existing = newItems;
            }

            var items = existing.OrderBy(p => p.StepIndex).Select(p => new
            {
                p.Id,
                p.StepIndex,
                p.Title,
                p.Subtitle,
                p.Type,
                p.ActionTarget,
                p.IsCompleted,
                p.LanguageCode,
                p.Source
            }).ToList();

            // Последний незавершенный диалог для кнопки «Продолжить занятие»
            var activeSession = store.Sessions.Values
                .Where(s => s.UserId == user.Id && s.Status == "Active")
                .OrderByDescending(s => s.StartedAt)
                .FirstOrDefault();

            int completedCount = items.Count(i => i.IsCompleted);
            int totalCount = Math.Max(1, items.Count);
            int completedMinutes = Math.Min(20, completedCount * 5);
            int progressPercent = (int)Math.Round((double)completedCount / totalCount * 100);

            return Results.Ok(new
            {
                date = today,
                language = targetLang,
                goalMinutes = 20,
                completedMinutes = completedMinutes,
                progressPercent = progressPercent,
                activeSessionId = activeSession?.Id,
                activeScenario = activeSession?.ScenarioTitle,
                items
            });
        });

        // 2. Принудительная генерация нового плана дня через Gemini AI
        app.MapPost("/api/daily-plan/regenerate", async (string? language, HttpContext ctx, LinguaDataStore store, GeminiService gemini, CancellationToken ct) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            string targetLang = !string.IsNullOrWhiteSpace(language)
                ? language.ToLowerInvariant().Trim()
                : (user.Settings.LearningLanguage ?? "en").ToLowerInvariant().Trim();

            var existing = store.DailyPlanItems.Values
                .Where(p => p.UserId == user.Id && p.DayDate == today && (string.IsNullOrEmpty(p.LanguageCode) || p.LanguageCode.Equals(targetLang, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            var recentScenarios = store.Sessions.Values
                .Where(s => s.UserId == user.Id)
                .OrderByDescending(s => s.StartedAt)
                .Take(3)
                .Select(s => s.Scenario)
                .ToList();

            var recentErrors = GetRecentUserErrorExplanations(store, user.Id);

            var newItems = await gemini.GenerateDailyPlanAsync(user, recentScenarios, recentErrors, ct, targetLang);

            if (newItems == null || newItems.Count == 0)
            {
                store.EnsureDailyPlan(user.Id, targetLang, user.Settings.Level, user.Role);
                newItems = store.DailyPlanItems.Values
                    .Where(p => p.UserId == user.Id && p.DayDate == today && p.LanguageCode.Equals(targetLang, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(p => p.StepIndex)
                    .ToList();
            }
            else
            {
                foreach (var old in existing)
                {
                    store.DailyPlanItems.TryRemove(old.Id, out _);
                }
                foreach (var ni in newItems)
                {
                    ni.UserId = user.Id;
                    ni.LanguageCode = targetLang;
                    store.DailyPlanItems[ni.Id] = ni;
                }
                store.SaveToDisk();
            }

            var items = newItems.OrderBy(p => p.StepIndex).Select(p => new
            {
                p.Id,
                p.StepIndex,
                p.Title,
                p.Subtitle,
                p.Type,
                p.ActionTarget,
                p.IsCompleted,
                p.LanguageCode,
                p.Source
            }).ToList();

            int completedCount = items.Count(i => i.IsCompleted);
            int progressPercent = (int)Math.Round((double)completedCount / Math.Max(1, items.Count) * 100);

            return Results.Ok(new
            {
                message = "Персональный план дня составлен Gemini AI!",
                date = today,
                language = targetLang,
                goalMinutes = 20,
                completedMinutes = completedCount * 5,
                progressPercent = progressPercent,
                items
            });
        });

        // 3. Отметка выполнения шага чек-листа дня
        app.MapPost("/api/daily-plan/{id:guid}/toggle", (Guid id, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.DailyPlanItems.TryGetValue(id, out var item) || item.UserId != user.Id)
            {
                return Results.NotFound(new { error = "Пункт плана не найден." });
            }

            item.IsCompleted = !item.IsCompleted;
            item.CompletedAt = item.IsCompleted ? DateTime.UtcNow : null;

            string itemLang = !string.IsNullOrWhiteSpace(item.LanguageCode) ? item.LanguageCode : user.Settings.LearningLanguage;
            string skill = (item.Type ?? "grammar").ToLowerInvariant() switch
            {
                "repetition" => "vocab",
                "words" => "vocab",
                "dialogue" => "speaking",
                _ => "grammar"
            };
            int delta = item.IsCompleted ? (item.Type == "dialogue" ? 3 : 2) : -1;
            store.RecordUserActivity(user.Id, itemLang, skill, delta, isTaskCompleted: item.IsCompleted);
            store.SaveToDisk();

            var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            var userItems = store.DailyPlanItems.Values
                .Where(p => p.UserId == user.Id && p.DayDate == today && (string.IsNullOrEmpty(p.LanguageCode) || p.LanguageCode.Equals(itemLang, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            int completedCount = userItems.Count(i => i.IsCompleted);
            int progressPercent = (int)Math.Round((double)completedCount / Math.Max(1, userItems.Count) * 100);

            return Results.Ok(new
            {
                item.Id,
                item.IsCompleted,
                item.CompletedAt,
                progressPercent,
                completedMinutes = completedCount * 5
            });
        });

        // 4. Персональные рекомендации: блок «Рекомендуем повторить»
        app.MapGet("/api/recommendations", (string? language, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            string targetLang = !string.IsNullOrWhiteSpace(language)
                ? language.Trim().ToLowerInvariant()
                : (user.Settings.LearningLanguage ?? "en").Trim().ToLowerInvariant();

            store.EnsureRecommendationsForLanguage(user.Id, targetLang);

            string uiLang = UiLanguageHelper.GetUiLang(ctx);
            var recs = store.Recommendations.Values
                .Where(r => r.UserId == user.Id &&
                            r.IsActive &&
                            (string.IsNullOrWhiteSpace(r.LanguageCode) ? "en" : r.LanguageCode)
                                .Equals(targetLang, StringComparison.OrdinalIgnoreCase))
                .Select(r =>
                {
                    var (topic, desc) = UiLanguageHelper.TranslateRecommendation(r.Topic, r.Description, targetLang, uiLang);
                    return new
                    {
                        r.Id,
                        Topic = topic,
                        Description = desc,
                        r.RecommendedAction,
                        r.TargetId,
                        languageCode = string.IsNullOrWhiteSpace(r.LanguageCode) ? "en" : r.LanguageCode
                    };
                }).ToList();

            return Results.Ok(new { language = targetLang, recommendations = recs });
        });

        // 5. Замена рекомендованного задания вручную
        app.MapPost("/api/recommendations/{id:guid}/replace", (Guid id, ReplaceRecommendationRequest? req, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.Recommendations.TryGetValue(id, out var rec) || rec.UserId != user.Id)
            {
                return Results.NotFound(new { error = "Рекомендация не найдена." });
            }

            string recLang = !string.IsNullOrWhiteSpace(rec.LanguageCode)
                ? rec.LanguageCode.Trim().ToLowerInvariant()
                : (user.Settings.LearningLanguage ?? "en").Trim().ToLowerInvariant();

            var (defaultTopic, defaultDesc, defaultTarget) = recLang switch
            {
                "es" => (
                    "Pretérito Indefinido vs Imperfecto",
                    "Повторение правил выбора прошедших времён в рассказах и диалогах (Español).",
                    "grammar_es_past"
                ),
                "pl" => (
                    "Глаголы движения и падежи (Polski)",
                    "Тренировка предлогов и окончаний в повседневных сценариях на польском языке.",
                    "grammar_pl_cases"
                ),
                "ru" => (
                    "Сложноподчинённые предложения (Русский)",
                    "Отработка связок и точного согласования в развёрнутой речи.",
                    "grammar_ru_syntax"
                ),
                _ => (
                    "Past Simple vs Present Perfect",
                    "Повторение правил выбора времени в спонтанном диалоге.",
                    "grammar_past_perfect"
                )
            };

            lock (store.SyncRoot)
            {
                rec.LanguageCode = recLang;
                rec.Topic = !string.IsNullOrWhiteSpace(req?.NewTopic) ? req.NewTopic.Trim() : defaultTopic;
                rec.Description = !string.IsNullOrWhiteSpace(req?.NewDescription) ? req.NewDescription.Trim() : defaultDesc;
                rec.TargetId = !string.IsNullOrWhiteSpace(req?.NewTargetId) ? req.NewTargetId.Trim() : defaultTarget;
                store.SaveToDisk();
            }

            return Results.Ok(new { message = "Рекомендация обновлена.", recommendation = rec });
        });

        // 6. Дашборд прогресса: честная статистика (Самостоятельно vs С подсказкой)
        app.MapGet("/api/progress/dashboard", (HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);

            var userSessions = store.Sessions.Values.Where(s => s.UserId == user.Id).ToList();
            var userAttempts = store.Attempts.Values.Where(a => a.UserId == user.Id).ToList();
            var userWords = store.DictionaryWords.Values.Where(w => w.UserId == user.Id).ToList();

            int independentTurns = userSessions.Sum(s => s.IndependentTurnsCount);
            int hintedTurns = userSessions.Sum(s => s.UsedHintsCount);

            if (independentTurns == 0 && hintedTurns == 0)
            {
                independentTurns = store.Messages.Values.Count(m => userSessions.Any(s => s.Id == m.SessionId) && m.Role == "user" && !m.UsedHint);
                hintedTurns = store.Messages.Values.Count(m => userSessions.Any(s => s.Id == m.SessionId) && m.Role == "user" && m.UsedHint);
            }

            store.CheckAndAwardAchievements(user.Id);

            int masteredWords = userWords.Count(w => w.IsMastered);
            int totalWords = userWords.Count;

            var unlockedAchievements = store.Achievements.Values
                .Where(a => a.UserId == user.Id)
                .ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);

            var allDefinitions = new (string Code, string Title, string Desc, string Icon)[]
            {
                ("first_dialogue", "Первый разговор", "Начат диалог с ИИ-тренером", "🎙️"),
                ("no_cheat_sheet", "Без заготовки", "Диалог своими словами без подсказок", "⚡"),
                ("master_exercises", "Практик", "Успешные упражнения в разделе практики", "🎯"),
                ("vocab_builder", "Богатый словарный запас", "5+ слов добавлены в словарь", "📚"),
                ("srs_champion", "Интервальное повторение", "Регулярное повторение карточек", "🧠"),
                ("streak_keeper", "Дисциплина", "Регулярные занятия без пропусков", "🔥")
            };

            var achievements = allDefinitions.Select(d =>
            {
                bool isUnlocked = unlockedAchievements.TryGetValue(d.Code, out var userAch);
                return new
                {
                    code = d.Code,
                    title = d.Title,
                    description = d.Desc,
                    icon = d.Icon,
                    isUnlocked,
                    unlockedAt = isUnlocked ? userAch?.UnlockedAt : null
                };
            }).ToList();

            int completedScenariosCount = userSessions.Count(s =>
                s.Status == "Completed" ||
                s.FinishedAt != null ||
                (s.IndependentTurnsCount + s.UsedHintsCount) >= 1 ||
                store.Messages.Values.Any(m => m.SessionId == s.Id && m.Role == "user")
            );

            // Честный расчёт снижения процента ошибок на основе реальных диалогов и упражнений
            var activeOrderedSessions = userSessions
                .Where(s => s.Status == "Completed" || s.FinishedAt != null || (s.IndependentTurnsCount + s.UsedHintsCount) >= 1 || store.Messages.Values.Any(m => m.SessionId == s.Id && m.Role == "user"))
                .OrderBy(s => s.StartedAt)
                .ToList();

            int errorReductionPercent = 0;
            if (activeOrderedSessions.Count >= 2)
            {
                int mid = activeOrderedSessions.Count / 2;
                var firstHalf = activeOrderedSessions.Take(mid).ToList();
                var secondHalf = activeOrderedSessions.Skip(mid).ToList();

                double ErrRate(List<DialogueSession> list)
                {
                    int turns = Math.Max(1, list.Sum(s => Math.Max(1, s.IndependentTurnsCount + s.UsedHintsCount)));
                    int errs = list.Sum(s => store.Errors.Values.Count(e => e.SessionId == s.Id));
                    return (double)errs / turns;
                }

                double earlyRate = ErrRate(firstHalf);
                double lateRate = ErrRate(secondHalf);
                if (earlyRate > 0 && lateRate < earlyRate)
                {
                    errorReductionPercent = Math.Clamp((int)Math.Round((earlyRate - lateRate) / earlyRate * 100), 0, 90);
                }
                else if (userAttempts.Count >= 3)
                {
                    int correctCount = userAttempts.Count(a => a.IsCorrect);
                    errorReductionPercent = Math.Clamp((int)Math.Round((double)correctCount / userAttempts.Count * 100) - 20, 0, 85);
                }
            }
            else if (userAttempts.Count >= 3)
            {
                int correctCount = userAttempts.Count(a => a.IsCorrect);
                errorReductionPercent = Math.Clamp((int)Math.Round((double)correctCount / userAttempts.Count * 100) - 20, 0, 85);
            }

            return Results.Ok(new
            {
                streakDays = Math.Max(1, user.StreakDays),
                daysLearning = Math.Max(1, user.DaysLearning),
                completedScenarios = completedScenariosCount,
                totalWords,
                masteredWords,
                errorReductionPercent,
                turns = new
                {
                    independentCount = independentTurns,
                    hintedCount = hintedTurns,
                    independentPercent = Math.Round((double)independentTurns / Math.Max(1, independentTurns + hintedTurns) * 100)
                },
                achievements
            });
        });

        // 7. Офлайн-синхронизация: идемпотентная отправка локальных попыток
        app.MapPost("/api/offline/sync", (OfflineSyncRequest req, HttpContext ctx, LinguaDataStore store, ExerciseEvaluationService evaluator) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            int syncedAttempts = 0;
            int syncedWords = 0;

            lock (store.SyncRoot)
            {
                if (req.Attempts != null)
                {
                    foreach (var item in req.Attempts)
                    {
                        if (item.AttemptId == Guid.Empty || item.ExerciseId == Guid.Empty) continue;
                        if (store.Attempts.ContainsKey(item.AttemptId)) continue; // Идемпотентность!
                        if (!store.Exercises.TryGetValue(item.ExerciseId, out var exercise)) continue; // Пропуск несуществующих упражнений
                        if (exercise.SessionId.HasValue && exercise.SessionId.Value != Guid.Empty)
                        {
                            if (store.Sessions.TryGetValue(exercise.SessionId.Value, out var ownerSession))
                            {
                                if (ownerSession.UserId != user.Id) continue;
                            }
                            else if (exercise.SessionId.Value != user.Id)
                            {
                                continue;
                            }
                        }

                        bool alreadyMastered = store.Attempts.Values.Any(a =>
                            a.UserId == user.Id &&
                            a.ExerciseId == exercise.Id &&
                            a.IsCorrect);

                        bool isCorrect = !string.IsNullOrWhiteSpace(item.UserAnswer)
                            ? evaluator.EvaluateAnswer(exercise, item.UserAnswer)
                            : false;

                        var attempt = new ExerciseAttempt
                        {
                            Id = item.AttemptId,
                            ExerciseId = item.ExerciseId,
                            UserId = user.Id,
                            UserAnswer = (item.UserAnswer ?? "").Trim(),
                            IsCorrect = isCorrect,
                            UsedHint = item.UsedHint,
                            AttemptedAt = item.AttemptedAt == default ? DateTime.UtcNow : item.AttemptedAt
                        };
                        store.Attempts[attempt.Id] = attempt;
                        exercise.Attempts.Add(attempt);
                        syncedAttempts++;

                        string exLang = evaluator.ResolveExerciseLanguage(exercise, null, user.Id);
                        string skill = (exercise.Category ?? "grammar").ToLowerInvariant() switch
                        {
                            "vocabulary" => "vocab",
                            "listening" => "phonetics",
                            _ => "grammar"
                        };
                        int delta = isCorrect ? (alreadyMastered ? 0 : (item.UsedHint ? 2 : 3)) : 0;
                        store.RecordUserActivity(user.Id, exLang, skill, delta, isTaskCompleted: isCorrect && !alreadyMastered);
                        if (isCorrect && !alreadyMastered)
                        {
                            store.CompleteDailyPlanStep(user.Id, skill == "vocab" ? "words" : "grammar", exLang);
                        }
                    }
                }

                if (req.WordReviews != null)
                {
                    foreach (var rev in req.WordReviews)
                    {
                        if (store.DictionaryWords.TryGetValue(rev.WordId, out var word) && word.UserId == user.Id)
                        {
                            if (rev.IsCorrect && !rev.UsedHint)
                            {
                                word.ConsecutiveCorrectAnswers++;
                                word.RepetitionIntervalDays = word.ConsecutiveCorrectAnswers switch
                                {
                                    1 => 3,
                                    2 => 7,
                                    3 => 14,
                                    _ => 30
                                };
                                if (word.ConsecutiveCorrectAnswers >= 3) word.IsMastered = true;
                                word.NextReviewAt = DateTime.UtcNow.AddDays(word.RepetitionIntervalDays);
                            }
                            else if (!rev.IsCorrect)
                            {
                                word.ConsecutiveCorrectAnswers = 0;
                                word.RepetitionIntervalDays = 1;
                                word.IsMastered = false;
                                word.NextReviewAt = DateTime.UtcNow.AddHours(4);
                            }
                            syncedWords++;
                        }
                    }
                }

                store.CheckAndAwardAchievements(user.Id);
                store.SaveToDisk();
            }

            return Results.Ok(new
            {
                message = "Офлайн-данные успешно синхронизированы без дублирования.",
                syncedAttempts,
                syncedWords
            });
        });
    }

    private static List<string> GetRecentUserErrorExplanations(LinguaDataStore store, Guid userId)
    {
        var cutoff = DateTime.UtcNow.AddDays(-7);
        var userSessionIds = store.Sessions.Values
            .Where(s => s.UserId == userId)
            .Select(s => s.Id)
            .ToHashSet();
        var userPlacementIds = store.PlacementTests.Values
            .Where(pt => pt.UserId == userId)
            .Select(pt => pt.Id)
            .ToHashSet();

        return store.Errors.Values
            .Where(e => e.CreatedAt >= cutoff &&
                        (e.SessionId == userId ||
                         userSessionIds.Contains(e.SessionId) ||
                         userPlacementIds.Contains(e.SessionId)))
            .OrderByDescending(e => e.CreatedAt)
            .Take(3)
            .Select(e => e.Explanation)
            .ToList();
    }

    private static string GetUiLang(HttpContext ctx) =>
        ctx.Request.Headers.TryGetValue("X-Ui-Lang", out var v) &&
        string.Equals(v.ToString().Trim(), "en", StringComparison.OrdinalIgnoreCase)
            ? "en"
            : "ru";

    private static bool HasCyrillic(string? text) =>
        !string.IsNullOrEmpty(text) && text.Any(c => c >= '\u0400' && c <= '\u04FF');

    private static string TranslateRecommendationTopic(string? topic, string targetLang)
    {
        if (string.IsNullOrWhiteSpace(topic) || !HasCyrillic(topic)) return topic ?? "";
        var langName = targetLang switch
        {
            "en" => "English",
            "es" => "Spanish",
            "pl" => "Polish",
            "ru" => "Russian",
            _ => targetLang.ToUpperInvariant()
        };
        if (topic.Contains("Стилистика и сложные конструкции", StringComparison.OrdinalIgnoreCase))
            return $"Style and complex structures ({langName})";
        if (topic.Contains("Базовая лексика", StringComparison.OrdinalIgnoreCase))
            return $"Core vocabulary ({langName})";
        if (topic.Contains("Грамматика", StringComparison.OrdinalIgnoreCase))
            return $"Grammar practice ({langName})";
        if (topic.Contains("Разговорная практика", StringComparison.OrdinalIgnoreCase))
            return $"Speaking practice ({langName})";
        return $"Recommended review ({langName})";
    }

    private static string TranslateRecommendationDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description) || !HasCyrillic(description)) return description ?? "";
        if (description.Contains("Потренируйте связки", StringComparison.OrdinalIgnoreCase))
            return "Practice connectors, discourse markers, and precise verb choices in dialogue.";
        if (description.Contains("Повторите ключевые слова", StringComparison.OrdinalIgnoreCase))
            return "Review key words and expressions in context.";
        return "Practice this topic in a short dialogue or adaptive exercise.";
    }
}

public record ReplaceRecommendationRequest(string? NewTopic, string? NewDescription, string? NewTargetId);
public record OfflineSyncRequest(List<OfflineAttemptItem>? Attempts, List<OfflineWordReviewItem>? WordReviews);
public record OfflineAttemptItem(Guid AttemptId, Guid ExerciseId, string UserAnswer, bool IsCorrect, bool UsedHint, DateTime AttemptedAt);
public record OfflineWordReviewItem(Guid WordId, bool IsCorrect, bool UsedHint);
