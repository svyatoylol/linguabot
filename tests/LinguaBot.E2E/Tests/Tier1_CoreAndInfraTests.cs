using System.Net;
using System.Text.Json;
using LinguaBot.E2E.Infrastructure;
using Xunit;

namespace LinguaBot.E2E.Tests;

[Trait("Tier", "Tier1")]
public sealed class Tier1_CoreAndInfraTests : IClassFixture<KestrelTestServer>
{
    private readonly KestrelTestServer _server;

    public Tier1_CoreAndInfraTests(KestrelTestServer server)
    {
        _server = server;
    }

    // ==================== F1: Health, Static SPA, PWA, SW, Nav & Theme ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T1-F1-01")]
    public async Task T1_F1_01_HealthEndpointReturnsHealthyMetadata()
    {
        using var client = _server.CreateApiClient();
        var resp = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = resp.Json;
        Assert.Equal("healthy", json.GetProperty("status").GetString());
        Assert.Equal("LinguaBot", json.GetProperty("product").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("version").GetString()));
        Assert.True(DateTime.TryParse(json.GetProperty("time").GetString(), out _));
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T1-F1-02")]
    public async Task T1_F1_02_RootSpaHtmlAndCriticalAssetsLoad()
    {
        using var client = _server.CreateApiClient();
        var htmlResp = await client.GetAsync("/");
        var jsResp = await client.GetAsync("/app.js?v=24");
        var cssResp = await client.GetAsync("/styles.css?v=24");

        Assert.Equal(HttpStatusCode.OK, htmlResp.StatusCode);
        Assert.Equal(HttpStatusCode.OK, jsResp.StatusCode);
        Assert.Equal(HttpStatusCode.OK, cssResp.StatusCode);

        Assert.Contains("id=\"page-today\"", htmlResp.Body);
        Assert.Contains("id=\"page-catalog\"", htmlResp.Body);
        Assert.Contains("id=\"page-chat\"", htmlResp.Body);
        Assert.Contains("id=\"page-practice\"", htmlResp.Body);
        Assert.Contains("id=\"page-dictionary\"", htmlResp.Body);
        Assert.Contains("id=\"page-progress\"", htmlResp.Body);
        Assert.Contains("id=\"page-profile\"", htmlResp.Body);
        Assert.Contains("<link rel=\"manifest\" href=\"/manifest.json\"", htmlResp.Body);
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T1-F1-03")]
    public async Task T1_F1_03_PwaManifestAndBothIconsResolve()
    {
        using var client = _server.CreateApiClient();
        var manifestResp = await client.GetAsync("/manifest.json");
        var icon192 = await client.GetAsync("/icon-192.png");
        var icon512 = await client.GetAsync("/icon-512.png");

        Assert.Equal(HttpStatusCode.OK, manifestResp.StatusCode);
        var manifest = manifestResp.Json;
        Assert.Equal("/#today", manifest.GetProperty("start_url").GetString());
        Assert.Equal("standalone", manifest.GetProperty("display").GetString());

        Assert.Equal(HttpStatusCode.OK, icon192.StatusCode);
        Assert.Contains("image/png", icon192.ContentType ?? "", StringComparison.OrdinalIgnoreCase);
        Assert.True(icon192.Bytes.Length > 100);

        Assert.Equal(HttpStatusCode.OK, icon512.StatusCode);
        Assert.Contains("image/png", icon512.ContentType ?? "", StringComparison.OrdinalIgnoreCase);
        Assert.True(icon512.Bytes.Length > 100);
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T1-F1-04")]
    public async Task T1_F1_04_ServiceWorkerRegistersAndDefinesLifecycleAndPushHandlers()
    {
        using var client = _server.CreateApiClient();
        var swResp = await client.GetAsync("/service-worker.js");
        Assert.Equal(HttpStatusCode.OK, swResp.StatusCode);

        var swCode = swResp.Body;
        Assert.Contains("install", swCode);
        Assert.Contains("activate", swCode);
        Assert.Contains("fetch", swCode);
        // M2 contract assertions: SW must cache manifest icons and handle push + notificationclick
        Assert.Contains("/icon-192.png", swCode);
        Assert.Contains("/icon-512.png", swCode);
        Assert.Contains("push", swCode);
        Assert.Contains("notificationclick", swCode);

        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForConditionAsync("'serviceWorker' in navigator");
        var swRegistered = await browser.EvaluateAsync<bool>(
            "(async () => { const reg = await navigator.serviceWorker.getRegistration(); return Boolean(reg || await navigator.serviceWorker.ready); })()");
        Assert.True(swRegistered);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T1-F1-05")]
    public async Task T1_F1_05_SpaNavigationAndThemePersistenceAcrossReload()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForSelectorAsync(".nav-link[data-page='catalog']");

        await browser.ClickAsync(".nav-link[data-page='catalog']");
        await browser.WaitForConditionAsync("window.location.hash === '#catalog'");
        var catalogActive = await browser.EvaluateAsync<bool>("document.querySelector('#page-catalog').classList.contains('active')");
        Assert.True(catalogActive);

        var initialTheme = await browser.EvaluateAsync<string>("document.documentElement.getAttribute('data-theme')");
        await browser.ClickAsync("#theme-toggle");
        var switchedTheme = await browser.EvaluateAsync<string>("document.documentElement.getAttribute('data-theme')");
        Assert.NotEqual(initialTheme, switchedTheme);
        Assert.Equal(switchedTheme, await browser.EvaluateAsync<string>("localStorage.getItem('linguabot_theme')"));

        await browser.ReloadAsync();
        await browser.WaitForSelectorAsync("#page-catalog");
        Assert.Equal(switchedTheme, await browser.EvaluateAsync<string>("document.documentElement.getAttribute('data-theme')"));
        Assert.Empty(browser.GetUncaughtErrors());
    }

    // ==================== F2: Auth & Profile ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T1-F2-01")]
    public async Task T1_F2_01_GuestAutoProvisioningSetsHttpOnlySameSiteLaxCookie()
    {
        using var client = _server.CreateApiClient();
        var resp = await client.GetAsync("/api/profile");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = resp.Json;
        Assert.True(Guid.TryParse(json.GetProperty("id").GetString(), out var guestId));
        Assert.NotEqual(Guid.Empty, guestId);

        Assert.NotEmpty(resp.SetCookieHeaders);
        var cookieHeader = string.Join("; ", resp.SetCookieHeaders);
        Assert.Contains("linguabot_guest=", cookieHeader);
        Assert.Contains("httponly", cookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookieHeader, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T1-F2-02")]
    public async Task T1_F2_02_EmailRegistrationCreatesAccountAndPersistsProfileInUi()
    {
        var email = TestDataHelpers.UniqueEmail("reg");
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForSelectorAsync("#open-auth");

        await browser.ClickAsync("#open-auth");
        await browser.WaitForSelectorAsync(".auth-tab[data-auth-mode='register']", requireVisible: true);
        await browser.ClickAsync(".auth-tab[data-auth-mode='register']");

        await browser.FillAsync("#auth-form input[name='name']", "Alice E2E");
        await browser.FillAsync("#auth-login-input", email);
        await browser.FillAsync("#auth-form input[name='password']", "Secret123");
        await browser.EvaluateVoidAsync("document.querySelector('#auth-form').requestSubmit()");

        await browser.WaitForConditionAsync("document.querySelector('#auth-modal').hidden === true");
        await browser.WaitForConditionAsync($"document.querySelector('#profile-summary-email').textContent.includes({JsonSerializer.Serialize(email)})");

        var loginAction = await browser.EvaluateAsync<string>("document.querySelector('#profile-login').dataset.action");
        Assert.Equal("logout", loginAction);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T1-F2-03")]
    public async Task T1_F2_03_LoginByEmailAndUsernameSucceedsAfterLogout()
    {
        var email = TestDataHelpers.UniqueEmail("login");
        var username = $"User_{Guid.NewGuid():N}"[..14];

        using var client = _server.CreateApiClient();
        var reg = await client.PostJsonAsync("/api/auth/register", new { name = username, email, password = "PassWord99" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
        var userId = reg.Json.GetProperty("user").GetProperty("id").GetString();

        var logout = await client.PostJsonAsync("/api/auth/logout");
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);

        var loginEmail = await client.PostJsonAsync("/api/auth/login", new { email, password = "PassWord99" });
        Assert.Equal(HttpStatusCode.OK, loginEmail.StatusCode);
        Assert.Equal(userId, loginEmail.Json.GetProperty("user").GetProperty("id").GetString());
        Assert.NotEmpty(loginEmail.SetCookieHeaders);

        await client.PostJsonAsync("/api/auth/logout");
        var loginUser = await client.PostJsonAsync("/api/auth/login", new { email = username, password = "PassWord99" });
        Assert.Equal(HttpStatusCode.OK, loginUser.StatusCode);
        Assert.Equal(userId, loginUser.Json.GetProperty("user").GetProperty("id").GetString());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T1-F2-04")]
    public async Task T1_F2_04_PhoneOtpSendCodeAndValidCodeVerifyFlow()
    {
        // Demo OTP flow requires Development or configured SMS provider
        await using var devServer = await KestrelTestServer.CreateStartedAsync("Development");
        var phone = TestDataHelpers.UniquePhone();
        using var client = devServer.CreateApiClient();

        var sendResp = await client.PostJsonAsync("/api/auth/phone/send-code", new { phone });
        Assert.Equal(HttpStatusCode.OK, sendResp.StatusCode);
        var msg = sendResp.Json.GetProperty("message").GetString();
        var code = TestDataHelpers.ExtractOtpCodeFromMessage(msg) ?? "1234";

        var verifyResp = await client.PostJsonAsync("/api/auth/phone/verify", new { phone, code });
        Assert.Equal(HttpStatusCode.OK, verifyResp.StatusCode);
        Assert.Equal(phone, verifyResp.Json.GetProperty("user").GetProperty("phone").GetString());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T1-F2-05")]
    public async Task T1_F2_05_ProfileUpdateAndHistoryAccountDeletion()
    {
        using var client = _server.CreateApiClient();
        var initial = await client.GetAsync("/api/profile");
        var userId = initial.Json.GetProperty("id").GetString();

        var patch = await client.PatchJsonAsync("/api/profile", new
        {
            name = "Updated Learner",
            nativeLanguage = "en",
            role = "work"
        });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal("Updated Learner", patch.Json.GetProperty("name").GetString());
        Assert.Equal("en", patch.Json.GetProperty("nativeLanguage").GetString());
        Assert.Equal("work", patch.Json.GetProperty("role").GetString());

        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        Assert.Equal(HttpStatusCode.OK, dlg.StatusCode);

        var delHistory = await client.DeleteAsync("/api/profile/history");
        Assert.Equal(HttpStatusCode.OK, delHistory.StatusCode);

        var profileAfterHist = await client.GetAsync("/api/profile");
        Assert.Equal(userId, profileAfterHist.Json.GetProperty("id").GetString());

        var histAfter = await client.GetAsync("/api/dialogues/history");
        Assert.Empty(histAfter.Json.GetProperty("history").EnumerateArray());

        var delAccount = await client.DeleteAsync("/api/profile");
        Assert.Equal(HttpStatusCode.OK, delAccount.StatusCode);

        var afterDelete = await client.GetAsync("/api/profile");
        Assert.NotEqual(userId, afterDelete.Json.GetProperty("id").GetString());
    }

    // ==================== F3: Onboarding & 12-Question CEFR Placement Test ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T1-F3-01")]
    public async Task T1_F3_01_GuestOneClickDialogueStartCompletesUnderTwoMinutes()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForSelectorAsync("#start-guest");

        await browser.ClickAsync("#start-guest");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active') && document.querySelectorAll('#chat-messages .chat-row.assistant').length > 0");
        sw.Stop();

        Assert.True(sw.Elapsed < TimeSpan.FromMinutes(2));
        var greetingText = await browser.EvaluateAsync<string>("document.querySelector('#chat-messages .chat-row.assistant').textContent");
        Assert.False(string.IsNullOrWhiteSpace(greetingText));
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T1-F3-02")]
    public async Task T1_F3_02_GuestWelcomeGreetingsWorkForAllFourLanguagesIncludingPolish()
    {
        var expectations = new (string Lang, string[] ExpectedTokens)[]
        {
            ("en", new[] { "coffee", "cafe", "order", "welcome", "hello" }),
            ("ru", new[] { "кофе", "кафе", "здравствуйте", "привет", "заказать" }),
            ("es", new[] { "hola", "café", "cafetería", "buenos", "pedir" }),
            ("pl", new[] { "dzień dobry", "cześć", "kaw", "kawiarn", "proszę" })
        };

        foreach (var (lang, tokens) in expectations)
        {
            using var client = _server.CreateApiClient();
            var resp = await client.PostJsonAsync("/api/guest/sessions", new
            {
                scenarioId = "cafe",
                targetLanguage = lang,
                goal = "travel",
                level = "A1-A2"
            });

            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var json = resp.Json;
            var sessionId = json.GetProperty("sessionId").GetString();
            var welcome = json.GetProperty("welcomeMessage").GetString() ?? "";

            Assert.True(
                tokens.Any(t => welcome.Contains(t, StringComparison.OrdinalIgnoreCase)),
                $"Language '{lang}' returned unexpected greeting: '{welcome}'");

            var histResp = await client.GetAsync("/api/dialogues/history");
            Assert.Equal(HttpStatusCode.OK, histResp.StatusCode);
            var ids = histResp.Json.GetProperty("history").EnumerateArray()
                .Select(h => h.GetProperty("sessionId").GetString())
                .ToList();
            Assert.Contains(sessionId, ids);
        }
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T1-F3-03")]
    public async Task T1_F3_03_QuickThreeStepOnboardingAssessmentSetsLevelAndNavigatesToCatalog()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForSelectorAsync("#next-assessment");

        for (int i = 0; i < 3; i++)
        {
            await browser.ClickAsync("input[name='assessmentAnswer'][value='confident']");
            await browser.ClickAsync("#next-assessment");
            await Task.Delay(150);
        }

        await browser.WaitForConditionAsync("document.querySelector('#page-catalog').classList.contains('active')");
        var catalogLevel = await browser.EvaluateAsync<string>("document.querySelector('#catalog-level').textContent");
        Assert.Contains("C1", catalogLevel);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T1-F3-04")]
    public async Task T1_F3_04_PlacementTestRunsTwelveQuestionsForAllFourLanguages()
    {
        foreach (var lang in new[] { "en", "ru", "es", "pl" })
        {
            using var client = _server.CreateApiClient();
            var createResp = await client.PostJsonAsync("/api/placement-tests", new { languageCode = lang, forceNew = true });
            Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);

            var testJson = createResp.Json;
            var testId = testJson.GetProperty("id").GetGuid();
            var questions = testJson.GetProperty("questions").EnumerateArray().ToList();
            Assert.Equal(12, questions.Count);

            foreach (var q in questions)
            {
                var qId = q.GetProperty("id").GetGuid();
                var answer = TestDataHelpers.PickPlacementAnswer(q, wantCorrect: true);
                var ansResp = await client.PostJsonAsync($"/api/placement-tests/{testId}/answers", new
                {
                    questionId = qId,
                    answer
                });
                Assert.Equal(HttpStatusCode.OK, ansResp.StatusCode);
                Assert.False(string.IsNullOrWhiteSpace(ansResp.Json.GetProperty("explanation").GetString()));
            }

            var finishResp = await client.PostJsonAsync($"/api/placement-tests/{testId}/finish");
            Assert.Equal(HttpStatusCode.OK, finishResp.StatusCode);
            var res = finishResp.Json;
            Assert.Equal("Completed", res.GetProperty("status").GetString());
            Assert.Equal(lang, res.GetProperty("languageCode").GetString());
            Assert.True(res.GetProperty("dailyPlanRegenerated").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(res.GetProperty("levelTitle").GetString()));
            Assert.Equal(100, res.GetProperty("score").GetDouble());
        }
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T1-F3-05")]
    public async Task T1_F3_05_PlacementTestResumesMidTestWhenReopened()
    {
        using var client = _server.CreateApiClient();
        var createResp = await client.PostJsonAsync("/api/placement-tests", new { languageCode = "en" });
        Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);

        var testId = createResp.Json.GetProperty("id").GetGuid();
        var questions = createResp.Json.GetProperty("questions").EnumerateArray().ToList();

        for (int i = 0; i < 3; i++)
        {
            var qId = questions[i].GetProperty("id").GetGuid();
            var ans = TestDataHelpers.PickPlacementAnswer(questions[i], wantCorrect: true);
            var r = await client.PostJsonAsync($"/api/placement-tests/{testId}/answers", new { questionId = qId, answer = ans });
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }

        var resumeResp = await client.PostJsonAsync("/api/placement-tests", new { languageCode = "en" });
        Assert.Equal(HttpStatusCode.OK, resumeResp.StatusCode);
        Assert.Equal(testId, resumeResp.Json.GetProperty("id").GetGuid());

        var resumedQs = resumeResp.Json.GetProperty("questions").EnumerateArray().ToList();
        Assert.True(resumedQs[0].GetProperty("isAnswered").GetBoolean());
        Assert.True(resumedQs[1].GetProperty("isAnswered").GetBoolean());
        Assert.True(resumedQs[2].GetProperty("isAnswered").GetBoolean());
        Assert.False(resumedQs[3].GetProperty("isAnswered").GetBoolean());
    }

    // ==================== F4: 10 Dialogue Scenarios, Turns, Hints, Analysis, Retry, /api/chat ====================

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T1-F4-01")]
    public async Task T1_F4_01_CatalogExposesTenScenariosWithCategoryFilterAndSearch()
    {
        using var client = _server.CreateApiClient();
        var resp = await client.GetAsync("/api/scenarios");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var ids = resp.Json.EnumerateArray().Select(s => s.GetProperty("id").GetString()).ToList();
        Assert.Equal(10, ids.Count);
        foreach (var expected in new[] { "introduction", "cafe", "shop", "directions", "transport", "hotel", "trip", "interview", "business-meeting", "film" })
        {
            Assert.Contains(expected, ids);
        }

        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForConditionAsync("document.querySelectorAll('#scenario-grid .scenario-card').length === 10");

        await browser.ClickAsync(".filter-chip[data-filter='work']");
        var workCount = await browser.EvaluateAsync<int>("document.querySelectorAll('#scenario-grid .scenario-card').length");
        Assert.Equal(2, workCount);

        await browser.ClickAsync(".filter-chip[data-filter='all']");
        await browser.FillAsync("#scenario-search", "отель");
        var searchCount = await browser.EvaluateAsync<int>("document.querySelectorAll('#scenario-grid .scenario-card').length");
        Assert.Equal(1, searchCount);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T1-F4-02")]
    public async Task T1_F4_02_DialogueTurnCompletesUnderThreeSecondsWithInstantFeedback()
    {
        using var client = _server.CreateApiClient();
        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en", level = "A1-A2" });
        Assert.Equal(HttpStatusCode.OK, dlg.StatusCode);
        var sessionId = dlg.Json.GetProperty("sessionId").GetGuid();

        var turn = await client.PostJsonAsync($"/api/dialogues/{sessionId}/messages", new
        {
            content = "I am work here and want coffee.",
            usedHint = false,
            isVoice = false
        });

        Assert.Equal(HttpStatusCode.OK, turn.StatusCode);
        Assert.True(turn.ElapsedMs <= 3000, $"Bot turn took {turn.ElapsedMs}ms (>3000ms SLA)");

        var fb = turn.Json.GetProperty("feedback");
        Assert.True(fb.GetProperty("hasError").GetBoolean());
        Assert.Equal("I work", fb.GetProperty("correctedText").GetString());

        // Verify UI renders clean feedback callout
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        await browser.FillAsync("#chat-text-input", "I am work here and want coffee.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForSelectorAsync(".chat-feedback-callout");
        var calloutText = await browser.EvaluateAsync<string>("document.querySelector('.chat-feedback-callout').textContent");
        Assert.False(string.IsNullOrWhiteSpace(calloutText));
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T1-F4-03")]
    public async Task T1_F4_03_ContextHintsLoadAndMarkTurnUsedHint()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        await browser.ClickAsync("#btn-show-hints");
        await browser.WaitForSelectorAsync(".hint-chip");
        await browser.ClickAsync(".hint-chip");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");

        await browser.WaitForSelectorAsync(".hint-flag");
        var flagText = await browser.EvaluateAsync<string>("document.querySelector('.hint-flag').textContent");
        Assert.Contains("подсказ", flagText, StringComparison.OrdinalIgnoreCase);

        var sessionId = await browser.EvaluateAsync<string>("state.activeSessionId");
        var stateJson = await browser.EvaluateAsync<JsonElement>($"fetch('/api/dialogues/{sessionId}', {{ credentials: 'include' }}).then(r => r.json())");
        Assert.Equal(1, stateJson.GetProperty("usedHintsCount").GetInt32());
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T1-F4-04")]
    public async Task T1_F4_04_FinishDialogueGeneratesAnalysisUpToThreeErrorsAndUpdatesHistory()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='introduction']");
        await browser.ClickAsync(".scenario-start[data-scenario='introduction']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        await browser.FillAsync("#chat-text-input", "I am work in Moscow.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");

        await browser.ClickAsync("#btn-finish-dialogue");
        await browser.WaitForConditionAsync("document.querySelector('#analysis-modal').hidden === false");

        var overall = await browser.EvaluateAsync<string>("document.querySelector('#analysis-overall-text').textContent");
        var errCount = await browser.EvaluateAsync<int>("document.querySelectorAll('#analysis-errors-list .error-card').length");
        Assert.False(string.IsNullOrWhiteSpace(overall));
        Assert.InRange(errCount, 1, 3);

        await browser.ClickAsync("#analysis-modal [data-close-modal]");
        await browser.ClickAsync(".nav-link[data-page='progress']");
        await browser.WaitForSelectorAsync("#dialogues-history-list .history-item");
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T1-F4-05")]
    public async Task T1_F4_05_RetryInNoCheatSheetModeCreatesNewSessionSyncedToHistory()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        var firstSessionId = await browser.EvaluateAsync<string>("state.activeSessionId");
        await browser.FillAsync("#chat-text-input", "I would like a coffee please.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");

        await browser.ClickAsync("#btn-finish-dialogue");
        await browser.WaitForConditionAsync("document.querySelector('#analysis-modal').hidden === false");
        await browser.ClickAsync("#btn-analysis-retry-nocheat");
        await browser.WaitForConditionAsync($"state.activeSessionId && state.activeSessionId !== {JsonSerializer.Serialize(firstSessionId)}");

        var modeBadge = await browser.EvaluateAsync<string>("document.querySelector('#chat-mode-badge').textContent");
        Assert.Contains("Без заготовки", modeBadge);

        var histJson = await browser.EvaluateAsync<JsonElement>("fetch('/api/dialogues/history', { credentials: 'include' }).then(r => r.json())");
        var retrySessionId = await browser.EvaluateAsync<string>("state.activeSessionId");
        var historyIds = histJson.GetProperty("history").EnumerateArray()
            .Select(h => h.GetProperty("sessionId").GetString())
            .ToList();
        Assert.Contains(retrySessionId, historyIds);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier1")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T1-F4-06")]
    public async Task T1_F4_06_DirectChatEndpointRespondsWithoutDatabase42703Error()
    {
        using var client = _server.CreateApiClient();
        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en", level = "A1-A2" });
        Assert.Equal(HttpStatusCode.OK, dlg.StatusCode);
        var sessionId = dlg.Json.GetProperty("sessionId").GetGuid();

        var chatResp = await client.PostJsonAsync("/api/chat", new
        {
            message = "Hello!",
            sessionId,
            scenario = "cafe",
            lang = "en",
            level = "A1-A2"
        });

        Assert.Equal(HttpStatusCode.OK, chatResp.StatusCode);
        var text = chatResp.Json.GetProperty("text").GetString();
        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.False(_server.HasPostgres42703Error(), "Server logs contained PostgreSQL 42703 column error.");
    }
}
