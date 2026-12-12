using System.Text.RegularExpressions;
using LinguaBot.Models;
using LinguaBot.Models.Exercises;

namespace LinguaBot.Services;

public enum AttemptEvaluationStatus
{
    Success,
    BadRequest,
    NotFound
}

public sealed record AttemptEvaluationResult(
    AttemptEvaluationStatus Status,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    ExerciseAttemptResponse? Response = null
);

public class ExerciseEvaluationService
{
    private readonly LinguaDataStore _store;

    private static readonly (Regex Pattern, string Replacement)[] ContractionRules =
    {
        (new Regex(@"\bi'd\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "i would"),
        (new Regex(@"\bi'm\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "i am"),
        (new Regex(@"\bi've\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "i have"),
        (new Regex(@"\bi'll\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "i will"),
        (new Regex(@"\byou're\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "you are"),
        (new Regex(@"\bwe're\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "we are"),
        (new Regex(@"\bthey're\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "they are"),
        (new Regex(@"\bit's\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "it is"),
        (new Regex(@"\bthat's\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "that is"),
        (new Regex(@"\bdon't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "do not"),
        (new Regex(@"\bdoesn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "does not"),
        (new Regex(@"\bdidn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "did not"),
        (new Regex(@"\bcan't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "cannot"),
        (new Regex(@"\bcouldn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "could not"),
        (new Regex(@"\bwouldn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "would not"),
        (new Regex(@"\bwon't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "will not"),
        (new Regex(@"\bisn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "is not"),
        (new Regex(@"\baren't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "are not"),
        (new Regex(@"\bwasn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "was not"),
        (new Regex(@"\bweren't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "were not"),
        (new Regex(@"\bhaven't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "have not"),
        (new Regex(@"\bhasn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "has not"),
        (new Regex(@"\bhadn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "had not"),
        (new Regex(@"\bshouldn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "should not"),
        (new Regex(@"\bmustn't\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "must not"),
        (new Regex(@"\blet's\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "let us")
    };

    private static readonly HashSet<string> NegationTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        // English
        "no", "not", "cannot", "never", "none", "nothing", "nobody", "nowhere", "neither", "nor", "without",
        // Spanish
        "nunca", "jamás", "jamas", "nada", "nadie", "ningún", "ningun", "ninguno", "ninguna", "tampoco", "sin",
        // Polish
        "nie", "nigdy", "nic", "nikt", "żaden", "zaden", "żadna", "zadna", "żadne", "zadne", "bez",
        // Russian
        "не", "нет", "ни", "никогда", "ничего", "никто", "никакой", "никакая", "никакое", "без"
    };

    private static readonly HashSet<string> NumberTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        // English
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
        "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
        "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety", "hundred", "thousand",
        "first", "second", "third", "fourth", "fifth", "once", "twice", "single", "double", "triple",
        // Spanish
        "cero", "uno", "una", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez",
        "once", "doce", "trece", "catorce", "quince", "veinte", "treinta", "cuarenta", "cincuenta", "cien", "ciento", "mil",
        "primero", "primera", "segundo", "segunda", "tercero", "tercera", "doble",
        // Polish
        "jeden", "jedna", "jedno", "dwa", "dwie", "dwóch", "dwoch", "dwoje", "trzy", "trzech", "cztery", "czterech",
        "pięć", "piec", "pięciu", "pieciu", "sześć", "szesc", "sześciu", "szesciu", "siedem", "osiem", "dziewięć", "dziewięc", "dziesięć", "dziesiec",
        "pierwszy", "pierwsza", "drugi", "druga", "trzeci", "trzecia",
        // Russian
        "ноль", "нуль", "один", "одна", "одно", "одного", "два", "две", "двое", "двоих", "три", "трое", "троих",
        "четыре", "четверо", "четверых", "пять", "пятеро", "пятерых", "шесть", "шестеро", "шестерых",
        "семь", "восемь", "девять", "десять", "первый", "первая", "второй", "вторая", "третий", "третья"
    };

    private static readonly HashSet<string> OptionalArticleTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "the", "el", "la", "los", "las", "un", "una"
    };

    public ExerciseEvaluationService(LinguaDataStore store)
    {
        _store = store;
    }

    public AttemptEvaluationResult EvaluateAndRecordAttempt(
        Guid sessionId,
        Guid exerciseId,
        Guid userId,
        string? answer,
        bool usedHint = false)
    {
        if (string.IsNullOrWhiteSpace(answer))
        {
            return new AttemptEvaluationResult(
                AttemptEvaluationStatus.BadRequest,
                "invalid_answer",
                "Ответ не может быть пустым.");
        }

        if (answer.Trim().Length > 500)
        {
            return new AttemptEvaluationResult(
                AttemptEvaluationStatus.BadRequest,
                "answer_too_long",
                "Ответ слишком длинный (максимум 500 символов).");
        }

        if (!_store.Exercises.TryGetValue(exerciseId, out var exercise))
        {
            return new AttemptEvaluationResult(
                AttemptEvaluationStatus.NotFound,
                "exercise_not_found",
                "Упражнение не найдено.");
        }

        DialogueSession? session = null;
        if (sessionId != Guid.Empty)
        {
            if (!_store.Sessions.TryGetValue(sessionId, out session) || session.UserId != userId)
            {
                return new AttemptEvaluationResult(
                    AttemptEvaluationStatus.NotFound,
                    "session_not_found",
                    "Сессия диалога не найдена.");
            }

            if (exercise.SessionId.HasValue &&
                exercise.SessionId.Value != Guid.Empty &&
                exercise.SessionId.Value != sessionId)
            {
                return new AttemptEvaluationResult(
                    AttemptEvaluationStatus.NotFound,
                    "exercise_not_in_session",
                    "Упражнение не найдено в данной сессии.");
            }
        }
        else if (exercise.SessionId.HasValue &&
                 exercise.SessionId.Value != Guid.Empty)
        {
            if (_store.Sessions.TryGetValue(exercise.SessionId.Value, out var ownerSession))
            {
                if (ownerSession.UserId != userId)
                {
                    return new AttemptEvaluationResult(
                        AttemptEvaluationStatus.NotFound,
                        "exercise_not_found",
                        "Упражнение не найдено.");
                }
            }
            else if (exercise.SessionId.Value != userId)
            {
                return new AttemptEvaluationResult(
                    AttemptEvaluationStatus.NotFound,
                    "exercise_not_found",
                    "Упражнение не найдено.");
            }
        }

        bool isCorrect = EvaluateAnswer(exercise, answer);

        ExerciseAttempt attempt;
        int count;

        lock (_store.SyncRoot)
        {
            bool alreadyMastered = _store.Attempts.Values.Any(a =>
                a.UserId == userId &&
                a.ExerciseId == exercise.Id &&
                a.IsCorrect);

            attempt = new ExerciseAttempt
            {
                ExerciseId = exercise.Id,
                UserId = userId,
                UserAnswer = answer.Trim(),
                IsCorrect = isCorrect,
                UsedHint = usedHint,
                AttemptedAt = DateTime.UtcNow
            };

            _store.Attempts[attempt.Id] = attempt;
            exercise.Attempts.Add(attempt);

            string skill = (exercise.Category ?? "grammar").ToLowerInvariant() switch
            {
                "vocabulary" => "vocab",
                "listening" => "phonetics",
                _ => "grammar"
            };

            string exerciseLang = ResolveExerciseLanguage(exercise, session, userId);

            int scoreDelta = isCorrect
                ? (alreadyMastered ? 0 : (usedHint ? 2 : 3))
                : 0;

            _store.RecordUserActivity(
                userId,
                exerciseLang,
                skill,
                scoreDelta,
                isTaskCompleted: isCorrect && !alreadyMastered);

            if (isCorrect && !alreadyMastered)
            {
                if (exercise.Type.Equals("FillInTheBlank", StringComparison.OrdinalIgnoreCase) ||
                    exercise.Type.Equals("Translation", StringComparison.OrdinalIgnoreCase))
                {
                    _store.RecordUserActivity(userId, exerciseLang, "writing", 3, isTaskCompleted: false);
                }
                string planStep = skill == "vocab" ? "words" : "grammar";
                _store.CompleteDailyPlanStep(userId, planStep, exerciseLang);
            }

            count = _store.Attempts.Values.Count(a =>
                a.ExerciseId == exercise.Id &&
                (a.UserId == userId || a.UserId == null));

            _store.SaveToDisk();
        }

        var response = new ExerciseAttemptResponse
        {
            Id = attempt.Id,
            IsCorrect = isCorrect,
            AttemptsCount = count,
            CanRetry = !isCorrect,
            Feedback = isCorrect
                ? $"Отлично! {exercise.Explanation}"
                : $"Ответ не совсем точный. Подсказка: {exercise.Explanation}",
            AttemptedAt = attempt.AttemptedAt
        };

        return new AttemptEvaluationResult(AttemptEvaluationStatus.Success, Response: response);
    }

    public bool EvaluateAnswer(Exercise exercise, string userAnswer)
    {
        if (exercise == null || string.IsNullOrWhiteSpace(userAnswer) || string.IsNullOrWhiteSpace(exercise.CorrectAnswer))
        {
            return false;
        }

        string type = (exercise.Type ?? "MultipleChoice").Trim();

        if (type.Equals("MultipleChoice", StringComparison.OrdinalIgnoreCase) ||
            type.Equals("Listening", StringComparison.OrdinalIgnoreCase))
        {
            string normUser = NormalizeBasic(userAnswer, stripOuterPunctuation: true);
            string normCorrect = NormalizeBasic(exercise.CorrectAnswer, stripOuterPunctuation: true);
            return string.Equals(normUser, normCorrect, StringComparison.OrdinalIgnoreCase);
        }

        if (type.Equals("FillInTheBlank", StringComparison.OrdinalIgnoreCase))
        {
            string normUser = NormalizeBasic(userAnswer, stripOuterPunctuation: true);
            string normCorrect = NormalizeBasic(exercise.CorrectAnswer, stripOuterPunctuation: true);
            return string.Equals(normUser, normCorrect, StringComparison.OrdinalIgnoreCase);
        }

        if (type.Equals("Translation", StringComparison.OrdinalIgnoreCase))
        {
            string normUser = NormalizeTranslation(userAnswer);
            string normCorrect = NormalizeTranslation(exercise.CorrectAnswer);

            if (string.IsNullOrEmpty(normUser) || string.IsNullOrEmpty(normCorrect))
            {
                return false;
            }

            if (string.Equals(normUser, normCorrect, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Controlled similarity for minor typos on long translations only (no 4-char substring exploit,
            // no semantic/negation/number inversions)
            if (normUser.Length < normCorrect.Length * 0.75)
            {
                return false;
            }

            int maxLen = Math.Max(normUser.Length, normCorrect.Length);
            int distance = ComputeLevenshteinDistance(normUser, normCorrect);
            double similarity = 1.0 - (double)distance / maxLen;
            if (similarity < 0.85)
            {
                return false;
            }

            return ValidateTranslationTokens(normUser, normCorrect);
        }

        // Default strict fallback
        return string.Equals(
            NormalizeBasic(userAnswer, stripOuterPunctuation: true),
            NormalizeBasic(exercise.CorrectAnswer, stripOuterPunctuation: true),
            StringComparison.OrdinalIgnoreCase);
    }

    public string ResolveExerciseLanguage(Exercise exercise, DialogueSession? session, Guid userId)
    {
        if (!string.IsNullOrWhiteSpace(exercise.LanguageCode))
        {
            return exercise.LanguageCode.ToLowerInvariant().Trim();
        }

        if (session != null && !string.IsNullOrWhiteSpace(session.LanguageCode))
        {
            return session.LanguageCode.ToLowerInvariant().Trim();
        }

        if (exercise.SessionId.HasValue &&
            exercise.SessionId.Value != Guid.Empty &&
            _store.Sessions.TryGetValue(exercise.SessionId.Value, out var exSession) &&
            !string.IsNullOrWhiteSpace(exSession.LanguageCode))
        {
            return exSession.LanguageCode.ToLowerInvariant().Trim();
        }

        if (_store.Users.TryGetValue(userId, out var user) &&
            !string.IsNullOrWhiteSpace(user.Settings?.LearningLanguage))
        {
            return user.Settings.LearningLanguage.ToLowerInvariant().Trim();
        }

        return "en";
    }

    private static string NormalizeBasic(string value, bool stripOuterPunctuation)
    {
        var collapsed = NormalizeQuotesAndSpaces(value).ToLowerInvariant();
        if (stripOuterPunctuation)
        {
            collapsed = collapsed.Trim('.', ',', '!', '?', ':', ';', '"', '\'', '«', '»', '¿', '¡', ' ');
        }
        return collapsed;
    }

    private static string NormalizeTranslation(string value)
    {
        var text = NormalizeQuotesAndSpaces(value).ToLowerInvariant();
        foreach (var (pattern, replacement) in ContractionRules)
        {
            text = pattern.Replace(text, replacement);
        }

        text = Regex.Replace(text, @"[.,!?;:""'«»¿¡—–\-()]+", " ");
        return string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim();
    }

    private static string NormalizeQuotesAndSpaces(string value)
    {
        var replaced = (value ?? string.Empty)
            .Replace('’', '\'')
            .Replace('‘', '\'')
            .Replace('`', '\'')
            .Replace('“', '"')
            .Replace('”', '"');
        return string.Join(" ", replaced.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim();
    }

    private static int ComputeLevenshteinDistance(string s, string t)
    {
        int n = s.Length;
        int m = t.Length;
        if (n == 0) return m;
        if (m == 0) return n;

        var prev = new int[m + 1];
        var curr = new int[m + 1];

        for (int j = 0; j <= m; j++) prev[j] = j;

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= m; j++)
            {
                int cost = s[i - 1] == t[j - 1] ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(curr[j - 1] + 1, prev[j] + 1),
                    prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }

    private static bool ValidateTranslationTokens(string normUser, string normCorrect)
    {
        var userTokens = normUser.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var correctTokens = normCorrect.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (userTokens.Length == 0 || correctTokens.Length == 0)
        {
            return false;
        }

        // 1. Negation tokens must match exactly (prevents adding/removing "not", "never", "nie", "не", etc.)
        var userNegs = userTokens.Where(NegationTokens.Contains)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase);
        var correctNegs = correctTokens.Where(NegationTokens.Contains)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase);
        if (!userNegs.SequenceEqual(correctNegs, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        // 2. Numeric / quantity tokens must match exactly (prevents "two" -> "six", "ten", "6", etc.)
        var userNums = userTokens.Where(IsNumberOrQuantity)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase);
        var correctNums = correctTokens.Where(IsNumberOrQuantity)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase);
        if (!userNums.SequenceEqual(correctNums, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        // 3. Token-by-token alignment: require exact match on short words and only minor typos on longer words
        int lengthDiff = Math.Abs(userTokens.Length - correctTokens.Length);
        if (correctTokens.Length <= 4 && lengthDiff > 0)
        {
            return false;
        }
        if (lengthDiff > 1)
        {
            return false;
        }

        int i = 0;
        int j = 0;
        int typoCount = 0;
        bool skippedArticle = false;

        while (i < userTokens.Length && j < correctTokens.Length)
        {
            string u = userTokens[i];
            string c = correctTokens[j];

            if (string.Equals(u, c, StringComparison.OrdinalIgnoreCase))
            {
                i++;
                j++;
                continue;
            }

            if (IsTokenTypoMatch(u, c))
            {
                typoCount++;
                if (typoCount > 2) return false;
                i++;
                j++;
                continue;
            }

            if (!skippedArticle &&
                userTokens.Length < correctTokens.Length &&
                OptionalArticleTokens.Contains(c) &&
                j + 1 < correctTokens.Length &&
                (string.Equals(u, correctTokens[j + 1], StringComparison.OrdinalIgnoreCase) || IsTokenTypoMatch(u, correctTokens[j + 1])))
            {
                skippedArticle = true;
                j++;
                continue;
            }

            if (!skippedArticle &&
                userTokens.Length > correctTokens.Length &&
                OptionalArticleTokens.Contains(u) &&
                i + 1 < userTokens.Length &&
                (string.Equals(userTokens[i + 1], c, StringComparison.OrdinalIgnoreCase) || IsTokenTypoMatch(userTokens[i + 1], c)))
            {
                skippedArticle = true;
                i++;
                continue;
            }

            return false;
        }

        return i == userTokens.Length && j == correctTokens.Length;
    }

    private static bool IsNumberOrQuantity(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        if (NumberTokens.Contains(token)) return true;
        foreach (char ch in token)
        {
            if (char.IsDigit(ch)) return true;
        }
        return false;
    }

    private static bool IsTokenTypoMatch(string userToken, string correctToken)
    {
        if (NegationTokens.Contains(userToken) || NegationTokens.Contains(correctToken) ||
            IsNumberOrQuantity(userToken) || IsNumberOrQuantity(correctToken))
        {
            return false;
        }

        int maxLen = Math.Max(userToken.Length, correctToken.Length);
        if (maxLen < 5)
        {
            return false;
        }

        return ComputeDamerauLevenshteinDistance(userToken.ToLowerInvariant(), correctToken.ToLowerInvariant()) <= 1;
    }

    private static int ComputeDamerauLevenshteinDistance(string s, string t)
    {
        int n = s.Length;
        int m = t.Length;
        if (n == 0) return m;
        if (m == 0) return n;

        var dp = new int[n + 1, m + 1];
        for (int i = 0; i <= n; i++) dp[i, 0] = i;
        for (int j = 0; j <= m; j++) dp[0, j] = j;

        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= m; j++)
            {
                int cost = s[i - 1] == t[j - 1] ? 0 : 1;
                int val = Math.Min(
                    Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1),
                    dp[i - 1, j - 1] + cost);

                if (i > 1 && j > 1 && s[i - 1] == t[j - 2] && s[i - 2] == t[j - 1])
                {
                    val = Math.Min(val, dp[i - 2, j - 2] + 1);
                }

                dp[i, j] = val;
            }
        }

        return dp[n, m];
    }
}
