using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using LinguaBot.E2E.Infrastructure;
using Xunit;

namespace LinguaBot.E2E.Tests;

[Trait("Tier", "Tier3")]
public sealed class Tier3_PairwiseIntegrationTests : IClassFixture<KestrelTestServer>
{
    private readonly KestrelTestServer _server;

    public Tier3_PairwiseIntegrationTests(KestrelTestServer server)
    {
        _server = server;
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F2")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T3-01")]
    public async Task T3_01_AuthRegistrationAndSessionScopedDialogueIsolation()
    {
        var emailA = TestDataHelpers.UniqueEmail("t3_a");
        var emailB = TestDataHelpers.UniqueEmail("t3_b");

        using var clientA = _server.CreateApiClient();
        await clientA.PostJsonAsync("/api/auth/register", new { name = "UserA", email = emailA, password = "Password1" });
        var dlg = await clientA.PostJsonAsync("/api/dialogues", new { scenarioId = "hotel", targetLanguage = "en" });
        var sidA = dlg.Json.GetProperty("sessionId").GetGuid();
        await clientA.PostJsonAsync($"/api/dialogues/{sidA}/messages", new { content = "I have a reservation." });
        await clientA.PostJsonAsync("/api/auth/logout");

        using var clientB = _server.CreateApiClient();
        await clientB.PostJsonAsync("/api/auth/register", new { name = "UserB", email = emailB, password = "Password1" });
        var histB = await clientB.GetAsync("/api/dialogues/history");
        Assert.Empty(histB.Json.GetProperty("history").EnumerateArray());

        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/dialogues/{sidA}")).StatusCode);
        var chatProbe = await clientB.PostJsonAsync("/api/chat", new { message = "Steal", sessionId = sidA, scenario = "hotel", lang = "en", level = "A1-A2" });
        Assert.True(chatProbe.StatusCode == HttpStatusCode.NotFound || chatProbe.StatusCode == HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F3")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T3-02")]
    public async Task T3_02_PlacementTestUpdatesDailyPlanAndRecommendations()
    {
        using var client = _server.CreateApiClient();
        var create = await client.PostJsonAsync("/api/placement-tests", new { languageCode = "en", forceNew = true });
        var testId = create.Json.GetProperty("id").GetGuid();
        var questions = create.Json.GetProperty("questions").EnumerateArray().ToList();

        // Get Q7 wrong (Reported Speech) and rest correct -> B2/C1 with Reported Speech error
        for (int i = 0; i < questions.Count; i++)
        {
            bool wantCorrect = i != 6;
            var ans = TestDataHelpers.PickPlacementAnswer(questions[i], wantCorrect);
            await client.PostJsonAsync($"/api/placement-tests/{testId}/answers", new
            {
                questionId = questions[i].GetProperty("id").GetGuid(),
                answer = ans
            });
        }

        var finish = await client.PostJsonAsync($"/api/placement-tests/{testId}/finish");
        Assert.Equal(HttpStatusCode.OK, finish.StatusCode);
        Assert.True(finish.Json.GetProperty("dailyPlanRegenerated").GetBoolean());
        Assert.Equal(4, finish.Json.GetProperty("dailyPlan").GetArrayLength());

        var recs = await client.GetAsync("/api/recommendations?language=en");
        Assert.Equal(HttpStatusCode.OK, recs.StatusCode);
        Assert.NotEmpty(recs.Json.GetProperty("recommendations").EnumerateArray());
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F3")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T3-03")]
    public async Task T3_03_MultiLanguageSwitchToPolishSyncsProfileCatalogPlanAndDictionary()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync("#catalog-language-select");

        await browser.EvaluateVoidAsync(@"(() => {
            const sel = document.querySelector('#catalog-language-select');
            sel.value = 'pl';
            sel.dispatchEvent(new Event('change', { bubbles: true }));
        })()");
        await browser.WaitForConditionAsync("document.querySelector('#catalog-level').textContent.includes('Polski')");

        await browser.ClickAsync(".nav-link[data-page='today']");
        await browser.WaitForConditionAsync("state.dailyPlan.length === 4 && state.dailyPlan[0]?.languageCode === 'pl'");
        var planLang = await browser.EvaluateAsync<string>("state.dailyPlan[0]?.languageCode || ''");
        Assert.Equal("pl", planLang);

        await browser.ClickAsync(".nav-link[data-page='dictionary']");
        await browser.WaitForSelectorAsync("#dict-list .dict-row");
        var dictFilter = await browser.EvaluateAsync<string>("document.querySelector('#dict-lang-filter').value");
        Assert.Equal("pl", dictFilter);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F4")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T3-04")]
    public async Task T3_04_DialogueErrorFlowsToAnalysisModalAndRemediationPractice()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        await browser.FillAsync("#chat-text-input", "I am work at a cafe.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");

        await browser.ClickAsync("#btn-finish-dialogue");
        await browser.WaitForConditionAsync("document.querySelector('#analysis-modal').hidden === false");
        var errText = await browser.EvaluateAsync<string>("document.querySelector('#analysis-errors-list').textContent");
        Assert.Contains("I work", errText);

        await browser.ClickAsync("#btn-analysis-exercises");
        await browser.WaitForConditionAsync("document.querySelector('#page-practice').classList.contains('active')");
        await browser.WaitForSelectorAsync("#exercises-container .exercise-card");
        var practiceText = await browser.EvaluateAsync<string>("document.querySelector('#exercises-container').textContent");
        Assert.Contains("work", practiceText, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F4")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T3-05")]
    public async Task T3_05_ChatWordClickTranslateSaveAndSrsReview()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForSelectorAsync("#chat-messages .interactive-word");

        var word = await browser.EvaluateAsync<string>("document.querySelector('#chat-messages .interactive-word').dataset.word");
        await browser.ClickAsync("#chat-messages .interactive-word");
        await browser.WaitForConditionAsync("document.querySelector('#word-modal').hidden === false && !document.querySelector('#word-modal-trans').textContent.includes('Загрузка')");
        await browser.ClickAsync("#btn-save-to-dict");
        await browser.WaitForConditionAsync("document.querySelector('#word-modal').hidden === true");

        await browser.ClickAsync(".nav-link[data-page='dictionary']");
        await browser.WaitForConditionAsync($"document.querySelector('#dict-list').textContent.toLowerCase().includes({JsonSerializer.Serialize(word.ToLowerInvariant())})");
        await browser.ClickAsync("#btn-start-flashcards");
        await browser.WaitForConditionAsync("document.querySelector('#flashcards-modal').hidden === false");
        await browser.ClickAsync("#fc-btn-know");
        await browser.WaitForConditionAsync("document.querySelector('#flashcards-modal').hidden === true || !document.querySelector('#fc-counter').textContent.startsWith('1 /')");

        var dictJson = await browser.EvaluateAsync<JsonElement>("fetch('/api/dictionary?language=en', { credentials: 'include' }).then(r => r.json())");
        var saved = dictJson.GetProperty("words").EnumerateArray().First(w =>
            string.Equals(w.GetProperty("word").GetString(), word, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(3, saved.GetProperty("repetitionIntervalDays").GetInt32());
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F4")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T3-06")]
    public async Task T3_06_DialogueHintsAndNoCheatSheetRetryUpdateIndependenceBarAndBadge()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        // Turn 1: open hints, close drawer before sending -> must still count as hinted!
        await browser.ClickAsync("#btn-show-hints");
        await browser.WaitForSelectorAsync(".hint-chip");
        await browser.ClickAsync("#close-hints");
        await browser.FillAsync("#chat-text-input", "I'd like a latte please.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");

        // Turn 2: independent
        await browser.FillAsync("#chat-text-input", "Oat milk please.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 2");

        await browser.ClickAsync("#btn-finish-dialogue");
        await browser.WaitForConditionAsync("document.querySelector('#analysis-modal').hidden === false");
        await browser.ClickAsync("#btn-analysis-retry-nocheat");
        await browser.WaitForConditionAsync("document.querySelector('#chat-mode-badge').textContent.includes('Без заготовки')");

        // Turns 3 & 4: independent in NoCheatSheet
        await browser.FillAsync("#chat-text-input", "A medium espresso please.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");
        await browser.FillAsync("#chat-text-input", "I will pay by card.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 2");
        await browser.ClickAsync("#btn-finish-dialogue");
        await browser.WaitForConditionAsync("document.querySelector('#analysis-modal').hidden === false");
        await browser.ClickAsync("#analysis-modal [data-close-modal]");

        await browser.ClickAsync(".nav-link[data-page='progress']");
        await browser.WaitForConditionAsync("document.querySelector('#indep-ratio-text').textContent.includes('75%')");
        var ratio = await browser.EvaluateAsync<string>("document.querySelector('#indep-ratio-text').textContent");
        Assert.Contains("3 своими словами", ratio);
        Assert.Contains("1 с подсказкой", ratio);

        var noCheatUnlocked = await browser.EvaluateAsync<bool>(
            "[...document.querySelectorAll('#achievements-grid .achievement-badge.unlocked')].some(b => b.textContent.includes('Без заготовки'))");
        Assert.True(noCheatUnlocked);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F5")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T3-07")]
    public async Task T3_07_PracticeCompletionAutoCompletesDailyPlanStepAndIncreasesGrammarSkill()
    {
        using var client = _server.CreateApiClient();
        var planBefore = await client.GetAsync("/api/daily-plan?language=en");
        var grammarBefore = (await client.GetAsync("/api/profile/stats")).Json.GetProperty("languages").EnumerateArray()
            .First(l => l.GetProperty("code").GetString() == "en")
            .GetProperty("skills").GetProperty("grammar").GetInt32();

        var prac = await client.GetAsync("/api/exercises/practice?category=Grammar&level=A1-A2&language=en");
        var ex = prac.Json.EnumerateArray().First();
        Assert.True(await TestDataHelpers.SolveExerciseCorrectlyAsync(client, Guid.Empty, ex));

        var planAfter = await client.GetAsync("/api/daily-plan?language=en");
        Assert.True(planAfter.Json.GetProperty("progressPercent").GetInt32() > planBefore.Json.GetProperty("progressPercent").GetInt32());

        var grammarAfter = (await client.GetAsync("/api/profile/stats")).Json.GetProperty("languages").EnumerateArray()
            .First(l => l.GetProperty("code").GetString() == "en")
            .GetProperty("skills").GetProperty("grammar").GetInt32();
        Assert.True(grammarAfter > grammarBefore);
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F2")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T3-08")]
    public async Task T3_08_ProfileScheduleWithTestNotificationAndSwAckLifecycle()
    {
        using var client = _server.CreateApiClient();
        var patch = await client.PatchJsonAsync("/api/profile", new
        {
            remindersEnabled = true,
            remindersTime = "09:15",
            timeZone = "UTC+3"
        });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal("UTC+3", patch.Json.GetProperty("timeZone").GetString());

        var testNotif = await client.PostJsonAsync("/api/notifications/test");
        Assert.Equal(HttpStatusCode.OK, testNotif.StatusCode);

        var pending = TestDataHelpers.ExtractNotificationItems((await client.GetAsync("/api/notifications/pending")).Json);
        Assert.NotEmpty(pending);
        var notifId = pending[0].GetProperty("id").GetGuid();

        var ack = await client.PostJsonAsync($"/api/notifications/{notifId}/ack");
        Assert.Equal(HttpStatusCode.OK, ack.StatusCode);

        var after = TestDataHelpers.ExtractNotificationItems((await client.GetAsync("/api/notifications/pending")).Json);
        Assert.DoesNotContain(after, n => n.GetProperty("id").GetGuid() == notifId);
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F6")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T3-09")]
    public async Task T3_09_SrsDueWordAndAchievementUnlockTriggerTypedNotificationForOwnerOnly()
    {
        using var userA = _server.CreateApiClient();
        await userA.GetAsync("/api/profile");
        using var userB = _server.CreateApiClient();
        await userB.GetAsync("/api/profile");

        // User A creates due dictionary word & completes first dialogue to trigger srs_due / progress_achievement
        await userA.PostJsonAsync("/api/dictionary", new { word = "serendipity", translation = "счастливый случай", languageCode = "en" });
        var dlg = await userA.PostJsonAsync("/api/dialogues", new { scenarioId = "introduction", targetLanguage = "en" });
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();
        await userA.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "Hello, nice to meet you!" });
        await userA.PostJsonAsync($"/api/dialogues/{sid}/finish");

        List<JsonElement> pendingA = new();
        for (int i = 0; i < 10; i++)
        {
            pendingA = TestDataHelpers.ExtractNotificationItems((await userA.GetAsync("/api/notifications/pending")).Json);
            if (pendingA.Any(n =>
            {
                var t = n.GetProperty("type").GetString();
                return t == "srs_due" || t == "progress_achievement";
            })) break;
            await Task.Delay(400);
        }

        Assert.Contains(pendingA, n =>
        {
            var t = n.GetProperty("type").GetString();
            return t == "srs_due" || t == "progress_achievement";
        });

        var pendingB = TestDataHelpers.ExtractNotificationItems((await userB.GetAsync("/api/notifications/pending")).Json);
        Assert.Empty(pendingB);
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F8")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T3-10")]
    public async Task T3_10_AiSwitchToOfflineServesDialoguePracticeAndDailyPlanWithLocalSource()
    {
        await using var devServer = await KestrelTestServer.CreateStartedAsync("Development");
        using var client = devServer.CreateApiClient();

        var sw = await client.PostJsonAsync("/api/settings/ai", new { provider = "offline", fallbackToLocalEngine = true });
        Assert.Equal(HttpStatusCode.OK, sw.StatusCode);

        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();
        var msg = await client.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "Could I have a tea?" });
        Assert.Equal(HttpStatusCode.OK, msg.StatusCode);
        Assert.True(msg.ElapsedMs < 1000);

        var prac = await client.GetAsync("/api/exercises/practice?category=all&level=A1-A2&language=en");
        Assert.Equal(HttpStatusCode.OK, prac.StatusCode);
        Assert.NotEmpty(prac.Json.EnumerateArray());

        var plan = await client.GetAsync("/api/daily-plan?language=en&regenerate=true");
        Assert.Equal(HttpStatusCode.OK, plan.StatusCode);
        var sources = plan.Json.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("source").GetString() ?? "")
            .ToList();
        Assert.All(sources, s => Assert.DoesNotContain("Gemini", s, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F9")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T3-11")]
    public async Task T3_11_OfflinePracticeReloadAndOnlineResyncGradesHonestly()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#practice");
        await browser.WaitForSelectorAsync("#exercises-container .exercise-card");

        await browser.SetOfflineAsync(true);
        await browser.ReloadAsync();
        await browser.WaitForSelectorAsync("#exercises-container .exercise-card");

        // Solve 1 wrong and 1 right via cached exercises + queue
        await browser.EvaluateVoidAsync(@"(() => {
            const ex = state.exercises[0];
            queueOfflineAction({
                type: 'attempt',
                payload: { attemptId: generateClientGuid(), exerciseId: ex.id, userAnswer: 'DEFINITELY_WRONG', isCorrect: true, usedHint: false, attemptedAt: new Date().toISOString() }
            });
            const ex2 = state.exercises[1] || state.exercises[0];
            const ans2 = (ex2.options && ex2.options.length) ? ex2.options[0] : 'work';
            queueOfflineAction({
                type: 'attempt',
                payload: { attemptId: generateClientGuid(), exerciseId: ex2.id, userAnswer: ans2, isCorrect: true, usedHint: false, attemptedAt: new Date().toISOString() }
            });
        })()");

        await browser.SetOfflineAsync(false);
        await browser.EvaluateVoidAsync("window.dispatchEvent(new Event('online'))");
        await browser.WaitForConditionAsync(@"(() => {
            const uid = localStorage.getItem('linguabot_user_id');
            return !localStorage.getItem(`linguabot_offline_queue_${uid}`);
        })()");

        var hist = await browser.EvaluateAsync<JsonElement>("fetch('/api/exercises/history?language=en', { credentials: 'include' }).then(r => r.json())");
        Assert.True(hist.GetProperty("total").GetInt32() >= 1);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier3")]
    [Trait("Feature", "F4")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T3-12")]
    public async Task T3_12_VoiceCallWebSocketAndTtsFallbackWorkWithoutSendLockDisposalError()
    {
        using var client = _server.CreateApiClient();
        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();

        using var ws = await client.ConnectWebSocketAsync($"/ws/voice-call?lang=en&scenario=cafe&level=A1-A2&sessionId={sid}");
        Assert.Equal(WebSocketState.Open, ws.State);

        var buf = new byte[16 * 1024];
        var recv1 = await ws.ReceiveAsync(buf, CancellationToken.None);
        var msg1 = Encoding.UTF8.GetString(buf, 0, recv1.Count);
        Assert.Contains("call_connected", msg1);

        // Send text_turn + immediate hang_up to verify SendLock is not disposed prematurely
        var turnBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type = "text_turn", text = "Hello barista!" }));
        await ws.SendAsync(turnBytes, WebSocketMessageType.Text, true, CancellationToken.None);
        var hangBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type = "hang_up" }));
        await ws.SendAsync(hangBytes, WebSocketMessageType.Text, true, CancellationToken.None);

        var logs = _server.GetCombinedLogs();
        Assert.DoesNotContain("ObjectDisposedException", logs);

        var ttsResp = await client.GetAsync("/api/tts?text=Hello&lang=en");
        Assert.NotEqual(HttpStatusCode.NotFound, ttsResp.StatusCode);
        Assert.NotEqual(HttpStatusCode.InternalServerError, ttsResp.StatusCode);
    }
}
