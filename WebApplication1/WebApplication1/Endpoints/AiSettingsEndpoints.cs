using System.Net;
using System.Security.Cryptography;
using System.Text;
using LinguaBot.Models;
using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class AiSettingsEndpoints
{
    public static void MapAiSettingsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/settings/ai")
            .AddEndpointFilter(async (efiContext, next) =>
            {
                var ctx = efiContext.HttpContext;
                var config = ctx.RequestServices.GetRequiredService<IConfiguration>();
                var store = ctx.RequestServices.GetRequiredService<LinguaDataStore>();

                if (IsAuthorized(ctx, config, store))
                {
                    return await next(efiContext);
                }

                return Results.Json(
                    new { error = "Доступ запрещён. Требуются права администратора или локальный доступ." },
                    statusCode: StatusCodes.Status403Forbidden);
            });

        // 1. Получение текущих настроек ИИ и каталога пресетов
        group.MapGet("", (IAiProviderService aiService) =>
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
        group.MapPost("", (UpdateAiSettingsRequest request, IAiProviderService aiService) =>
        {
            if (request == null)
            {
                return Results.BadRequest(new { error = "Некорректный запрос настроек ИИ." });
            }

            if (!IsValidProvider(request.Provider, aiService))
            {
                return Results.BadRequest(new { error = $"Неподдерживаемый AI-провайдер: '{request.Provider}'." });
            }

            if (!IsValidHttpBaseUrl(request.BaseUrl))
            {
                return Results.BadRequest(new { error = "BaseUrl должен быть корректным URL со схемой http или https." });
            }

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
        group.MapPost("/test", async (AiConnectionTestRequest request, IAiProviderService aiService, CancellationToken ct) =>
        {
            if (request == null)
            {
                return Results.BadRequest(new { error = "Некорректный запрос тестирования ИИ." });
            }

            if (!IsValidProvider(request.Provider, aiService))
            {
                return Results.BadRequest(new { error = $"Неподдерживаемый AI-провайдер: '{request.Provider}'." });
            }

            if (!IsValidHttpBaseUrl(request.BaseUrl))
            {
                return Results.BadRequest(new { error = "BaseUrl должен быть корректным URL со схемой http или https." });
            }

            var result = await aiService.TestConnectionAsync(request, ct);
            return Results.Ok(result);
        });
    }

    private static bool IsAuthorized(HttpContext ctx, IConfiguration config, LinguaDataStore store)
    {
        var configuredAdminKey = config["Admin:ApiKey"];
        if (string.IsNullOrWhiteSpace(configuredAdminKey))
        {
            configuredAdminKey = Environment.GetEnvironmentVariable("ADMIN_API_KEY");
        }

        if (!string.IsNullOrWhiteSpace(configuredAdminKey))
        {
            string? providedKey = null;
            if (ctx.Request.Headers.TryGetValue("X-Admin-Key", out var adminKeyHeader))
            {
                providedKey = adminKeyHeader.FirstOrDefault();
            }
            else if (ctx.Request.Headers.TryGetValue("Authorization", out var authHeader))
            {
                var authVal = authHeader.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(authVal) &&
                    authVal.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    providedKey = authVal["Bearer ".Length..].Trim();
                }
            }

            if (!string.IsNullOrWhiteSpace(providedKey))
            {
                var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(configuredAdminKey.Trim()));
                var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(providedKey.Trim()));
                if (CryptographicOperations.FixedTimeEquals(expectedHash, providedHash))
                {
                    return true;
                }
            }
        }

        // Direct non-proxied localhost access (Development only)
        var env = ctx.RequestServices.GetRequiredService<IWebHostEnvironment>();
        if (env.IsDevelopment() &&
            !ctx.Request.Headers.ContainsKey("X-Forwarded-For") &&
            (ctx.Connection.RemoteIpAddress == null || IPAddress.IsLoopback(ctx.Connection.RemoteIpAddress)))
        {
            return true;
        }

        // Authenticated admin user
        var user = AuthEndpoints.TryGetCurrentUser(ctx, store);
        if (user != null && string.Equals(user.Role, "admin", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static bool IsValidProvider(string? provider, IAiProviderService aiService)
    {
        if (string.IsNullOrWhiteSpace(provider)) return true;
        var clean = provider.Trim();
        if (string.Equals(clean, "custom", StringComparison.OrdinalIgnoreCase)) return true;
        return aiService.GetAvailablePresets()
            .Any(p => string.Equals(p.Id, clean, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsValidHttpBaseUrl(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) return true;
        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;

        string host = uri.DnsSafeHost.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(host) || host == "localhost" || host.EndsWith(".local", StringComparison.Ordinal) || !host.Contains('.'))
            return false;

        if (IPAddress.TryParse(host, out var ip))
        {
            if (IPAddress.IsLoopback(ip)) return false;
            var bytes = ip.GetAddressBytes();
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && bytes.Length == 4)
            {
                if (bytes[0] == 10 || bytes[0] == 127 ||
                    (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                    (bytes[0] == 192 && bytes[1] == 168) ||
                    (bytes[0] == 169 && bytes[1] == 254))
                    return false;
            }
            else if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (bytes.Length > 0 && (bytes[0] & 0xFE) == 0xFC))
                    return false;
            }
        }
        return true;
    }

    private static string MaskApiKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        string trimmed = key.Trim();
        if (trimmed.Length <= 8) return "••••••••";
        return $"{trimmed[..4]}...{trimmed[^4..]}";
    }
}
