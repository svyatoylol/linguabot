using LinguaBot.Data;
using LinguaBot.Models;
using LinguaBot.Models.Analysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LinguaBot.Services;

public class DialogueAnalysisService
{
    private readonly ApplicationDbContext _db;
    private readonly IntelligentLanguageEngine _engine;
    private readonly LinguaDataStore _store;
    private readonly ILogger<DialogueAnalysisService>? _logger;

    public DialogueAnalysisService(
        ApplicationDbContext db,
        IntelligentLanguageEngine engine,
        LinguaDataStore store,
        ILogger<DialogueAnalysisService>? logger = null)
    {
        _db = db;
        _engine = engine;
        _store = store;
        _logger = logger;
    }

    public async Task<DialogueAnalysis> AnalyzeAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        // 1. Проверяем хранилище
        if (_store.Analyses.TryGetValue(sessionId, out var cached))
        {
            return cached;
        }

        // 2. Ищем сессию в store или db
        var session = _store.Sessions.Values.FirstOrDefault(s => s.Id == sessionId);
        var messages = _store.Messages.Values
            .Where(m => m.SessionId == sessionId)
            .OrderBy(m => m.CreatedAt)
            .Select(m => (m.Role, m.Content))
            .ToList();

        string scenarioId = session?.Scenario ?? "introduction";
        string lang = session?.LanguageCode ?? "en";
        string level = session?.Level ?? "A1-A2";

        // Анализируем диалог движком
        var result = _engine.AnalyzeDialogue(scenarioId, lang, level, messages);

        var analysis = new DialogueAnalysis
        {
            SessionId = sessionId,
            OverallFeedback = result.OverallFeedback,
            Strengths = result.Strengths,
            RecommendedLevel = result.RecommendedLevel,
            ErrorCount = result.Errors.Count,
            CreatedAt = DateTime.UtcNow
        };

        lock (_store.SyncRoot)
        {
            // Сохраняем выявленные ошибки (с дедупликацией по сессии и тексту ошибки)
            foreach (var err in result.Errors)
            {
                if (!_store.Errors.Values.Any(e => e.SessionId == sessionId &&
                    string.Equals(e.OriginalText, err.OriginalText, StringComparison.OrdinalIgnoreCase)))
                {
                    var de = new DetectedError
                    {
                        SessionId = sessionId,
                        OriginalText = err.OriginalText,
                        CorrectedText = err.CorrectedText,
                        Explanation = err.Explanation,
                        Category = err.Category,
                        Severity = err.Severity,
                        CreatedAt = DateTime.UtcNow
                    };
                    _store.Errors[de.Id] = de;
                }
            }

            // Учитываем как локально найденные ошибки, так и ошибки из 💡 подсказок ИИ
            analysis.ErrorCount = _store.Errors.Values.Count(e => e.SessionId == sessionId);
            _store.Analyses[analysis.SessionId] = analysis;

            // Проверяем и начисляем достижения
            if (session != null)
            {
                _store.CheckAndAwardAchievements(session.UserId);
            }

            _store.SaveToDisk();
        }

        // Попытка асинхронной записи в БД, если PostgreSQL доступен
        if (_store.IsDatabaseAvailable)
        {
            try
            {
                var dbReady = await DbSyncHelper.EnsureSessionGraphAsync(_db, _store, sessionId, cancellationToken);
                if (dbReady)
                {
                    await DbSyncHelper.EnsureDetectedErrorsAsync(_db, _store, sessionId, null, cancellationToken);

                    var exists = await _db.DialogueAnalyses
                        .AsNoTracking()
                        .AnyAsync(a => a.SessionId == sessionId, cancellationToken);
                    if (!exists)
                    {
                        _db.DialogueAnalyses.Add(new DialogueAnalysis
                        {
                            Id = analysis.Id,
                            SessionId = analysis.SessionId,
                            OverallFeedback = analysis.OverallFeedback,
                            Strengths = analysis.Strengths,
                            RecommendedLevel = analysis.RecommendedLevel,
                            ErrorCount = analysis.ErrorCount,
                            CreatedAt = DbSyncHelper.NormalizeUtc(analysis.CreatedAt)
                        });
                        await _db.SaveChangesAsync(cancellationToken);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "DialogueAnalysisService: DB sync failed for session {SessionId}", sessionId);
                _db.ChangeTracker.Clear();
                if (DbSyncHelper.IsTransientDbConnectionFailure(ex))
                {
                    _store.IsDatabaseAvailable = false;
                }
            }
        }

        return analysis;
    }
}
