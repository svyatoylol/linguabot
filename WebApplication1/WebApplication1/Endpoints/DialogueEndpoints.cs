using System.Text.RegularExpressions;
using LinguaBot.Models;
using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class DialogueEndpoints
{
    public static void MapDialogueEndpoints(this WebApplication app)
    {
        // 1. Каталог 10 диалоговых сценариев
        app.MapGet("/api/scenarios", (ScenarioCatalog catalog) =>
        {
            return Results.Ok(catalog.GetAll());
        });

        // 2. Создание диалога по выбранному сценарию (контракт POST /api/dialogues)
        app.MapPost("/api/dialogues", (CreateDialogueSessionRequest req, HttpContext ctx, LinguaDataStore store, ScenarioCatalog catalog) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var scenario = catalog.GetById(req.ScenarioId ?? "introduction") ?? catalog.GetAll().First();

            string lang = !string.IsNullOrWhiteSpace(req.TargetLanguage)
                ? req.TargetLanguage.Trim().ToLowerInvariant()
                : user.Settings.LearningLanguage;

            // Синхронизируем выбранный язык в профиле пользователя
            user.Settings.LearningLanguage = lang;
            var activeProf = user.LanguageProfiles.FirstOrDefault(p => p.LanguageCode == lang);
            if (activeProf == null)
            {
                activeProf = new UserLanguageProfile
                {
                    UserId = user.Id,
                    LanguageCode = lang,
                    SelectedLevel = user.Settings.Level,
                    IsSelected = true
                };
                user.LanguageProfiles.Add(activeProf);
            }
            foreach (var lp in user.LanguageProfiles) lp.IsSelected = false;
            activeProf.IsSelected = true;

            string level = !string.IsNullOrWhiteSpace(req.Level)
                ? req.Level.Trim()
                : user.Settings.Level;

            string mode = !string.IsNullOrWhiteSpace(req.Mode) ? req.Mode.Trim() : "Standard";

            var session = new DialogueSession
            {
                UserId = user.Id,
                Scenario = scenario.Id,
                ScenarioTitle = scenario.Title,
                LanguageCode = lang,
                Level = level,
                Mode = mode,
                Status = "Active",
                StartedAt = DateTime.UtcNow
            };

            // Стартовая реплика бота
            string greeting = mode == "NoCheatSheet"
                ? "Давайте проверим ваши навыки без заготовок! Попробуйте ответить на мой вопрос своими словами, объяснив причину своими формулировками."
                : OnboardingEndpointsExtension.MapOnboardingEndpointsExtensionGetWelcome(scenario.Id, lang);

            var welcomeMessage = new DialogueMessage
            {
                SessionId = session.Id,
                Role = "assistant",
                Content = greeting
            };

            session.Messages.Add(welcomeMessage);
            store.Sessions[session.Id] = session;
            store.Messages[welcomeMessage.Id] = welcomeMessage;

            user.Sessions.Add(session);
            store.SaveToDisk();

            return Results.Ok(new
            {
                dialogueId = session.Id,
                sessionId = session.Id,
                mode = session.Mode,
                languageCode = session.LanguageCode,
                targetLanguage = session.LanguageCode,
                level = session.Level,
                scenario = new
                {
                    scenario.Id,
                    scenario.Title,
                    scenario.Description,
                    scenario.BotRole,
                    scenario.UserGoal,
                    scenario.Category,
                    scenario.Tag,
                    scenario.Icon
                },
                welcomeMessage = welcomeMessage.Content,
                messages = new object[]
                {
                    new
                    {
                        welcomeMessage.Id,
                        welcomeMessage.Role,
                        welcomeMessage.Content,
                        welcomeMessage.CreatedAt
                    }
                }
            });
        });

        // 3. Получение состояния диалога
        app.MapGet("/api/dialogues/{sessionId:guid}", (Guid sessionId, HttpContext ctx, LinguaDataStore store, ScenarioCatalog catalog) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.Sessions.TryGetValue(sessionId, out var session) ||
                (session.UserId != Guid.Empty && session.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Диалог не найден." });
            }

            var scenario = catalog.GetById(session.Scenario);
            var messages = store.Messages.Values
                .Where(m => m.SessionId == sessionId)
                .OrderBy(m => m.CreatedAt)
                .Select(m => new
                {
                    m.Id,
                    m.Role,
                    m.Content,
                    m.UsedHint,
                    m.IsVoice,
                    m.ReplyToMessageId,
                    m.CreatedAt
                })
                .ToList();

            return Results.Ok(new
            {
                session.Id,
                scenarioId = session.Scenario,
                session.ScenarioTitle,
                session.Status,
                session.Mode,
                session.LanguageCode,
                session.Level,
                session.UsedHintsCount,
                session.IndependentTurnsCount,
                scenario = scenario != null ? new
                {
                    scenario.Id,
                    scenario.Title,
                    scenario.Description,
                    scenario.BotRole,
                    scenario.UserGoal
                } : null,
                messages
            });
        });

        // 4. Отправка сообщения и ответ бота (время отклика ≤ 3 сек)
        app.MapPost("/api/dialogues/{sessionId:guid}/messages", async (
            Guid sessionId,
            SendMessageRequest req,
            HttpContext ctx,
            LinguaDataStore store,
            ScenarioCatalog catalog,
            GeminiService gemini,
            IntelligentLanguageEngine engine,
            CancellationToken ct) =>
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Content))
            {
                return Results.BadRequest(new { error = "Сообщение не может быть пустым." });
            }

            if (req.Content.Trim().Length > 2000)
            {
                return Results.BadRequest(new { error = "Сообщение не должно превышать 2000 символов." });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.Sessions.TryGetValue(sessionId, out var session) ||
                (session.UserId != Guid.Empty && session.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Диалог не найден." });
            }

            if (session.Status != "Active")
            {
                return Results.BadRequest(new { error = "Этот диалог уже завершён." });
            }

            bool usedHint = req.UsedHint ?? false;
            if (usedHint)
            {
                session.UsedHintsCount++;
            }
            else
            {
                session.IndependentTurnsCount++;
            }

            // Сохраняем сообщение пользователя
            var userMsg = new DialogueMessage
            {
                SessionId = session.Id,
                Role = "user",
                Content = req.Content.Trim(),
                UsedHint = usedHint,
                IsVoice = req.IsVoice ?? false,
                ReplyToMessageId = req.ReplyToMessageId
            };

            store.Messages[userMsg.Id] = userMsg;
            session.Messages.Add(userMsg);

            var currentUser = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            store.RecordUserActivity(currentUser.Id, session.LanguageCode, userMsg.IsVoice ? "phonetics" : "speaking", userMsg.IsVoice ? 3 : 2);
            if (!userMsg.IsVoice)
            {
                store.RecordUserActivity(currentUser.Id, session.LanguageCode, "writing", 2);
            }
            if (!usedHint)
            {
                store.RecordUserActivity(currentUser.Id, session.LanguageCode, "grammar", 2);
            }

            // Формируем историю для генерации ответа (20 последних реплик)
            var history = store.Messages.Values
                .Where(m => m.SessionId == sessionId)
                .OrderBy(m => m.CreatedAt)
                .TakeLast(20)
                .ToList();

            var scenario = catalog.GetById(session.Scenario);

            // Генерация реплики бота (Gemini или встроенный интеллектуальный движок)
            string botReply;
            try
            {
                var prompt = new System.Text.StringBuilder();
                prompt.AppendLine("You are LinguaBot, a language learning tutor.");
                prompt.AppendLine($"Dialogue scenario: {session.Scenario}");
                prompt.AppendLine($"Learning language: {session.LanguageCode}");
                prompt.AppendLine($"User level: {session.Level}");
                string uiLang = UiLanguageHelper.GetUiLang(ctx);
                string uiLangName = UiLanguageHelper.GetLanguageEnglishName(uiLang);
                prompt.AppendLine($"Tip language: {uiLangName} (any 💡 tip/feedback line MUST be written in {uiLangName}).");
                if (session.Mode == "NoCheatSheet") prompt.AppendLine("Mode: NoCheatSheet (test user's spontaneous formulation)");
                if (scenario != null)
                {
                    prompt.AppendLine($"Bot role: {scenario.BotRole}");
                    prompt.AppendLine($"User goal: {scenario.UserGoal}");
                }
                foreach (var h in history)
                {
                    prompt.AppendLine($"{(h.Role == "user" ? "User" : "Assistant")}: {h.Content}");
                }

                botReply = await gemini.GenerateResponseAsync(prompt.ToString(), currentUser, ct);
            }
            catch
            {
                botReply = engine.GenerateDialogueReply(session.Scenario, session.LanguageCode, session.Level, userMsg.Content, history.Count, session.Mode == "NoCheatSheet");
            }

            botReply = NormalizeHintFormatting(botReply);

            // Проверка на ошибки и деликатная обратная связь без перебивания
            var detectedErr = engine.QuickDetectError(userMsg.Content, session.LanguageCode);
            if (detectedErr == null && botReply.Contains("💡", StringComparison.Ordinal))
            {
                int bulbPos = botReply.IndexOf("💡", StringComparison.Ordinal);
                string aiTipText = botReply[(bulbPos + "💡".Length)..].Trim();
                if (!string.IsNullOrWhiteSpace(aiTipText))
                {
                    detectedErr = new LinguaBot.Models.Analysis.DetectedErrorResult
                    {
                        OriginalText = userMsg.Content,
                        CorrectedText = "",
                        Explanation = aiTipText,
                        Category = "Grammar",
                        Severity = 2
                    };
                }
            }

            if (detectedErr != null)
            {
                if (!store.Errors.Values.Any(e => e.SessionId == session.Id && string.Equals(e.OriginalText, detectedErr.OriginalText, StringComparison.OrdinalIgnoreCase)))
                {
                    var de = new DetectedError
                    {
                        SessionId = session.Id,
                        OriginalText = detectedErr.OriginalText,
                        CorrectedText = detectedErr.CorrectedText,
                        Explanation = detectedErr.Explanation,
                        Category = detectedErr.Category,
                        Severity = detectedErr.Severity,
                        CreatedAt = DateTime.UtcNow
                    };
                    store.Errors[de.Id] = de;
                }

                if (!botReply.Contains("💡") &&
                    !botReply.Contains("Подсказка", StringComparison.OrdinalIgnoreCase) &&
                    !botReply.Contains("Tip", StringComparison.OrdinalIgnoreCase))
                {
                    botReply += $"\n\n{UiLanguageHelper.GetDialogueTipPrefix(detectedErr.OriginalText, detectedErr.CorrectedText, UiLanguageHelper.GetUiLang(ctx))} {detectedErr.Explanation}";
                }
            }

            var assistantMsg = new DialogueMessage
            {
                SessionId = session.Id,
                Role = "assistant",
                Content = botReply
            };

            store.Messages[assistantMsg.Id] = assistantMsg;
            session.Messages.Add(assistantMsg);
            store.Analyses.TryRemove(session.Id, out _);
            store.SaveToDisk();

            return Results.Ok(new
            {
                userMessage = new
                {
                    userMsg.Id,
                    userMsg.Role,
                    userMsg.Content,
                    userMsg.UsedHint,
                    userMsg.IsVoice,
                    userMsg.CreatedAt
                },
                assistantMessage = new
                {
                    assistantMsg.Id,
                    assistantMsg.Role,
                    assistantMsg.Content,
                    assistantMsg.CreatedAt
                },
                feedback = detectedErr != null ? new
                {
                    hasError = true,
                    originalText = detectedErr.OriginalText,
                    correctedText = detectedErr.CorrectedText,
                    explanation = detectedErr.Explanation,
                    category = detectedErr.Category
                } : new
                {
                    hasError = false,
                    originalText = "",
                    correctedText = "",
                    explanation = UiLanguageHelper.GetGreatReplyText(UiLanguageHelper.GetUiLang(ctx)),
                    category = ""
                }
            });
        });

        // 5. Контекстная подсказка (опорные слова и фраза)
        app.MapGet("/api/dialogues/{sessionId:guid}/hints", (Guid sessionId, HttpContext ctx, LinguaDataStore store, IntelligentLanguageEngine engine) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.Sessions.TryGetValue(sessionId, out var session) ||
                (session.UserId != Guid.Empty && session.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Диалог не найден." });
            }

            var hints = engine.GetContextHints(session.Scenario, session.LanguageCode, session.Level);
            return Results.Ok(new
            {
                keywords = hints.Keywords,
                examplePhrase = hints.ExamplePhrase
            });
        });

        // 6. Завершение диалога и запуск анализа
        app.MapPost("/api/dialogues/{sessionId:guid}/finish", async (Guid sessionId, HttpContext ctx, LinguaDataStore store, DialogueAnalysisService analysisService, CancellationToken ct) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.Sessions.TryGetValue(sessionId, out var session) ||
                (session.UserId != Guid.Empty && session.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Диалог не найден." });
            }

            bool wasAlreadyCompleted = string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase);
            session.Status = "Completed";
            session.FinishedAt ??= DateTime.UtcNow;

            if (!wasAlreadyCompleted)
            {
                store.Analyses.TryRemove(sessionId, out _);
            }
            var analysis = await analysisService.AnalyzeAsync(sessionId, ct);

            if (!wasAlreadyCompleted)
            {
                store.RecordUserActivity(user.Id, session.LanguageCode, "speaking", 4, isTaskCompleted: true);
                store.CompleteDailyPlanStep(user.Id, "dialogue", session.LanguageCode);
            }
            store.UpdateRecommendationsFromErrors(user.Id, session.LanguageCode);
            store.SaveToDisk();

            return Results.Ok(new
            {
                message = "Диалог успешно завершён.",
                analysisId = analysis.Id,
                status = session.Status
            });
        });

        // 7. Получение анализа диалога и разбора ошибок
        app.MapGet("/api/dialogues/{sessionId:guid}/analysis", async (Guid sessionId, HttpContext ctx, LinguaDataStore store, DialogueAnalysisService analysisService, CancellationToken ct) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.Sessions.TryGetValue(sessionId, out var session) ||
                (session.UserId != Guid.Empty && session.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Диалог не найден." });
            }

            var analysis = await analysisService.AnalyzeAsync(sessionId, ct);
            var errors = store.Errors.Values
                .Where(e => e.SessionId == sessionId)
                .OrderByDescending(e => e.Severity)
                .Select(e => new
                {
                    e.Id,
                    e.OriginalText,
                    e.CorrectedText,
                    e.Explanation,
                    e.Category,
                    e.Severity
                })
                .ToList();

            return Results.Ok(new
            {
                analysis.Id,
                analysis.SessionId,
                analysis.OverallFeedback,
                analysis.Strengths,
                analysis.RecommendedLevel,
                sessionMode = session.Mode,
                usedHintsCount = session.UsedHintsCount,
                independentTurnsCount = session.IndependentTurnsCount,
                errors
            });
        });

        // 8. Режим «Без заготовки»: окно «Новая попытка»
        app.MapPost("/api/dialogues/{sessionId:guid}/retry", (Guid sessionId, HttpContext ctx, LinguaDataStore store, ScenarioCatalog catalog) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!store.Sessions.TryGetValue(sessionId, out var prevSession) ||
                (prevSession.UserId != Guid.Empty && prevSession.UserId != user.Id))
            {
                return Results.NotFound(new { error = "Исходный диалог не найден." });
            }

            // Создаем новую сессию в режиме "NoCheatSheet"
            var newSession = new DialogueSession
            {
                UserId = user.Id,
                Scenario = prevSession.Scenario,
                ScenarioTitle = prevSession.ScenarioTitle,
                LanguageCode = prevSession.LanguageCode,
                Level = prevSession.Level,
                Mode = "NoCheatSheet",
                Status = "Active",
                StartedAt = DateTime.UtcNow
            };

            var welcome = new DialogueMessage
            {
                SessionId = newSession.Id,
                Role = "assistant",
                Content = "Режим «Без заготовки»: попробуйте ответить на вопрос своими словами, объяснив причину или подробности без использования шаблонов и подсказок!"
            };

            newSession.Messages.Add(welcome);
            lock (store.SyncRoot)
            {
                user.Sessions.Add(newSession);
                store.Sessions[newSession.Id] = newSession;
                store.Messages[welcome.Id] = welcome;
                store.SaveToDisk();
            }

            return Results.Ok(new
            {
                sessionId = newSession.Id,
                mode = newSession.Mode,
                welcomeMessage = welcome.Content
            });
        });

        // 9. История диалогов пользователя
        app.MapGet("/api/dialogues/history", (HttpContext ctx, LinguaDataStore store, ScenarioCatalog catalog) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var history = store.Sessions.Values
                .Where(s => s.UserId == user.Id &&
                    (s.Status == "Completed" ||
                     s.FinishedAt != null ||
                     (s.IndependentTurnsCount + s.UsedHintsCount) > 0 ||
                     store.Messages.Values.Any(m => m.SessionId == s.Id && m.Role == "user")))
                .OrderByDescending(s => s.StartedAt)
                .Select(s =>
                {
                    var sc = catalog.GetById(s.Scenario);
                    int msgCount = store.Messages.Values.Count(m => m.SessionId == s.Id);
                    int errCount = store.Errors.Values.Count(e => e.SessionId == s.Id);
                    int totalTurns = s.IndependentTurnsCount + s.UsedHintsCount;
                    int indepPct = totalTurns > 0 ? (int)Math.Round((double)s.IndependentTurnsCount / totalTurns * 100) : 100;

                    return new
                    {
                        sessionId = s.Id,
                        scenarioId = s.Scenario,
                        scenarioTitle = sc?.Title ?? s.ScenarioTitle,
                        icon = sc?.Icon ?? "💬",
                        status = s.Status,
                        mode = s.Mode,
                        languageCode = s.LanguageCode,
                        level = s.Level,
                        startedAt = s.StartedAt,
                        finishedAt = s.FinishedAt,
                        messagesCount = msgCount,
                        usedHintsCount = s.UsedHintsCount,
                        independentTurnsCount = s.IndependentTurnsCount,
                        independencePercent = indepPct,
                        errorsCount = errCount
                    };
                })
                .ToList();

            return Results.Ok(new { history });
        });

        // 7. Перевод всего сообщения чата на родной язык пользователя
        app.MapPost("/api/dialogues/translate", async (
            TranslateMessageRequest req,
            HttpContext ctx,
            LinguaDataStore store,
            IAiProviderService ai,
            GeminiService gemini,
            CancellationToken ct) =>
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Text))
            {
                return Results.BadRequest(new { error = "Текст для перевода не может быть пустым." });
            }

            string cleanText = req.Text.Trim();
            if (cleanText.Length > 1500)
            {
                return Results.BadRequest(new { error = "Сообщение слишком длинное (максимум 1500 символов)." });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            string fromLang = !string.IsNullOrWhiteSpace(req.FromLang)
                ? req.FromLang.Trim().ToLowerInvariant()
                : (user.Settings.LearningLanguage ?? "en");
            string toLang = !string.IsNullOrWhiteSpace(req.ToLang)
                ? req.ToLang.Trim().ToLowerInvariant()
                : UiLanguageHelper.GetUiLang(ctx);

            string toLangName = toLang switch
            {
                "ru" => "Russian",
                "en" => "English",
                "es" => "Spanish",
                "fr" => "French",
                "de" => "German",
                "pl" => "Polish",
                "it" => "Italian",
                "pt" => "Portuguese",
                "zh" => "Chinese",
                "ja" => "Japanese",
                _ => toLang
            };

            async Task<string> TranslatePartAsync(string part)
            {
                if (string.IsNullOrWhiteSpace(part)) return string.Empty;
                string? res = null;
                if (ai.HasLiveAiConfigured(user))
                {
                    try
                    {
                        string systemPrompt = $"You are a professional translator. Translate the user's text naturally and accurately into {toLangName}. Return ONLY the {toLangName} translation without quotes, markdown, or extra commentary.";
                        string userPrompt = $"Translate into {toLangName}: {part}";
                        res = await ai.GenerateReplyAsync(systemPrompt, userPrompt, user, ct);
                    }
                    catch
                    {
                        res = null;
                    }
                }
                if (string.IsNullOrWhiteSpace(res))
                {
                    var fallback = await gemini.TranslateAndExplainWordAsync(part, fromLang, toLang, null, user, ct);
                    res = fallback.translation;
                }
                return (res ?? string.Empty).Trim();
            }

            string translated;
            int bulbIdx = cleanText.IndexOf("💡", StringComparison.Ordinal);
            if (bulbIdx >= 0)
            {
                string mainPart = cleanText[..bulbIdx].Trim();
                string tipPart = cleanText[(bulbIdx + "💡".Length)..].Trim();
                var mainTask = TranslatePartAsync(mainPart);
                var tipTask = TranslatePartAsync(tipPart);
                await Task.WhenAll(mainTask, tipTask);
                string trMain = mainTask.Result;
                string trTip = tipTask.Result;
                translated = !string.IsNullOrWhiteSpace(trMain) && !string.IsNullOrWhiteSpace(trTip)
                    ? $"{trMain}\n\n💡 {trTip}"
                    : !string.IsNullOrWhiteSpace(trTip)
                        ? $"💡 {trTip}"
                        : trMain;
            }
            else
            {
                translated = await TranslatePartAsync(cleanText);
            }

            return Results.Ok(new
            {
                text = cleanText,
                translation = translated.Trim(),
                fromLang,
                toLang
            });
        });
    }

    public static string NormalizeHintFormatting(string reply)
    {
        if (string.IsNullOrWhiteSpace(reply)) return reply;

        // Если уже есть 💡 — только убираем лишние markdown-звёздочки вокруг подсказки
        int bulbIdx = reply.IndexOf("💡", StringComparison.Ordinal);
        if (bulbIdx >= 0)
        {
            var mainPart = reply[..bulbIdx].TrimEnd();
            var tipPart = reply[bulbIdx..].Replace("**", "").Replace("*", "").Trim();
            return string.IsNullOrEmpty(mainPart) ? tipPart : $"{mainPart}\n\n{tipPart}";
        }

        // Преобразуем *(Tip: ...)*, (Tip: ...), **Tip:** ..., *(Подсказка: ...)*, **Подсказка:** ... в "\n\n💡 Небольшая подсказка: ..."
        var match = Regex.Match(
            reply,
            @"(?:\r?\n)*\s*\*{0,2}\(?\s*(?:Tip|Gentle\s+tip|Подсказка|Небольшая\s+подсказка)\s*:\s*\*{0,2}\s*(.+?)\s*\)?\*{0,2}\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        if (match.Success)
        {
            var mainPart = reply[..match.Index].TrimEnd();
            var tipBody = match.Groups[1].Value.Trim().TrimEnd(')').Trim('*', ' ');
            if (!string.IsNullOrWhiteSpace(tipBody))
            {
                var normalizedTip = $"💡 Небольшая подсказка: {tipBody}";
                return string.IsNullOrEmpty(mainPart) ? normalizedTip : $"{mainPart}\n\n{normalizedTip}";
            }
        }

        return reply;
    }
}

public static class OnboardingEndpointsExtension
{
    public static string MapOnboardingEndpointsExtensionGetWelcome(string scenarioId, string lang)
    {
        if (lang == "es")
        {
            return scenarioId switch
            {
                "cafe" => "¡Hola! Bienvenido a nuestra cafetería. ¿Qué le gustaría tomar hoy?",
                "shop" or "shopping" => "¡Hola! ¿Busca alguna prenda en particular o desea echar un vistazo a la nueva colección?",
                "directions" => "¡Hola! Parece que está buscando un lugar. ¿Le puedo ayudar a encontrar la dirección?",
                "transport" => "¡Siguiente en la ventanilla, por favor! ¿A qué destino desea viajar hoy?",
                "hotel" => "¡Buenas tardes! Bienvenido a nuestro hotel. ¿Tiene una reserva con nosotros?",
                "trip" or "trip_planning" => "¡Hola! Me alegra mucho preparar este viaje contigo. ¿Qué destino deberíamos visitar primero?",
                "interview" or "job_interview" => "Buenos días, gracias por venir a la entrevista. Para comenzar, ¿podría presentarse brevemente?",
                "business-meeting" or "business_meeting" => "Buenos días a todos. Comenzamos la reunión de seguimiento del proyecto. ¿Revisamos los puntos clave?",
                "film" => "¡Hola! Acabo de ver esa película de la que todos hablan. ¿Has visto alguna película interesante últimamente?",
                _ => "¡Hola! Bienvenido a nuestro club de idiomas. ¿Cómo te llamas y de dónde eres?"
            };
        }
        if (lang == "pl")
        {
            return scenarioId switch
            {
                "cafe" => "Dzień dobry! Witamy w naszej kawiarni. Na co masz dzisiaj ochotę?",
                "shop" or "shopping" => "Dzień dobry! Czy szukasz czegoś konkretnego, czy po prostu przeglądasz?",
                "directions" => "Przepraszam! Czy potrzebujesz pomocy w odnalezieniu drogi? Dokąd zmierzasz?",
                "transport" => "Następny pasażer, proszę! Dokąd chciałbyś dzisiaj pojechać?",
                "hotel" => "Dzień dobry! Witamy w hotelu. Czy masz u nas rezerwację?",
                "trip" or "trip_planning" => "Cześć! Cieszę się na naszą podróż. Co powinniśmy odwiedzić w pierwszej kolejności?",
                "interview" or "job_interview" => "Dzień dobry, dziękujemy za przybycie. Na początek opowiedz krótko o sobie.",
                "business-meeting" or "business_meeting" => "Dzień dobry wszystkim! Zaczynamy spotkanie projektowe od krótkiego podsumowania zadań.",
                "film" => "Cześć! Oglądałeś ostatnio jakiś ciekawy film? Chętnie o tym porozmawiam.",
                _ => "Cześć! Miło cię poznać w LinguaBot. Opowiedz mi trochę o sobie!"
            };
        }
        if (lang == "ru")
        {
            return scenarioId switch
            {
                "cafe" => "Здравствуйте! Добро пожаловать. Что для вас приготовить сегодня?",
                "shop" or "shopping" => "Добрый день! Ищете что-то конкретное или хотите посмотреть новую коллекцию?",
                "directions" => "Здравствуйте! Выглядите растерянно, подсказать дорогу?",
                "transport" => "Следующий пассажир в кассу, пожалуйста! Куда оформляем билет?",
                "hotel" => "Добрый день! Рады приветствовать вас в нашем отеле. Вы бронировали номер?",
                "trip" or "trip_planning" => "Привет! Я в предвкушении нашей поездки. Какой город или страну посмотрим в первую очередь?",
                "interview" or "job_interview" => "Добрый день, спасибо, что пришли на собеседование. Для начала расскажите немного о себе.",
                "business-meeting" or "business_meeting" => "Доброе утро, коллеги. Начнем со статуса ключевых задач по проекту.",
                "film" => "Привет! Только что досмотрел нашумевший фильм. Что интересного смотрел в последнее время?",
                _ => "Привет! Рад познакомиться. Как вас зовут и чем вы любите заниматься?"
            };
        }

        return scenarioId switch
        {
            "cafe" => "Hi there! Welcome to Central Perk café. What can I get started for you today?",
            "shop" or "shopping" => "Hello! Are you looking for anything in particular today, or just browsing our new arrivals?",
            "directions" => "Excuse me! You look like you might need some help finding your way. Where are you heading?",
            "transport" => "Next passenger, please! Where would you like to travel today?",
            "hotel" => "Good afternoon and welcome to Grand Hotel! Are you checking in today?",
            "trip" or "trip_planning" => "Hey! I'm so excited about our vacation. Where should we plan to visit first?",
            "interview" or "job_interview" => "Good morning, thank you for joining us today. To start our conversation, could you briefly introduce yourself?",
            "business-meeting" or "business_meeting" => "Good morning team! Thanks for joining the sprint alignment. Let's start with a quick update on current tasks.",
            "film" => "Hey! I just saw that new movie everyone's discussing. Have you seen anything interesting recently?",
            _ => "Hello! Welcome to LinguaBot practice. Could you tell me a little bit about yourself?"
        };
    }
}

public record CreateDialogueSessionRequest(
    string? ScenarioId,
    string? TargetLanguage,
    string? Level,
    string? Goal,
    string? Mode
);

public record SendMessageRequest(
    string Content,
    bool? UsedHint = false,
    bool? IsVoice = false,
    Guid? ReplyToMessageId = null
);

public record TranslateMessageRequest(
    string Text,
    string? FromLang = null,
    string? ToLang = null
);
