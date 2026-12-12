using System.Net;
using System.Text.Json;
using LinguaBot.E2E.Infrastructure;
using Xunit;

namespace LinguaBot.E2E.Tests;

[Trait("Tier", "Tier1")]
public sealed class Tier1_LearningAndNotifTests : IClassFixture<KestrelTestServer>
{
    private readonly KestrelTestServer _server;

    public Tier1_LearningAndNotifTests(KestrelTestServer server)
    {
        _server = server;
    }

    // ==================== F5: Adaptive Exercises & Evaluation ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T1-F5-01")]
    public async Task T1_F5_01_AdaptivePracticeLoadsAcrossAllFourLanguagesAndThreeCategories()
    {
        using var client = _server.CreateApiClient();
        var languages = new[] { "en", "ru", "es", "pl" };
        var categories = new[] { "Grammar", "Vocabulary", "Listening" };
        var levels = new[] { "A1-A2", "B1-B2", "C1" };

        foreach (var lang in languages)
        {
            foreach (var cat in categories)
            {
                // Spot-check all 3 levels for en, and A1-A2/B1-B2/C1 distributed across langs
                foreach (var lvl in levels)
                {
                    var resp = await client.GetAsync($"/api/exercises/practice?category={cat}&level={lvl}&language={lang}");
                    Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

                    var list = resp.Json.EnumerateArray().ToList();
                    Assert.NotEmpty(list);

                    var first = list[0];
                    Assert.Equal(lang, first.GetProperty("languageCode").GetString());
                    Assert.Equal(cat, first.GetProperty("category").GetString());
                    Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("explanation").GetString()));
                    if (cat == "Listening")
                    {
                        Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("audioText").GetString()));
                    }
                }
            }
        }
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T1-F5-02")]
    public async Task T1_F5_02_PracticeTabSwitchingAndAnswerEvaluationInUi()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#practice");
        await browser.WaitForSelectorAsync("#exercises-container .exercise-card");

        foreach (var cat in new[] { "Grammar", "Vocabulary", "Listening" })
        {
            await browser.ClickAsync($".practice-tab[data-category='{cat}']");
            await browser.WaitForConditionAsync($@"(() => {{
                const activeTab = document.querySelector('.practice-tab.active');
                const cards = document.querySelectorAll('#exercises-container .exercise-card');
                if (!activeTab || activeTab.dataset.category !== {JsonSerializer.Serialize(cat)} || cards.length === 0) return false;
                return [...cards].every(c => c.querySelector('.ex-type-badge')?.textContent.toLowerCase().includes({JsonSerializer.Serialize(cat.ToLowerInvariant())}));
            }})()");

            var hasChoice = await browser.EvaluateAsync<bool>("Boolean(document.querySelector('#exercises-container .exercise-card:first-child .ex-choice-btn'))");
            if (hasChoice)
            {
                await browser.ClickAsync("#exercises-container .exercise-card:first-child .ex-choice-btn");
            }
            else
            {
                await browser.FillAsync("#exercises-container .exercise-card:first-child .ex-text-answer", "sample answer");
                await browser.ClickAsync("#exercises-container .exercise-card:first-child .btn-submit-input");
            }

            await browser.WaitForConditionAsync("document.querySelector('#exercises-container .exercise-card:first-child .ex-feedback-box')?.hidden === false");
            var badgeText = await browser.EvaluateAsync<string>("document.querySelector('#exercises-container .exercise-card:first-child .ex-status-badge')?.textContent || ''");
            Assert.True(badgeText.Contains("Решено") || badgeText.Contains("Повторить"), $"Unexpected badge text: '{badgeText}'");
        }

        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T1-F5-03")]
    public async Task T1_F5_03_RemediationExercisesGeneratedFromDialogueErrors()
    {
        using var client = _server.CreateApiClient();
        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "introduction", targetLanguage = "en", level = "A1-A2" });
        Assert.Equal(HttpStatusCode.OK, dlg.StatusCode);
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();

        await client.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "I am work in Moscow.", usedHint = false });
        await client.PostJsonAsync($"/api/dialogues/{sid}/finish");

        var practice = await client.GetAsync("/api/exercises/practice?category=all&level=A1-A2&language=en");
        Assert.Equal(HttpStatusCode.OK, practice.StatusCode);
        var items = practice.Json.EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.Contains(items, ex =>
            (ex.GetProperty("question").GetString() ?? "").Contains("work", StringComparison.OrdinalIgnoreCase) ||
            (ex.GetProperty("explanation").GetString() ?? "").Contains("Present Simple", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T1-F5-04")]
    public async Task T1_F5_04_ExerciseHistoryTracksAttemptsAndMasteredCount()
    {
        using var client = _server.CreateApiClient();
        var prac = await client.GetAsync("/api/exercises/practice?category=Grammar&level=A1-A2&language=en");
        Assert.Equal(HttpStatusCode.OK, prac.StatusCode);
        var exercises = prac.Json.EnumerateArray().Take(2).ToList();
        Assert.Equal(2, exercises.Count);

        foreach (var ex in exercises)
        {
            var solved = await TestDataHelpers.SolveExerciseCorrectlyAsync(client, Guid.Empty, ex);
            Assert.True(solved);
        }

        var hist = await client.GetAsync("/api/exercises/history?language=en");
        Assert.Equal(HttpStatusCode.OK, hist.StatusCode);
        var hJson = hist.Json;
        Assert.True(hJson.GetProperty("total").GetInt32() >= 2);
        Assert.True(hJson.GetProperty("masteredCount").GetInt32() >= 2);

        var firstHist = hJson.GetProperty("exercises").EnumerateArray().First();
        Assert.True(firstHist.GetProperty("attemptsCount").GetInt32() >= 1);
        Assert.False(string.IsNullOrWhiteSpace(firstHist.GetProperty("lastUserAnswer").GetString()));
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T1-F5-05")]
    public async Task T1_F5_05_SessionSpecificExercisesGenerationIsIdempotent()
    {
        using var client = _server.CreateApiClient();
        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en", level = "A1-A2" });
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();
        await client.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "I am want coffee.", usedHint = false });
        await client.PostJsonAsync($"/api/dialogues/{sid}/finish");

        var ex1 = await client.GetAsync($"/api/dialogues/{sid}/exercises");
        var ex2 = await client.GetAsync($"/api/dialogues/{sid}/exercises");

        Assert.Equal(HttpStatusCode.OK, ex1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ex2.StatusCode);

        var ids1 = ex1.Json.EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToList();
        var ids2 = ex2.Json.EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToList();
        Assert.NotEmpty(ids1);
        Assert.Equal(ids1, ids2);
        Assert.All(ex1.Json.EnumerateArray(), e => Assert.Equal(sid, e.GetProperty("sessionId").GetGuid()));
    }

    // ==================== F6: Dictionary, SRS, Daily Plan, Recommendations, Progress & Radar ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T1-F6-01")]
    public async Task T1_F6_01_DictionaryLoadsLanguageFilteredWordsAndCounts()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#dictionary");
        await browser.WaitForSelectorAsync("#dict-lang-filter");

        foreach (var lang in new[] { "en", "pl", "es", "ru", "all" })
        {
            await browser.EvaluateVoidAsync($@"(() => {{
                const sel = document.querySelector('#dict-lang-filter');
                sel.value = {JsonSerializer.Serialize(lang)};
                sel.dispatchEvent(new Event('change', {{ bubbles: true }}));
            }})()");
            await Task.Delay(250);

            var rowCount = await browser.EvaluateAsync<int>("document.querySelectorAll('#dict-list .dict-row').length");
            var totalText = await browser.EvaluateAsync<string>("document.querySelector('#total-words-count').textContent");
            Assert.Equal(rowCount.ToString(), totalText.Trim());
        }

        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T1-F6-02")]
    public async Task T1_F6_02_ClickWordInChatTranslatesAndSavesToDictionary()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForSelectorAsync("#chat-messages .interactive-word");

        var clickedWord = await browser.EvaluateAsync<string>("document.querySelector('#chat-messages .interactive-word').dataset.word");
        await browser.ClickAsync("#chat-messages .interactive-word");
        await browser.WaitForConditionAsync("document.querySelector('#word-modal').hidden === false && !document.querySelector('#word-modal-trans').textContent.includes('Загрузка')");

        await browser.ClickAsync("#btn-save-to-dict");
        await browser.WaitForConditionAsync("document.querySelector('#word-modal').hidden === true");

        var dictJson = await browser.EvaluateAsync<JsonElement>("fetch('/api/dictionary?language=en', { credentials: 'include' }).then(r => r.json())");
        var words = dictJson.GetProperty("words").EnumerateArray().Select(w => w.GetProperty("word").GetString() ?? "").ToList();
        Assert.Contains(words, w => string.Equals(w, clickedWord, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T1-F6-03")]
    public async Task T1_F6_03_ManualAddWordWithAutotranslateAndDelete()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#dictionary");
        await browser.WaitForSelectorAsync("#btn-open-add-word");

        await browser.ClickAsync("#btn-open-add-word");
        await browser.WaitForConditionAsync("document.querySelector('#add-word-modal').hidden === false");

        await browser.FillAsync("#manual-word-input", "umbrella");
        await browser.ClickAsync("#btn-dict-autotranslate");
        await browser.WaitForConditionAsync("document.querySelector('#manual-trans-input').value.trim().length > 0");

        await browser.EvaluateVoidAsync("document.querySelector('#add-word-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelector('#add-word-modal').hidden === true");
        await browser.WaitForSelectorAsync(".btn-delete-dict[data-word='umbrella' i]");

        await browser.ClickAsync(".btn-delete-dict[data-word='umbrella' i]");
        await browser.WaitForConditionAsync("document.querySelector('#confirm-modal').hidden === false");
        await browser.ClickAsync("#confirm-action");
        await browser.WaitForConditionAsync("!document.querySelector('.btn-delete-dict[data-word=\"umbrella\" i]')");
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T1-F6-04")]
    public async Task T1_F6_04_SrsFlashcardsProgressIntervalsToMastered()
    {
        using var client = _server.CreateApiClient();
        var add = await client.PostJsonAsync("/api/dictionary", new
        {
            word = "resilient",
            translation = "устойчивый",
            languageCode = "en"
        });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        var wordId = add.Json.GetProperty("word").GetProperty("id").GetGuid();

        var r1 = await client.PostJsonAsync($"/api/dictionary/{wordId}/review", new { result = "remembered" });
        Assert.Equal(3, r1.Json.GetProperty("repetitionIntervalDays").GetInt32());
        Assert.False(r1.Json.GetProperty("isMastered").GetBoolean());

        var r2 = await client.PostJsonAsync($"/api/dictionary/{wordId}/review", new { result = "remembered" });
        Assert.Equal(7, r2.Json.GetProperty("repetitionIntervalDays").GetInt32());
        Assert.False(r2.Json.GetProperty("isMastered").GetBoolean());

        var r3 = await client.PostJsonAsync($"/api/dictionary/{wordId}/review", new { result = "remembered" });
        Assert.Equal(14, r3.Json.GetProperty("repetitionIntervalDays").GetInt32());
        Assert.True(r3.Json.GetProperty("isMastered").GetBoolean());

        // UI Flashcards flip & review smoke check
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#dictionary");
        await browser.WaitForSelectorAsync("#btn-start-flashcards");
        await browser.ClickAsync("#btn-start-flashcards");
        await browser.WaitForConditionAsync("document.querySelector('#flashcards-modal').hidden === false");
        await browser.ClickAsync("#active-flashcard");
        Assert.True(await browser.EvaluateAsync<bool>("document.querySelector('#card-inner').classList.contains('flipped')"));
        await browser.ClickAsync("#fc-btn-know");
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T1-F6-05")]
    public async Task T1_F6_05_DailyPlanRecommendationsProgressDashboardAndRadarStats()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#today");
        await browser.WaitForConditionAsync("document.querySelectorAll('#daily-steps-list .daily-step-item').length === 4");

        // M2 contract: badge shows real item.source rather than hardcoded Gemini AI in offline mode
        var badgeTexts = await browser.EvaluateAsync<string[]>(
            "[...document.querySelectorAll('#daily-steps-list .badge-gemini')].map(e => e.textContent)");
        Assert.All(badgeTexts, b => Assert.DoesNotContain("Gemini AI", b, StringComparison.OrdinalIgnoreCase));

        await browser.ClickAsync("#daily-steps-list .daily-step-item input[type='checkbox']");
        await browser.WaitForConditionAsync("document.querySelector('#daily-goal-pill').textContent.includes('25%')");

        await browser.ClickAsync(".nav-link[data-page='progress']");
        await browser.WaitForConditionAsync("document.querySelectorAll('#achievements-grid .achievement-badge').length === 6");

        await browser.ClickAsync(".nav-link[data-page='profile']");
        await browser.WaitForConditionAsync("document.querySelectorAll('#language-stats-grid .radar-chart').length === 4");
        Assert.Empty(browser.GetUncaughtErrors());
    }

    // ==================== F7: Notification Subsystem ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T1-F7-01")]
    public async Task T1_F7_01_ProfileExposesAndPersistsReminderScheduleAndTimeZone()
    {
        using var client = _server.CreateApiClient();
        var patch = await client.PatchJsonAsync("/api/profile", new
        {
            remindersEnabled = true,
            remindersTime = "08:30",
            timeZone = "UTC+3"
        });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var pJson = patch.Json;
        Assert.True(pJson.GetProperty("remindersEnabled").GetBoolean());
        Assert.Equal("08:30", pJson.GetProperty("remindersTime").GetString());
        Assert.Equal("UTC+3", pJson.GetProperty("timeZone").GetString());

        var get = await client.GetAsync("/api/profile");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.True(get.Json.GetProperty("remindersEnabled").GetBoolean());
        Assert.Equal("08:30", get.Json.GetProperty("remindersTime").GetString());
        Assert.Equal("UTC+3", get.Json.GetProperty("timeZone").GetString());

        // UI check for M2 profile controls
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#profile");
        await browser.WaitForSelectorAsync("#reminders-enabled");
        var hasTimeCtrl = await browser.EvaluateAsync<bool>(
            "Boolean(document.querySelector('input[name=\"remindersTime\"], #reminders-time'))");
        var hasTzCtrl = await browser.EvaluateAsync<bool>(
            "Boolean(document.querySelector('select[name=\"timeZone\"], input[name=\"timeZone\"], #profile-timezone, #reminders-timezone'))");
        Assert.True(hasTimeCtrl, "Profile UI is missing remindersTime control.");
        Assert.True(hasTzCtrl, "Profile UI is missing timeZone control.");
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T1-F7-02")]
    public async Task T1_F7_02_VapidPublicKeyEndpointReturnsKeyAndStatus()
    {
        using var client = _server.CreateApiClient();
        var resp = await client.GetAsync("/api/notifications/vapid-public-key");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var json = resp.Json;
        Assert.True(json.TryGetProperty("enabled", out var enabledProp));
        Assert.True(json.TryGetProperty("publicKey", out var pkProp));
        Assert.True(enabledProp.GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(pkProp.GetString()));
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T1-F7-03")]
    public async Task T1_F7_03_WebPushSubscribeAndUnsubscribeLifecycle()
    {
        using var client = _server.CreateApiClient();
        await client.GetAsync("/api/profile");

        var sub = await client.PostJsonAsync("/api/notifications/subscribe", new
        {
            endpoint = $"https://push.example.test/sub/{Guid.NewGuid():N}",
            p256dh = "BNcRdreALRFXTkOOUHK1EtK2wtaz5Ry4YfYCA_0QTpQtUbVlUls0VJXg7A8u-Ts1XbjhazAkj7I99e8p8REfXRs",
            auth = "tBHItJI5svbpez7KI4CCXg"
        });
        Assert.Equal(HttpStatusCode.OK, sub.StatusCode);

        var unsub = await client.PostJsonAsync("/api/notifications/unsubscribe", new { });
        Assert.Equal(HttpStatusCode.OK, unsub.StatusCode);
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T1-F7-04")]
    public async Task T1_F7_04_TestNotificationTriggerQueuesPendingAndAcknowledges()
    {
        using var client = _server.CreateApiClient();
        await client.GetAsync("/api/profile");

        var trigger = await client.PostJsonAsync("/api/notifications/test", new { });
        Assert.Equal(HttpStatusCode.OK, trigger.StatusCode);

        var pending = await client.GetAsync("/api/notifications/pending");
        Assert.Equal(HttpStatusCode.OK, pending.StatusCode);

        var items = TestDataHelpers.ExtractNotificationItems(pending.Json);
        Assert.NotEmpty(items);
        var notif = items[0];
        var id = notif.GetProperty("id").GetGuid();
        Assert.False(string.IsNullOrWhiteSpace(notif.GetProperty("type").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(notif.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(notif.GetProperty("body").GetString()));

        var ack = await client.PostJsonAsync($"/api/notifications/{id}/ack");
        Assert.Equal(HttpStatusCode.OK, ack.StatusCode);

        var pendingAfter = await client.GetAsync("/api/notifications/pending");
        Assert.Equal(HttpStatusCode.OK, pendingAfter.StatusCode);
        var afterIds = TestDataHelpers.ExtractNotificationItems(pendingAfter.Json)
            .Select(n => n.GetProperty("id").GetGuid())
            .ToList();
        Assert.DoesNotContain(id, afterIds);
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T1-F7-05")]
    public async Task T1_F7_05_DailyReminderAndProgressTriggersGenerateTypedNotifications()
    {
        using var client = _server.CreateApiClient();
        var pastUtc = DateTime.UtcNow.AddMinutes(-2).ToString("HH:mm");
        var patch = await client.PatchJsonAsync("/api/profile", new
        {
            remindersEnabled = true,
            remindersTime = pastUtc,
            timeZone = "UTC+0"
        });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        // Ensure incomplete daily plan + unlock first_dialogue achievement + add due SRS word
        await client.GetAsync("/api/daily-plan?language=en");
        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();
        await client.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "Hello barista!", usedHint = false });
        await client.PostJsonAsync($"/api/dialogues/{sid}/finish");
        await client.PostJsonAsync("/api/dictionary", new { word = "espresso", translation = "эспрессо", languageCode = "en" });

        // Poll /pending briefly for background scheduler / event triggers
        List<JsonElement> notifications = new();
        for (int i = 0; i < 12; i++)
        {
            var pending = await client.GetAsync("/api/notifications/pending");
            Assert.Equal(HttpStatusCode.OK, pending.StatusCode);
            notifications = TestDataHelpers.ExtractNotificationItems(pending.Json);
            if (notifications.Count > 0) break;
            await Task.Delay(500);
        }

        Assert.NotEmpty(notifications);
        var allowedTypes = new[] { "daily_reminder", "progress_achievement", "progress_streak", "srs_due" };
        Assert.Contains(notifications, n =>
            allowedTypes.Contains(n.GetProperty("type").GetString(), StringComparer.OrdinalIgnoreCase));
    }

    // ==================== F8: AI Settings & TTS ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T1-F8-01")]
    public async Task T1_F8_01_GetAiSettingsReturnsMaskedKeyAndAllPresets()
    {
        await using var devServer = await KestrelTestServer.CreateStartedAsync("Development");
        using var client = devServer.CreateApiClient();

        var resp = await client.GetAsync("/api/settings/ai");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var json = resp.Json;
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("provider").GetString()));
        var presets = json.GetProperty("presets");
        var presetKeys = presets.ValueKind == JsonValueKind.Object
            ? presets.EnumerateObject().Select(p => p.Name.ToLowerInvariant()).ToList()
            : presets.EnumerateArray().Select(p => p.TryGetProperty("id", out var id) ? (id.GetString() ?? "").ToLowerInvariant() : (p.GetString() ?? "").ToLowerInvariant()).ToList();

        foreach (var expected in new[] { "gemini", "deepseek", "groq", "openai", "openrouter", "ollama", "vllm", "custom", "offline" })
        {
            Assert.Contains(expected, presetKeys);
        }
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T1-F8-02")]
    public async Task T1_F8_02_PostAiSettingsSwitchesProviderAndModelToOffline()
    {
        await using var devServer = await KestrelTestServer.CreateStartedAsync("Development");
        using var client = devServer.CreateApiClient();

        var toGemini = await client.PostJsonAsync("/api/settings/ai", new
        {
            provider = "gemini",
            fallbackToLocalEngine = true
        });
        Assert.Equal(HttpStatusCode.OK, toGemini.StatusCode);
        Assert.Equal("gemini", toGemini.Json.GetProperty("provider").GetString());

        var resp = await client.PostJsonAsync("/api/settings/ai", new
        {
            provider = "offline",
            fallbackToLocalEngine = true
        });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var json = resp.Json;
        Assert.Equal("offline", json.GetProperty("provider").GetString());
        Assert.Equal("local-engine", json.GetProperty("model").GetString());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T1-F8-03")]
    public async Task T1_F8_03_PostAiSettingsTestValidatesOfflineProvider()
    {
        await using var devServer = await KestrelTestServer.CreateStartedAsync("Development");
        using var client = devServer.CreateApiClient();

        var resp = await client.PostJsonAsync("/api/settings/ai/test", new
        {
            provider = "offline"
        });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var json = resp.Json;
        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.True(json.GetProperty("latencyMs").GetInt64() >= 0);
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("reply").GetString()));
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T1-F8-04")]
    public async Task T1_F8_04_GetAndPostTtsReturnAudioWavOrStructured503Fallback()
    {
        using var client = _server.CreateApiClient();
        var getResp = await client.GetAsync("/api/tts?text=Hello&lang=en");
        var postResp = await client.PostJsonAsync("/api/tts", new { text = "Hello", lang = "en" });

        foreach (var resp in new[] { getResp, postResp })
        {
            Assert.NotEqual(HttpStatusCode.NotFound, resp.StatusCode);
            Assert.NotEqual(HttpStatusCode.InternalServerError, resp.StatusCode);

            if (resp.StatusCode == HttpStatusCode.OK)
            {
                Assert.Contains("audio/wav", resp.ContentType ?? "", StringComparison.OrdinalIgnoreCase);
                Assert.True(resp.Bytes.Length > 44);
            }
            else
            {
                Assert.Equal(HttpStatusCode.ServiceUnavailable, resp.StatusCode);
                Assert.True(resp.TryGetJson(out var errJson));
                Assert.False(string.IsNullOrWhiteSpace(errJson.GetProperty("error").GetString()));
            }
        }
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T1-F8-05")]
    public async Task T1_F8_05_PracticeListeningAudioButtonTriggersWithoutJsErrors()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#practice");
        await browser.WaitForSelectorAsync(".practice-tab[data-category='Listening']");
        await browser.ClickAsync(".practice-tab[data-category='Listening']");
        await browser.WaitForSelectorAsync(".btn-audio-ex");

        await browser.ClickAsync(".btn-audio-ex");
        await Task.Delay(200);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    // ==================== F9: Offline Mode Contract ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T1-F9-01")]
    public async Task T1_F9_01_BootstrapPreloadsOfflineExercisesWithoutVisitingPracticeTab()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForConditionAsync("Boolean(localStorage.getItem('linguabot_user_id'))");

        await browser.WaitForConditionAsync(@"(() => {
            const uid = localStorage.getItem('linguabot_user_id');
            const raw = localStorage.getItem(`linguabot_offline_exercises_${uid}_en`);
            if (!raw) return false;
            try { return JSON.parse(raw).length > 0; } catch { return false; }
        })()");

        var statusText = await browser.EvaluateAsync<string>("document.querySelector('#offline-storage-status')?.textContent || ''");
        Assert.Contains("Загружено офлайн", statusText);
        Assert.DoesNotContain("(0)", statusText);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T1-F9-02")]
    public async Task T1_F9_02_OfflinePracticeServesCachedExercisesAndShowsHonestFeedback()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#practice");
        await browser.WaitForSelectorAsync("#exercises-container .exercise-card");

        await browser.SetOfflineAsync(true);
        await browser.EvaluateVoidAsync("window.dispatchEvent(new Event('offline'))");

        var hasChoice = await browser.EvaluateAsync<bool>("Boolean(document.querySelector('#exercises-container .exercise-card:first-child .ex-choice-btn'))");
        if (hasChoice)
        {
            await browser.ClickAsync("#exercises-container .exercise-card:first-child .ex-choice-btn");
        }
        else
        {
            await browser.FillAsync("#exercises-container .exercise-card:first-child .ex-text-answer", "offline guess");
            await browser.ClickAsync("#exercises-container .exercise-card:first-child .btn-submit-input");
        }

        await browser.WaitForConditionAsync("document.querySelector('#exercises-container .exercise-card:first-child .ex-feedback-box')?.hidden === false");
        var fbClass = await browser.EvaluateAsync<string>("document.querySelector('#exercises-container .exercise-card:first-child .ex-feedback-box').className");
        Assert.DoesNotContain("correct", fbClass.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        var queueLen = await browser.EvaluateAsync<int>(@"(() => {
            const uid = localStorage.getItem('linguabot_user_id');
            const q = JSON.parse(localStorage.getItem(`linguabot_offline_queue_${uid}`) || '[]');
            return q.filter(i => i.type === 'attempt').length;
        })()");
        Assert.True(queueLen >= 1);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T1-F9-03")]
    public async Task T1_F9_03_OfflineReloadPreservesProfileDailyPlanDictionaryAndRecommendations()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#today");
        await browser.WaitForConditionAsync("document.querySelectorAll('#daily-steps-list .daily-step-item').length === 4");
        await browser.ClickAsync(".nav-link[data-page='dictionary']");
        await browser.WaitForSelectorAsync("#dict-list .dict-row");
        await browser.ClickAsync(".nav-link[data-page='today']");
        await browser.WaitForSelectorAsync("#recommendation-box:not([hidden])");

        await browser.SetOfflineAsync(true);
        await browser.ReloadAsync();
        await browser.WaitForSelectorAsync("#connection-status");

        var connText = await browser.EvaluateAsync<string>("document.querySelector('#conn-text').textContent");
        Assert.Equal("Офлайн", connText.Trim());

        var stepsCount = await browser.EvaluateAsync<int>("document.querySelectorAll('#daily-steps-list .daily-step-item').length");
        Assert.Equal(4, stepsCount);
        var recTopic = await browser.EvaluateAsync<string>("document.querySelector('#rec-topic').textContent");
        Assert.False(string.IsNullOrWhiteSpace(recTopic));

        await browser.ClickAsync(".nav-link[data-page='dictionary']");
        await browser.WaitForSelectorAsync("#dict-list .dict-row");
        Assert.True(await browser.EvaluateAsync<int>("document.querySelectorAll('#dict-list .dict-row').length") > 0);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T1-F9-04")]
    public async Task T1_F9_04_OfflineFlashcardReviewQueuesAndSyncsOnline()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#dictionary");
        await browser.WaitForSelectorAsync("#dict-list .dict-row");

        await browser.SetOfflineAsync(true);
        await browser.EvaluateVoidAsync("window.dispatchEvent(new Event('offline'))");

        await browser.ClickAsync("#btn-start-flashcards");
        await browser.WaitForConditionAsync("document.querySelector('#flashcards-modal').hidden === false");
        await browser.ClickAsync("#fc-btn-know");

        await browser.WaitForConditionAsync(@"(() => {
            const uid = localStorage.getItem('linguabot_user_id');
            const q = JSON.parse(localStorage.getItem(`linguabot_offline_queue_${uid}`) || '[]');
            return q.filter(i => i.type === 'word_review').length >= 1;
        })()");

        await browser.SetOfflineAsync(false);
        await browser.EvaluateVoidAsync("window.dispatchEvent(new Event('online'))");
        await browser.WaitForConditionAsync(@"(() => {
            const uid = localStorage.getItem('linguabot_user_id');
            return !localStorage.getItem(`linguabot_offline_queue_${uid}`);
        })()");
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T1-F9-05")]
    public async Task T1_F9_05_OfflineSyncEvaluatesServerSideAndRecordsAttempt()
    {
        using var client = _server.CreateApiClient();
        var prac = await client.GetAsync("/api/exercises/practice?category=Grammar&level=A1-A2&language=en");
        Assert.Equal(HttpStatusCode.OK, prac.StatusCode);
        var ex = prac.Json.EnumerateArray().First();
        var exId = ex.GetProperty("id").GetGuid();
        var answer = TestDataHelpers.PickExerciseAnswer(ex, wantCorrect: true);

        var sync = await client.PostJsonAsync("/api/offline/sync", new
        {
            attempts = new[]
            {
                new
                {
                    attemptId = Guid.NewGuid(),
                    exerciseId = exId,
                    userAnswer = answer,
                    isCorrect = true,
                    usedHint = false,
                    attemptedAt = DateTime.UtcNow
                }
            },
            wordReviews = Array.Empty<object>()
        });

        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);
        Assert.Equal(1, sync.Json.GetProperty("syncedAttempts").GetInt32());

        var hist = await client.GetAsync("/api/exercises/history?language=en");
        Assert.Equal(HttpStatusCode.OK, hist.StatusCode);
        Assert.True(hist.Json.GetProperty("total").GetInt32() >= 1);
    }
}
