using LinguaBot.Models;
using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class AiSettingsEndpoints
{
    public static void MapAiSettingsEndpoints(this WebApplication app)
    {
        // 1. Получение текущих настроек ИИ и каталога пресетов
        app.MapGet("/api/settings/ai", (IAiProviderService aiService) =>
        {
            var s = aiService.GetCurrentSettings();
            string maskedKey = MaskApiKey(s.ApiKey);

            var savedProviders = s.ProviderKeys?
                .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
                .Select(kv => kv.Key.ToLowerInvariant())
                .ToList() ?? new List<string>();
            if (!string.IsNullOrWhiteSpace(s.ApiKey) && !savedProviders.Contains(s.Provider.ToLowerInvariant()))
            {
                savedProviders.Add(s.Provider.ToLowerInvariant());
            }

            return Results.Ok(new
            {
                provider = s.Provider,
                apiKey = maskedKey,
                hasApiKey = !string.IsNullOrWhiteSpace(s.ApiKey),
                model = s.Model,
                baseUrl = s.BaseUrl,
                timeoutSeconds = s.TimeoutSeconds,
                temperature = s.Temperature,
                fallbackToLocalEngine = s.FallbackToLocalEngine,
                presets = aiService.GetAvailablePresets(),
                savedProviders
            });
        });

        // 2. Обновление настроек ИИ (переключение провайдера, модели, ключа, baseUrl)
        app.MapPost("/api/settings/ai", (UpdateAiSettingsRequest request, IAiProviderService aiService) =>
        {
            aiService.UpdateSettings(request);
            var updated = aiService.GetCurrentSettings();

            return Results.Ok(new
            {
                message = "Настройки ИИ успешно сохранены и применены в реальном времени.",
                provider = updated.Provider,
                apiKey = MaskApiKey(updated.ApiKey),
                hasApiKey = !string.IsNullOrWhiteSpace(updated.ApiKey),
                model = updated.Model,
                baseUrl = updated.BaseUrl,
                timeoutSeconds = updated.TimeoutSeconds,
                temperature = updated.Temperature,
                fallbackToLocalEngine = updated.FallbackToLocalEngine
            });
        });

        // 3. Экспресс-тестирование подключения к выбранному провайдеру ИИ с замером latency
        app.MapPost("/api/settings/ai/test", async (AiConnectionTestRequest request, IAiProviderService aiService, CancellationToken ct) =>
        {
            var result = await aiService.TestConnectionAsync(request, ct);
            return Results.Ok(result);
        });
    }

    private static string MaskApiKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        string trimmed = key.Trim();
        if (trimmed.Length <= 8) return "••••••••";
        return $"{trimmed[..4]}...{trimmed[^4..]}";
    }
}
