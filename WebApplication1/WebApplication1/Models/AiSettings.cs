namespace LinguaBot.Models;

public class AiSettings
{
    public string Provider { get; set; } = "gemini"; // gemini | openai | deepseek | groq | openrouter | ollama | vllm | custom | offline
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gemini-2.5-flash";
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta";
    public int TimeoutSeconds { get; set; } = 15;
    public double Temperature { get; set; } = 0.7;
    public bool FallbackToLocalEngine { get; set; } = true;
    public bool HasRuntimeOverride { get; set; } = false;

    // Per-provider persistence so switching providers does not lose previously entered keys or settings
    public Dictionary<string, string> ProviderKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> ProviderModels { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> ProviderBaseUrls { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class AiProviderPreset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string DefaultModel { get; set; } = "";
    public List<string> Models { get; set; } = new();
    public string DefaultBaseUrl { get; set; } = "";
    public bool RequiresKey { get; set; } = true;
    public string Description { get; set; } = "";
}

public class AiConnectionTestRequest
{
    public string? Provider { get; set; }
    public string? ApiKey { get; set; }
    public string? Model { get; set; }
    public string? BaseUrl { get; set; }
}

public class AiConnectionTestResult
{
    public bool Success { get; set; }
    public long LatencyMs { get; set; }
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public string? Reply { get; set; }
    public string? Error { get; set; }
    public string Message { get; set; } = "";
}

public class UpdateAiSettingsRequest
{
    public string? Provider { get; set; }
    public string? ApiKey { get; set; }
    public string? Model { get; set; }
    public string? BaseUrl { get; set; }
    public int? TimeoutSeconds { get; set; }
    public double? Temperature { get; set; }
    public bool? FallbackToLocalEngine { get; set; }
    public bool? ClearApiKey { get; set; }
}
