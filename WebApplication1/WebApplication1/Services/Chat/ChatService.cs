using System.Text.Json;
using LinguaBot.Data;
using LinguaBot.Models;
using LinguaBot.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebApplication1.Models;

namespace WebApplication1.Services.Chat
{
    /// <summary>
    /// Сервис оркестрации диалога LinguaBot с поддержкой динамических ИИ-провайдеров.
    /// </summary>
    public class ChatService : IChatService
    {
        private readonly IConversationContextService _contextService;
        private readonly ApplicationDbContext _db;
        private readonly HttpClient _httpClient;
        private readonly GeminiOptions _options;
        private readonly IAiProviderService _aiProvider;
        private readonly LinguaDataStore? _store;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ChatService> _logger;

        public ChatService(
            IConversationContextService contextService,
            ApplicationDbContext db,
            HttpClient httpClient,
            IOptions<GeminiOptions> options,
            IAiProviderService aiProvider,
            IWebHostEnvironment env,
            ILogger<ChatService> logger,
            LinguaDataStore? store = null)
        {
            _contextService = contextService ?? throw new ArgumentNullException(nameof(contextService));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _aiProvider = aiProvider ?? throw new ArgumentNullException(nameof(aiProvider));
            _env = env ?? throw new ArgumentNullException(nameof(env));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _store = store;
        }

        public async Task<ChatExecutionResult> ProcessMessageAsync(
            ChatRequest request,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(request.Message))
            {
                return new ChatExecutionResult(false, null, 400, "Сообщение не может быть пустым.");
            }

            if (request.Message.Length > 2000)
            {
                return new ChatExecutionResult(false, null, 400, "Сообщение слишком длинное.");
            }

            // 1. Проверка сессии при передаче SessionId (из локального хранилища или DB)
            DialogueSession? session = null;
            if (request.SessionId.HasValue)
            {
                if (_store != null && _store.Sessions.TryGetValue(request.SessionId.Value, out var sSession))
                {
                    session = sSession;
                }
                else if (_store == null || _store.IsDatabaseAvailable)
                {
                    try
                    {
                        session = await _db.DialogueSessions.FindAsync(new object[] { request.SessionId.Value }, cancellationToken);
                    }
                    catch
                    {
                        if (_store != null) _store.IsDatabaseAvailable = false;
                    }
                }
            }

            // 2. Валидация языка, сценария и уровня по белому списку
            var validation = _contextService.ValidateContextParameters(request, session);
            if (!validation.IsValid)
            {
                return new ChatExecutionResult(false, null, 400, validation.ErrorMessage);
            }

            try
            {
                // 3. Формирование системной инструкции
                var systemPrompt = _contextService.BuildSystemPrompt(
                    validation.Scenario,
                    validation.LanguageName,
                    validation.LanguageCode,
                    validation.Level);

                // 4. Формируем историю диалога (если передан SessionId) и отправляем через унифицированный сервис ИИ
                string? aiText = null;
                var historyForAi = new List<(string Role, string Content)>();

                if (request.SessionId.HasValue && _store != null)
                {
                    var recent = _store.Messages.Values
                        .Where(m => m.SessionId == request.SessionId.Value)
                        .OrderBy(m => m.CreatedAt)
                        .TakeLast(10);
                    foreach (var m in recent)
                    {
                        historyForAi.Add((m.Role, m.Content));
                    }
                }
                historyForAi.Add(("user", request.Message));

                try
                {
                    aiText = await _aiProvider.GenerateChatReplyAsync(systemPrompt, historyForAi, null, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "ChatService: AI provider call threw exception.");
                }

                if (string.IsNullOrEmpty(aiText))
                {
                    return new ChatExecutionResult(false, null, 502, "Не удалось получить ответ. Попробуйте переформулировать вопрос.");
                }

                // 5. Сохранение сообщений в хранилище и PostgreSQL при наличии активной сессии
                if (request.SessionId.HasValue)
                {
                    if (_store != null)
                    {
                        var userMsg = new DialogueMessage
                        {
                            SessionId = request.SessionId.Value,
                            Role = "user",
                            Content = request.Message,
                            IsVoice = request.IsVoice
                        };
                        var botMsg = new DialogueMessage
                        {
                            SessionId = request.SessionId.Value,
                            Role = "assistant",
                            Content = aiText
                        };
                        _store.Messages[userMsg.Id] = userMsg;
                        _store.Messages[botMsg.Id] = botMsg;
                        if (_store.Sessions.TryGetValue(request.SessionId.Value, out var s))
                        {
                            s.Messages.Add(userMsg);
                            s.Messages.Add(botMsg);
                            s.IndependentTurnsCount++;
                            _store.RecordUserActivity(s.UserId, s.LanguageCode, request.IsVoice ? "phonetics" : "speaking", request.IsVoice ? 3 : 2);
                            _store.RecordUserActivity(s.UserId, s.LanguageCode, "grammar", 2);
                        }
                        _store.SaveToDisk();
                    }

                    if (session != null && (_store == null || _store.IsDatabaseAvailable))
                    {
                        try
                        {
                            _db.DialogueMessages.Add(new DialogueMessage
                            {
                                SessionId = request.SessionId.Value,
                                Role = "user",
                                Content = request.Message,
                                IsVoice = request.IsVoice
                            });

                            _db.DialogueMessages.Add(new DialogueMessage
                            {
                                SessionId = request.SessionId.Value,
                                Role = "assistant",
                                Content = aiText
                            });

                            await _db.SaveChangesAsync(cancellationToken);
                        }
                        catch
                        {
                            if (_store != null) _store.IsDatabaseAvailable = false;
                        }
                    }
                }

                return new ChatExecutionResult(true, aiText);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in ChatService");
                return new ChatExecutionResult(false, null, 500, "Внутренняя ошибка сервиса чата.");
            }
        }
    }
}
