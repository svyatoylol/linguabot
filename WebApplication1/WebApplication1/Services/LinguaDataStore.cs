using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LinguaBot.Models;
using Microsoft.AspNetCore.Identity;

namespace LinguaBot.Services;

/// <summary>
/// Потокобезопасное отказоустойчивое хранилище данных LinguaBot.
/// Поддерживает автоматическое сохранение в JSON (App_Data/linguabot_store.json),
/// гарантируя мгновенный отклик (<5мс) и работу даже без запущенного сервиса PostgreSQL.
/// </summary>
public class LinguaDataStore
{
    private readonly string _storagePath;
    private readonly object _lock = new();

    public object SyncRoot => _lock;

    public ConcurrentDictionary<Guid, User> Users { get; } = new();
    public ConcurrentDictionary<Guid, DialogueSession> Sessions { get; } = new();
    public ConcurrentDictionary<Guid, DialogueMessage> Messages { get; } = new();
    public ConcurrentDictionary<Guid, DialogueAnalysis> Analyses { get; } = new();
    public ConcurrentDictionary<Guid, DetectedError> Errors { get; } = new();
    public ConcurrentDictionary<Guid, Exercise> Exercises { get; } = new();
    public ConcurrentDictionary<Guid, ExerciseAttempt> Attempts { get; } = new();
    public ConcurrentDictionary<Guid, DictionaryWord> DictionaryWords { get; } = new();
    public ConcurrentDictionary<Guid, DailyPlanItem> DailyPlanItems { get; } = new();
    public ConcurrentDictionary<Guid, UserAchievement> Achievements { get; } = new();
    public ConcurrentDictionary<Guid, PersonalRecommendation> Recommendations { get; } = new();
    public ConcurrentDictionary<Guid, PlacementTestSession> PlacementTests { get; } = new();
    public ConcurrentDictionary<Guid, PushSubscriptionEntity> PushSubscriptions { get; } = new();
    public ConcurrentDictionary<Guid, UserNotification> Notifications { get; } = new();
    public string? VapidPublicKey { get; set; }
    public string? VapidPrivateKey { get; set; }
    public AiSettings CurrentAiSettings { get; set; } = new();
    public bool IsDatabaseAvailable { get; set; } = false;

    public LinguaDataStore(IWebHostEnvironment env) : this(env, null)
    {
    }

    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public LinguaDataStore(IWebHostEnvironment env, IConfiguration? config)
    {
        var configuredPath = config?["Storage:Path"];
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            _storagePath = Path.GetFullPath(configuredPath);
            var dir = Path.GetDirectoryName(_storagePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        }
        else
        {
            var dir = Path.Combine(env.ContentRootPath, "App_Data");
            Directory.CreateDirectory(dir);
            _storagePath = Path.Combine(dir, "linguabot_store.json");
        }
        LoadFromDisk();
    }

    private static readonly PasswordHasher<User> PasswordHasher = new();

    public static string HashPassword(User user, string password)
    {
        return PasswordHasher.HashPassword(user, password);
    }

    public static string HashPassword(string password)
    {
        return PasswordHasher.HashPassword(new User(), password);
    }

    public static bool VerifyPassword(User user, string password, string? hash, out bool needsRehash)
    {
        needsRehash = false;
        if (string.IsNullOrEmpty(hash)) return false;

        try
        {
            var result = PasswordHasher.VerifyHashedPassword(user, hash, password);
            if (result == PasswordVerificationResult.Success)
            {
                return true;
            }
            if (result == PasswordVerificationResult.SuccessRehashNeeded)
            {
                needsRehash = true;
                return true;
            }
        }
        catch (FormatException)
        {
            // Legacy non-Identity hash format (e.g. static-salt SHA-256)
        }

        // Constant-time fallback verification for legacy static-salt SHA-256 hashes (32 bytes = 44 base64 chars)
        byte[] storedBytes;
        try
        {
            storedBytes = Convert.FromBase64String(hash);
        }
        catch (FormatException)
        {
            return false;
        }

        if (storedBytes.Length != 32) return false;

        var legacyBytes = SHA256.HashData(Encoding.UTF8.GetBytes(password + "_linguabot_salt_2026"));
        if (CryptographicOperations.FixedTimeEquals(legacyBytes, storedBytes))
        {
            needsRehash = true;
            return true;
        }

        return false;
    }

    public static bool VerifyPassword(string password, string? hash)
    {
        return VerifyPassword(new User(), password, hash, out _);
    }

    public User GetOrCreateUser(Guid? guestId)
    {
        lock (_lock)
        {
            if (guestId.HasValue && Users.TryGetValue(guestId.Value, out var existing))
            {
                return existing;
            }

            var user = new User
            {
                Id = guestId ?? Guid.NewGuid(),
                Name = "Ученик LinguaBot",
                Role = "travel",
                CreatedAt = DateTime.UtcNow,
                Settings = new UserSettings
                {
                    NativeLanguage = "ru",
                    LearningLanguage = "en",
                    Level = "A1-A2"
                }
            };
            user.Settings.UserId = user.Id;

            // Языковые профили по умолчанию: EN, ES, PL, RU
            user.LanguageProfiles.Add(new UserLanguageProfile
            {
                UserId = user.Id,
                LanguageCode = "en",
                SelectedLevel = "A1-A2",
                IsSelected = true,
                GrammarScore = 65,
                SpeakingScore = 60,
                PhoneticsScore = 55,
                VocabScore = 70,
                WritingScore = 65
            });
            user.LanguageProfiles.Add(new UserLanguageProfile
            {
                UserId = user.Id,
                LanguageCode = "es",
                SelectedLevel = "A1-A2",
                IsSelected = false,
                GrammarScore = 38,
                SpeakingScore = 31,
                PhoneticsScore = 44,
                VocabScore = 57,
                WritingScore = 35
            });
            user.LanguageProfiles.Add(new UserLanguageProfile
            {
                UserId = user.Id,
                LanguageCode = "pl",
                SelectedLevel = "A1-A2",
                IsSelected = false,
                GrammarScore = 48,
                SpeakingScore = 42,
                PhoneticsScore = 40,
                VocabScore = 52,
                WritingScore = 46
            });
            user.LanguageProfiles.Add(new UserLanguageProfile
            {
                UserId = user.Id,
                LanguageCode = "ru",
                SelectedLevel = "C1",
                IsSelected = false,
                GrammarScore = 95,
                SpeakingScore = 95,
                PhoneticsScore = 95,
                VocabScore = 95,
                WritingScore = 95
            });

            // Базовые слова в словарь
            AddDefaultDictionaryWords(user.Id);

            // Базовые рекомендации
            AddDefaultRecommendations(user.Id);

            Users[user.Id] = user;
            SaveToDisk();
            return user;
        }
    }

    public void AddDefaultDictionaryWords(Guid userId, string? targetLang = null)
    {
        EnsureUserDictionaryWords(userId, targetLang);
    }

    public void EnsureUserDictionaryWords(Guid userId, string? targetLang = null)
    {
        lock (_lock)
        {
            var existingForUser = DictionaryWords.Values.Where(w => w.UserId == userId).ToList();
        
        var sampleWords = new[]
        {
            // English - Everyday & Business Vocabulary (including Anna's professional set)
            ("appointment", "деловая встреча / приём", "/əˈpɔɪnt.mənt/", "I have an appointment at 10 AM.", "en"),
            ("delicious", "очень вкусный", "/dɪˈlɪʃ.əs/", "The coffee here is delicious.", "en"),
            ("convenient", "удобный", "/kənˈviː.ni.ənt/", "Is 3 PM convenient for you?", "en"),
            ("deadline", "крайний срок / дедлайн", "/ˈded.laɪn/", "Our project deadline is next Friday.", "en"),
            ("deliverable", "результат работы / сдаваемый материал", "/dɪˈlɪv.ər.ə.bəl/", "We need to align on key deliverables for this sprint.", "en"),
            ("agenda", "повестка дня / план встречи", "/əˈdʒen.də/", "Let's review the meeting agenda.", "en"),
            ("align", "согласовать / синхронизировать", "/əˈlaɪn/", "We should align with the team before deployment.", "en"),
            ("action item", "пункт плана действий / задача", "/ˈæk.ʃən ˌaɪ.təm/", "I'll assign this action item to John.", "en"),
            ("blocker", "блокер / препятствие", "/ˈblɒk.ər/", "Are there any blockers preventing release?", "en"),
            ("milestone", "ключевой этап / веха проекта", "/ˈmaɪl.stəʊn/", "We reached an important milestone.", "en"),
            ("stakeholder", "заинтересованная сторона / стейкхолдер", "/ˈsteɪkˌhəʊl.dər/", "The stakeholders approved the plan.", "en"),
            ("feedback", "обратная связь / отзыв", "/ˈfiːd.bæk/", "Thank you for the constructive feedback.", "en"),
            ("sprint", "спринт / рабочий цикл", "/sprɪnt/", "We are completing our two-week sprint.", "en"),
            // Spanish
            ("desayuno", "завтрак", "/de.saˈʝu.no/", "El desayuno está incluido en el hotel.", "es"),
            ("billete", "билет", "/biˈʎe.te/", "¿Dónde puedo comprar un billete?", "es"),
            ("reunión", "встреча / собрание", "/rewˈnjon/", "Tenemos una reunión importante hoy.", "es"),
            // Polish
            ("dzień dobry", "добрый день / здравствуйте", "/dʑɛɲ ˈdɔbrɨ/", "Dzień dobry, miło Cię poznać!", "pl"),
            ("dziękuję", "спасибо / благодарю", "/dʑɛŋˈkujɛ/", "Dziękuję bardzo za pomoc.", "pl"),
            ("proszę", "пожалуйста / прошу", "/ˈprɔʂɛ/", "Proszę mi pomóc.", "pl"),
            ("przepraszam", "извините / прошу прощения", "/pʂɛˈpraʂam/", "Przepraszam, gdzie jest dworzec?", "pl"),
            ("spotkanie", "встреча", "/spɔtˈkaɲɛ/", "Mamy ważne spotkanie o 10.", "pl"),
            ("pyszny", "очень вкусный", "/ˈpɨʂnɨ/", "Ten sernik jest naprawdę pyszny!", "pl")
        };

        bool needsWords = existingForUser.Count == 0;
        if (!needsWords && !string.IsNullOrWhiteSpace(targetLang))
        {
            // If user has words but none for their selected target language
            bool hasLangWords = existingForUser.Any(w => w.LanguageCode.Equals(targetLang, StringComparison.OrdinalIgnoreCase));
            if (!hasLangWords)
            {
                var langWords = sampleWords.Where(s => s.Item5.Equals(targetLang, StringComparison.OrdinalIgnoreCase));
                foreach (var (word, tr, phon, ex, lang) in langWords)
                {
                    var dw = new DictionaryWord
                    {
                        UserId = userId,
                        Word = word,
                        Translation = tr,
                        Transcription = phon,
                        ContextPhrase = ex,
                        LanguageCode = lang,
                        AddedAt = DateTime.UtcNow.AddDays(-1),
                        NextReviewAt = DateTime.UtcNow,
                        RepetitionIntervalDays = 1,
                        ConsecutiveCorrectAnswers = 0,
                        IsMastered = false
                    };
                    DictionaryWords[dw.Id] = dw;
                }
                SaveToDisk();
                return;
            }
        }

            if (needsWords)
            {
                foreach (var (word, tr, phon, ex, lang) in sampleWords)
                {
                    var dw = new DictionaryWord
                    {
                        UserId = userId,
                        Word = word,
                        Translation = tr,
                        Transcription = phon,
                        ContextPhrase = ex,
                        LanguageCode = lang,
                        AddedAt = DateTime.UtcNow.AddDays(-2),
                        NextReviewAt = DateTime.UtcNow,
                        RepetitionIntervalDays = 1,
                        ConsecutiveCorrectAnswers = 0,
                        IsMastered = false
                    };
                    DictionaryWords[dw.Id] = dw;
                }
                SaveToDisk();
            }
        }
    }

    public void EnsureDailyPlan(Guid userId, string? lang = null, string? level = null, string? goal = null)
    {
        lock (_lock)
        {
            var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        Users.TryGetValue(userId, out var user);
        string l = (lang ?? user?.Settings?.LearningLanguage ?? "en").ToLowerInvariant().Trim();
        string lvl = level ?? user?.Settings?.Level ?? "A1-A2";
        string g = (goal ?? user?.Role ?? "travel").ToLowerInvariant();

        var existing = DailyPlanItems.Values.Where(p => p.UserId == userId && p.DayDate == today && p.LanguageCode.Equals(l, StringComparison.OrdinalIgnoreCase)).ToList();
        if (existing.Count > 0) return;

        string vocabTitle = l switch { "es" => "Новая лексика (Español)", "pl" => "Новая лексика (Polski)", _ => "Новая лексика (English)" };
        string vocabSub = l switch { "es" => "5 полезных фраз для отеля: «¿Tiene una habitación libre?»", "pl" => "5 полезных фраз в кафе: «Poproszę rachunek»", _ => "5 полезных фраз: «Could I get the bill, please?»" };
        string grammarTitle = l switch { "es" => "Грамматика (Español)", "pl" => "Грамматика (Polski)", _ => "Грамматика (English)" };
        string grammarSub = l switch { "es" => "Кратко: Вежливые просьбы с «Quisiera...»", "pl" => "Кратко: Формы вежливости «Czy mogę prosić...»", _ => "Кратко: Would you like vs Do you like" };
        string scenarioTarget = g == "work" ? "interview" : "cafe";
        string scenarioTitle = g == "work" ? "Собеседование" : "В кафе";

        bool hasReportedSpeechGap = Errors.Values.Any(e =>
            (e.SessionId == userId || Sessions.Values.Any(s => s.UserId == userId && s.Id == e.SessionId) || PlacementTests.Values.Any(pt => pt.UserId == userId && pt.Id == e.SessionId)) &&
            (e.Explanation.Contains("Reported", StringComparison.OrdinalIgnoreCase) || e.Explanation.Contains("согласован", StringComparison.OrdinalIgnoreCase)));

        if ((g == "work" && (lvl.Contains("B2") || lvl.Contains("Upper") || lvl == "B1-B2" || lvl.Contains("B1"))) || hasReportedSpeechGap)
        {
            if (g == "work" || lvl.Contains("B2") || lvl.Contains("Upper") || lvl == "B1-B2" || lvl.Contains("B1"))
            {
                vocabTitle = "10 новых слов по профессиональной тематике";
                vocabSub = "Деловая лексика в контексте: deadline, agenda, align, deliverable, action item...";
                scenarioTarget = "business-meeting";
                scenarioTitle = "Деловая встреча";
            }
            grammarTitle = "Грамматический блок «Reported Speech»";
            grammarSub = "Согласование времён и косвенная речь в рабочих обсуждениях (said that he was ready)";
        }

        string aiProviderName = "LinguaBot Engine";

        var items = new[]
        {
            (1, "Интервальное повторение", "3 карточки из личного словаря (SRS)", "repetition", "dictionary"),
            (2, vocabTitle, vocabSub, "words", "practice:vocabulary"),
            (3, grammarTitle, grammarSub, "grammar", "practice:grammar"),
            (4, "Диалоговая практика", $"Живой диалог: {scenarioTitle}", "dialogue", scenarioTarget)
        };

        foreach (var (idx, title, sub, type, target) in items)
        {
            var dpi = new DailyPlanItem
            {
                UserId = userId,
                LanguageCode = l,
                StepIndex = idx,
                Title = title,
                Subtitle = sub,
                Type = type,
                ActionTarget = target,
                DayDate = today,
                IsCompleted = false,
                Source = aiProviderName
            };
                DailyPlanItems[dpi.Id] = dpi;
            }
        }
    }

    public void CompleteDailyPlanStep(Guid userId, string stepType, string? languageCode = null)
    {
        lock (_lock)
        {
            var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            Users.TryGetValue(userId, out var user);
            string l = (languageCode ?? user?.Settings?.LearningLanguage ?? "en").ToLowerInvariant().Trim();

            var item = DailyPlanItems.Values.FirstOrDefault(p =>
                p.UserId == userId &&
                p.DayDate == today &&
                (string.IsNullOrEmpty(p.LanguageCode) || p.LanguageCode.Equals(l, StringComparison.OrdinalIgnoreCase)) &&
                p.Type == stepType &&
                !p.IsCompleted);

            if (item == null)
            {
                item = DailyPlanItems.Values.FirstOrDefault(p =>
                    p.UserId == userId &&
                    p.DayDate == today &&
                    p.Type == stepType &&
                    !p.IsCompleted);
            }

            if (item != null)
            {
                item.IsCompleted = true;
                item.CompletedAt = DateTime.UtcNow;
                SaveToDisk();
            }
        }
    }

    public void RecordUserActivity(
        Guid userId,
        string? languageCode = null,
        string? skillType = null,
        int scoreDelta = 2,
        bool isTaskCompleted = false)
    {
        lock (_lock)
        {
            if (!Users.TryGetValue(userId, out var user)) return;

            var now = DateTime.UtcNow;
            if (user.LastActiveDate == null)
            {
                user.StreakDays = 1;
                user.DaysLearning = 1;
                user.LastActiveDate = now;
            }
            else
            {
                var diff = (now.Date - user.LastActiveDate.Value.Date).TotalDays;
                if (diff == 1)
                {
                    user.StreakDays = Math.Max(1, user.StreakDays + 1);
                    user.DaysLearning++;
                    user.LastActiveDate = now;
                }
                else if (diff > 1)
                {
                    user.StreakDays = 1;
                    user.DaysLearning++;
                    user.LastActiveDate = now;
                }
                else
                {
                    user.LastActiveDate = now;
                    if (user.StreakDays < 1) user.StreakDays = 1;
                    if (user.DaysLearning < 1) user.DaysLearning = 1;
                }
            }

            string lang = (languageCode ?? user.Settings.LearningLanguage ?? "en").ToLowerInvariant().Trim();
            var profile = user.LanguageProfiles.FirstOrDefault(p => p.LanguageCode.Equals(lang, StringComparison.OrdinalIgnoreCase));
            if (profile == null)
            {
                profile = new UserLanguageProfile
                {
                    UserId = user.Id,
                    LanguageCode = lang,
                    SelectedLevel = user.Settings.Level,
                    IsSelected = true
                };
                user.LanguageProfiles.Add(profile);
            }

            if (!string.IsNullOrWhiteSpace(skillType) && scoreDelta != 0)
            {
                switch (skillType.ToLowerInvariant())
                {
                    case "grammar":
                        profile.GrammarScore = Math.Clamp(profile.GrammarScore + scoreDelta, 15, 100);
                        break;
                    case "speaking":
                        profile.SpeakingScore = Math.Clamp(profile.SpeakingScore + scoreDelta, 15, 100);
                        break;
                    case "phonetics":
                        profile.PhoneticsScore = Math.Clamp(profile.PhoneticsScore + scoreDelta, 15, 100);
                        break;
                    case "vocab":
                    case "vocabulary":
                        profile.VocabScore = Math.Clamp(profile.VocabScore + scoreDelta, 15, 100);
                        break;
                    case "writing":
                        profile.WritingScore = Math.Clamp(profile.WritingScore + scoreDelta, 15, 100);
                        break;
                }
            }

            CheckAndAwardAchievements(userId);
            SaveToDisk();
        }
    }

    public void AddDefaultRecommendations(Guid userId)
    {
        EnsureRecommendationsForLanguage(userId, "en");
    }

    public void EnsureRecommendationsForLanguage(Guid userId, string? languageCode)
    {
        string lang = string.IsNullOrWhiteSpace(languageCode) ? "en" : languageCode.Trim().ToLowerInvariant();
        lock (_lock)
        {
            bool hasForLang = Recommendations.Values.Any(r =>
                r.UserId == userId &&
                r.IsActive &&
                (string.IsNullOrWhiteSpace(r.LanguageCode) ? "en" : r.LanguageCode).Equals(lang, StringComparison.OrdinalIgnoreCase));

            if (hasForLang) return;

            var (r1Topic, r1Desc, r1Target, r2Topic, r2Desc, r2Target) = lang switch
            {
                "es" => (
                    "Ser vs Estar и предлоги в речи",
                    "Закрепите различие между постоянными и временными состояниями в испанском языке.",
                    "grammar_ser_estar",
                    "Вежливые просьбы в отеле (Español)",
                    "Потренируйте фразы «Quisiera una habitación...» и «¿Podría ayudarme?» в диалоге.",
                    "hotel"
                ),
                "pl" => (
                    "Вежливые формы и падежи (Polski)",
                    "Отработайте базовые конструкции «Poproszę...» и «Czy mogę...» в повседневной речи.",
                    "grammar_pl_cases",
                    "Заказ в кафе на польском (Polski)",
                    "Закрепите живую беседу с официантом: «Poproszę kawę z mlekiem» и счёт.",
                    "cafe"
                ),
                "ru" => (
                    "Стилистика и сложные конструкции (Русский)",
                    "Потренируйте связки, вводные слова и точный выбор глаголов в диалоге.",
                    "grammar_ru_style",
                    "Деловая встреча и аргументация (Русский)",
                    "Отработайте формулировку позиции и согласование задач в деловой беседе.",
                    "business-meeting"
                ),
                _ => (
                    "Present Perfect vs Past Simple",
                    "В последних диалогах вы путали времена при описании личного опыта. Рекомендуем короткую практику.",
                    "grammar_past_perfect",
                    "Вежливые просьбы в отеле",
                    "Закрепите конструкции «Could I have...» и «Would it be possible...» в диалоге.",
                    "hotel"
                )
            };

            var r1 = new PersonalRecommendation
            {
                UserId = userId,
                LanguageCode = lang,
                Topic = r1Topic,
                Description = r1Desc,
                RecommendedAction = "exercise",
                TargetId = r1Target
            };
            var r2 = new PersonalRecommendation
            {
                UserId = userId,
                LanguageCode = lang,
                Topic = r2Topic,
                Description = r2Desc,
                RecommendedAction = "dialogue",
                TargetId = r2Target
            };
            Recommendations[r1.Id] = r1;
            Recommendations[r2.Id] = r2;
            SaveToDisk();
        }
    }

    public void UpdateRecommendationsFromErrors(Guid userId, string? languageCode = null)
    {
        lock (_lock)
        {
            Users.TryGetValue(userId, out var user);
            string targetLang = !string.IsNullOrWhiteSpace(languageCode)
                ? languageCode.Trim().ToLowerInvariant()
                : (user?.Settings?.LearningLanguage ?? "en").Trim().ToLowerInvariant();

            var langSessionIds = Sessions.Values
                .Where(s => s.UserId == userId && s.LanguageCode.Equals(targetLang, StringComparison.OrdinalIgnoreCase))
                .Select(s => s.Id)
                .ToHashSet();

            var langProfileIds = user?.LanguageProfiles
                .Where(p => p.LanguageCode.Equals(targetLang, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Id)
                .ToHashSet() ?? new HashSet<Guid>();

            var langPlacementIds = PlacementTests.Values
                .Where(pt => pt.UserId == userId && langProfileIds.Contains(pt.LanguageProfileId))
                .Select(pt => pt.Id)
                .ToHashSet();

            var userErrors = Errors.Values
                .Where(e => langSessionIds.Contains(e.SessionId) || langPlacementIds.Contains(e.SessionId))
                .OrderByDescending(e => e.CreatedAt)
                .Take(10)
                .ToList();

            EnsureRecommendationsForLanguage(userId, targetLang);

            var existing = Recommendations.Values
                .Where(r => r.UserId == userId &&
                            (string.IsNullOrWhiteSpace(r.LanguageCode) ? "en" : r.LanguageCode).Equals(targetLang, StringComparison.OrdinalIgnoreCase))
                .ToList();

            bool hasReported = userErrors.Any(e => e.Explanation.Contains("Reported", StringComparison.OrdinalIgnoreCase) || e.Explanation.Contains("согласован", StringComparison.OrdinalIgnoreCase));
            bool hasToBe = userErrors.Any(e => e.Explanation.Contains("Present Simple", StringComparison.OrdinalIgnoreCase) || e.OriginalText.Contains("am work", StringComparison.OrdinalIgnoreCase));

            if (targetLang == "en" && hasReported)
            {
                var r = existing.FirstOrDefault(x => x.TargetId == "grammar_reported_speech") ?? new PersonalRecommendation
                {
                    UserId = userId,
                    LanguageCode = targetLang,
                    TargetId = "grammar_reported_speech"
                };
                r.LanguageCode = targetLang;
                r.Topic = "Reported Speech (согласование времён)";
                r.Description = "В тестировании или диалоге выявлены неточности в косвенной речи. Рекомендуем закрепить правило сдвига времён.";
                r.RecommendedAction = "practice";
                r.IsActive = true;
                Recommendations[r.Id] = r;
            }

            if (targetLang == "en" && hasToBe)
            {
                var r = existing.FirstOrDefault(x => x.TargetId == "grammar_present_simple") ?? new PersonalRecommendation
                {
                    UserId = userId,
                    LanguageCode = targetLang,
                    TargetId = "grammar_present_simple"
                };
                r.LanguageCode = targetLang;
                r.Topic = "Present Simple vs to be";
                r.Description = "Повторите: 'I work' вместо 'I am work'. Вспомогательный глагол to be не используется со смысловыми глаголами.";
                r.RecommendedAction = "practice";
                r.IsActive = true;
                Recommendations[r.Id] = r;
            }

            bool isWork = (user?.Role ?? "travel") == "work" || (user?.Settings?.Level ?? "").Contains("B2");
            var rDia = existing.FirstOrDefault(x => x.RecommendedAction == "dialogue") ?? new PersonalRecommendation
            {
                UserId = userId,
                LanguageCode = targetLang
            };
            rDia.LanguageCode = targetLang;
            if (isWork)
            {
                rDia.Topic = targetLang switch
                {
                    "es" => "Reunión de trabajo y plazos (Español)",
                    "pl" => "Spotkanie biznesowe i terminy (Polski)",
                    "ru" => "Деловая встреча и согласование сроков",
                    _ => "Деловая встреча и согласование сроков"
                };
                rDia.Description = "Отработайте обсуждение статуса проекта, дедлайнов и распределение задач с коллегами.";
                rDia.TargetId = "business-meeting";
            }
            else
            {
                rDia.Topic = targetLang switch
                {
                    "es" => "Диалог в отеле: вежливые просьбы (Español)",
                    "pl" => "Заказ в кафе и вежливые просьбы (Polski)",
                    "ru" => "Диалог в отеле: вежливые просьбы",
                    _ => "Диалог в отеле: вежливые просьбы"
                };
                rDia.Description = targetLang switch
                {
                    "es" => "Закрепите конструкции «Quisiera...» и «¿Podría ayudarme?» в диалоге.",
                    "pl" => "Закрепите конструкции «Poproszę...» и «Czy mogę prosić...» в диалоге.",
                    _ => "Закрепите конструкции «Could I have...» и «Would it be possible...» в диалоге."
                };
                rDia.TargetId = targetLang == "pl" ? "cafe" : "hotel";
            }
            rDia.RecommendedAction = "dialogue";
            rDia.IsActive = true;
            Recommendations[rDia.Id] = rDia;

            SaveToDisk();
        }
    }

    public void CheckAndAwardAchievements(Guid userId)
    {
        lock (_lock)
        {
            var userSessions = Sessions.Values.Where(s => s.UserId == userId).ToList();
            var userAttempts = Attempts.Values.Where(a => a.UserId == userId).ToList();
            var userWords = DictionaryWords.Values.Where(w => w.UserId == userId).ToList();

            void Award(string code, string title, string desc, string icon)
            {
                if (!Achievements.Values.Any(a => a.UserId == userId && a.Code == code))
                {
                    var ach = new UserAchievement
                    {
                        UserId = userId,
                        Code = code,
                        Title = title,
                        Description = desc,
                        Icon = icon,
                        UnlockedAt = DateTime.UtcNow
                    };
                    Achievements[ach.Id] = ach;

                    var dedupeKey = $"achievement:{code}";
                    if (!Notifications.Values.Any(n => n.UserId == userId && n.DedupeKey == dedupeKey))
                    {
                        var notif = new UserNotification
                        {
                            UserId = userId,
                            Type = "progress_achievement",
                            Title = $"{icon} Новое достижение: {title}",
                            Body = desc,
                            Url = "/#progress",
                            DedupeKey = dedupeKey,
                            CreatedAt = DateTime.UtcNow
                        };
                        Notifications[notif.Id] = notif;
                    }
                }
            }

            var currentUser = Users.Values.FirstOrDefault(u => u.Id == userId);

            if (userSessions.Any(s => (s.IndependentTurnsCount + s.UsedHintsCount) >= 1 || Messages.Values.Any(m => m.SessionId == s.Id && m.Role == "user")))
                Award("first_dialogue", "Первый разговор", "Успешно начат первый диалог с ИИ-тренером", "🎙️");

            if (userSessions.Any(s => s.UsedHintsCount == 0 && ((s.Mode == "NoCheatSheet" && s.IndependentTurnsCount >= 1) || s.IndependentTurnsCount >= 3 || Messages.Values.Count(m => m.SessionId == s.Id && m.Role == "user") >= 3)))
                Award("no_cheat_sheet", "Без заготовки", "Успешный самостоятельный диалог без использования подсказок", "⚡");

            if (userAttempts.Count(a => a.IsCorrect) >= 5)
                Award("master_exercises", "Практик", "Выполнено 5 адаптивных упражнений без ошибок", "🎯");

            int userAddedWordsCount = userWords.Count(w => currentUser != null && w.AddedAt >= currentUser.CreatedAt.AddMinutes(-1));
            if (userWords.Count(w => w.IsMastered) >= 3 || userAddedWordsCount >= 5)
                Award("vocab_builder", "Богатый словарный запас", "Добавлено 5+ слов в личный словарь", "📚");

            if (userWords.Count(w => w.ConsecutiveCorrectAnswers >= 1 || w.IsMastered) >= 3)
                Award("srs_champion", "Интервальное повторение", "Регулярное повторение карточек", "🧠");

            if (currentUser != null && currentUser.StreakDays >= 3)
                Award("streak_keeper", "Дисциплина", "Регулярные занятия без пропусков", "🔥");
        }
    }

    public void SaveToDisk()
    {
        lock (_lock)
        {
            string? tempPath = null;
            try
            {
                var dir = Path.GetDirectoryName(_storagePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                var data = new StoreSnapshot
                {
                    Users = Users.Values.ToList(),
                    Sessions = Sessions.Values.ToList(),
                    Messages = Messages.Values.ToList(),
                    Analyses = Analyses.Values.ToList(),
                    Errors = Errors.Values.ToList(),
                    Exercises = Exercises.Values.ToList(),
                    Attempts = Attempts.Values.ToList(),
                    DictionaryWords = DictionaryWords.Values.ToList(),
                    DailyPlanItems = DailyPlanItems.Values.ToList(),
                    Achievements = Achievements.Values.ToList(),
                    Recommendations = Recommendations.Values.ToList(),
                    PlacementTests = PlacementTests.Values.ToList(),
                    PushSubscriptions = PushSubscriptions.Values.ToList(),
                    Notifications = Notifications.Values.ToList(),
                    VapidPublicKey = VapidPublicKey,
                    VapidPrivateKey = VapidPrivateKey,
                    CurrentAiSettings = CurrentAiSettings
                };

                var options = new JsonSerializerOptions { WriteIndented = true };
                var json = JsonSerializer.Serialize(data, options);
                string moveTempPath = $"{_storagePath}.{Guid.NewGuid():N}.tmp";
                tempPath = moveTempPath;
                File.WriteAllText(moveTempPath, json);
                const int maxMoveAttempts = 3;
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        File.Move(moveTempPath, _storagePath, overwrite: true);
                        tempPath = null;
                        break;
                    }
                    catch (Exception moveEx) when ((moveEx is IOException || moveEx is UnauthorizedAccessException) && attempt < maxMoveAttempts)
                    {
                        Thread.Sleep(20 * attempt);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LinguaDataStore] Save warning: {ex.Message}");
            }
            finally
            {
                if (tempPath != null && File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
            }
        }
    }

    private void LoadFromDisk()
    {
        lock (_lock)
        {
            try
            {
                if (!File.Exists(_storagePath)) return;
                var json = File.ReadAllText(_storagePath);
                if (string.IsNullOrWhiteSpace(json)) return;

                var data = JsonSerializer.Deserialize<StoreSnapshot>(json);
                if (data == null) return;

                foreach (var u in data.Users ?? Enumerable.Empty<User>()) Users[u.Id] = u;
                foreach (var s in data.Sessions ?? Enumerable.Empty<DialogueSession>()) Sessions[s.Id] = s;
                foreach (var m in data.Messages ?? Enumerable.Empty<DialogueMessage>()) Messages[m.Id] = m;
                foreach (var a in data.Analyses ?? Enumerable.Empty<DialogueAnalysis>()) Analyses[a.SessionId != Guid.Empty ? a.SessionId : a.Id] = a;
                foreach (var e in data.Errors ?? Enumerable.Empty<DetectedError>()) Errors[e.Id] = e;
                var seenExKeys = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
                var duplicateExMap = new Dictionary<Guid, Guid>();
                bool storeModified = false;

                foreach (var ex in data.Exercises ?? Enumerable.Empty<Exercise>())
                {
                    string oldLang = ex.LanguageCode ?? "en";
                    ex.LanguageCode = NormalizeExerciseLanguage(ex.LanguageCode, ex.Question, ex.AudioText);
                    if (!string.Equals(oldLang, ex.LanguageCode, StringComparison.OrdinalIgnoreCase))
                    {
                        storeModified = true;
                    }

                    if (!ex.IsAiGenerated &&
                        ex.SessionId.HasValue &&
                        ex.SessionId.Value != Guid.Empty &&
                        ex.Order < 0 &&
                        Users.ContainsKey(ex.SessionId.Value))
                    {
                        ex.IsAiGenerated = true;
                        storeModified = true;
                    }

                    string ownerScope = ex.SessionId.HasValue && ex.SessionId.Value != Guid.Empty
                        ? ex.SessionId.Value.ToString("N")
                        : "catalog";
                    string dedupeKey = $"{ownerScope}_{ex.Category}_{ex.LanguageCode}_{ex.Question.Trim()}_{(ex.AudioText ?? "").Trim()}";
                    if (seenExKeys.TryGetValue(dedupeKey, out var canonicalId))
                    {
                        duplicateExMap[ex.Id] = canonicalId;
                    }
                    else
                    {
                        ex.Attempts.Clear();
                        seenExKeys[dedupeKey] = ex.Id;
                        Exercises[ex.Id] = ex;
                    }
                }

                foreach (var at in data.Attempts ?? Enumerable.Empty<ExerciseAttempt>())
                {
                    if (duplicateExMap.TryGetValue(at.ExerciseId, out var canonicalId))
                    {
                        at.ExerciseId = canonicalId;
                    }
                    Attempts[at.Id] = at;
                    if (Exercises.TryGetValue(at.ExerciseId, out var linkedEx) &&
                        !linkedEx.Attempts.Any(a => a.Id == at.Id))
                    {
                        linkedEx.Attempts.Add(at);
                    }
                }

                foreach (var d in data.DictionaryWords ?? Enumerable.Empty<DictionaryWord>()) DictionaryWords[d.Id] = d;
                foreach (var p in data.DailyPlanItems ?? Enumerable.Empty<DailyPlanItem>()) DailyPlanItems[p.Id] = p;
                foreach (var ac in data.Achievements ?? Enumerable.Empty<UserAchievement>()) Achievements[ac.Id] = ac;
                foreach (var r in data.Recommendations ?? Enumerable.Empty<PersonalRecommendation>())
                {
                    if (string.IsNullOrWhiteSpace(r.LanguageCode)) r.LanguageCode = "en";
                    Recommendations[r.Id] = r;
                }
                foreach (var pt in data.PlacementTests ?? Enumerable.Empty<PlacementTestSession>()) PlacementTests[pt.Id] = pt;
                foreach (var sub in data.PushSubscriptions ?? Enumerable.Empty<PushSubscriptionEntity>()) PushSubscriptions[sub.Id] = sub;
                foreach (var notif in data.Notifications ?? Enumerable.Empty<UserNotification>()) Notifications[notif.Id] = notif;
                if (!string.IsNullOrWhiteSpace(data.VapidPublicKey)) VapidPublicKey = data.VapidPublicKey;
                if (!string.IsNullOrWhiteSpace(data.VapidPrivateKey)) VapidPrivateKey = data.VapidPrivateKey;
                if (data.CurrentAiSettings != null)
                {
                    CurrentAiSettings = data.CurrentAiSettings;
                    if (CurrentAiSettings.ProviderKeys != null)
                        CurrentAiSettings.ProviderKeys = new(CurrentAiSettings.ProviderKeys, StringComparer.OrdinalIgnoreCase);
                    if (CurrentAiSettings.ProviderModels != null)
                        CurrentAiSettings.ProviderModels = new(CurrentAiSettings.ProviderModels, StringComparer.OrdinalIgnoreCase);
                    if (CurrentAiSettings.ProviderBaseUrls != null)
                        CurrentAiSettings.ProviderBaseUrls = new(CurrentAiSettings.ProviderBaseUrls, StringComparer.OrdinalIgnoreCase);
                }

                if (duplicateExMap.Count > 0 || storeModified)
                {
                    SaveToDisk();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LinguaDataStore] Load warning: {ex.Message}");
            }
        }
    }

    public static string NormalizeExerciseLanguage(string? currentLang, string question, string? audio)
    {
        string text = ((question ?? "") + " " + (audio ?? "")).ToLowerInvariant();

        // Polish markers
        if (text.Contains("krakow") || text.Contains("kraków") || text.Contains("krakowa") ||
            text.Contains("gdańsk") || text.Contains("bramka") || text.Contains("pociąg") ||
            text.Contains("peron") || text.Contains("sernik") || text.Contains("złote") ||
            text.Contains("śniadanie") || text.Contains("spotkanie") || text.Contains("syrop") ||
            text.Contains("spodnie") || text.Contains("muzeum") || text.Contains("stolik") ||
            text.Contains("analityk") || text.Contains("mieszkanie") || text.Contains("cześć"))
        {
            return "pl";
        }

        // Spanish markers
        if (text.Contains("barcelona") || text.Contains("madrid") || text.Contains("puerta") ||
            text.Contains("andén") || text.Contains("suéter") || text.Contains("descuento") ||
            text.Contains("alquiler") || text.Contains("por favor") || text.Contains("café con leche") ||
            text.Contains("habitación") || text.Contains("desayuno") || text.Contains("pastilla") ||
            text.Contains("saldrá de la vía") || text.Contains("informe final") || text.Contains("gestor de proyectos") ||
            text.Contains("tenemos reservada") || text.Contains("buenas tardes") || text.Contains("siga todo recto"))
        {
            return "es";
        }

        // Russian audio / content markers
        if (!string.IsNullOrWhiteSpace(audio))
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(audio, @"[а-яА-ЯёЁ]{4,}"))
            {
                return "ru";
            }
            return !string.IsNullOrWhiteSpace(currentLang) ? currentLang.ToLowerInvariant() : "en";
        }
        if (text.Contains("петербург") || text.Contains("сапсан") || text.Contains("рублей") ||
            text.Contains("казани") || text.Contains("причастный") ||
            text.Contains("деепричастный") || text.Contains("сослагательное"))
        {
            return "ru";
        }

        return !string.IsNullOrWhiteSpace(currentLang) ? currentLang.ToLowerInvariant() : "en";
    }

    private class StoreSnapshot
    {
        public List<User> Users { get; set; } = new();
        public List<DialogueSession> Sessions { get; set; } = new();
        public List<DialogueMessage> Messages { get; set; } = new();
        public List<DialogueAnalysis> Analyses { get; set; } = new();
        public List<DetectedError> Errors { get; set; } = new();
        public List<Exercise> Exercises { get; set; } = new();
        public List<ExerciseAttempt> Attempts { get; set; } = new();
        public List<DictionaryWord> DictionaryWords { get; set; } = new();
        public List<DailyPlanItem> DailyPlanItems { get; set; } = new();
        public List<UserAchievement> Achievements { get; set; } = new();
        public List<PersonalRecommendation> Recommendations { get; set; } = new();
        public List<PlacementTestSession> PlacementTests { get; set; } = new();
        public List<PushSubscriptionEntity> PushSubscriptions { get; set; } = new();
        public List<UserNotification> Notifications { get; set; } = new();
        public string? VapidPublicKey { get; set; }
        public string? VapidPrivateKey { get; set; }
        public AiSettings? CurrentAiSettings { get; set; }
    }
}
