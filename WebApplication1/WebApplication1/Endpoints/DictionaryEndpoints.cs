using LinguaBot.Models;
using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class DictionaryEndpoints
{
    public static void MapDictionaryEndpoints(this WebApplication app)
    {
        // 1. Получение слов из личного словаря
        app.MapGet("/api/dictionary", (string? language, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            bool allLanguages = string.Equals(language, "all", StringComparison.OrdinalIgnoreCase);
            string targetLang = !string.IsNullOrWhiteSpace(language) && !allLanguages
                ? language.ToLowerInvariant().Trim()
                : user.Settings.LearningLanguage.ToLowerInvariant().Trim();

            store.EnsureUserDictionaryWords(user.Id, targetLang);
            var query = store.DictionaryWords.Values.Where(w => w.UserId == user.Id);

            if (!allLanguages)
            {
                query = query.Where(w => w.LanguageCode.Equals(targetLang, StringComparison.OrdinalIgnoreCase));
            }

            var words = query.OrderByDescending(w => w.AddedAt).Select(w => new
            {
                w.Id,
                w.Word,
                w.Translation,
                w.Transcription,
                w.ContextPhrase,
                w.LanguageCode,
                w.IsMastered,
                w.RepetitionIntervalDays,
                w.NextReviewAt,
                isDueForReview = w.NextReviewAt <= DateTime.UtcNow
            }).ToList();

            return Results.Ok(new
            {
                language = allLanguages ? "all" : targetLang,
                totalWords = words.Count,
                masteredWords = words.Count(w => w.IsMastered),
                dueCount = words.Count(w => w.isDueForReview),
                words
            });
        });

        // 2. Добавление слова в личный словарь
        app.MapPost("/api/dictionary", (AddDictionaryWordRequest req, HttpContext ctx, LinguaDataStore store) =>
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Word) || string.IsNullOrWhiteSpace(req.Translation))
            {
                return Results.BadRequest(new { error = "Укажите слово и перевод." });
            }

            string wordClean = req.Word.Trim();
            string translationClean = req.Translation.Trim();
            if (wordClean.Length > 120 || translationClean.Length > 300)
            {
                return Results.BadRequest(new { error = "Слово или перевод слишком длинные." });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            string lang = string.IsNullOrWhiteSpace(req.LanguageCode)
                ? user.Settings.LearningLanguage.Trim().ToLowerInvariant()
                : req.LanguageCode.Trim().ToLowerInvariant();
            if (lang is not ("en" or "es" or "pl" or "ru"))
            {
                return Results.BadRequest(new { error = "Неподдерживаемый язык словаря. Допустимые: en, es, pl, ru." });
            }

            lock (store.SyncRoot)
            {
                // Проверяем, нет ли уже такого слова
                var existing = store.DictionaryWords.Values.FirstOrDefault(w =>
                    w.UserId == user.Id &&
                    w.Word.Equals(wordClean, StringComparison.OrdinalIgnoreCase) &&
                    w.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase));

                if (existing != null)
                {
                    existing.Translation = translationClean;
                    existing.AddedAt = DateTime.UtcNow;
                    if (!string.IsNullOrWhiteSpace(req.ContextPhrase)) existing.ContextPhrase = req.ContextPhrase.Trim();
                    store.RecordUserActivity(user.Id, lang, "vocab", 2, isTaskCompleted: true);
                    store.CompleteDailyPlanStep(user.Id, "words", lang);
                    store.SaveToDisk();
                    return Results.Ok(new { message = "Слово обновлено в словаре.", word = existing });
                }

                var newWord = new DictionaryWord
                {
                    UserId = user.Id,
                    Word = wordClean,
                    Translation = translationClean,
                    Transcription = req.Transcription?.Trim() ?? $"/{wordClean.ToLowerInvariant()}/",
                    ContextPhrase = req.ContextPhrase?.Trim() ?? $"Example with '{wordClean}' in context.",
                    LanguageCode = lang,
                    AddedAt = DateTime.UtcNow,
                    NextReviewAt = DateTime.UtcNow,
                    RepetitionIntervalDays = 1,
                    ConsecutiveCorrectAnswers = 0,
                    IsMastered = false
                };

                store.DictionaryWords[newWord.Id] = newWord;
                user.DictionaryWords.Add(newWord);

                store.RecordUserActivity(user.Id, lang, "vocab", 2, isTaskCompleted: true);
                store.CompleteDailyPlanStep(user.Id, "words", lang);
                store.CheckAndAwardAchievements(user.Id);
                store.SaveToDisk();

                return Results.Ok(new { message = "Слово сохранено в словарь.", word = newWord });
            }
        });

        // 3. Отправка результата интервального повторения карточки (SRS)
        app.MapPost("/api/dictionary/{id:guid}/review", (Guid id, WordReviewRequest? req, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            string result = (req?.Result ?? "remembered").Trim().ToLowerInvariant();
            DictionaryWord word;
            lock (store.SyncRoot)
            {
                if (!store.DictionaryWords.TryGetValue(id, out var found) || found.UserId != user.Id)
                {
                    return Results.NotFound(new { error = "Слово не найдено в словаре." });
                }
                word = found;

                if (result == "remembered" || result == "know")
                {
                    word.ConsecutiveCorrectAnswers++;

                    // Алгоритм SRS: 1 день -> 3 дня -> 7 дней -> 14 дней -> 30 дней
                    word.RepetitionIntervalDays = word.ConsecutiveCorrectAnswers switch
                    {
                        1 => 3,
                        2 => 7,
                        3 => 14,
                        _ => 30
                    };

                    // Статус "Изучено" присваивается ТОЛЬКО при отложенном повторении без подсказки (3+ успешных повторения)
                    if (word.ConsecutiveCorrectAnswers >= 3)
                    {
                        word.IsMastered = true;
                    }

                    word.NextReviewAt = DateTime.UtcNow.AddDays(word.RepetitionIntervalDays);
                    store.RecordUserActivity(user.Id, word.LanguageCode, "vocab", 2, isTaskCompleted: true);
                    store.CompleteDailyPlanStep(user.Id, "repetition", word.LanguageCode);
                }
                else
                {
                    // При ошибке или затруднении сбрасываем счетчик повторений
                    word.ConsecutiveCorrectAnswers = 0;
                    word.RepetitionIntervalDays = 1;
                    word.IsMastered = false;
                    word.NextReviewAt = DateTime.UtcNow.AddHours(4);
                    store.RecordUserActivity(user.Id, word.LanguageCode, "vocab", 1, isTaskCompleted: false);
                }

                store.SaveToDisk();
            }

            return Results.Ok(new
            {
                message = "Результат повторения учтён.",
                word.Id,
                word.IsMastered,
                word.RepetitionIntervalDays,
                word.NextReviewAt
            });
        });

        // 4. Удаление слова из личного словаря
        app.MapDelete("/api/dictionary/{id:guid}", (Guid id, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            lock (store.SyncRoot)
            {
                if (!store.DictionaryWords.TryGetValue(id, out var word) || word.UserId != user.Id)
                {
                    return Results.NotFound(new { error = "Слово не найдено в словаре." });
                }

                store.DictionaryWords.TryRemove(id, out _);
                user.DictionaryWords.Remove(word);
                store.SaveToDisk();

                return Results.Ok(new { message = $"Слово «{word.Word}» удалено из словаря.", id });
            }
        });

        // 5. Внешний переводчик и поиск по словарю (Gemini AI + Fallback)
        app.MapPost("/api/dictionary/translate", async (TranslateRequest req, HttpContext ctx, LinguaDataStore store, GeminiService gemini, CancellationToken ct) =>
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Text))
            {
                return Results.BadRequest(new { error = "Введите слово для перевода." });
            }

            string text = req.Text.Trim();
            if (text.Length > 200)
            {
                return Results.BadRequest(new { error = "Текст для перевода не должен превышать 200 символов." });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            string from = req.FromLang ?? user.Settings.LearningLanguage ?? "en";
            string to = req.ToLang ?? UiLanguageHelper.GetUiLang(ctx);

            var result = await gemini.TranslateAndExplainWordAsync(text, from, to, null, user, ct);

            return Results.Ok(new
            {
                word = result.word,
                translation = result.translation,
                transcription = result.transcription,
                contextPhrase = result.context
            });
        });
    }
}

public record AddDictionaryWordRequest(
    string Word,
    string Translation,
    string? Transcription,
    string? ContextPhrase,
    string? LanguageCode
);

public record WordReviewRequest(string? Result);
public record TranslateRequest(string Text, string? FromLang, string? ToLang);
