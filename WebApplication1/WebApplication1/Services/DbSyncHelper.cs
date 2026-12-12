using System.Net.Sockets;
using LinguaBot.Data;
using LinguaBot.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LinguaBot.Services;

public static class DbSyncHelper
{
    public static DateTime NormalizeUtc(DateTime dt) =>
        dt.Kind switch
        {
            DateTimeKind.Utc => dt,
            DateTimeKind.Local => dt.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
        };

    public static DateTime? NormalizeUtc(DateTime? dt) =>
        dt.HasValue ? NormalizeUtc(dt.Value) : null;

    public static bool IsTransientDbConnectionFailure(Exception ex)
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            if (current is PostgresException pgEx)
            {
                // 08xxx = Connection Exception, 57Pxx = Operator Intervention / shutdown
                if (!string.IsNullOrEmpty(pgEx.SqlState) &&
                    (pgEx.SqlState.StartsWith("08", StringComparison.Ordinal) ||
                     pgEx.SqlState.StartsWith("57P", StringComparison.Ordinal)))
                {
                    return true;
                }
                return false;
            }

            if (current is NpgsqlException ||
                current is SocketException ||
                current is TimeoutException ||
                current is EndOfStreamException)
            {
                return true;
            }
        }

        return false;
    }

    public static async Task<bool> EnsureSessionGraphAsync(
        ApplicationDbContext db,
        LinguaDataStore? store,
        Guid sessionId,
        CancellationToken ct = default)
    {
        if (sessionId == Guid.Empty) return false;

        if (await db.DialogueSessions.AsNoTracking().AnyAsync(s => s.Id == sessionId, ct))
        {
            return true;
        }

        if (store == null || !store.Sessions.TryGetValue(sessionId, out var memSession) || memSession.UserId == Guid.Empty)
        {
            return false;
        }

        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == memSession.UserId, ct))
        {
            store.Users.TryGetValue(memSession.UserId, out var memUser);
            var dbUser = new User
            {
                Id = memSession.UserId,
                Name = memUser?.Name ?? "Ученик LinguaBot",
                Email = memUser?.Email,
                PasswordHash = memUser?.PasswordHash,
                Phone = memUser?.Phone,
                Role = memUser?.Role ?? "travel",
                RemindersEnabled = memUser?.RemindersEnabled ?? false,
                RemindersTime = memUser?.RemindersTime ?? "19:00",
                TimeZone = memUser?.TimeZone ?? "UTC+3",
                StreakDays = memUser?.StreakDays ?? 1,
                DaysLearning = memUser?.DaysLearning ?? 1,
                LastActiveDate = NormalizeUtc(memUser?.LastActiveDate),
                CreatedAt = NormalizeUtc(memUser?.CreatedAt ?? DateTime.UtcNow),
                Settings = new UserSettings
                {
                    UserId = memSession.UserId,
                    NativeLanguage = memUser?.Settings?.NativeLanguage ?? "ru",
                    LearningLanguage = memUser?.Settings?.LearningLanguage ?? memSession.LanguageCode ?? "en",
                    Level = memUser?.Settings?.Level ?? memSession.Level ?? "A1-A2",
                    GeminiApiKey = memUser?.Settings?.GeminiApiKey
                }
            };

            try
            {
                db.Users.Add(dbUser);
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == memSession.UserId, ct))
                {
                    throw;
                }
            }
        }

        if (!await db.DialogueSessions.AsNoTracking().AnyAsync(s => s.Id == sessionId, ct))
        {
            var dbSession = new DialogueSession
            {
                Id = memSession.Id,
                UserId = memSession.UserId,
                Scenario = memSession.Scenario ?? "introduction",
                ScenarioTitle = memSession.ScenarioTitle ?? "Знакомство",
                Status = memSession.Status ?? "Active",
                Mode = memSession.Mode ?? "Standard",
                LanguageCode = memSession.LanguageCode ?? "en",
                Level = memSession.Level ?? "A1-A2",
                UsedHintsCount = memSession.UsedHintsCount,
                IndependentTurnsCount = memSession.IndependentTurnsCount,
                StartedAt = NormalizeUtc(memSession.StartedAt),
                FinishedAt = NormalizeUtc(memSession.FinishedAt)
            };

            try
            {
                db.DialogueSessions.Add(dbSession);
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                if (!await db.DialogueSessions.AsNoTracking().AnyAsync(s => s.Id == sessionId, ct))
                {
                    throw;
                }
            }
        }

        return true;
    }

    public static async Task<HashSet<Guid>> EnsureDetectedErrorsAsync(
        ApplicationDbContext db,
        LinguaDataStore? store,
        Guid sessionId,
        IEnumerable<Guid>? additionalErrorIds = null,
        CancellationToken ct = default)
    {
        var resultIds = new HashSet<Guid>();
        if (store == null) return resultIds;

        var candidates = store.Errors.Values
            .Where(e => e.SessionId == sessionId)
            .ToDictionary(e => e.Id);

        if (additionalErrorIds != null)
        {
            foreach (var eid in additionalErrorIds)
            {
                if (!candidates.ContainsKey(eid) &&
                    store.Errors.TryGetValue(eid, out var extraErr) &&
                    extraErr.SessionId == sessionId)
                {
                    candidates[eid] = extraErr;
                }
            }
        }

        if (candidates.Count == 0)
        {
            return resultIds;
        }

        var candidateIds = candidates.Keys.ToList();
        var existingDbIds = await db.DetectedErrors
            .AsNoTracking()
            .Where(e => candidateIds.Contains(e.Id))
            .Select(e => e.Id)
            .ToListAsync(ct);

        foreach (var id in existingDbIds)
        {
            resultIds.Add(id);
        }

        var missing = candidates.Values.Where(e => !resultIds.Contains(e.Id)).ToList();
        if (missing.Count == 0)
        {
            return resultIds;
        }

        foreach (var err in missing)
        {
            db.DetectedErrors.Add(new DetectedError
            {
                Id = err.Id,
                SessionId = err.SessionId,
                OriginalText = err.OriginalText ?? "",
                CorrectedText = err.CorrectedText ?? "",
                Explanation = err.Explanation ?? "",
                Category = err.Category ?? "Grammar",
                Severity = err.Severity,
                CreatedAt = NormalizeUtc(err.CreatedAt)
            });
            resultIds.Add(err.Id);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            resultIds.Clear();
            var reloaded = await db.DetectedErrors
                .AsNoTracking()
                .Where(e => candidateIds.Contains(e.Id))
                .Select(e => e.Id)
                .ToListAsync(ct);
            foreach (var id in reloaded)
            {
                resultIds.Add(id);
            }
        }

        return resultIds;
    }
}
