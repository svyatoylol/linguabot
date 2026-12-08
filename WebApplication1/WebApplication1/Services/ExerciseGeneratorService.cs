using LinguaBot.Data;
using LinguaBot.Models;
using LinguaBot.Models.Analysis;
using LinguaBot.Models.Exercises;
using Microsoft.EntityFrameworkCore;

namespace LinguaBot.Services;

public class ExerciseGeneratorService
{
    private readonly ApplicationDbContext _db;
    private readonly IntelligentLanguageEngine _engine;
    private readonly LinguaDataStore _store;

    public ExerciseGeneratorService(
        ApplicationDbContext db,
        IntelligentLanguageEngine engine,
        LinguaDataStore store)
    {
        _db = db;
        _engine = engine;
        _store = store;
    }

    public async Task<List<ExerciseResponse>> GenerateAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        List<Exercise> generated;

        lock (_store.SyncRoot)
        {
            // 1. Проверяем, есть ли уже упражнения для этой сессии
            var existing = _store.Exercises.Values
                .Where(e => e.SessionId == sessionId)
                .OrderBy(e => e.Order)
                .ToList();

            if (existing.Count > 0)
            {
                return MapToResponses(existing);
            }

            var session = _store.Sessions.Values.FirstOrDefault(s => s.Id == sessionId);
            var sessionErrors = _store.Errors.Values
                .Where(e => e.SessionId == sessionId)
                .Select(e => new DetectedErrorResult
                {
                    ErrorId = e.Id,
                    OriginalText = e.OriginalText,
                    CorrectedText = e.CorrectedText,
                    Explanation = e.Explanation,
                    Category = e.Category,
                    Severity = e.Severity
                })
                .ToList();

            string lang = session?.LanguageCode ?? "en";
            string level = session?.Level ?? "A1-A2";

            generated = _engine.GenerateAdaptiveExercises(sessionId, lang, level, sessionErrors);

            foreach (var ex in generated)
            {
                _store.Exercises[ex.Id] = ex;
            }

            _store.SaveToDisk();
        }

        // Попытка сохранения в БД при доступности PostgreSQL
        if (_store.IsDatabaseAvailable)
        {
            try
            {
                var dbSession = await _db.DialogueSessions.FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
                if (dbSession != null)
                {
                    foreach (var ex in generated)
                    {
                        _db.Exercises.Add(ex);
                    }
                    await _db.SaveChangesAsync(cancellationToken);
                }
            }
            catch
            {
                _store.IsDatabaseAvailable = false;
            }
        }

        return MapToResponses(generated);
    }

    public List<ExerciseResponse> GetPracticeExercises(string? category, string? level, string? language = "en")
    {
        var adaptive = new AdaptivePracticeService(_store, _engine);
        var validation = adaptive.ValidateQuery(category, level, language);
        if (!validation.IsValid || validation.Query == null)
        {
            return new List<ExerciseResponse>();
        }

        var guest = _store.GetOrCreateUser(null);
        return adaptive.GetPracticeExercises(guest.Id, validation.Query);
    }

    private static List<ExerciseResponse> MapToResponses(List<Exercise> exercises)
    {
        return exercises.Select(e =>
        {
            List<string> options = new();
            try
            {
                options = System.Text.Json.JsonSerializer.Deserialize<List<string>>(e.Options) ?? new();
            }
            catch { }

            return new ExerciseResponse
            {
                Id = e.Id,
                SessionId = e.SessionId ?? Guid.Empty,
                Type = e.Type,
                Category = e.Category,
                Level = e.Level,
                LanguageCode = e.LanguageCode ?? "en",
                Question = e.Question,
                Options = options,
                Explanation = e.Explanation,
                AudioText = e.AudioText,
                Order = e.Order
            };
        }).ToList();
    }
}
