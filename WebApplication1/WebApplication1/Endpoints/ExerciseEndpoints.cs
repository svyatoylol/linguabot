using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class ExerciseEndpoints
{
    public static void MapExerciseEndpoints(this WebApplication app)
    {
        // Получение адаптивных упражнений для сессии
        app.MapGet("/api/dialogues/{sessionId:guid}/exercises", async (
            Guid sessionId,
            HttpContext ctx,
            LinguaDataStore store,
            ExerciseGeneratorService generator,
            CancellationToken ct) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.Sessions.TryGetValue(sessionId, out var session) ||
                (session.UserId != Guid.Empty && session.UserId != user.Id))
            {
                return Results.NotFound(new
                {
                    error = "session_not_found",
                    message = "Сессия диалога не найдена."
                });
            }

            var exercises = await generator.GenerateAsync(sessionId, ct);
            return Results.Ok(exercises);
        });

        // Отправка ответа на упражнение с мгновенной проверкой
        app.MapPost("/api/dialogues/{sessionId:guid}/exercises/{exerciseId:guid}/attempts", (
            Guid sessionId,
            Guid exerciseId,
            SubmitExerciseAttemptRequest req,
            HttpContext ctx,
            LinguaDataStore store,
            ExerciseEvaluationService evaluator) =>
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Answer))
            {
                return Results.BadRequest(new
                {
                    error = "invalid_answer",
                    message = "Ответ не может быть пустым."
                });
            }
            if (req.Answer.Trim().Length > 500)
            {
                return Results.BadRequest(new
                {
                    error = "answer_too_long",
                    message = "Ответ слишком длинный (максимум 500 символов)."
                });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var result = evaluator.EvaluateAndRecordAttempt(
                sessionId,
                exerciseId,
                user.Id,
                req.Answer,
                req.UsedHint ?? false);

            return result.Status switch
            {
                AttemptEvaluationStatus.BadRequest => Results.BadRequest(new
                {
                    error = result.ErrorCode ?? "invalid_request",
                    message = result.ErrorMessage ?? "Некорректный запрос."
                }),
                AttemptEvaluationStatus.NotFound => Results.NotFound(new
                {
                    error = result.ErrorCode ?? "not_found",
                    message = result.ErrorMessage ?? "Ресурс не найден."
                }),
                _ => Results.Ok(result.Response)
            };
        });

        // Персонализированная выдача адаптивных упражнений (с живой ИИ-генерацией при наличии ключа)
        app.MapGet("/api/exercises/practice", async (
            string? category,
            string? level,
            string? language,
            bool? refresh,
            HttpContext ctx,
            LinguaDataStore store,
            AdaptivePracticeService adaptivePractice,
            IAiProviderService aiProvider,
            CancellationToken ct) =>
        {
            var validation = adaptivePractice.ValidateQuery(category, level, language);
            if (!validation.IsValid || validation.Query == null)
            {
                return Results.BadRequest(new
                {
                    error = validation.ErrorCode ?? "invalid_query",
                    message = validation.ErrorMessage ?? "Некорректные параметры фильтра."
                });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            string uiLang = UiLanguageHelper.GetUiLang(ctx);
            var result = await adaptivePractice.GetPracticeExercisesAsync(
                user.Id,
                validation.Query,
                aiProvider,
                refresh ?? false,
                ct,
                uiLang);
            return Results.Ok(result);
        });

        // Личная история заданий пользователя (сохранённые ИИ-задания и история попыток)
        app.MapGet("/api/exercises/history", (
            string? category,
            string? level,
            string? language,
            HttpContext ctx,
            LinguaDataStore store,
            AdaptivePracticeService adaptivePractice) =>
        {
            var validation = adaptivePractice.ValidateQuery(
                string.IsNullOrWhiteSpace(category) ? "all" : category,
                string.IsNullOrWhiteSpace(level) ? "all" : level,
                language);
            if (!validation.IsValid || validation.Query == null)
            {
                return Results.BadRequest(new
                {
                    error = validation.ErrorCode ?? "invalid_query",
                    message = validation.ErrorMessage ?? "Некорректные параметры фильтра."
                });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var history = adaptivePractice.GetUserExerciseHistory(user.Id, validation.Query);
            return Results.Ok(new
            {
                language = validation.Query.Language,
                total = history.Count,
                aiCount = history.Count(e => e.IsAiGenerated),
                masteredCount = history.Count(e => e.IsMastered),
                exercises = history
            });
        });
    }
}

public record SubmitExerciseAttemptRequest(string? Answer, bool? UsedHint = null);
