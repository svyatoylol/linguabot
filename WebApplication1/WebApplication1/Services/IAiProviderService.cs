using LinguaBot.Models;

namespace LinguaBot.Services;

public interface IAiProviderService
{
    AiSettings GetCurrentSettings();
    void UpdateSettings(UpdateAiSettingsRequest request);
    IReadOnlyList<AiProviderPreset> GetAvailablePresets();
    Task<AiConnectionTestResult> TestConnectionAsync(AiConnectionTestRequest request, CancellationToken ct = default);
    Task<string> GenerateReplyAsync(string systemPrompt, string userPrompt, User? user = null, CancellationToken ct = default);
    Task<string> GenerateChatReplyAsync(string systemPrompt, List<(string Role, string Content)> history, User? user = null, CancellationToken ct = default);
    Task<string> GeneratePlanJsonAsync(string prompt, User? user = null, CancellationToken ct = default);
    bool HasLiveAiConfigured(User? user = null);
    Task<string?> GenerateAdaptiveExercisesJsonAsync(string prompt, User? user = null, CancellationToken ct = default);
    Task<(string word, string translation, string transcription, string context)> TranslateWordAsync(string word, string fromLang, string toLang, User? user = null, CancellationToken ct = default);
}
