using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LinguaBot.Models;

namespace LinguaBot.Services;

public class AiProviderService : IAiProviderService
{
    /// <summary>
    /// Developer default AI provider constant. Changing this takes 1 second in code.
    /// Options: "gemini", "deepseek", "groq", "openai", "openrouter", "ollama", "vllm", "offline"
    /// </summary>
    public const string CodeDefaultProvider = "gemini";
    public const string CodeDefaultModel = "gemini-3.5-flash-lite";

    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly IntelligentLanguageEngine _engine;
    private readonly LinguaDataStore _store;
    private readonly ILogger<AiProviderService> _logger;

    private string? _runtimeProviderOverride;
    private string? _runtimeModelOverride;
    private string? _runtimeBaseUrlOverride;

    private static readonly List<AiProviderPreset> Presets = new()
    {
        new AiProviderPreset
        {
            Id = "gemini",
            Name = "Google Gemini (Cloud)",
            DefaultModel = "gemini-3.5-flash-lite",
            Models = new() { "gemini-3.5-flash-lite", "gemini-flash-lite-latest", "gemini-3.1-flash-lite", "gemini-3.5-flash" },
            DefaultBaseUrl = "https://generativelanguage.googleapis.com/v1beta",
            RequiresKey = true,
            Description = "Современные модели Google Gemini с поддержкой диалогового контекста и мультиязычности."
        },
        new AiProviderPreset
        {
            Id = "deepseek",
            Name = "DeepSeek AI",
            DefaultModel = "deepseek-chat",
            Models = new() { "deepseek-chat", "deepseek-reasoner" },
            DefaultBaseUrl = "https://api.deepseek.com",
            RequiresKey = true,
            Description = "Мощные и доступные модели DeepSeek с отличным качеством грамматики и перевода."
        },
        new AiProviderPreset
        {
            Id = "groq",
            Name = "Groq (Ultra-Fast LPU)",
            DefaultModel = "llama-3.3-70b-versatile",
            Models = new() { "llama-3.3-70b-versatile", "mixtral-8x7b-32768", "gemma2-9b-it" },
            DefaultBaseUrl = "https://api.groq.com/openai/v1",
            RequiresKey = true,
            Description = "Мгновенный отклик на чипах Groq LPU (latency < 300 мс) для живого разговорного тренажёра."
        },
        new AiProviderPreset
        {
            Id = "openai",
            Name = "OpenAI (ChatGPT)",
            DefaultModel = "gpt-4o-mini",
            Models = new() { "gpt-4o-mini", "gpt-4o", "gpt-3.5-turbo" },
            DefaultBaseUrl = "https://api.openai.com/v1",
            RequiresKey = true,
            Description = "Отраслевой стандарт OpenAI: высокое качество диалогов и строгое следование инструкциям."
        },
        new AiProviderPreset
        {
            Id = "openrouter",
            Name = "OpenRouter",
            DefaultModel = "meta-llama/llama-3.3-70b-instruct",
            Models = new() { "meta-llama/llama-3.3-70b-instruct", "google/gemini-flash-1.5", "deepseek/deepseek-chat" },
            DefaultBaseUrl = "https://openrouter.ai/api/v1",
            RequiresKey = true,
            Description = "Шлюз к сотням открытых и коммерческих нейросетей через единый API-ключ."
        },
        new AiProviderPreset
        {
            Id = "ollama",
            Name = "Ollama (Локальный сервер)",
            DefaultModel = "llama3",
            Models = new() { "llama3", "mistral", "qwen2.5", "phi3" },
            DefaultBaseUrl = "http://localhost:11434/v1",
            RequiresKey = false,
            Description = "Автономная работа без интернета и внешних ключей через локально запущенную Ollama."
        },
        new AiProviderPreset
        {
            Id = "vllm",
            Name = "vLLM / Local Endpoint",
            DefaultModel = "custom",
            Models = new() { "custom" },
            DefaultBaseUrl = "http://localhost:8000/v1",
            RequiresKey = false,
            Description = "Локальный высокопроизводительный сервер инференса с OpenAI-совместимым API."
        },
        new AiProviderPreset
        {
            Id = "custom",
            Name = "Пользовательский OpenAI-совместимый API",
            DefaultModel = "custom-model",
            Models = new(),
            DefaultBaseUrl = "",
            RequiresKey = true,
            Description = "Любой сторонний провайдер, поддерживающий стандартный протокол Chat Completions."
        },
        new AiProviderPreset
        {
            Id = "offline",
            Name = "Встроенный интеллектуальный движок LinguaBot (Офлайн)",
            DefaultModel = "local-engine",
            Models = new() { "local-engine" },
            DefaultBaseUrl = "",
            RequiresKey = false,
            Description = "100% автономная работа без сетевых обращений. Гарантированный отклик < 100 мс."
        }
    };

    public AiProviderService(
        HttpClient httpClient,
        IConfiguration configuration,
        IntelligentLanguageEngine engine,
        LinguaDataStore store,
        ILogger<AiProviderService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _engine = engine;
        _store = store;
        _logger = logger;

        // Применяем настройки из секции "Ai" в appsettings.json или CodeDefaultProvider,
        // только если настройки ещё не были переопределены через API (/api/settings/ai)
        if (!_store.CurrentAiSettings.HasRuntimeOverride)
        {
            string configuredProvider = _configuration["Ai:Provider"]?.Trim() ?? "";
            string configuredModel = _configuration["Ai:Model"]?.Trim() ?? "";
            string configuredKey = _configuration["Ai:ApiKey"]?.Trim() ?? "";
            string configuredBaseUrl = _configuration["Ai:BaseUrl"]?.Trim() ?? "";

            string activeProvider = !string.IsNullOrWhiteSpace(configuredProvider)
                ? configuredProvider.ToLowerInvariant()
                : CodeDefaultProvider.ToLowerInvariant();

            _store.CurrentAiSettings.Provider = activeProvider;

            var preset = Presets.FirstOrDefault(p => p.Id == activeProvider);
            if (!string.IsNullOrWhiteSpace(configuredModel))
            {
                _store.CurrentAiSettings.Model = configuredModel;
            }
            else
            {
                _store.CurrentAiSettings.Model = preset?.DefaultModel ?? CodeDefaultModel;
            }

            if (!string.IsNullOrWhiteSpace(configuredKey))
            {
                _store.CurrentAiSettings.ApiKey = configuredKey;
            }

            if (!string.IsNullOrWhiteSpace(configuredBaseUrl))
            {
                _store.CurrentAiSettings.BaseUrl = configuredBaseUrl;
            }
            else if (string.IsNullOrWhiteSpace(_store.CurrentAiSettings.BaseUrl))
            {
                _store.CurrentAiSettings.BaseUrl = preset?.DefaultBaseUrl ?? "";
            }
        }
    }

    public IReadOnlyList<AiProviderPreset> GetAvailablePresets() => Presets;

    public AiSettings GetCurrentSettings()
    {
        var effective = ResolveEffectiveConfig();
        var current = _store.CurrentAiSettings;
        return new AiSettings
        {
            Provider = effective.provider,
            Model = effective.model,
            BaseUrl = effective.baseUrl,
            ApiKey = effective.apiKey,
            TimeoutSeconds = effective.timeout,
            Temperature = effective.temp,
            FallbackToLocalEngine = current.FallbackToLocalEngine,
            ProviderKeys = current.ProviderKeys,
            ProviderModels = current.ProviderModels,
            ProviderBaseUrls = current.ProviderBaseUrls
        };
    }

    public void UpdateSettings(UpdateAiSettingsRequest request)
    {
        lock (_store.SyncRoot)
        {
        var current = _store.CurrentAiSettings;
        if (current.ProviderKeys == null) current.ProviderKeys = new(StringComparer.OrdinalIgnoreCase);
        if (current.ProviderModels == null) current.ProviderModels = new(StringComparer.OrdinalIgnoreCase);
        if (current.ProviderBaseUrls == null) current.ProviderBaseUrls = new(StringComparer.OrdinalIgnoreCase);

        string oldProvider = current.Provider;
        bool providerChanged = !string.IsNullOrWhiteSpace(request.Provider) &&
            !string.Equals(oldProvider, request.Provider.Trim(), StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(request.Provider))
        {
            _runtimeProviderOverride = request.Provider.Trim().ToLowerInvariant();
            current.Provider = _runtimeProviderOverride;
        }

        var newPreset = Presets.FirstOrDefault(p => p.Id == current.Provider);

        // Handle model: if explicitly given, save it; if provider changed and model omitted, restore or default
        if (!string.IsNullOrWhiteSpace(request.Model))
        {
            _runtimeModelOverride = request.Model.Trim();
            current.Model = _runtimeModelOverride;
            current.ProviderModels[current.Provider] = current.Model;
        }
        else if (providerChanged)
        {
            if (current.ProviderModels.TryGetValue(current.Provider, out var savedM) && !string.IsNullOrWhiteSpace(savedM))
            {
                current.Model = savedM;
                _runtimeModelOverride = savedM;
            }
            else
            {
                current.Model = newPreset?.DefaultModel ?? "default";
                _runtimeModelOverride = current.Model;
            }
        }

        // Handle baseUrl: if explicitly given, save it; if provider changed and baseUrl omitted, restore or default
        if (request.BaseUrl != null && !string.IsNullOrWhiteSpace(request.BaseUrl))
        {
            _runtimeBaseUrlOverride = request.BaseUrl.Trim();
            current.BaseUrl = _runtimeBaseUrlOverride;
            current.ProviderBaseUrls[current.Provider] = current.BaseUrl;
        }
        else if (providerChanged)
        {
            if (current.ProviderBaseUrls.TryGetValue(current.Provider, out var savedUrl) && !string.IsNullOrWhiteSpace(savedUrl))
            {
                current.BaseUrl = savedUrl;
                _runtimeBaseUrlOverride = savedUrl;
            }
            else
            {
                current.BaseUrl = newPreset?.DefaultBaseUrl ?? "";
                _runtimeBaseUrlOverride = current.BaseUrl;
            }
        }

        // Handle API key: do not wipe key if empty string was passed unless ClearApiKey is true
        if (request.ClearApiKey == true)
        {
            current.ApiKey = "";
            current.ProviderKeys[current.Provider] = "";
        }
        else if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            string trimmedKey = request.ApiKey.Trim();
            if (!trimmedKey.Contains("..."))
            {
                current.ApiKey = trimmedKey;
                current.ProviderKeys[current.Provider] = trimmedKey;
            }
        }
        else if (providerChanged)
        {
            // Restore previously stored key for this provider if available
            if (current.ProviderKeys.TryGetValue(current.Provider, out var savedKey))
            {
                current.ApiKey = savedKey;
            }
            else
            {
                current.ApiKey = "";
            }
        }

        if (request.TimeoutSeconds.HasValue && request.TimeoutSeconds.Value > 0)
        {
            current.TimeoutSeconds = Math.Clamp(request.TimeoutSeconds.Value, 2, 120);
        }

        if (request.Temperature.HasValue)
        {
            current.Temperature = Math.Clamp(request.Temperature.Value, 0.0, 2.0);
        }

        if (request.FallbackToLocalEngine.HasValue)
        {
            current.FallbackToLocalEngine = request.FallbackToLocalEngine.Value;
        }

        current.HasRuntimeOverride = true;
        _store.SaveToDisk();
        _logger.LogInformation("AI Settings updated: Provider={Provider}, Model={Model}, BaseUrl={BaseUrl}",
            current.Provider, current.Model, current.BaseUrl);
        }
    }

    private (string provider, string apiKey, string model, string baseUrl, int timeout, double temp) ResolveEffectiveConfig(User? user = null)
    {
        var settings = _store.CurrentAiSettings;
        if (settings.ProviderKeys == null) settings.ProviderKeys = new(StringComparer.OrdinalIgnoreCase);

        // Priority for provider:
        // 1. Runtime override (e.g. from API UpdateSettings in tests/admin)
        // 2. Configuration in appsettings.json / env var ("Ai:Provider")
        // 3. Developer constant CodeDefaultProvider
        // 4. Stored setting
        string configuredProvider = _configuration["Ai:Provider"]?.Trim() ?? "";
        string provider;
        if (!string.IsNullOrWhiteSpace(_runtimeProviderOverride))
        {
            provider = _runtimeProviderOverride;
        }
        else if (settings.HasRuntimeOverride && !string.IsNullOrWhiteSpace(settings.Provider))
        {
            provider = settings.Provider.ToLowerInvariant();
        }
        else if (!string.IsNullOrWhiteSpace(configuredProvider))
        {
            provider = configuredProvider.ToLowerInvariant();
        }
        else if (!string.IsNullOrWhiteSpace(CodeDefaultProvider))
        {
            provider = CodeDefaultProvider.ToLowerInvariant();
        }
        else
        {
            provider = (!string.IsNullOrWhiteSpace(settings.Provider) ? settings.Provider : "gemini").ToLowerInvariant();
        }

        var preset = Presets.FirstOrDefault(p => p.Id == provider);

        string configuredModel = _configuration["Ai:Model"]?.Trim() ?? "";
        string model;
        if (!string.IsNullOrWhiteSpace(_runtimeModelOverride))
        {
            model = _runtimeModelOverride;
        }
        else if (settings.HasRuntimeOverride && !string.IsNullOrWhiteSpace(settings.Model))
        {
            model = settings.Model;
        }
        else if (!string.IsNullOrWhiteSpace(configuredModel))
        {
            model = configuredModel;
        }
        else if (!string.IsNullOrWhiteSpace(settings.Model))
        {
            model = settings.Model;
        }
        else
        {
            model = preset?.DefaultModel ?? CodeDefaultModel;
        }

        string configuredBaseUrl = _configuration["Ai:BaseUrl"]?.Trim() ?? "";
        string baseUrl;
        if (!string.IsNullOrWhiteSpace(_runtimeBaseUrlOverride))
        {
            baseUrl = _runtimeBaseUrlOverride;
        }
        else if (settings.HasRuntimeOverride)
        {
            baseUrl = settings.BaseUrl ?? preset?.DefaultBaseUrl ?? "";
        }
        else if (!string.IsNullOrWhiteSpace(configuredBaseUrl))
        {
            baseUrl = configuredBaseUrl;
        }
        else if (!string.IsNullOrWhiteSpace(settings.BaseUrl))
        {
            baseUrl = settings.BaseUrl;
        }
        else
        {
            baseUrl = preset?.DefaultBaseUrl ?? "";
        }

        string configuredKey = _configuration["Ai:ApiKey"]?.Trim() ?? "";
        string apiKey = !string.IsNullOrWhiteSpace(configuredKey)
            ? configuredKey
            : (settings.ApiKey ?? "");

        int timeout = settings.TimeoutSeconds > 0 ? settings.TimeoutSeconds : 15;
        double temp = settings.Temperature > 0 ? settings.Temperature : 0.7;

        // Восстановление из ProviderKeys
        if (string.IsNullOrWhiteSpace(apiKey) && settings.ProviderKeys.TryGetValue(provider, out var savedKey) && !string.IsNullOrWhiteSpace(savedKey))
        {
            apiKey = savedKey;
        }

        // Если ключ не задан в настройках, проверим IConfiguration / переменные окружения
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            if (provider == "gemini")
            {
                apiKey = _configuration["Gemini:ApiKey"]
                    ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY")
                    ?? Environment.GetEnvironmentVariable("Gemini__ApiKey")
                    ?? "";
            }
            else if (provider == "deepseek")
            {
                apiKey = _configuration["DeepSeek:ApiKey"] ?? Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY") ?? "";
            }
            else if (provider == "groq")
            {
                apiKey = _configuration["Groq:ApiKey"] ?? Environment.GetEnvironmentVariable("GROQ_API_KEY") ?? "";
            }
            else if (provider == "openai")
            {
                apiKey = _configuration["OpenAI:ApiKey"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "";
            }
            else if (provider == "openrouter")
            {
                apiKey = _configuration["OpenRouter:ApiKey"] ?? Environment.GetEnvironmentVariable("OPENROUTER_API_KEY") ?? "";
            }
        }

        return (provider, apiKey, model, baseUrl, timeout, temp);
    }

    public async Task<AiConnectionTestResult> TestConnectionAsync(AiConnectionTestRequest request, CancellationToken ct = default)
    {
        var effective = ResolveEffectiveConfig();
        string provider = !string.IsNullOrWhiteSpace(request?.Provider) ? request.Provider.Trim().ToLowerInvariant() : effective.provider;
        string apiKey = !string.IsNullOrWhiteSpace(request?.ApiKey) && !request.ApiKey.Contains("...") ? request.ApiKey.Trim() : effective.apiKey;
        string model = !string.IsNullOrWhiteSpace(request?.Model) ? request.Model.Trim() : effective.model;
        string baseUrl = !string.IsNullOrWhiteSpace(request?.BaseUrl) ? request.BaseUrl.Trim() : effective.baseUrl;

        var preset = Presets.FirstOrDefault(p => p.Id == provider);
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = preset?.DefaultBaseUrl ?? "";
        }
        if (string.IsNullOrWhiteSpace(model))
        {
            model = preset?.DefaultModel ?? "default";
        }

        if (provider == "offline")
        {
            return new AiConnectionTestResult
            {
                Success = true,
                LatencyMs = 1,
                Provider = provider,
                Model = "local-engine",
                Reply = "OK: Встроенный интеллектуальный движок LinguaBot готов к работе.",
                Message = "Локальный движок LinguaBot активен (офлайн-режим)."
            };
        }

        // Проверка наличия ключа для провайдеров, которым он обязателен
        if (preset != null && preset.RequiresKey && string.IsNullOrWhiteSpace(apiKey))
        {
            return new AiConnectionTestResult
            {
                Success = false,
                LatencyMs = 0,
                Provider = provider,
                Model = model,
                Error = $"API-ключ для провайдера '{preset.Name}' не указан.",
                Message = $"Введите действующий API-ключ для {preset.Name}."
            };
        }

        var sw = Stopwatch.StartNew();

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Min(12, effective.timeout)));

            if (provider == "gemini")
            {
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    return new AiConnectionTestResult
                    {
                        Success = false,
                        LatencyMs = 0,
                        Provider = provider,
                        Model = model,
                        Error = "API-ключ Google Gemini не указан.",
                        Message = "Введите действующий API-ключ Google Cloud / AI Studio."
                    };
                }

                string endpoint = $"{baseUrl.TrimEnd('/')}/models/{model}:generateContent";
                using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
                req.Headers.Add("x-goog-api-key", apiKey);
                req.Content = JsonContent.Create(new
                {
                    contents = new object[]
                    {
                        new { role = "user", parts = new object[] { new { text = "Reply with 'LinguaBot AI connection successful' in 5 words." } } }
                    },
                    generationConfig = new { temperature = 0.2, maxOutputTokens = 60 }
                });

                using var resp = await _httpClient.SendAsync(req, cts.Token);
                sw.Stop();

                string body = await resp.Content.ReadAsStringAsync(cts.Token);
                if (!resp.IsSuccessStatusCode)
                {
                    string cleanErrMsg = ExtractErrorMessage(body, (int)resp.StatusCode);
                    return new AiConnectionTestResult
                    {
                        Success = false,
                        LatencyMs = sw.ElapsedMilliseconds,
                        Provider = provider,
                        Model = model,
                        Error = cleanErrMsg,
                        Message = $"Ошибка ответа Google Gemini (HTTP {(int)resp.StatusCode}): {cleanErrMsg}"
                    };
                }

                using var doc = JsonDocument.Parse(body);
                string replyText = "";
                if (doc.RootElement.TryGetProperty("candidates", out var cands) && cands.GetArrayLength() > 0)
                {
                    var parts = cands[0].GetProperty("content").GetProperty("parts");
                    if (parts.GetArrayLength() > 0 && parts[0].TryGetProperty("text", out var t))
                    {
                        replyText = t.GetString() ?? "";
                    }
                }

                return new AiConnectionTestResult
                {
                    Success = true,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Provider = provider,
                    Model = model,
                    Reply = replyText.Trim(),
                    Message = $"Соединение с Google Gemini успешно установлено! Задержка: {sw.ElapsedMilliseconds} мс."
                };
            }
            else
            {
                // OpenAI-совместимый эндпоинт (DeepSeek, Groq, OpenAI, OpenRouter, Ollama, vLLM)
                string endpoint = NormalizeOpenAiEndpoint(baseUrl, provider);
                using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);

                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                }

                if (provider == "openrouter")
                {
                    req.Headers.Add("HTTP-Referer", "https://linguabot.app");
                    req.Headers.Add("X-Title", "LinguaBot");
                }

                req.Content = JsonContent.Create(new
                {
                    model = model,
                    messages = new object[]
                    {
                        new { role = "user", content = "Reply with 'LinguaBot AI connection successful' in 5 words." }
                    },
                    temperature = 0.2,
                    max_tokens = 60
                });

                using var resp = await _httpClient.SendAsync(req, cts.Token);
                sw.Stop();

                string body = await resp.Content.ReadAsStringAsync(cts.Token);
                if (!resp.IsSuccessStatusCode)
                {
                    string cleanErrMsg = ExtractErrorMessage(body, (int)resp.StatusCode);
                    return new AiConnectionTestResult
                    {
                        Success = false,
                        LatencyMs = sw.ElapsedMilliseconds,
                        Provider = provider,
                        Model = model,
                        Error = cleanErrMsg,
                        Message = $"Ошибка подключения к {provider} (HTTP {(int)resp.StatusCode}): {cleanErrMsg}"
                    };
                }

                using var doc = JsonDocument.Parse(body);
                string replyText = "";
                if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
                {
                    var msg = choices[0].GetProperty("message");
                    if (msg.TryGetProperty("content", out var c))
                    {
                        if (c.ValueKind == JsonValueKind.String)
                        {
                            replyText = c.GetString() ?? "";
                        }
                        else if (c.ValueKind == JsonValueKind.Array)
                        {
                            var sb = new System.Text.StringBuilder();
                            foreach (var part in c.EnumerateArray())
                            {
                                if (part.ValueKind == JsonValueKind.String) sb.Append(part.GetString());
                                else if (part.ValueKind == JsonValueKind.Object && part.TryGetProperty("text", out var tProp)) sb.Append(tProp.GetString());
                            }
                            replyText = sb.ToString();
                        }
                    }
                }

                return new AiConnectionTestResult
                {
                    Success = true,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Provider = provider,
                    Model = model,
                    Reply = replyText.Trim(),
                    Message = $"Соединение с {provider} успешно установлено! Задержка: {sw.ElapsedMilliseconds} мс."
                };
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogWarning(ex, "AI Connection test failed for {Provider}", provider);
            return new AiConnectionTestResult
            {
                Success = false,
                LatencyMs = sw.ElapsedMilliseconds,
                Provider = provider,
                Model = model,
                Error = ex.Message,
                Message = $"Не удалось подключиться к {provider}: {ex.Message}"
            };
        }
    }

    public Task<string> GenerateReplyAsync(string systemPrompt, string userPrompt, User? user = null, CancellationToken ct = default)
    {
        return GenerateChatReplyAsync(systemPrompt, new List<(string Role, string Content)> { ("user", userPrompt) }, user, ct);
    }

    public async Task<string> GenerateChatReplyAsync(string systemPrompt, List<(string Role, string Content)> history, User? user = null, CancellationToken ct = default)
    {
        var config = ResolveEffectiveConfig(user);
        if (config.provider == "offline" || (string.IsNullOrWhiteSpace(config.apiKey) && config.provider != "ollama" && config.provider != "vllm"))
        {
            return LocalFallbackReply(systemPrompt, history);
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(config.timeout));

            if (config.provider == "gemini")
            {
                var candidateModels = new List<string>();
                string? envGeminiModel = _configuration["Gemini:Model"];
                if (!string.IsNullOrWhiteSpace(envGeminiModel))
                    candidateModels.Add(envGeminiModel.Trim());
                if (!string.IsNullOrWhiteSpace(config.model) && !candidateModels.Contains(config.model, StringComparer.OrdinalIgnoreCase))
                    candidateModels.Add(config.model);

                foreach (var fallback in new[] { "gemini-3.5-flash-lite", "gemini-flash-lite-latest", "gemini-3.1-flash-lite", "gemini-3.5-flash" })
                {
                    if (!candidateModels.Contains(fallback, StringComparer.OrdinalIgnoreCase))
                        candidateModels.Add(fallback);
                }

                var contents = new List<object>();
                foreach (var (role, content) in history)
                {
                    contents.Add(new
                    {
                        role = role.Equals("user", StringComparison.OrdinalIgnoreCase) ? "user" : "model",
                        parts = new object[] { new { text = content } }
                    });
                }

                foreach (var m in candidateModels)
                {
                    try
                    {
                        using var modelCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        modelCts.CancelAfter(TimeSpan.FromSeconds(Math.Min(6, config.timeout)));

                        string endpoint = $"{config.baseUrl.TrimEnd('/')}/models/{m}:generateContent";
                        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
                        req.Headers.Add("x-goog-api-key", config.apiKey);
                        req.Content = JsonContent.Create(new
                        {
                            system_instruction = new { parts = new object[] { new { text = systemPrompt } } },
                            contents = contents,
                            generationConfig = new
                            {
                                temperature = config.temp,
                                maxOutputTokens = 800
                            }
                        });

                        using var resp = await _httpClient.SendAsync(req, modelCts.Token);
                        if (resp.IsSuccessStatusCode)
                        {
                            string body = await resp.Content.ReadAsStringAsync(modelCts.Token);
                            using var doc = JsonDocument.Parse(body);
                            if (doc.RootElement.TryGetProperty("candidates", out var cands) && cands.GetArrayLength() > 0)
                            {
                                var parts = cands[0].GetProperty("content").GetProperty("parts");
                                var sb = new System.Text.StringBuilder();
                                foreach (var p in parts.EnumerateArray())
                                {
                                    if (p.TryGetProperty("text", out var t)) sb.Append(t.GetString());
                                }
                                if (sb.Length > 0) return sb.ToString().Trim();
                            }
                        }
                    }
                    catch
                    {
                        // Попробуем следующую модель
                    }
                }
            }
            else
            {
                // OpenAI-compatible
                string endpoint = NormalizeOpenAiEndpoint(config.baseUrl, config.provider);
                using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);

                if (!string.IsNullOrWhiteSpace(config.apiKey))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.apiKey);
                }

                if (config.provider == "openrouter")
                {
                    req.Headers.Add("HTTP-Referer", "https://linguabot.app");
                    req.Headers.Add("X-Title", "LinguaBot");
                }

                var messages = new List<object>
                {
                    new { role = "system", content = systemPrompt }
                };
                foreach (var (role, content) in history)
                {
                    messages.Add(new
                    {
                        role = role.Equals("assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user",
                        content = content
                    });
                }

                req.Content = JsonContent.Create(new
                {
                    model = config.model,
                    messages = messages,
                    temperature = config.temp,
                    max_tokens = 800
                });

                using var resp = await _httpClient.SendAsync(req, cts.Token);
                if (resp.IsSuccessStatusCode)
                {
                    string body = await resp.Content.ReadAsStringAsync(cts.Token);
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
                    {
                        var msg = choices[0].GetProperty("message");
                        if (msg.TryGetProperty("content", out var c))
                        {
                            string? text = null;
                            if (c.ValueKind == JsonValueKind.String)
                            {
                                text = c.GetString();
                            }
                            else if (c.ValueKind == JsonValueKind.Array)
                            {
                                var sb = new System.Text.StringBuilder();
                                foreach (var part in c.EnumerateArray())
                                {
                                    if (part.ValueKind == JsonValueKind.String) sb.Append(part.GetString());
                                    else if (part.ValueKind == JsonValueKind.Object && part.TryGetProperty("text", out var tProp)) sb.Append(tProp.GetString());
                                }
                                text = sb.ToString();
                            }
                            if (!string.IsNullOrWhiteSpace(text)) return text.Trim();
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI remote generation failed with {Provider}. Falling back to internal engine.", config.provider);
        }

        return LocalFallbackReply(systemPrompt, history);
    }

    public async Task<string> GeneratePlanJsonAsync(string prompt, User? user = null, CancellationToken ct = default)
    {
        string system = "You are an expert AI language curriculum designer. Respond strictly in valid JSON without markdown fences.";
        return await GenerateReplyAsync(system, prompt, user, ct);
    }

    public bool HasLiveAiConfigured(User? user = null)
    {
        var config = ResolveEffectiveConfig(user);
        return config.provider != "offline" &&
               (!string.IsNullOrWhiteSpace(config.apiKey) || config.provider == "ollama" || config.provider == "vllm");
    }

    public async Task<string?> GenerateAdaptiveExercisesJsonAsync(string prompt, User? user = null, CancellationToken ct = default)
    {
        if (!HasLiveAiConfigured(user))
        {
            return null;
        }

        try
        {
            string system = "You are an expert adaptive language tutor. Respond ONLY with a valid JSON array of exercises without markdown fences or extra commentary.";
            string raw = await GenerateReplyAsync(system, prompt, user, ct);
            if (string.IsNullOrWhiteSpace(raw) || !raw.Contains('[') || !raw.Contains(']'))
            {
                return null;
            }
            return raw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI adaptive exercise generation failed; falling back to local pool.");
            return null;
        }
    }

    public async Task<(string word, string translation, string transcription, string context)> TranslateWordAsync(
        string word,
        string fromLang,
        string toLang,
        User? user = null,
        CancellationToken ct = default)
    {
        string cleanWord = (word ?? "").Trim();
        toLang = string.IsNullOrWhiteSpace(toLang) ? "ru" : toLang.Trim();
        var config = ResolveEffectiveConfig(user);

        if (config.provider != "offline" && (!string.IsNullOrWhiteSpace(config.apiKey) || config.provider == "ollama" || config.provider == "vllm") && cleanWord.Length > 0)
        {
            try
            {
                string toLangName = (toLang ?? "ru").Trim().ToLowerInvariant() switch
                {
                    "ru" => "Russian",
                    "en" => "English",
                    "es" => "Spanish",
                    "pl" => "Polish",
                    _ => toLang ?? "Russian"
                };
                string prompt = $"Translate the word or short phrase '{cleanWord}' from '{fromLang}' to '{toLangName}'. Provide natural translation into {toLangName}, phonetic transcription in /.../, and a simple example sentence using it. Respond in strict JSON format: {{\"word\":\"{cleanWord}\",\"translation\":\"...\",\"transcription\":\"/.../\",\"contextPhrase\":\"...\"}} without markdown.";
                string res = await GenerateReplyAsync("You are a concise multilingual dictionary translator. Output strict JSON only.", prompt, user, ct);

                int s = res.IndexOf('{');
                int e = res.LastIndexOf('}');
                if (s >= 0 && e > s)
                {
                    using var doc = JsonDocument.Parse(res.Substring(s, e - s + 1));
                    string tr = doc.RootElement.TryGetProperty("translation", out var trProp) ? trProp.GetString() ?? "" : "";
                    string ph = doc.RootElement.TryGetProperty("transcription", out var phProp) ? phProp.GetString() ?? $"/{cleanWord}/" : $"/{cleanWord}/";
                    string cx = doc.RootElement.TryGetProperty("contextPhrase", out var cxProp) ? cxProp.GetString() ?? "" : "";

                    if (!string.IsNullOrWhiteSpace(tr))
                    {
                        return (cleanWord, tr, ph, cx);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Online translation failed, using local dictionary.");
            }
        }

        return _engine.TranslateWord(cleanWord, fromLang, toLang ?? "ru");
    }

    private static string NormalizeOpenAiEndpoint(string baseUrl, string? provider = null)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) return "https://api.openai.com/v1/chat/completions";
        string trimmed = baseUrl.Trim().TrimEnd('/');
        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = (trimmed.StartsWith("localhost", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("127.0.0.1"))
                ? $"http://{trimmed}"
                : $"https://{trimmed}";
        }

        if (trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            return trimmed;
        if (string.Equals(provider, "ollama", StringComparison.OrdinalIgnoreCase) && !trimmed.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            return $"{trimmed}/v1/chat/completions";
        if (string.Equals(provider, "openai", StringComparison.OrdinalIgnoreCase) && !trimmed.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            return $"{trimmed}/v1/chat/completions";
        if (trimmed.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            return $"{trimmed}/chat/completions";
        return $"{trimmed}/chat/completions";
    }

    private static string ExtractErrorMessage(string responseBody, int statusCode)
    {
        if (string.IsNullOrWhiteSpace(responseBody)) return $"HTTP {statusCode}";
        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (doc.RootElement.TryGetProperty("error", out var errEl))
            {
                if (errEl.ValueKind == JsonValueKind.Object && errEl.TryGetProperty("message", out var msgProp))
                {
                    string? msg = msgProp.GetString();
                    if (!string.IsNullOrWhiteSpace(msg)) return msg.Trim();
                }
                else if (errEl.ValueKind == JsonValueKind.String)
                {
                    string? msg = errEl.GetString();
                    if (!string.IsNullOrWhiteSpace(msg)) return msg.Trim();
                }
            }
            if (doc.RootElement.TryGetProperty("message", out var directMsg))
            {
                string? msg = directMsg.GetString();
                if (!string.IsNullOrWhiteSpace(msg)) return msg.Trim();
            }
        }
        catch { }
        return responseBody.Length > 200 ? responseBody[..200] + "..." : responseBody;
    }

    private string LocalFallbackReply(string systemPrompt, List<(string Role, string Content)> history)
    {
        string raw = history.LastOrDefault(h => h.Role.Equals("user", StringComparison.OrdinalIgnoreCase)).Content ?? "";
        string sys = systemPrompt ?? "";
        string scenario = "introduction";
        string lang = "en";
        string level = "A1-A2";

        if (raw.Contains("Dialogue scenario: "))
        {
            var m = System.Text.RegularExpressions.Regex.Match(raw, @"Dialogue scenario:\s*([^\r\n]+)");
            if (m.Success) scenario = m.Groups[1].Value.Trim();
        }
        else if (sys.Contains("Сценарий:"))
        {
            var m = System.Text.RegularExpressions.Regex.Match(sys, @"Сценарий:\s*([^\.\r\n]+)");
            if (m.Success) scenario = m.Groups[1].Value.Trim();
        }

        if (raw.Contains("Learning language: "))
        {
            var m = System.Text.RegularExpressions.Regex.Match(raw, @"Learning language:\s*([^\r\n]+)");
            if (m.Success) lang = m.Groups[1].Value.Trim();
        }
        else if (sys.Contains("Язык общения:"))
        {
            var m = System.Text.RegularExpressions.Regex.Match(sys, @"Язык общения:[^\(]*\(([a-zA-Z]{2})\)");
            if (m.Success) lang = m.Groups[1].Value.Trim().ToLowerInvariant();
        }

        if (raw.Contains("User level: "))
        {
            var m = System.Text.RegularExpressions.Regex.Match(raw, @"User level:\s*([^\r\n]+)");
            if (m.Success) level = m.Groups[1].Value.Trim();
        }
        else if (sys.Contains("Уровень ученика:"))
        {
            var m = System.Text.RegularExpressions.Regex.Match(sys, @"Уровень ученика:\s*([^\.\r\n]+)");
            if (m.Success) level = m.Groups[1].Value.Trim();
        }

        string lastUser = raw;
        var userMatches = System.Text.RegularExpressions.Regex.Matches(raw, @"User:\s*([^\r\n]+)");
        if (userMatches.Count > 0)
        {
            lastUser = userMatches[^1].Groups[1].Value.Trim();
        }

        int turnCount = Math.Max(1, Math.Max(userMatches.Count, history.Count(h => h.Role.Equals("user", StringComparison.OrdinalIgnoreCase))));
        bool isNoCheatSheet = raw.Contains("NoCheatSheet") || raw.Contains("измененный вопрос") || sys.Contains("NoCheatSheet");
        return _engine.GenerateDialogueReply(scenario, lang, level, lastUser, turnCount, isNoCheatSheet);
    }
}
