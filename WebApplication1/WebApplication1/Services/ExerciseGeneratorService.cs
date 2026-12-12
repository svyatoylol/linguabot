using LinguaBot.Data;
using LinguaBot.Models;
using LinguaBot.Models.Analysis;
using LinguaBot.Models.Exercises;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LinguaBot.Services;

public class ExerciseGeneratorService
{
    private readonly ApplicationDbContext _db;
    private readonly IntelligentLanguageEngine _engine;
    private readonly LinguaDataStore _store;
    private readonly ILogger<ExerciseGeneratorService>? _logger;

    public ExerciseGeneratorService(
        ApplicationDbContext db,
        IntelligentLanguageEngine engine,
        LinguaDataStore store,
        ILogger<ExerciseGeneratorService>? logger = null)
    {
        _db = db;
        _engine = engine;
        _store = store;
        _logger = logger;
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
        if (_store.IsDatabaseAvailable && generated.Count > 0)
        {
            try
            {
                var dbReady = await DbSyncHelper.EnsureSessionGraphAsync(_db, _store, sessionId, cancellationToken);
                if (dbReady)
                {
                    var requiredErrorIds = generated
                        .Where(e => e.DetectedErrorId.HasValue)
                        .Select(e => e.DetectedErrorId!.Value)
                        .Distinct()
                        .ToList();

                    var validErrorIds = await DbSyncHelper.EnsureDetectedErrorsAsync(
                        _db, _store, sessionId, requiredErrorIds, cancellationToken);

                    var genIds = generated.Select(e => e.Id).ToList();
                    var existingDbIds = (await _db.Exercises
                        .AsNoTracking()
                        .Where(e => genIds.Contains(e.Id))
                        .Select(e => e.Id)
                        .ToListAsync(cancellationToken))
                        .ToHashSet();

                    bool addedAny = false;
                    foreach (var ex in generated)
                    {
                        if (existingDbIds.Contains(ex.Id)) continue;

                        _db.Exercises.Add(new Exercise
                        {
                            Id = ex.Id,
                            SessionId = ex.SessionId,
                            DetectedErrorId = (ex.DetectedErrorId.HasValue && validErrorIds.Contains(ex.DetectedErrorId.Value))
                                ? ex.DetectedErrorId
                                : null,
                            Category = ex.Category ?? "Grammar",
                            Level = ex.Level ?? "A1-A2",
                            LanguageCode = ex.LanguageCode ?? "en",
                            Type = ex.Type ?? "MultipleChoice",
                            Question = ex.Question ?? "",
                            Options = ex.Options ?? "[]",
                            CorrectAnswer = ex.CorrectAnswer ?? "",
                            Explanation = ex.Explanation ?? "",
                            AudioText = ex.AudioText,
                            Order = ex.Order,
                            CreatedAt = DbSyncHelper.NormalizeUtc(ex.CreatedAt)
                        });
                        addedAny = true;
                    }

                    if (addedAny)
                    {
                        await _db.SaveChangesAsync(cancellationToken);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "ExerciseGeneratorService: DB sync failed for session {SessionId}", sessionId);
                _db.ChangeTracker.Clear();
                if (DbSyncHelper.IsTransientDbConnectionFailure(ex))
                {
                    _store.IsDatabaseAvailable = false;
                }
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
