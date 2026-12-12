using LinguaBot.Data;
using LinguaBot.Models;
using LinguaBot.Services;
using Microsoft.EntityFrameworkCore;

namespace LinguaBot.Endpoints;

public static class ProfileEndpoints
{
    public static void MapProfileEndpoints(this WebApplication app)
    {
        // Получение профиля текущего пользователя (контракт GET /api/profile)
        app.MapGet("/api/profile", (HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            return Results.Ok(AuthEndpoints.BuildUserProfile(user));
        });

        // Обработчик обновления профиля
        var updateProfileHandler = (UpdateProfileRequest req, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            string? selectedLangToEnsure = null;

            lock (store.SyncRoot)
            {
                // 1. Сначала валидируем все входные поля без мутации состояния
                string? validatedEmail = null;
                bool clearEmail = false;
                if (req.Email != null)
                {
                    var trimmedEmail = req.Email.Trim();
                    if (string.IsNullOrEmpty(trimmedEmail))
                    {
                        if (!string.IsNullOrEmpty(user.PasswordHash))
                        {
                            return Results.BadRequest(new { error = "Нельзя удалить Email у аккаунта с паролем." });
                        }
                        clearEmail = true;
                    }
                    else if (!trimmedEmail.Equals("email не указан", StringComparison.OrdinalIgnoreCase))
                    {
                        var normalizedEmail = trimmedEmail.ToLowerInvariant();
                        if (!AuthEndpoints.IsValidEmail(normalizedEmail))
                        {
                            return Results.BadRequest(new { error = "Некорректный формат Email." });
                        }

                        bool duplicate = store.Users.Values.Any(u =>
                            u.Id != user.Id &&
                            !string.IsNullOrWhiteSpace(u.Email) &&
                            u.Email.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase));

                        if (duplicate)
                        {
                            return Results.Conflict(new { error = "Этот Email уже используется другим аккаунтом." });
                        }

                        validatedEmail = normalizedEmail;
                    }
                }

                string? validatedRole = null;
                if (!string.IsNullOrWhiteSpace(req.Role))
                {
                    var normalizedRole = req.Role.Trim().ToLowerInvariant();
                    if (normalizedRole is not ("travel" or "work" or "study"))
                    {
                        return Results.BadRequest(new { error = "Недопустимая роль. Допустимые значения: travel, work, study." });
                    }
                    validatedRole = normalizedRole;
                }

                string? validatedRemindersTime = null;
                if (!string.IsNullOrWhiteSpace(req.RemindersTime))
                {
                    var rt = req.RemindersTime.Trim();
                    if (!TimeSpan.TryParseExact(rt, @"hh\:mm", System.Globalization.CultureInfo.InvariantCulture, out _))
                    {
                        return Results.BadRequest(new { error = "Некорректный формат времени напоминаний (ожидается ЧЧ:ММ)." });
                    }
                    validatedRemindersTime = rt;
                }

                string? validatedTimeZone = null;
                if (!string.IsNullOrWhiteSpace(req.TimeZone))
                {
                    var tz = req.TimeZone.Trim();
                    if (tz.Length > 40 || !NotificationService.TryParseTimeZoneOffset(tz, out _))
                    {
                        return Results.BadRequest(new { error = "Некорректный часовой пояс." });
                    }
                    validatedTimeZone = tz;
                }

                // 2. Все проверки пройдены — применяем изменения
                if (clearEmail) user.Email = null;
                else if (validatedEmail != null) user.Email = validatedEmail;

                if (validatedRole != null) user.Role = validatedRole;
                if (!string.IsNullOrWhiteSpace(req.Name)) user.Name = req.Name.Trim();
                if (!string.IsNullOrWhiteSpace(req.NativeLanguage)) user.Settings.NativeLanguage = req.NativeLanguage.Trim();
                if (!string.IsNullOrWhiteSpace(req.TargetLanguage))
                {
                    var lang = req.TargetLanguage.Trim().ToLowerInvariant();
                    user.Settings.LearningLanguage = lang;
                    var p = user.LanguageProfiles.FirstOrDefault(x => x.LanguageCode == lang);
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
                    selectedLangToEnsure = lang;
                }
                if (!string.IsNullOrWhiteSpace(req.Level))
                {
                    user.Settings.Level = req.Level.Trim();
                    var p = user.LanguageProfiles.FirstOrDefault(x => x.LanguageCode == user.Settings.LearningLanguage);
                    if (p != null) p.SelectedLevel = req.Level.Trim();
                }
                if (req.RemindersEnabled.HasValue) user.RemindersEnabled = req.RemindersEnabled.Value;
                if (validatedRemindersTime != null) user.RemindersTime = validatedRemindersTime;
                if (validatedTimeZone != null) user.TimeZone = validatedTimeZone;

                store.Users[user.Id] = user;
                if (selectedLangToEnsure != null)
                {
                    store.EnsureUserDictionaryWords(user.Id, selectedLangToEnsure);
                }
                store.SaveToDisk();
            }

            return Results.Ok(AuthEndpoints.BuildUserProfile(user));
        };

        // Обновление профиля (поддержка PATCH и POST)
        app.MapPatch("/api/profile", updateProfileHandler);
        app.MapPost("/api/profile", updateProfileHandler);

        // Метрики и радарные диаграммы навыков (контракт GET /api/profile/stats)
        app.MapGet("/api/profile/stats", (HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var userSessions = store.Sessions.Values.Where(s => s.UserId == user.Id).ToList();
            var userAttempts = store.Attempts.Values.Where(a => a.UserId == user.Id).ToList();
            var userWords = store.DictionaryWords.Values.Where(w => w.UserId == user.Id).ToList();

            var supportedLangs = new (string Code, string Name, string Flag)[]
            {
                ("en", "English", "🇬🇧"),
                ("pl", "Polski", "🇵🇱"),
                ("es", "Español", "🇪🇸"),
                ("ru", "Русский", "🇷🇺")
            };

            var languages = supportedLangs.Select(l =>
            {
                UserLanguageProfile? profile;
                lock (store.SyncRoot)
                {
                    profile = user.LanguageProfiles.FirstOrDefault(p => p.LanguageCode.Equals(l.Code, StringComparison.OrdinalIgnoreCase));
                    if (profile == null)
                    {
                        profile = new UserLanguageProfile
                        {
                            UserId = user.Id,
                            LanguageCode = l.Code,
                            SelectedLevel = user.Settings.LearningLanguage == l.Code ? user.Settings.Level : "A1-A2",
                            IsSelected = user.Settings.LearningLanguage == l.Code,
                            GrammarScore = 0,
                            SpeakingScore = 0,
                            PhoneticsScore = 0,
                            VocabScore = 0,
                            WritingScore = 0
                        };
                        user.LanguageProfiles.Add(profile);
                    }
                }

                var langSessions = userSessions.Where(s => s.LanguageCode.Equals(l.Code, StringComparison.OrdinalIgnoreCase)).ToList();
                int activeLangSessions = langSessions.Count(s => s.Status == "Completed" || s.FinishedAt != null || (s.IndependentTurnsCount + s.UsedHintsCount) > 0);
                int userAddedWordsCount = userWords.Count(w => w.LanguageCode.Equals(l.Code, StringComparison.OrdinalIgnoreCase) && w.AddedAt >= user.CreatedAt.AddMinutes(-1));
                int langMasteredWords = userWords.Count(w => w.LanguageCode.Equals(l.Code, StringComparison.OrdinalIgnoreCase) && w.IsMastered);

                bool isCurrent = user.Settings.LearningLanguage.Equals(l.Code, StringComparison.OrdinalIgnoreCase);

                int completedDailyTasks = store.DailyPlanItems.Values.Count(p =>
                    p.UserId == user.Id &&
                    p.IsCompleted &&
                    (string.IsNullOrEmpty(p.LanguageCode) || p.LanguageCode.Equals(l.Code, StringComparison.OrdinalIgnoreCase)));

                int langReviewsCount = userWords
                    .Where(w => w.LanguageCode.Equals(l.Code, StringComparison.OrdinalIgnoreCase))
                    .Sum(w => w.ConsecutiveCorrectAnswers);

                string? ResolveAttemptLanguage(ExerciseAttempt a)
                {
                    if (store.Exercises.TryGetValue(a.ExerciseId, out var ex))
                    {
                        if (!string.IsNullOrWhiteSpace(ex.LanguageCode))
                        {
                            return ex.LanguageCode;
                        }
                        if (ex.SessionId.HasValue && ex.SessionId.Value != Guid.Empty &&
                            store.Sessions.TryGetValue(ex.SessionId.Value, out var s) &&
                            !string.IsNullOrWhiteSpace(s.LanguageCode))
                        {
                            return s.LanguageCode;
                        }
                    }
                    return null;
                }

                int langSolvedExercises = userAttempts
                    .Where(a =>
                    {
                        if (!a.IsCorrect) return false;
                        var resolved = ResolveAttemptLanguage(a);
                        return resolved != null
                            ? resolved.Equals(l.Code, StringComparison.OrdinalIgnoreCase)
                            : isCurrent;
                    })
                    .Select(a => a.ExerciseId)
                    .Distinct()
                    .Count();

                int tasksComplete = activeLangSessions
                    + langSolvedExercises
                    + userAddedWordsCount
                    + langReviewsCount
                    + completedDailyTasks;

                int successfulTasks = activeLangSessions
                    + langSolvedExercises
                    + langMasteredWords
                    + completedDailyTasks;

                // Честный прогресс по реальной активности пользователя
                int progress = Math.Clamp((tasksComplete * 5) + (langMasteredWords * 5), 0, 100);

                return new
                {
                    language = l.Name,
                    code = l.Code,
                    flag = l.Flag,
                    level = isCurrent ? user.Settings.Level : profile.SelectedLevel,
                    progress = progress,
                    daysLearning = Math.Max(1, user.DaysLearning),
                    tasksComplete = tasksComplete,
                    successfulTasks = successfulTasks,
                    skills = new
                    {
                        grammar = profile.GrammarScore,
                        speaking = profile.SpeakingScore,
                        phonetics = profile.PhoneticsScore,
                        vocab = profile.VocabScore,
                        writing = profile.WritingScore
                    }
                };
            }).ToList();

            return Results.Ok(new { languages });
        });

        // Удаление истории обучения (контракт DELETE /api/profile/history)
        app.MapDelete("/api/profile/history", async (HttpContext ctx, LinguaDataStore store, ApplicationDbContext db, CancellationToken ct) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);

            lock (store.SyncRoot)
            {
                var userSessionIds = store.Sessions.Values.Where(s => s.UserId == user.Id).Select(s => s.Id).ToHashSet();

                foreach (var sid in userSessionIds)
                {
                    store.Sessions.TryRemove(sid, out _);
                    store.Analyses.TryRemove(sid, out _);

                    foreach (var mid in store.Messages.Values.Where(m => m.SessionId == sid).Select(m => m.Id).ToList())
                        store.Messages.TryRemove(mid, out _);

                    foreach (var eid in store.Errors.Values.Where(e => e.SessionId == sid).Select(e => e.Id).ToList())
                        store.Errors.TryRemove(eid, out _);

                    foreach (var exid in store.Exercises.Values.Where(e => e.SessionId == sid).Select(e => e.Id).ToList())
                        store.Exercises.TryRemove(exid, out _);
                }

                user.Sessions.Clear();

                foreach (var eid in store.Errors.Values.Where(e => e.SessionId == user.Id).Select(e => e.Id).ToList())
                    store.Errors.TryRemove(eid, out _);

                foreach (var exid in store.Exercises.Values.Where(e => e.SessionId == user.Id).Select(e => e.Id).ToList())
                    store.Exercises.TryRemove(exid, out _);

                foreach (var aid in store.Attempts.Values.Where(a => a.UserId == user.Id).Select(a => a.Id).ToList())
                {
                    if (store.Attempts.TryRemove(aid, out var removed) &&
                        store.Exercises.TryGetValue(removed.ExerciseId, out var ex))
                    {
                        ex.Attempts.Remove(removed);
                    }
                }

                foreach (var achId in store.Achievements.Values.Where(a => a.UserId == user.Id).Select(a => a.Id).ToList())
                    store.Achievements.TryRemove(achId, out _);

                foreach (var pid in store.DailyPlanItems.Values.Where(p => p.UserId == user.Id).Select(p => p.Id).ToList())
                    store.DailyPlanItems.TryRemove(pid, out _);

                var ptIds = store.PlacementTests.Values.Where(pt => pt.UserId == user.Id).Select(pt => pt.Id).ToHashSet();
                foreach (var ptId in ptIds)
                {
                    store.PlacementTests.TryRemove(ptId, out _);
                    foreach (var eid in store.Errors.Values.Where(e => e.SessionId == ptId).Select(e => e.Id).ToList())
                        store.Errors.TryRemove(eid, out _);
                }
                user.PlacementTests.Clear();

                foreach (var recId in store.Recommendations.Values.Where(r => r.UserId == user.Id).Select(r => r.Id).ToList())
                    store.Recommendations.TryRemove(recId, out _);
                store.AddDefaultRecommendations(user.Id);

                foreach (var notifId in store.Notifications.Values.Where(n => n.UserId == user.Id && n.Type.StartsWith("progress_", StringComparison.OrdinalIgnoreCase)).Select(n => n.Id).ToList())
                    store.Notifications.TryRemove(notifId, out _);

                foreach (var w in store.DictionaryWords.Values.Where(w => w.UserId == user.Id))
                {
                    w.ConsecutiveCorrectAnswers = 0;
                    w.IsMastered = false;
                    w.RepetitionIntervalDays = 1;
                    w.NextReviewAt = DateTime.UtcNow;
                }

                user.StreakDays = 1;
                user.DaysLearning = 1;
                user.LastActiveDate = null;

                foreach (var lp in user.LanguageProfiles)
                {
                    lp.GrammarScore = 0;
                    lp.SpeakingScore = 0;
                    lp.PhoneticsScore = 0;
                    lp.VocabScore = 0;
                    lp.WritingScore = 0;
                }

                store.EnsureDailyPlan(user.Id, user.Settings.LearningLanguage, user.Settings.Level, user.Role);
            }

            store.SaveToDisk();

            try
            {
                await db.ExerciseAttempts.Where(a => a.UserId == user.Id).ExecuteDeleteAsync(ct);
                await db.DialogueSessions.Where(s => s.UserId == user.Id).ExecuteDeleteAsync(ct);
            }
            catch
            {
                // Не прерываем очистку истории при временной недоступности БД
            }

            return Results.Ok(new { message = "История обучения успешно удалена." });
        });

        // Удаление аккаунта (контракт DELETE /api/profile)
        app.MapDelete("/api/profile", async (HttpContext ctx, LinguaDataStore store, ApplicationDbContext db, CancellationToken ct) =>
        {
            var user = AuthEndpoints.TryGetCurrentUser(ctx, store);
            if (user == null)
            {
                AuthEndpoints.ClearUserCookie(ctx);
                return Results.Json(new { error = "Сессия не найдена или истекла. Войдите в аккаунт и повторите удаление." }, statusCode: 401);
            }

            var uid = user.Id;
            lock (store.SyncRoot)
            {
                store.Users.TryRemove(uid, out _);

                var userSessionIds = store.Sessions.Values.Where(s => s.UserId == uid).Select(s => s.Id).ToHashSet();
                foreach (var sid in userSessionIds)
                {
                    store.Sessions.TryRemove(sid, out _);
                    store.Analyses.TryRemove(sid, out _);

                    foreach (var mid in store.Messages.Values.Where(m => m.SessionId == sid).Select(m => m.Id).ToList())
                        store.Messages.TryRemove(mid, out _);

                    foreach (var eid in store.Errors.Values.Where(e => e.SessionId == sid).Select(e => e.Id).ToList())
                        store.Errors.TryRemove(eid, out _);

                    foreach (var exid in store.Exercises.Values.Where(e => e.SessionId == sid).Select(e => e.Id).ToList())
                        store.Exercises.TryRemove(exid, out _);
                }

                user.Sessions.Clear();

                foreach (var eid in store.Errors.Values.Where(e => e.SessionId == uid).Select(e => e.Id).ToList())
                    store.Errors.TryRemove(eid, out _);

                foreach (var exid in store.Exercises.Values.Where(e => e.SessionId == uid).Select(e => e.Id).ToList())
                    store.Exercises.TryRemove(exid, out _);

                foreach (var aid in store.Attempts.Values.Where(a => a.UserId == uid).Select(a => a.Id).ToList())
                {
                    if (store.Attempts.TryRemove(aid, out var removed) &&
                        store.Exercises.TryGetValue(removed.ExerciseId, out var ex))
                    {
                        ex.Attempts.Remove(removed);
                    }
                }

                foreach (var wid in store.DictionaryWords.Values.Where(w => w.UserId == uid).Select(w => w.Id).ToList())
                    store.DictionaryWords.TryRemove(wid, out _);

                foreach (var pid in store.DailyPlanItems.Values.Where(p => p.UserId == uid).Select(p => p.Id).ToList())
                    store.DailyPlanItems.TryRemove(pid, out _);

                foreach (var achId in store.Achievements.Values.Where(a => a.UserId == uid).Select(a => a.Id).ToList())
                    store.Achievements.TryRemove(achId, out _);

                foreach (var recId in store.Recommendations.Values.Where(r => r.UserId == uid).Select(r => r.Id).ToList())
                    store.Recommendations.TryRemove(recId, out _);

                var ptIds = store.PlacementTests.Values.Where(pt => pt.UserId == uid).Select(pt => pt.Id).ToHashSet();
                foreach (var ptId in ptIds)
                {
                    store.PlacementTests.TryRemove(ptId, out _);
                    foreach (var eid in store.Errors.Values.Where(e => e.SessionId == ptId).Select(e => e.Id).ToList())
                        store.Errors.TryRemove(eid, out _);
                }
                user.PlacementTests.Clear();

                foreach (var subId in store.PushSubscriptions.Values.Where(s => s.UserId == uid).Select(s => s.Id).ToList())
                    store.PushSubscriptions.TryRemove(subId, out _);

                foreach (var notifId in store.Notifications.Values.Where(n => n.UserId == uid).Select(n => n.Id).ToList())
                    store.Notifications.TryRemove(notifId, out _);
            }
            store.SaveToDisk();

            try
            {
                await db.PlacementTestSessions.Where(p => p.UserId == uid).ExecuteDeleteAsync(ct);
                await db.Users.Where(u => u.Id == uid).ExecuteDeleteAsync(ct);
            }
            catch
            {
                // Не прерываем удаление аккаунта при временной недоступности БД
            }

            AuthEndpoints.ClearUserCookie(ctx);

            return Results.Ok(new { message = "Аккаунт успешно удалён." });
        });
    }
}

public record UpdateProfileRequest(
    string? Name,
    string? Email,
    string? NativeLanguage,
    string? TargetLanguage,
    string? Level,
    string? Role,
    string? GeminiApiKey,
    bool? RemindersEnabled,
    string? RemindersTime,
    string? TimeZone
);
