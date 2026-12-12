using System.Collections.Concurrent;
using System.Text.Json;
using LinguaBot.Models;
using LinguaBot.Models.Analysis;
using LinguaBot.Models.Exercises;

namespace LinguaBot.Services;

public sealed record PracticeQuery(
    string Category,
    string Level,
    string Language,
    bool IsOfflineRequest
);

public sealed record PracticeQueryValidationResult(
    bool IsValid,
    PracticeQuery? Query = null,
    string? ErrorCode = null,
    string? ErrorMessage = null
);

public class AdaptivePracticeService
{
    private const int DefaultPracticeLimit = 12;
    private const int MaxHistoryLimit = 100;

    private static readonly HashSet<string> AllowedLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "en", "es", "pl", "ru"
    };

    private static readonly HashSet<string> AllowedCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "all", "offline", "grammar", "vocabulary", "listening"
    };

    private readonly LinguaDataStore _store;
    private readonly IntelligentLanguageEngine _engine;
    private readonly ConcurrentDictionary<string, DateTime> _aiGenerationCooldowns = new(StringComparer.OrdinalIgnoreCase);

    public AdaptivePracticeService(LinguaDataStore store, IntelligentLanguageEngine engine)
    {
        _store = store;
        _engine = engine;
    }

    public PracticeQueryValidationResult ValidateQuery(string? category, string? level, string? language)
    {
        string lang = string.IsNullOrWhiteSpace(language) ? "en" : language.Trim().ToLowerInvariant();
        if (!AllowedLanguages.Contains(lang))
        {
            return new PracticeQueryValidationResult(
                false,
                ErrorCode: "invalid_language",
                ErrorMessage: "Неподдерживаемый язык. Доступны: en, es, pl, ru.");
        }

        string rawCat = string.IsNullOrWhiteSpace(category) ? "all" : category.Trim().ToLowerInvariant();
        if (!AllowedCategories.Contains(rawCat))
        {
            return new PracticeQueryValidationResult(
                false,
                ErrorCode: "invalid_category",
                ErrorMessage: "Недопустимая категория. Доступны: all, offline, Grammar, Vocabulary, Listening.");
        }

        bool isOffline = rawCat == "offline";
        string normalizedCat = rawCat switch
        {
            "grammar" => "Grammar",
            "vocabulary" => "Vocabulary",
            "listening" => "Listening",
            _ => "all"
        };

        string normalizedLevel;
        if (string.IsNullOrWhiteSpace(level))
        {
            normalizedLevel = "A1-A2";
        }
        else
        {
            var parsed = IntelligentLanguageEngine.NormalizeCefrLevel(level);
            if (parsed == null)
            {
                return new PracticeQueryValidationResult(
                    false,
                    ErrorCode: "invalid_level",
                    ErrorMessage: "Недопустимый уровень CEFR. Доступны: A1-A2, B1-B2, C1, all.");
            }
            normalizedLevel = parsed;
        }

        return new PracticeQueryValidationResult(
            true,
            new PracticeQuery(normalizedCat, normalizedLevel, lang, isOffline));
    }

    public async Task<List<ExerciseResponse>> GetPracticeExercisesAsync(
        Guid userId,
        PracticeQuery query,
        IAiProviderService? aiProvider = null,
        bool forceRefresh = false,
        CancellationToken ct = default,
        string uiLang = "ru")
    {
        uiLang = UiLanguageHelper.Normalize(uiLang);
        EnsureCatalogSeeded(query.Language);
        EnsureUserErrorRemediationExercises(userId, query.Language, query.Level);

        if ((!query.IsOfflineRequest || forceRefresh) && aiProvider != null)
        {
            _store.Users.TryGetValue(userId, out var user);
            if (aiProvider.HasLiveAiConfigured(user))
            {
                await TryGenerateAiPracticeExercisesAsync(userId, user, query, aiProvider, forceRefresh, ct, uiLang);
            }
        }

        return GetPracticeExercises(userId, query, uiLang);
    }

    public List<ExerciseResponse> GetUserExerciseHistory(Guid userId, PracticeQuery query)
    {
        var userSessionIds = _store.Sessions.Values
            .Where(s => s.UserId == userId)
            .Select(s => s.Id)
            .ToHashSet();

        var userErrorIds = GetUserErrorIds(userId, query.Language, userSessionIds);
        var attemptStats = BuildAttemptStats(userId);

        var historyCandidates = _store.Exercises.Values
            .Where(e => IsEligibleForUser(e, userId, query.Language, userSessionIds, userErrorIds))
            .Where(e => IsAiPracticeExercise(e, userId) || attemptStats.ContainsKey(e.Id))
            .Where(e => query.Category == "all" ||
                        e.Category.Equals(query.Category, StringComparison.OrdinalIgnoreCase))
            .Where(e => query.Level == "all" ||
                        string.Equals(
                            IntelligentLanguageEngine.NormalizeCefrLevel(e.Level),
                            query.Level,
                            StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => IsAiPracticeExercise(e, userId))
            .ThenByDescending(e => GetHistorySortTimestamp(e, attemptStats))
            .GroupBy(e => MakeDedupeKey(e.Category, e.Question, e.AudioText), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .Take(MaxHistoryLimit)
            .ToList();

        return MapToResponses(historyCandidates, userId, attemptStats);
    }

    public List<ExerciseResponse> GetPracticeExercises(Guid userId, PracticeQuery query, string uiLang = "ru")
    {
        uiLang = UiLanguageHelper.Normalize(uiLang);
        EnsureCatalogSeeded(query.Language);
        EnsureUserErrorRemediationExercises(userId, query.Language, query.Level);

        _store.Users.TryGetValue(userId, out var user);

        var userSessionIds = _store.Sessions.Values
            .Where(s => s.UserId == userId)
            .Select(s => s.Id)
            .ToHashSet();

        var userPlacementIds = _store.PlacementTests.Values
            .Where(pt => pt.UserId == userId)
            .Select(pt => pt.Id)
            .ToHashSet();

        var userErrors = _store.Errors.Values
            .Where(e =>
                e.SessionId == userId ||
                (userSessionIds.Contains(e.SessionId) &&
                 _store.Sessions.TryGetValue(e.SessionId, out var sess) &&
                 sess.LanguageCode.Equals(query.Language, StringComparison.OrdinalIgnoreCase)) ||
                (userPlacementIds.Contains(e.SessionId) &&
                 IsPlacementErrorForLanguage(e.SessionId, user, query.Language)))
            .OrderByDescending(e => e.CreatedAt)
            .ToList();

        var userErrorIds = userErrors.Select(e => e.Id).ToHashSet();
        var userErrorCategories = userErrors
            .Select(e => MapErrorCategoryToExerciseCategory(e.Category))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Собираем историю попыток конкретного пользователя
        var attemptStats = BuildAttemptStats(userId);

        if (query.IsOfflineRequest)
        {
            return BuildOfflineAndHistoryPack(
                userId,
                query,
                user,
                userSessionIds,
                userErrorIds,
                userErrorCategories,
                attemptStats);
        }

        var unmasteredWords = _store.DictionaryWords.Values
            .Where(w => w.UserId == userId &&
                        !w.IsMastered &&
                        w.LanguageCode.Equals(query.Language, StringComparison.OrdinalIgnoreCase))
            .Select(w => w.Word.Trim())
            .Where(w => w.Length >= 3)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Формируем пул кандидатов, изолированный от чужих сессионных упражнений
        var rawCandidates = _store.Exercises.Values
            .Where(e => IsEligibleForUser(e, userId, query.Language, userSessionIds, userErrorIds))
            .Where(e => query.Category == "all" ||
                        e.Category.Equals(query.Category, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Дедупликация по содержимому, с приоритетом на упражнения по ошибкам пользователя и ИИ-задания
        var deduped = rawCandidates
            .OrderByDescending(e => e.DetectedErrorId.HasValue && userErrorIds.Contains(e.DetectedErrorId.Value))
            .ThenByDescending(e => IsAiPracticeExercise(e, userId))
            .ThenByDescending(e => e.SessionId.HasValue && e.SessionId.Value != Guid.Empty && userSessionIds.Contains(e.SessionId.Value))
            .ThenByDescending(e => e.CreatedAt)
            .ThenBy(e => e.Order)
            .GroupBy(e => MakeDedupeKey(e.Category, e.Question, e.AudioText), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        if (deduped.Count == 0)
        {
            return new List<ExerciseResponse>();
        }

        // Уровневая фильтрация без порчи исходного Level у шаблонов
        List<Exercise> levelPool;
        if (query.Level != "all")
        {
            var exactLevel = deduped
                .Where(e => string.Equals(
                    IntelligentLanguageEngine.NormalizeCefrLevel(e.Level),
                    query.Level,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();

            levelPool = exactLevel.Count > 0
                ? exactLevel
                : deduped.OrderBy(e => GetCefrDistance(e.Level, query.Level)).ToList();
        }
        else
        {
            levelPool = deduped;
        }

        // Разделяем кандидатов по адаптивным бакетам:
        // 1) Неверно решённые / требующие закрепления
        // 2) Новые целевые по выявленным ошибкам (диалоги + входной тест)
        // 3) Новые из каталога (взвешенные по слабым навыкам профиля и неизученным словам)
        var dueFailed = new List<Exercise>();
        var unseenErrorTargeted = new List<Exercise>();
        var unseenGeneral = new List<Exercise>();
        var mastered = new List<Exercise>();

        foreach (var ex in levelPool)
        {
            if (attemptStats.TryGetValue(ex.Id, out var stat))
            {
                if (stat.NeedsRemediation)
                {
                    dueFailed.Add(ex);
                }
                else
                {
                    mastered.Add(ex);
                }
            }
            else
            {
                bool isDirectError = ex.DetectedErrorId.HasValue && userErrorIds.Contains(ex.DetectedErrorId.Value);
                bool isUserSessionExercise = ex.SessionId.HasValue && ex.SessionId.Value != Guid.Empty && (ex.SessionId.Value == userId || userSessionIds.Contains(ex.SessionId.Value));
                if (isDirectError || isUserSessionExercise)
                {
                    unseenErrorTargeted.Add(ex);
                }
                else
                {
                    unseenGeneral.Add(ex);
                }
            }
        }

        var selected = new List<Exercise>();
        int limit = 60;

        if (dueFailed.Count > 0 || unseenErrorTargeted.Count > 0 || unseenGeneral.Count > 0)
        {
            // 1. Сначала проваленные упражнения (от наиболее проблемных/свежих)
            selected.AddRange(dueFailed
                .OrderByDescending(e => attemptStats[e.Id].WrongCount)
                .ThenByDescending(e => attemptStats[e.Id].LastAttemptedAt));

            // 2. Затем целевые упражнения по выявленным ошибкам пользователя и свежие ИИ-задания
            selected.AddRange(unseenErrorTargeted
                .OrderByDescending(e => IsAiPracticeExercise(e, userId))
                .ThenByDescending(e => e.DetectedErrorId.HasValue && userErrorIds.Contains(e.DetectedErrorId.Value))
                .ThenByDescending(e => e.CreatedAt)
                .ThenBy(e => e.Order));

            // 3. Затем новые упражнения из каталога, отранжированные по слабым навыкам и словарю
            int remainingSlots = Math.Max(0, limit - selected.Count);
            if (remainingSlots > 0 && unseenGeneral.Count > 0)
            {
                var rankedUnseen = RankUnseenGeneralExercises(
                    unseenGeneral,
                    query,
                    user,
                    userErrorCategories,
                    unmasteredWords,
                    remainingSlots);
                selected.AddRange(rankedUnseen);
            }

            // 4. Добавляем уже решённые задания в конец списка, чтобы работал фильтр «Сделанные»
            if (selected.Count < limit && mastered.Count > 0)
            {
                selected.AddRange(mastered
                    .OrderBy(e => attemptStats[e.Id].LastAttemptedAt)
                    .Take(limit - selected.Count));
            }
        }
        else
        {
            // Весь пул освоен: возвращаем старейшие по попытке упражнения (spaced review), не возвращая []
            selected.AddRange(mastered
                .OrderBy(e => attemptStats[e.Id].LastAttemptedAt)
                .Take(limit));
        }

        var finalSelection = selected.Take(limit).ToList();
        return MapToResponses(finalSelection, userId, attemptStats, uiLang);
    }

    private void EnsureCatalogSeeded(string lang)
    {
        var templates = _engine.GetLibraryCatalog(lang);
        if (templates.Count == 0) return;

        lock (_store.SyncRoot)
        {
            var existingByKey = _store.Exercises.Values
                .Where(e => (!e.SessionId.HasValue || e.SessionId.Value == Guid.Empty) &&
                            !e.DetectedErrorId.HasValue &&
                            e.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase))
                .GroupBy(e => MakeDedupeKey(e.Category, e.Question, e.AudioText), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            bool dirty = false;
            int order = 1;

            foreach (var t in templates)
            {
                string key = MakeDedupeKey(t.Category, t.Question, t.AudioText);
                string serializedOptions = JsonSerializer.Serialize(t.Options);

                if (existingByKey.TryGetValue(key, out var existing))
                {
                    if (!string.Equals(existing.Level, t.Level, StringComparison.Ordinal) ||
                        !string.Equals(existing.CorrectAnswer, t.CorrectAnswer, StringComparison.Ordinal) ||
                        !string.Equals(existing.Options, serializedOptions, StringComparison.Ordinal))
                    {
                        existing.Level = t.Level;
                        existing.CorrectAnswer = t.CorrectAnswer;
                        existing.Options = serializedOptions;
                        existing.Explanation = t.Explanation;
                        existing.AudioText = t.AudioText;
                        dirty = true;
                    }
                }
                else
                {
                    var ex = new Exercise
                    {
                        Id = Guid.NewGuid(),
                        SessionId = Guid.Empty,
                        Category = t.Category,
                        Level = t.Level,
                        LanguageCode = lang,
                        Type = t.Type,
                        Question = t.Question,
                        Options = serializedOptions,
                        CorrectAnswer = t.CorrectAnswer,
                        Explanation = t.Explanation,
                        AudioText = t.AudioText,
                        Order = order
                    };
                    _store.Exercises[ex.Id] = ex;
                    existingByKey[key] = ex;
                    dirty = true;
                }
                order++;
            }

            if (dirty)
            {
                _store.SaveToDisk();
            }
        }
    }

    private void EnsureUserErrorRemediationExercises(Guid userId, string lang, string requestedLevel)
    {
        _store.Users.TryGetValue(userId, out var user);

        var userSessionMap = _store.Sessions.Values
            .Where(s => s.UserId == userId && s.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(s => s.Id, s => s);

        var userPlacementIds = _store.PlacementTests.Values
            .Where(pt => pt.UserId == userId && IsPlacementErrorForLanguage(pt.Id, user, lang))
            .Select(pt => pt.Id)
            .ToHashSet();

        var recentNonPlacementErrors = _store.Errors.Values
            .Where(e =>
                e.SessionId == userId ||
                userSessionMap.ContainsKey(e.SessionId))
            .OrderByDescending(e => e.CreatedAt)
            .Take(5)
            .ToList();

        var latestPlacementId = _store.PlacementTests.Values
            .Where(pt => userPlacementIds.Contains(pt.Id))
            .OrderByDescending(pt => pt.FinishedAt ?? pt.StartedAt)
            .Select(pt => (Guid?)pt.Id)
            .FirstOrDefault();

        var latestPlacementErrors = latestPlacementId.HasValue
            ? _store.Errors.Values
                .Where(e => e.SessionId == latestPlacementId.Value)
                .OrderByDescending(e => e.CreatedAt)
                .Take(12)
                .ToList()
            : new List<DetectedError>();

        var recentErrors = recentNonPlacementErrors
            .Concat(latestPlacementErrors)
            .ToList();

        if (recentErrors.Count == 0) return;

        lock (_store.SyncRoot)
        {
            var existingErrorIds = _store.Exercises.Values
                .Where(ex => ex.DetectedErrorId.HasValue &&
                             ex.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase))
                .Select(ex => ex.DetectedErrorId!.Value)
                .ToHashSet();

            bool addedAny = false;
            int order = 1;

            foreach (var err in recentErrors)
            {
                if (existingErrorIds.Contains(err.Id)) continue;

                List<Exercise> generated;
                if (_store.PlacementTests.TryGetValue(err.SessionId, out var pt))
                {
                    var matchedQuestion = FindMatchingPlacementQuestion(pt, err);
                    string errLevel = matchedQuestion != null
                        ? MapPlacementQuestionOrderToCefrLevel(matchedQuestion.Order)
                        : (!string.IsNullOrWhiteSpace(pt.ResultLevel)
                            ? (IntelligentLanguageEngine.NormalizeCefrLevel(pt.ResultLevel) ?? "A1-A2")
                            : "A1-A2");

                    generated = _engine.BuildRemediationExercisesForPlacementError(
                        Guid.Empty,
                        lang,
                        errLevel,
                        err,
                        matchedQuestion,
                        ref order);
                }
                else
                {
                    string errLevel;
                    if (userSessionMap.TryGetValue(err.SessionId, out var sess))
                    {
                        errLevel = IntelligentLanguageEngine.NormalizeCefrLevel(sess.Level) ?? "A1-A2";
                    }
                    else
                    {
                        errLevel = requestedLevel != "all"
                            ? requestedLevel
                            : (IntelligentLanguageEngine.NormalizeCefrLevel(user?.Settings?.Level) ?? "A1-A2");
                    }

                    var result = new DetectedErrorResult
                    {
                        ErrorId = err.Id,
                        OriginalText = err.OriginalText,
                        CorrectedText = err.CorrectedText,
                        Explanation = err.Explanation,
                        Category = err.Category,
                        Severity = err.Severity
                    };

                    generated = _engine.BuildRemediationExercisesForError(
                        Guid.Empty,
                        lang,
                        errLevel,
                        result,
                        ref order);
                }

                foreach (var ex in generated)
                {
                    _store.Exercises[ex.Id] = ex;
                    addedAny = true;
                }
            }

            if (addedAny)
            {
                _store.SaveToDisk();
            }
        }
    }

    private List<Exercise> RankUnseenGeneralExercises(
        List<Exercise> unseenGeneral,
        PracticeQuery query,
        User? user,
        HashSet<string> userErrorCategories,
        HashSet<string> unmasteredWords,
        int limit)
    {
        double grammarWeakness = 35;
        double vocabWeakness = 30;
        double listeningWeakness = 45;

        if (user != null)
        {
            lock (_store.SyncRoot)
            {
                var profile = user.LanguageProfiles?
                    .FirstOrDefault(p => p.LanguageCode.Equals(query.Language, StringComparison.OrdinalIgnoreCase));
                if (profile != null)
                {
                    grammarWeakness = 100 - profile.GrammarScore;
                    vocabWeakness = 100 - profile.VocabScore;
                    listeningWeakness = 100 - profile.PhoneticsScore;
                }
            }
        }

        double CategoryScore(Exercise ex)
        {
            double score = ex.Category.ToLowerInvariant() switch
            {
                "grammar" => grammarWeakness,
                "vocabulary" => vocabWeakness,
                "listening" => listeningWeakness,
                _ => 30
            };

            if (userErrorCategories.Contains(ex.Category))
            {
                score += 20;
            }

            if (ex.Category.Equals("Vocabulary", StringComparison.OrdinalIgnoreCase) && unmasteredWords.Count > 0)
            {
                foreach (var word in unmasteredWords)
                {
                    if (ex.Question.Contains(word, StringComparison.OrdinalIgnoreCase) ||
                        ex.CorrectAnswer.Contains(word, StringComparison.OrdinalIgnoreCase) ||
                        ex.Explanation.Contains(word, StringComparison.OrdinalIgnoreCase))
                    {
                        score += 15;
                        break;
                    }
                }
            }

            return score;
        }

        if (query.Category != "all")
        {
            return unseenGeneral
                .OrderByDescending(CategoryScore)
                .ThenBy(e => e.Order)
                .Take(limit)
                .ToList();
        }

        // Для category=all строим сбалансированную подборку, смещённую в сторону наиболее слабых навыков
        var buckets = new[] { "Grammar", "Vocabulary", "Listening" }
            .Select(cat => new
            {
                Category = cat,
                Items = new Queue<Exercise>(unseenGeneral
                    .Where(e => e.Category.Equals(cat, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(CategoryScore)
                    .ThenBy(e => e.Order)),
                Weakness = cat switch
                {
                    "Grammar" => grammarWeakness + (userErrorCategories.Contains("Grammar") ? 20 : 0),
                    "Vocabulary" => vocabWeakness + (userErrorCategories.Contains("Vocabulary") ? 20 : 0),
                    _ => listeningWeakness + (userErrorCategories.Contains("Listening") ? 20 : 0)
                }
            })
            .OrderByDescending(b => b.Weakness)
            .ToList();

        var result = new List<Exercise>(limit);
        // В каждом цикле самый слабый навык получает до 2 слотов раньше остальных, сохраняя разнообразие
        while (result.Count < limit && buckets.Any(b => b.Items.Count > 0))
        {
            for (int i = 0; i < buckets.Count && result.Count < limit; i++)
            {
                int burst = i == 0 && buckets[0].Weakness > buckets[^1].Weakness + 8 ? 2 : 1;
                for (int k = 0; k < burst && buckets[i].Items.Count > 0 && result.Count < limit; k++)
                {
                    result.Add(buckets[i].Items.Dequeue());
                }
            }
        }

        return result;
    }

    private bool IsPlacementErrorForLanguage(Guid placementTestId, User? user, string lang)
    {
        if (user == null) return false;
        if (!_store.PlacementTests.TryGetValue(placementTestId, out var pt)) return false;
        if (pt.UserId != user.Id) return false;

        UserLanguageProfile? profile;
        string? fallbackLang;
        lock (_store.SyncRoot)
        {
            profile = user.LanguageProfiles.FirstOrDefault(p => p.Id == pt.LanguageProfileId);
            fallbackLang = user.Settings?.LearningLanguage;
        }

        if (profile != null)
        {
            return profile.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(fallbackLang, lang, StringComparison.OrdinalIgnoreCase);
    }

    private static PlacementTestQuestion? FindMatchingPlacementQuestion(PlacementTestSession pt, DetectedError err)
    {
        if (pt.Questions == null || pt.Questions.Count == 0) return null;

        var exactMatches = pt.Questions
            .Where(q => string.Equals(q.CorrectAnswer?.Trim(), err.CorrectedText?.Trim(), StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(q.Explanation?.Trim(), err.Explanation?.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (exactMatches.Count == 1)
        {
            return exactMatches[0];
        }

        if (exactMatches.Count > 1)
        {
            var byAnswer = exactMatches.FirstOrDefault(q =>
                pt.Answers.Any(a => a.PlacementTestQuestionId == q.Id &&
                                    !a.IsCorrect &&
                                    string.Equals(a.UserAnswer?.Trim(), err.OriginalText?.Trim(), StringComparison.OrdinalIgnoreCase)));
            if (byAnswer != null) return byAnswer;
            return exactMatches[0];
        }

        return pt.Questions.FirstOrDefault(q =>
            string.Equals(q.CorrectAnswer?.Trim(), err.CorrectedText?.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static string MapPlacementQuestionOrderToCefrLevel(int order) => order switch
    {
        <= 4 => "A1-A2",
        <= 8 => "B1-B2",
        _ => "C1"
    };

    private async Task TryGenerateAiPracticeExercisesAsync(
        Guid userId,
        User? user,
        PracticeQuery query,
        IAiProviderService aiProvider,
        bool forceRefresh,
        CancellationToken ct,
        string uiLang = "ru")
    {
        uiLang = UiLanguageHelper.Normalize(uiLang);
        string uiLangName = UiLanguageHelper.GetLanguageEnglishName(uiLang);
        string targetLevel = query.Level == "all"
            ? (IntelligentLanguageEngine.NormalizeCefrLevel(user?.Settings?.Level) ?? "A1-A2")
            : query.Level;

        string cooldownKey = $"{userId}:{query.Language}:{query.Category}:{targetLevel}:{uiLang}";
        if (!forceRefresh &&
            _aiGenerationCooldowns.TryGetValue(cooldownKey, out var lastRun) &&
            (DateTime.UtcNow - lastRun).TotalSeconds < 20)
        {
            return;
        }

        var masteredExerciseIds = _store.Attempts.Values
            .Where(a => a.UserId == userId && a.IsCorrect)
            .Select(a => a.ExerciseId)
            .ToHashSet();

        int unseenAiCount = _store.Exercises.Values.Count(e =>
            IsAiPracticeExercise(e, userId) &&
            e.LanguageCode.Equals(query.Language, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(UiLanguageHelper.Normalize(e.UiLanguage), uiLang, StringComparison.OrdinalIgnoreCase) &&
            (query.Category == "all" || e.Category.Equals(query.Category, StringComparison.OrdinalIgnoreCase)) &&
            string.Equals(IntelligentLanguageEngine.NormalizeCefrLevel(e.Level), targetLevel, StringComparison.OrdinalIgnoreCase) &&
            !masteredExerciseIds.Contains(e.Id));

        if (!forceRefresh && unseenAiCount >= 3)
        {
            return;
        }

        _aiGenerationCooldowns[cooldownKey] = DateTime.UtcNow;
        bool generatedAny = false;
        try
        {

        var userSessionIds = _store.Sessions.Values
            .Where(s => s.UserId == userId)
            .Select(s => s.Id)
            .ToHashSet();

        var recentErrors = _store.Errors.Values
            .Where(e => e.SessionId == userId || userSessionIds.Contains(e.SessionId))
            .OrderByDescending(e => e.CreatedAt)
            .Take(4)
            .Select(e => $"{e.Category}: \"{e.OriginalText}\" -> \"{e.CorrectedText}\"")
            .ToList();

        var unmasteredWords = _store.DictionaryWords.Values
            .Where(w => w.UserId == userId && !w.IsMastered && w.LanguageCode.Equals(query.Language, StringComparison.OrdinalIgnoreCase))
            .Take(6)
            .Select(w => w.Word)
            .ToList();

        var existingQuestions = _store.Exercises.Values
            .Where(e => e.LanguageCode.Equals(query.Language, StringComparison.OrdinalIgnoreCase) &&
                        (!e.SessionId.HasValue ||
                         e.SessionId.Value == Guid.Empty ||
                         e.SessionId.Value == userId ||
                         userSessionIds.Contains(e.SessionId.Value)))
            .OrderByDescending(e => IsAiPracticeExercise(e, userId))
            .ThenByDescending(e => e.CreatedAt)
            .Select(e => e.Question)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(12)
            .ToList();

        string langName = query.Language switch
        {
            "es" => "Spanish",
            "pl" => "Polish",
            "ru" => "Russian",
            _ => "English"
        };

        string categoryInstruction = query.Category == "all"
            ? "Include a mix of categories: Grammar, Vocabulary, Listening."
            : $"All exercises MUST have category \"{query.Category}\".";

        string errorsBlock = recentErrors.Count > 0
            ? string.Join("; ", recentErrors)
            : "none recorded yet (focus on practical everyday communication)";

        string wordsBlock = unmasteredWords.Count > 0
            ? string.Join(", ", unmasteredWords)
            : "none";

        string avoidBlock = existingQuestions.Count > 0
            ? string.Join(" | ", existingQuestions.Select(q => q.Length > 70 ? q[..70] : q))
            : "none";

        string prompt = $@"Generate 4 fresh adaptive language exercises for a learner studying {langName} at CEFR level {targetLevel}.
{categoryInstruction}
Recent learner mistakes to target: {errorsBlock}
Unmastered learner vocabulary to reinforce: {wordsBlock}
Avoid repeating these existing questions: {avoidBlock}

Output ONLY a strict JSON array of 4 objects. Each object must have:
- ""category"": ""Grammar"" | ""Vocabulary"" | ""Listening""
- ""type"": ""MultipleChoice"" | ""FillInTheBlank"" | ""Listening""
- ""question"": string (instructions/prompt in {uiLangName}, sentence/blank in {langName}; for FillInTheBlank include ""___"")
- ""options"": array of 4 strings (for MultipleChoice and Listening; empty [] or 4 options for FillInTheBlank)
- ""correctAnswer"": string (must match one of the options verbatim when options is non-empty)
- ""audioText"": string (spoken {langName} sentence for Listening, otherwise empty """")
- ""explanation"": concise {uiLangName} explanation (1-2 sentences) of the rule or phrase.";

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));

        string? rawJson = await aiProvider.GenerateAdaptiveExercisesJsonAsync(prompt, user, timeoutCts.Token);
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return;
        }

        int startIdx = rawJson.IndexOf('[');
        int endIdx = rawJson.LastIndexOf(']');
        if (startIdx < 0 || endIdx <= startIdx)
        {
            return;
        }

        string jsonSlice = rawJson[startIdx..(endIdx + 1)];
        using var doc = JsonDocument.Parse(jsonSlice);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return;

            var existingKeys = _store.Exercises.Values
                .Where(e => e.LanguageCode.Equals(query.Language, StringComparison.OrdinalIgnoreCase) &&
                            (!e.SessionId.HasValue || e.SessionId.Value == Guid.Empty || e.SessionId.Value == userId))
                .Select(e => MakeDedupeKey(e.Category, e.Question, e.AudioText))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var added = new List<Exercise>();
            int orderCounter = -20;
            var batchCreatedAt = DateTime.UtcNow;

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;

                string rawCat = item.TryGetProperty("category", out var catEl) ? (catEl.GetString() ?? "") : "";
                string cat = rawCat.Trim().ToLowerInvariant() switch
                {
                    "vocabulary" => "Vocabulary",
                    "listening" => "Listening",
                    "grammar" => "Grammar",
                    _ => query.Category == "all" ? "Grammar" : query.Category
                };
                if (query.Category != "all" && !cat.Equals(query.Category, StringComparison.OrdinalIgnoreCase))
                {
                    cat = query.Category;
                }

                string rawType = item.TryGetProperty("type", out var typeEl) ? (typeEl.GetString() ?? "") : "";
                string exType = rawType.Trim().ToLowerInvariant() switch
                {
                    "listening" => "Listening",
                    "fillintheblank" or "fill_in_the_blank" => "FillInTheBlank",
                    _ => cat == "Listening" ? "Listening" : "MultipleChoice"
                };

                string question = (item.TryGetProperty("question", out var qEl) ? qEl.GetString() : null)?.Trim() ?? "";
                string correct = (item.TryGetProperty("correctAnswer", out var cEl) ? cEl.GetString() : null)?.Trim() ?? "";
                string audioText = (item.TryGetProperty("audioText", out var aEl) ? aEl.GetString() : null)?.Trim() ?? "";
                string explanation = (item.TryGetProperty("explanation", out var expEl) ? expEl.GetString() : null)?.Trim() ?? "";

                if (string.IsNullOrWhiteSpace(question) || string.IsNullOrWhiteSpace(correct) || string.IsNullOrWhiteSpace(explanation))
                {
                    continue;
                }

                var options = new List<string>();
                if (item.TryGetProperty("options", out var optEl) && optEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var o in optEl.EnumerateArray())
                    {
                        string s = (o.GetString() ?? "").Trim();
                        if (!string.IsNullOrWhiteSpace(s) && !options.Contains(s, StringComparer.OrdinalIgnoreCase))
                        {
                            options.Add(s);
                        }
                    }
                }

                if (exType is "MultipleChoice" or "Listening")
                {
                    if (options.Count < 2) continue;
                    string? matchedOption = options.FirstOrDefault(o => o.Equals(correct, StringComparison.OrdinalIgnoreCase));
                    if (matchedOption == null) continue;
                    correct = matchedOption;
                }

                if (exType == "Listening" && string.IsNullOrWhiteSpace(audioText))
                {
                    continue;
                }

                if (exType == "FillInTheBlank" && !question.Contains('_') && !question.Contains("[...]"))
                {
                    continue;
                }

                string dedupeKey = MakeDedupeKey(cat, question, audioText);
                if (existingKeys.Contains(dedupeKey))
                {
                    continue;
                }

                existingKeys.Add(dedupeKey);
                added.Add(new Exercise
                {
                    SessionId = userId,
                    Type = exType,
                    Category = cat,
                    Level = targetLevel,
                    LanguageCode = query.Language,
                    UiLanguage = uiLang,
                    Question = question,
                    Options = JsonSerializer.Serialize(options),
                    CorrectAnswer = correct,
                    AudioText = string.IsNullOrWhiteSpace(audioText) ? null : audioText,
                    Explanation = explanation,
                    Order = orderCounter++,
                    IsAiGenerated = true,
                    CreatedAt = batchCreatedAt
                });
            }

            if (added.Count > 0)
            {
                lock (_store.SyncRoot)
                {
                    foreach (var ex in added)
                    {
                        _store.Exercises[ex.Id] = ex;
                    }
                    _store.SaveToDisk();
                }
                generatedAny = true;
            }
        }
        catch
        {
            // Невалидный JSON или сбой ИИ не должен ломать выдачу практики
        }
        finally
        {
            if (!generatedAny)
            {
                _aiGenerationCooldowns.TryRemove(cooldownKey, out _);
            }
        }
    }

    private static bool IsEligibleForUser(
        Exercise ex,
        Guid userId,
        string lang,
        HashSet<Guid> userSessionIds,
        HashSet<Guid> userErrorIds)
    {
        string exLang = string.IsNullOrWhiteSpace(ex.LanguageCode) ? "en" : ex.LanguageCode;
        if (!exLang.Equals(lang, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (ex.DetectedErrorId.HasValue)
        {
            return userErrorIds.Contains(ex.DetectedErrorId.Value);
        }

        if (ex.SessionId.HasValue && ex.SessionId.Value != Guid.Empty)
        {
            return ex.SessionId.Value == userId || userSessionIds.Contains(ex.SessionId.Value);
        }

        return true;
    }

    private static string MapErrorCategoryToExerciseCategory(string? errCategory)
    {
        return IntelligentLanguageEngine.MapRemediationCategory(errCategory);
    }

    private static int GetCefrDistance(string? exLevel, string targetLevel)
    {
        static int Rank(string? lvl) => IntelligentLanguageEngine.NormalizeCefrLevel(lvl) switch
        {
            "A1-A2" => 1,
            "B1-B2" => 2,
            "C1" => 3,
            _ => 2
        };

        return Math.Abs(Rank(exLevel) - Rank(targetLevel));
    }

    private static string MakeDedupeKey(string category, string question, string? audioText)
    {
        return $"{category.Trim()}_{question.Trim()}_{(audioText ?? "").Trim()}";
    }

    private List<ExerciseResponse> BuildOfflineAndHistoryPack(
        Guid userId,
        PracticeQuery query,
        User? user,
        HashSet<Guid> userSessionIds,
        HashSet<Guid> userErrorIds,
        HashSet<string> userErrorCategories,
        Dictionary<Guid, AttemptStat> attemptStats)
    {
        var selected = new List<Exercise>();
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(Exercise ex)
        {
            string key = MakeDedupeKey(ex.Category, ex.Question, ex.AudioText);
            if (seenKeys.Add(key))
            {
                selected.Add(ex);
            }
        }

        // 1. Все сохранённые ИИ-задания пользователя по текущему языку (сначала самые свежие, независимо от статуса решения и уровня)
        var userAiExercises = _store.Exercises.Values
            .Where(e => IsEligibleForUser(e, userId, query.Language, userSessionIds, userErrorIds) &&
                        IsAiPracticeExercise(e, userId))
            .OrderByDescending(e => e.CreatedAt)
            .ThenBy(e => e.Order)
            .ToList();

        foreach (var ex in userAiExercises)
        {
            if (selected.Count >= MaxHistoryLimit) break;
            TryAdd(ex);
        }

        // 2. Остальные задания из личной истории попыток пользователя по текущему языку
        var attemptedExercises = _store.Exercises.Values
            .Where(e => IsEligibleForUser(e, userId, query.Language, userSessionIds, userErrorIds) &&
                        !IsAiPracticeExercise(e, userId) &&
                        attemptStats.ContainsKey(e.Id))
            .OrderByDescending(e => attemptStats[e.Id].LastAttemptedAt)
            .ToList();

        foreach (var ex in attemptedExercises)
        {
            if (selected.Count >= MaxHistoryLimit) break;
            TryAdd(ex);
        }

        // 3. Если сохранённых заданий меньше базового офлайн-пакета — дополняем базовыми упражнениями каталога для офлайн-доступа
        if (selected.Count < DefaultPracticeLimit)
        {
            var unmasteredWords = _store.DictionaryWords.Values
                .Where(w => w.UserId == userId &&
                            !w.IsMastered &&
                            w.LanguageCode.Equals(query.Language, StringComparison.OrdinalIgnoreCase))
                .Select(w => w.Word.Trim())
                .Where(w => w.Length >= 3)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var catalogCandidates = _store.Exercises.Values
                .Where(e => IsEligibleForUser(e, userId, query.Language, userSessionIds, userErrorIds))
                .Where(e => !seenKeys.Contains(MakeDedupeKey(e.Category, e.Question, e.AudioText)))
                .ToList();

            if (query.Level != "all")
            {
                var exactLevel = catalogCandidates
                    .Where(e => string.Equals(
                        IntelligentLanguageEngine.NormalizeCefrLevel(e.Level),
                        query.Level,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (exactLevel.Count > 0)
                {
                    catalogCandidates = exactLevel;
                }
            }

            int slots = DefaultPracticeLimit - selected.Count;
            var rankedFallback = RankUnseenGeneralExercises(
                catalogCandidates,
                query with { Category = "all" },
                user,
                userErrorCategories,
                unmasteredWords,
                slots);

            foreach (var ex in rankedFallback)
            {
                TryAdd(ex);
            }
        }

        return MapToResponses(selected, userId, attemptStats);
    }

    private HashSet<Guid> GetUserErrorIds(Guid userId, string language, HashSet<Guid> userSessionIds)
    {
        _store.Users.TryGetValue(userId, out var user);
        var userPlacementIds = _store.PlacementTests.Values
            .Where(pt => pt.UserId == userId)
            .Select(pt => pt.Id)
            .ToHashSet();

        return _store.Errors.Values
            .Where(e =>
                e.SessionId == userId ||
                (userSessionIds.Contains(e.SessionId) &&
                 _store.Sessions.TryGetValue(e.SessionId, out var sess) &&
                 sess.LanguageCode.Equals(language, StringComparison.OrdinalIgnoreCase)) ||
                (userPlacementIds.Contains(e.SessionId) &&
                 IsPlacementErrorForLanguage(e.SessionId, user, language)))
            .Select(e => e.Id)
            .ToHashSet();
    }

    private Dictionary<Guid, AttemptStat> BuildAttemptStats(Guid userId)
    {
        return _store.Attempts.Values
            .Where(a => a.UserId == userId)
            .GroupBy(a => a.ExerciseId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var ordered = g.OrderByDescending(a => a.AttemptedAt).ToList();
                    var latest = ordered[0];
                    int wrongCount = ordered.Count(a => !a.IsCorrect);
                    int correctCount = ordered.Count(a => a.IsCorrect);
                    return new AttemptStat(
                        IsMastered: latest.IsCorrect,
                        NeedsRemediation: !latest.IsCorrect,
                        WrongCount: wrongCount,
                        CorrectCount: correctCount,
                        TotalAttempts: ordered.Count,
                        LastUserAnswer: latest.UserAnswer,
                        LastAttemptedAt: latest.AttemptedAt);
                });
    }

    private static bool IsAiPracticeExercise(Exercise ex, Guid userId)
    {
        return ex.SessionId == userId && (ex.IsAiGenerated || ex.Order < 0);
    }

    private static DateTime GetHistorySortTimestamp(Exercise ex, Dictionary<Guid, AttemptStat> attemptStats)
    {
        if (attemptStats.TryGetValue(ex.Id, out var stat) && stat.LastAttemptedAt > ex.CreatedAt)
        {
            return stat.LastAttemptedAt;
        }
        return ex.CreatedAt;
    }

    private static List<ExerciseResponse> MapToResponses(
        List<Exercise> exercises,
        Guid userId,
        Dictionary<Guid, AttemptStat> attemptStats,
        string uiLang = "ru")
    {
        int order = 1;
        return exercises.Select(e =>
        {
            List<string> options = new();
            try
            {
                if (!string.IsNullOrWhiteSpace(e.Options))
                {
                    options = JsonSerializer.Deserialize<List<string>>(e.Options) ?? new();
                }
            }
            catch
            {
                options = new();
            }

            attemptStats.TryGetValue(e.Id, out var stat);

            return new ExerciseResponse
            {
                Id = e.Id,
                SessionId = e.SessionId ?? Guid.Empty,
                Type = e.Type,
                Category = e.Category,
                Level = e.Level,
                LanguageCode = string.IsNullOrWhiteSpace(e.LanguageCode) ? "en" : e.LanguageCode,
                Question = string.Equals(UiLanguageHelper.Normalize(e.UiLanguage), uiLang, StringComparison.OrdinalIgnoreCase)
                    ? e.Question
                    : UiLanguageHelper.TranslatePromptPrefix(e.Question, uiLang),
                Options = options,
                Explanation = e.Explanation,
                AudioText = e.AudioText,
                Order = order++,
                IsAiGenerated = IsAiPracticeExercise(e, userId),
                CreatedAt = e.CreatedAt,
                AttemptsCount = stat?.TotalAttempts ?? 0,
                IsMastered = stat?.IsMastered ?? false,
                LastUserAnswer = stat?.LastUserAnswer,
                LastAttemptedAt = stat?.LastAttemptedAt
            };
        }).ToList();
    }

    private sealed record AttemptStat(
        bool IsMastered,
        bool NeedsRemediation,
        int WrongCount,
        int CorrectCount,
        int TotalAttempts,
        string? LastUserAnswer,
        DateTime LastAttemptedAt
    );
}
