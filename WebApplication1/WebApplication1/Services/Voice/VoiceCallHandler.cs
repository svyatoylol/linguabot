using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LinguaBot.Endpoints;
using LinguaBot.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using WebApplication1.Models;
using WebApplication1.Services.Chat;

namespace VoiceService
{
    /// <summary>
    /// Обработчик сессий живого голосового звонка через WebSocket (Voice Call Mode).
    /// Обеспечивает непрерывное общение с выбором языка, детекцией речи, прерыванием (barge-in) и синтезом речи.
    /// </summary>
    public class VoiceCallHandler
    {
        private readonly IVoiceOrchestrator _orchestrator;
        private readonly ILogger<VoiceCallHandler> _logger;
        private readonly LinguaDataStore _store;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public VoiceCallHandler(
            IVoiceOrchestrator orchestrator,
            ILogger<VoiceCallHandler> logger,
            LinguaDataStore store)
        {
            _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>
        /// Обработка входящего WebSocket-соединения для голосового звонка.
        /// </summary>
        public async Task HandleCallAsync(HttpContext context, WebSocket webSocket, Guid? userId = null)
        {
            var resolvedUserId = userId ?? AuthEndpoints.TryGetCurrentUser(context, _store)?.Id ?? Guid.Empty;
            var query = context.Request.Query;
            var rawSessionId = query["sessionId"].FirstOrDefault();
            Guid? initialSessionId = null;

            if (!string.IsNullOrWhiteSpace(rawSessionId))
            {
                if (Guid.TryParse(rawSessionId, out var sId) &&
                    resolvedUserId != Guid.Empty &&
                    _store.Sessions.TryGetValue(sId, out var ownedSession) &&
                    ownedSession.UserId == resolvedUserId)
                {
                    initialSessionId = sId;
                }
                else
                {
                    using var errState = new CallState { UserId = resolvedUserId };
                    await SendJsonAsync(webSocket, errState, new
                    {
                        type = "error",
                        error = "Сессия диалога не найдена."
                    }, CancellationToken.None);
                    if (webSocket.State == WebSocketState.Open)
                    {
                        try
                        {
                            await webSocket.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Session not found", CancellationToken.None);
                        }
                        catch (WebSocketException) { }
                    }
                    return;
                }
            }

            var callState = new CallState
            {
                UserId = resolvedUserId,
                Language = NormalizeLanguage(query["lang"].FirstOrDefault()),
                Scenario = query["scenario"].FirstOrDefault() ?? "free_talk",
                Level = query["level"].FirstOrDefault() ?? "A1-A2",
                SessionId = initialSessionId
            };

            _logger.LogInformation("VoiceCall: Новое соединение звонка. Язык: {Lang}, Сценарий: {Scenario}, Уровень: {Level}",
                callState.Language, callState.Scenario, callState.Level);

            var buffer = new byte[1024 * 64]; // буфер 64 КБ

            try
            {
                // Отправляем клиенту подтверждение подключения к звонку
                await SendJsonAsync(webSocket, callState, new
                {
                    type = "call_connected",
                    language = callState.Language,
                    scenario = callState.Scenario,
                    level = callState.Level,
                    sessionId = callState.SessionId,
                    message = $"Звонок подключен. Язык общения: {callState.Language}."
                }, CancellationToken.None);

                while (webSocket.State == WebSocketState.Open)
                {
                    var receiveResult = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

                    if (receiveResult.MessageType == WebSocketMessageType.Close)
                    {
                        await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Call ended by client", CancellationToken.None);
                        break;
                    }

                    // 1. Клиент отправил бинарное аудио (чанк речи пользователя после VAD, макс. 10 МБ)
                    if (receiveResult.MessageType == WebSocketMessageType.Binary)
                    {
                        const int MaxAudioBytes = 10 * 1024 * 1024;
                        var audioStream = new MemoryStream();
                        audioStream.Write(buffer, 0, receiveResult.Count);

                        while (!receiveResult.EndOfMessage)
                        {
                            receiveResult = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                            if (audioStream.Length + receiveResult.Count > MaxAudioBytes)
                            {
                                audioStream.Dispose();
                                await webSocket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Audio payload too large", CancellationToken.None);
                                return;
                            }
                            audioStream.Write(buffer, 0, receiveResult.Count);
                        }

                        audioStream.Position = 0;
                        var turnCts = callState.NewTurn();

                        // Асинхронно обрабатываем голосовую реплику и отслеживаем задачу на время звонка
                        callState.TrackTurn(ProcessTurnAsync(webSocket, audioStream, "speech.webm", callState, null, turnCts.Token));
                    }
                    // 2. Клиент отправил текстовую команду (JSON, макс. 64 КБ)
                    else if (receiveResult.MessageType == WebSocketMessageType.Text)
                    {
                        const int MaxJsonBytes = 64 * 1024;
                        using var jsonStream = new MemoryStream();
                        jsonStream.Write(buffer, 0, receiveResult.Count);

                        while (!receiveResult.EndOfMessage)
                        {
                            receiveResult = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                            if (jsonStream.Length + receiveResult.Count > MaxJsonBytes)
                            {
                                await webSocket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "JSON payload too large", CancellationToken.None);
                                return;
                            }
                            jsonStream.Write(buffer, 0, receiveResult.Count);
                        }

                        var jsonString = Encoding.UTF8.GetString(jsonStream.ToArray());
                        await HandleJsonCommandAsync(webSocket, jsonString, callState);
                    }
                }
            }
            catch (WebSocketException ex) when (ex.WebSocketErrorCode == WebSocketError.ConnectionClosedPrematurely)
            {
                _logger.LogInformation("VoiceCall: Клиент отключился.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "VoiceCall: Ошибка в процессе звонка.");
            }
            finally
            {
                callState.CancelTurn();
                await callState.WaitForActiveTurnsAsync(TimeSpan.FromSeconds(5));
                callState.Dispose();
                _logger.LogInformation("VoiceCall: Звонок завершен.");
            }
        }

        private async Task HandleJsonCommandAsync(
            WebSocket webSocket,
            string jsonString,
            CallState state)
        {
            try
            {
                using var doc = JsonDocument.Parse(jsonString);
                var root = doc.RootElement;
                if (!root.TryGetProperty("type", out var typeProp)) return;

                var type = typeProp.GetString()?.ToLowerInvariant();

                switch (type)
                {
                    // Смена языка или параметров звонка на лету
                    case "init":
                    case "config":
                        if (root.TryGetProperty("language", out var langProp) || root.TryGetProperty("lang", out langProp))
                        {
                            state.Language = NormalizeLanguage(langProp.GetString());
                        }
                        if (root.TryGetProperty("scenario", out var scProp)) state.Scenario = scProp.GetString() ?? state.Scenario;
                        if (root.TryGetProperty("level", out var lvlProp)) state.Level = lvlProp.GetString() ?? state.Level;
                        if (root.TryGetProperty("sessionId", out var sProp) && sProp.ValueKind != JsonValueKind.Null)
                        {
                            var rawSid = sProp.GetString();
                            if (!string.IsNullOrWhiteSpace(rawSid))
                            {
                                if (Guid.TryParse(rawSid, out var sId) &&
                                    state.UserId != Guid.Empty &&
                                    _store.Sessions.TryGetValue(sId, out var ownedSession) &&
                                    ownedSession.UserId == state.UserId)
                                {
                                    state.SessionId = sId;
                                }
                                else
                                {
                                    await SendJsonAsync(webSocket, state, new
                                    {
                                        type = "error",
                                        error = "Сессия диалога не найдена."
                                    }, CancellationToken.None);
                                    break;
                                }
                            }
                        }

                        await SendJsonAsync(webSocket, state, new
                        {
                            type = "config_updated",
                            language = state.Language,
                            scenario = state.Scenario,
                            level = state.Level,
                            sessionId = state.SessionId
                        }, CancellationToken.None);
                        break;

                    // Прерывание речи бота (пользователь перебил бота)
                    case "barge_in":
                    case "interrupt":
                        _logger.LogInformation("VoiceCall: Пользователь перебил бота (barge-in). Прерываем генерацию.");
                        state.CancelTurn();
                        await SendJsonAsync(webSocket, state, new { type = "interrupted" }, CancellationToken.None);
                        break;

                    // Аудио, закодированное в Base64 (+ опциональный транскрипт от Web Speech API)
                    case "audio":
                        if (root.TryGetProperty("data", out var dataProp))
                        {
                            var base64 = dataProp.GetString();
                            var transcript = root.TryGetProperty("transcript", out var trProp) ? trProp.GetString() : null;
                            if (!string.IsNullOrWhiteSpace(base64))
                            {
                                var bytes = Convert.FromBase64String(base64);
                                var stream = new MemoryStream(bytes);
                                var format = root.TryGetProperty("format", out var fProp) ? fProp.GetString() ?? "webm" : "webm";

                                var turnCts = state.NewTurn();
                                state.TrackTurn(ProcessTurnAsync(webSocket, stream, $"speech.{format}", state, transcript, turnCts.Token));
                            }
                        }
                        break;

                    // Прямая голосовая реплика текстом (например, из браузерного ASR)
                    case "text_turn":
                        if (root.TryGetProperty("text", out var txtProp))
                        {
                            var text = txtProp.GetString();
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                var turnCts = state.NewTurn();
                                state.TrackTurn(ProcessTextTurnAsync(webSocket, text, state, turnCts.Token));
                            }
                        }
                        break;

                    // Завершение звонка
                    case "hang_up":
                    case "end_call":
                        state.CancelTurn();
                        await SendJsonAsync(webSocket, state, new { type = "call_ended" }, CancellationToken.None);
                        if (webSocket.State == WebSocketState.Open)
                        {
                            try
                            {
                                await webSocket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Hang up by client", CancellationToken.None);
                            }
                            catch (WebSocketException)
                            {
                                // Клиент уже закрыл соединение после получения call_ended
                            }
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "VoiceCall: Ошибка парсинга команды JSON: {Json}", jsonString);
            }
        }

        private async Task ProcessTurnAsync(
            WebSocket webSocket,
            Stream audioStream,
            string fileName,
            CallState state,
            string? fallbackTranscript,
            CancellationToken ct)
        {
            try
            {
                if (ct.IsCancellationRequested || webSocket.State != WebSocketState.Open) return;

                // Уведомляем клиента, что речь распознается
                await SendJsonAsync(webSocket, state, new { type = "processing_speech" }, ct);

                var result = await _orchestrator.ProcessVoiceAsync(
                    audioStream,
                    fileName,
                    state.SessionId,
                    state.Scenario,
                    state.Language,
                    state.Level,
                    ct,
                    fallbackTranscript,
                    state.UserId == Guid.Empty ? null : state.UserId);

                if (ct.IsCancellationRequested || webSocket.State != WebSocketState.Open) return;

                await EmitTurnResultAsync(webSocket, state, result, ct);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("VoiceCall: Обработка реплики прервана (barge-in или отмена).");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "VoiceCall: Ошибка обработки реплики звонка");
                if (webSocket.State == WebSocketState.Open)
                {
                    await SendJsonAsync(webSocket, state, new
                    {
                        type = "error",
                        error = "Ошибка обработки реплики в звонке."
                    }, CancellationToken.None);
                }
            }
            finally
            {
                await audioStream.DisposeAsync();
            }
        }

        private async Task ProcessTextTurnAsync(
            WebSocket webSocket,
            string userText,
            CallState state,
            CancellationToken ct)
        {
            try
            {
                if (ct.IsCancellationRequested || webSocket.State != WebSocketState.Open) return;

                await SendJsonAsync(webSocket, state, new { type = "processing_speech" }, ct);

                var result = await _orchestrator.ProcessTextTurnAsync(
                    userText,
                    state.SessionId,
                    state.Scenario,
                    state.Language,
                    state.Level,
                    null,
                    ct,
                    state.UserId == Guid.Empty ? null : state.UserId);

                if (ct.IsCancellationRequested || webSocket.State != WebSocketState.Open) return;

                await EmitTurnResultAsync(webSocket, state, result, ct);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("VoiceCall: Обработка текстовой реплики прервана.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "VoiceCall: Ошибка обработки текстовой реплики звонка");
                if (webSocket.State == WebSocketState.Open)
                {
                    await SendJsonAsync(webSocket, state, new
                    {
                        type = "error",
                        error = "Ошибка обработки реплики в звонке."
                    }, CancellationToken.None);
                }
            }
        }

        private static async Task EmitTurnResultAsync(
            WebSocket webSocket,
            CallState state,
            VoiceOrchestrationResult result,
            CancellationToken ct)
        {
            if (!result.IsSuccess)
            {
                await SendJsonAsync(webSocket, state, new
                {
                    type = "error",
                    error = result.Error,
                    userText = result.UserText
                }, ct);
                return;
            }

            // 1. Отправляем распознанный текст пользователя и оценку произношения
            await SendJsonAsync(webSocket, state, new
            {
                type = "user_speech",
                text = result.UserText,
                language = result.DetectedLanguage ?? state.Language,
                pronunciationScore = result.PronunciationScore
            }, ct);

            // 2. Отправляем ответ ИИ (текст + аудио для немедленного воспроизведения)
            await SendJsonAsync(webSocket, state, new
            {
                type = "ai_speech",
                text = result.AiText,
                audioBase64 = result.AudioBase64,
                audioMimeType = result.AudioMimeType ?? "audio/wav",
                language = state.Language
            }, ct);
        }

        private static string NormalizeLanguage(string? lang)
        {
            if (string.IsNullOrWhiteSpace(lang)) return "en";
            var clean = lang.Trim().ToLowerInvariant();
            return clean switch
            {
                "ru" or "russian" or "русский" => "ru",
                "pl" or "polish" or "polski" => "pl",
                "es" or "spanish" or "español" or "espanol" => "es",
                "de" or "german" or "deutsch" => "de",
                "fr" or "french" or "français" or "francais" => "fr",
                _ => "en"
            };
        }

        private static async Task SendJsonAsync(WebSocket socket, CallState state, object payload, CancellationToken ct)
        {
            if (state.IsDisposed || socket.State != WebSocketState.Open) return;
            var json = JsonSerializer.Serialize(payload, JsonOptions);
            var bytes = Encoding.UTF8.GetBytes(json);
            try
            {
                await state.SendLock.WaitAsync(ct);
            }
            catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException)
            {
                return;
            }

            try
            {
                if (!state.IsDisposed && socket.State == WebSocketState.Open)
                {
                    await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
                }
            }
            catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException or WebSocketException)
            {
                // Сокет закрыт или операция отменена во время отправки
            }
            finally
            {
                try
                {
                    state.SendLock.Release();
                }
                catch (ObjectDisposedException) { }
            }
        }

        private sealed class CallState : IDisposable
        {
            private readonly object _turnsLock = new();
            private readonly HashSet<Task> _activeTurns = new();
            private readonly List<CancellationTokenSource> _createdCts = new();
            private volatile bool _disposed;

            public Guid UserId { get; set; }
            public string Language { get; set; } = "en";
            public string Scenario { get; set; } = "free_talk";
            public string Level { get; set; } = "A1-A2";
            public Guid? SessionId { get; set; }
            public SemaphoreSlim SendLock { get; } = new(1, 1);
            public CancellationTokenSource? CurrentTurnCts { get; private set; }
            public bool IsDisposed => _disposed;

            public CancellationTokenSource NewTurn()
            {
                lock (_turnsLock)
                {
                    if (CurrentTurnCts != null)
                    {
                        try { CurrentTurnCts.Cancel(); } catch (ObjectDisposedException) { }
                    }
                    var cts = new CancellationTokenSource();
                    CurrentTurnCts = cts;
                    _createdCts.Add(cts);
                    return cts;
                }
            }

            public void CancelTurn()
            {
                lock (_turnsLock)
                {
                    if (CurrentTurnCts != null)
                    {
                        try { CurrentTurnCts.Cancel(); } catch (ObjectDisposedException) { }
                        CurrentTurnCts = null;
                    }
                }
            }

            public void TrackTurn(Task task)
            {
                if (task.IsCompleted) return;
                lock (_turnsLock)
                {
                    _activeTurns.Add(task);
                }
                task.ContinueWith(t =>
                {
                    lock (_turnsLock)
                    {
                        _activeTurns.Remove(t);
                    }
                }, TaskScheduler.Default);
            }

            public async Task WaitForActiveTurnsAsync(TimeSpan timeout)
            {
                Task[] snapshot;
                lock (_turnsLock)
                {
                    snapshot = _activeTurns.ToArray();
                }
                if (snapshot.Length == 0) return;
                try
                {
                    await Task.WhenAll(snapshot).WaitAsync(timeout);
                }
                catch
                {
                    // Игнорируем таймаут/отмену при закрытии звонка
                }
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                lock (_turnsLock)
                {
                    foreach (var cts in _createdCts)
                    {
                        try { cts.Dispose(); } catch { }
                    }
                    _createdCts.Clear();
                }
                SendLock.Dispose();
            }
        }
    }
}
