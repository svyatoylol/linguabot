using System.Diagnostics;
using System.Net;
using System.Text.Json;
using LinguaBot.E2E.Infrastructure;
using Xunit;

namespace LinguaBot.E2E.Tests;

[Trait("Tier", "Tier4")]
public sealed class Tier4_RealWorldJourneyTests : IClassFixture<KestrelTestServer>
{
    private readonly KestrelTestServer _server;

    public Tier4_RealWorldJourneyTests(KestrelTestServer server)
    {
        _server = server;
    }

    [Fact]
    [Trait("Tier", "Tier4")]
    [Trait("Feature", "F1")]
    [Trait("Feature", "F3")]
    [Trait("Feature", "F4")]
    [Trait("Feature", "F5")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T4-01")]
    public async Task T4_01_NewTravelerGuestUnderTwoMinuteValueFlow()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        var sw = Stopwatch.StartNew();

        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForSelectorAsync("#start-guest");
        await browser.ClickAsync("#start-guest");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active') && document.querySelectorAll('#chat-messages .chat-row.assistant').length > 0");

        // Turn 1: open hints drawer and close it before submitting
        await browser.ClickAsync("#btn-show-hints");
        await browser.WaitForSelectorAsync(".hint-chip");
        await browser.ClickAsync("#close-hints");
        await browser.FillAsync("#chat-text-input", "Hello! Nice to meet you.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");

        // Turn 2: independent with error "I am work"
        await browser.FillAsync("#chat-text-input", "I am work as an engineer.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 2");
        sw.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromMinutes(2));

        await browser.ClickAsync("#btn-finish-dialogue");
        await browser.WaitForConditionAsync("document.querySelector('#analysis-modal').hidden === false");
        var analysisText = await browser.EvaluateAsync<string>("document.querySelector('#analysis-errors-list').textContent");
        Assert.Contains("I work", analysisText);

        await browser.ClickAsync("#btn-analysis-exercises");
        await browser.WaitForConditionAsync("document.querySelector('#page-practice').classList.contains('active')");
        await browser.WaitForSelectorAsync("#exercises-container .exercise-card");

        // Solve first remediation exercise
        var hasChoice = await browser.EvaluateAsync<bool>("Boolean(document.querySelector('#exercises-container .exercise-card:first-child .ex-choice-btn'))");
        if (hasChoice)
        {
            await browser.ClickAsync("#exercises-container .exercise-card:first-child .ex-choice-btn");
        }
        else
        {
            await browser.FillAsync("#exercises-container .exercise-card:first-child .ex-text-answer", "work");
            await browser.ClickAsync("#exercises-container .exercise-card:first-child .btn-submit-input");
        }
        await browser.WaitForConditionAsync("document.querySelector('#exercises-container .exercise-card:first-child .ex-feedback-box')?.hidden === false");

        await browser.ClickAsync(".nav-link[data-page='progress']");
        await browser.WaitForConditionAsync("document.querySelector('#indep-ratio-text').textContent.includes('50%')");
        var ratio = await browser.EvaluateAsync<string>("document.querySelector('#indep-ratio-text').textContent");
        Assert.Contains("1 своими словами", ratio);
        Assert.Contains("1 с подсказкой", ratio);
        Assert.Equal("1", await browser.EvaluateAsync<string>("document.querySelector('#prog-scenarios').textContent"));

        var firstUnlocked = await browser.EvaluateAsync<bool>(
            "[...document.querySelectorAll('#achievements-grid .achievement-badge.unlocked')].some(b => b.textContent.includes('Первый разговор'))");
        Assert.True(firstUnlocked);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier4")]
    [Trait("Feature", "F2")]
    [Trait("Feature", "F3")]
    [Trait("Feature", "F4")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T4-02")]
    public async Task T4_02_MultiLanguageStudentProgressionEnAndPl()
    {
        var email = TestDataHelpers.UniqueEmail("multilang");
        using var client = _server.CreateApiClient();
        var reg = await client.PostJsonAsync("/api/auth/register", new { name = "Polyglot", email, password = "Password1" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);

        // EN placement test -> B1-B2 (4 basic + 1 inter + 0 adv)
        var ptEn = await client.PostJsonAsync("/api/placement-tests", new { languageCode = "en", forceNew = true });
        var ptEnId = ptEn.Json.GetProperty("id").GetGuid();
        var enQs = ptEn.Json.GetProperty("questions").EnumerateArray().ToList();
        for (int i = 0; i < enQs.Count; i++)
        {
            bool correct = i < 5;
            await client.PostJsonAsync($"/api/placement-tests/{ptEnId}/answers", new
            {
                questionId = enQs[i].GetProperty("id").GetGuid(),
                answer = TestDataHelpers.PickPlacementAnswer(enQs[i], correct)
            });
        }
        var enRes = await client.PostJsonAsync($"/api/placement-tests/{ptEnId}/finish");
        Assert.Equal("B1-B2", enRes.Json.GetProperty("resultLevel").GetString());

        // PL placement test -> C1 (all 12 correct)
        var ptPl = await client.PostJsonAsync("/api/placement-tests", new { languageCode = "pl", forceNew = true });
        var ptPlId = ptPl.Json.GetProperty("id").GetGuid();
        foreach (var q in ptPl.Json.GetProperty("questions").EnumerateArray())
        {
            await client.PostJsonAsync($"/api/placement-tests/{ptPlId}/answers", new
            {
                questionId = q.GetProperty("id").GetGuid(),
                answer = TestDataHelpers.PickPlacementAnswer(q, true)
            });
        }
        var plRes = await client.PostJsonAsync($"/api/placement-tests/{ptPlId}/finish");
        Assert.Equal("C1", plRes.Json.GetProperty("resultLevel").GetString());

        // Verify EN remains B1-B2 while PL is C1
        var stats = await client.GetAsync("/api/profile/stats");
        var langs = stats.Json.GetProperty("languages").EnumerateArray().ToList();
        Assert.Equal(4, langs.Count);
        var enStat = langs.First(l => l.GetProperty("code").GetString() == "en");
        var plStat = langs.First(l => l.GetProperty("code").GetString() == "pl");
        Assert.Equal("B1-B2", enStat.GetProperty("level").GetString());
        Assert.Equal("C1", plStat.GetProperty("level").GetString());

        // Polish cafe dialogue
        var plDlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "pl", level = "C1" });
        Assert.Equal(HttpStatusCode.OK, plDlg.StatusCode);
        var welcome = plDlg.Json.GetProperty("welcomeMessage").GetString() ?? "";
        Assert.True(
            welcome.Contains("Dzień dobry", StringComparison.OrdinalIgnoreCase) ||
            welcome.Contains("kaw", StringComparison.OrdinalIgnoreCase) ||
            welcome.Contains("proszę", StringComparison.OrdinalIgnoreCase),
            $"Expected Polish greeting, got '{welcome}'");
    }

    [Fact]
    [Trait("Tier", "Tier4")]
    [Trait("Feature", "F1")]
    [Trait("Feature", "F2")]
    [Trait("Feature", "F6")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T4-03")]
    public async Task T4_03_NotificationOptInDailyPracticeAndSrsReminderLifecycle()
    {
        var email = TestDataHelpers.UniqueEmail("notif_life");
        using var userA = _server.CreateApiClient();
        await userA.PostJsonAsync("/api/auth/register", new { name = "NotifUser", email, password = "Password1" });

        using var userB = _server.CreateApiClient();
        await userB.PostJsonAsync("/api/auth/register", new { name = "OtherUser", email = TestDataHelpers.UniqueEmail("other"), password = "Password1" });

        var patch = await userA.PatchJsonAsync("/api/profile", new
        {
            remindersEnabled = true,
            remindersTime = DateTime.UtcNow.AddMinutes(-2).ToString("HH:mm"),
            timeZone = "UTC+0"
        });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var vapid = await userA.GetAsync("/api/notifications/vapid-public-key");
        Assert.Equal(HttpStatusCode.OK, vapid.StatusCode);
        Assert.True(vapid.Json.GetProperty("enabled").GetBoolean());

        var sub = await userA.PostJsonAsync("/api/notifications/subscribe", new
        {
            endpoint = $"https://push.example.test/{Guid.NewGuid():N}",
            p256dh = "BNcRdreALRFXTkOOUHK1EtK2wtaz5Ry4YfYCA_0QTpQtUbVlUls0VJXg7A8u-Ts1XbjhazAkj7I99e8p8REfXRs",
            auth = "tBHItJI5svbpez7KI4CCXg"
        });
        Assert.Equal(HttpStatusCode.OK, sub.StatusCode);

        await userA.PostJsonAsync("/api/dictionary", new { word = "itinerary", translation = "маршрут", languageCode = "en" });
        await userA.PostJsonAsync("/api/notifications/test");

        var pendingA = TestDataHelpers.ExtractNotificationItems((await userA.GetAsync("/api/notifications/pending")).Json);
        Assert.NotEmpty(pendingA);

        foreach (var n in pendingA)
        {
            var id = n.GetProperty("id").GetGuid();
            var ack = await userA.PostJsonAsync($"/api/notifications/{id}/ack");
            Assert.Equal(HttpStatusCode.OK, ack.StatusCode);
        }

        var afterAckA = TestDataHelpers.ExtractNotificationItems((await userA.GetAsync("/api/notifications/pending")).Json);
        Assert.Empty(afterAckA);

        var pendingB = TestDataHelpers.ExtractNotificationItems((await userB.GetAsync("/api/notifications/pending")).Json);
        Assert.Empty(pendingB);
    }

    [Fact]
    [Trait("Tier", "Tier4")]
    [Trait("Feature", "F1")]
    [Trait("Feature", "F5")]
    [Trait("Feature", "F6")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T4-04")]
    public async Task T4_04_OfflineCommuterPracticeReloadAndIdempotentResync()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#today");
        await browser.WaitForConditionAsync("document.querySelectorAll('#daily-steps-list .daily-step-item').length === 4");
        await browser.ClickAsync(".nav-link[data-page='dictionary']");
        await browser.WaitForSelectorAsync("#dict-list .dict-row");
        await browser.ClickAsync(".nav-link[data-page='practice']");
        await browser.WaitForSelectorAsync("#exercises-container .exercise-card");

        // Go offline, reload (F5), verify pages remain populated
        await browser.SetOfflineAsync(true);
        await browser.ReloadAsync();
        await browser.WaitForSelectorAsync("#exercises-container .exercise-card");

        // Queue 2 offline exercises (1 right, 1 wrong) + 3 SRS word reviews (same word 3x -> mastered)
        var syncPayloadJson = await browser.EvaluateAsync<string>(@"(() => {
            const ex1 = state.exercises[0];
            const ex2 = state.exercises[1] || state.exercises[0];
            const ans1 = (ex1.options && ex1.options.length) ? ex1.options[0] : 'work';
            const uid = localStorage.getItem('linguabot_user_id');
            const wordId = state.dictionary[0].id;
            const a1 = { type: 'attempt', payload: { attemptId: generateClientGuid(), exerciseId: ex1.id, userAnswer: ans1, isCorrect: true, usedHint: false, attemptedAt: new Date().toISOString() } };
            const a2 = { type: 'attempt', payload: { attemptId: generateClientGuid(), exerciseId: ex2.id, userAnswer: 'WRONG_OFFLINE_ANS', isCorrect: true, usedHint: false, attemptedAt: new Date().toISOString() } };
            const w1 = { type: 'word_review', payload: { wordId, isCorrect: true, usedHint: false } };
            const q = [a1, a2, w1, w1, w1];
            localStorage.setItem(`linguabot_offline_queue_${uid}`, JSON.stringify(q));
            return JSON.stringify({ attempts: [a1.payload, a2.payload], wordReviews: [w1.payload, w1.payload, w1.payload], wordId });
        })()");

        await browser.SetOfflineAsync(false);
        await browser.EvaluateVoidAsync("window.dispatchEvent(new Event('online'))");
        await browser.WaitForConditionAsync(@"(() => {
            const uid = localStorage.getItem('linguabot_user_id');
            return !localStorage.getItem(`linguabot_offline_queue_${uid}`);
        })()");

        // Verify SRS mastered & repeat sync produces 0 new attempts
        using var payloadDoc = JsonDocument.Parse(syncPayloadJson);
        var wordId = payloadDoc.RootElement.GetProperty("wordId").GetString();
        var dictAfter = await browser.EvaluateAsync<JsonElement>("fetch('/api/dictionary?language=en', { credentials: 'include' }).then(r => r.json())");
        var reviewedWord = dictAfter.GetProperty("words").EnumerateArray().First(w => w.GetProperty("id").GetString() == wordId);
        Assert.True(reviewedWord.GetProperty("isMastered").GetBoolean());

        var repeatSync = await browser.EvaluateAsync<JsonElement>($@"(() => {{
            const p = {syncPayloadJson};
            return fetch('/api/offline/sync', {{
                method: 'POST',
                credentials: 'include',
                headers: {{ 'Content-Type': 'application/json' }},
                body: JSON.stringify({{ attempts: p.attempts, wordReviews: [] }})
            }}).then(r => r.json());
        }})()");
        Assert.Equal(0, repeatSync.GetProperty("syncedAttempts").GetInt32());
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier4")]
    [Trait("Feature", "F4")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T4-05")]
    public async Task T4_05_VocabularyAcquisitionToSpacedRepetitionMasteryAndReset()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='business-meeting']");
        await browser.ClickAsync(".scenario-start[data-scenario='business-meeting']");
        await browser.WaitForSelectorAsync("#chat-messages .interactive-word");

        await browser.ClickAsync("#chat-messages .interactive-word");
        await browser.WaitForConditionAsync("document.querySelector('#word-modal').hidden === false && !document.querySelector('#word-modal-trans').textContent.includes('Загрузка')");
        await browser.ClickAsync("#btn-save-to-dict");
        await browser.WaitForConditionAsync("document.querySelector('#word-modal').hidden === true");

        await browser.ClickAsync(".nav-link[data-page='dictionary']");
        await browser.WaitForSelectorAsync("#btn-open-add-word");
        await browser.ClickAsync("#btn-open-add-word");
        await browser.WaitForConditionAsync("document.querySelector('#add-word-modal').hidden === false");
        await browser.FillAsync("#manual-word-input", "deliverable");
        await browser.ClickAsync("#btn-dict-autotranslate");
        await browser.WaitForConditionAsync("document.querySelector('#manual-trans-input').value.trim().length > 0");
        await browser.EvaluateVoidAsync("document.querySelector('#add-word-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelector('#add-word-modal').hidden === true");

        // Fetch deliverable ID via browser session and exercise 3x know -> mastered -> 1x forgot -> reset
        var deliverableId = await browser.EvaluateAsync<string>(@"(async () => {
            const d = await fetch('/api/dictionary?language=en', { credentials: 'include' }).then(r => r.json());
            return d.words.find(w => w.word.toLowerCase() === 'deliverable').id;
        })()");

        for (int i = 0; i < 3; i++)
        {
            await browser.EvaluateVoidAsync($"fetch('/api/dictionary/{deliverableId}/review', {{ method: 'POST', credentials: 'include', headers: {{'Content-Type':'application/json'}}, body: JSON.stringify({{ result: 'remembered' }}) }})");
        }

        await browser.EvaluateVoidAsync("loadDictionary('en')");
        await browser.WaitForConditionAsync("document.querySelector('#dict-list .srs-mastered') !== null");

        await browser.EvaluateVoidAsync($"fetch('/api/dictionary/{deliverableId}/review', {{ method: 'POST', credentials: 'include', headers: {{'Content-Type':'application/json'}}, body: JSON.stringify({{ result: 'forgotten' }}) }})");
        var checkReset = await browser.EvaluateAsync<bool>($@"(async () => {{
            const d = await fetch('/api/dictionary?language=en', {{ credentials: 'include' }}).then(r => r.json());
            return d.words.find(w => w.id === '{deliverableId}').isMastered;
        }})()");
        Assert.False(checkReset);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier4")]
    [Trait("Feature", "F2")]
    [Trait("Feature", "F4")]
    [Trait("Feature", "F6")]
    [Trait("Feature", "F7")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T4-06")]
    public async Task T4_06_MultiUserSecurityPrivacyAndCompleteDataDeletionAudit()
    {
        var emailA = TestDataHelpers.UniqueEmail("secA");
        using var userA = _server.CreateApiClient();
        var regA = await userA.PostJsonAsync("/api/auth/register", new { name = "OwnerA", email = emailA, password = "Password1" });
        var userAId = regA.Json.GetProperty("user").GetProperty("id").GetString()!;

        var dlgA = await userA.PostJsonAsync("/api/dialogues", new { scenarioId = "hotel", targetLanguage = "en" });
        var sidA = dlgA.Json.GetProperty("sessionId").GetGuid();
        var ptA = await userA.PostJsonAsync("/api/placement-tests", new { languageCode = "en", forceNew = true });
        var ptAId = ptA.Json.GetProperty("id").GetGuid();
        var wordA = await userA.PostJsonAsync("/api/dictionary", new { word = "confidential", translation = "конфиденциальный", languageCode = "en" });
        var wordAId = wordA.Json.GetProperty("word").GetProperty("id").GetGuid();
        var recAId = (await userA.GetAsync("/api/recommendations?language=en")).Json.GetProperty("recommendations").EnumerateArray().First().GetProperty("id").GetGuid();
        await userA.PostJsonAsync("/api/notifications/test");
        var notifAId = TestDataHelpers.ExtractNotificationItems((await userA.GetAsync("/api/notifications/pending")).Json)[0].GetProperty("id").GetGuid();

        // Attacker B tries all cross-user & auth bypass vectors
        using var attacker = _server.CreateApiClient();
        await attacker.PostJsonAsync("/api/auth/register", new { name = "AttackerB", email = TestDataHelpers.UniqueEmail("secB"), password = "Password1" });

        // Forged X-User-Id header
        var spoofProfile = await attacker.GetAsync("/api/profile", new Dictionary<string, string> { ["X-User-Id"] = userAId });
        Assert.NotEqual(userAId, spoofProfile.Json.GetProperty("id").GetString());

        // Cross-user IDORs
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.GetAsync($"/api/dialogues/{sidA}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.GetAsync($"/api/placement-tests/{ptAId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.PostJsonAsync($"/api/recommendations/{recAId}/replace", new { newTopic = "Pwned" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.DeleteAsync($"/api/dictionary/{wordAId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.PostJsonAsync($"/api/notifications/{notifAId}/ack")).StatusCode);

        // Unauthorized AI settings in Production
        using var anon = _server.CreateApiClient();
        var aiProbe = await anon.GetAsync("/api/settings/ai");
        Assert.True(aiProbe.StatusCode == HttpStatusCode.Unauthorized || aiProbe.StatusCode == HttpStatusCode.Forbidden);

        // Complete erasure by Owner A
        Assert.Equal(HttpStatusCode.OK, (await userA.DeleteAsync("/api/profile/history")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await userA.DeleteAsync("/api/profile")).StatusCode);

        var postDelete = await userA.GetAsync("/api/profile");
        Assert.NotEqual(userAId, postDelete.Json.GetProperty("id").GetString());
    }
}
