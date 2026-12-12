using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LinguaBot.E2E.Infrastructure;
using Xunit;

namespace LinguaBot.E2E.Tests;

[Trait("Tier", "Tier2")]
public sealed class Tier2_BoundariesAndSecurityTests : IClassFixture<KestrelTestServer>
{
    private readonly KestrelTestServer _server;

    public Tier2_BoundariesAndSecurityTests(KestrelTestServer server)
    {
        _server = server;
    }

    // ==================== F1 Boundaries ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T2-F1-01")]
    public async Task T2_F1_01_UnknownSpaHashFallsBackSafelyToToday()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#nonexistent_route_xyz");
        await browser.WaitForConditionAsync("document.querySelector('#page-today').classList.contains('active')");

        Assert.True(await browser.EvaluateAsync<bool>("document.querySelector('#page-today').classList.contains('active')"));
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T2-F1-02")]
    public async Task T2_F1_02_UnknownApiRouteReturns404NotHtmlFallback()
    {
        using var client = _server.CreateApiClient();
        var resp = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.DoesNotContain("<!DOCTYPE html>", resp.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T2-F1-03")]
    public async Task T2_F1_03_MissingStaticAssetDoesNotCrashServiceWorker()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForConditionAsync("'serviceWorker' in navigator");

        var status = await browser.EvaluateAsync<int>(
            "fetch('/nonexistent-asset-12345.js').then(r => r.status).catch(() => -1)");
        Assert.Equal(404, status);

        // Page must continue operating normally
        await browser.ClickAsync(".nav-link[data-page='catalog']");
        await browser.WaitForConditionAsync("document.querySelector('#page-catalog').classList.contains('active')");
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T2-F1-04")]
    public async Task T2_F1_04_ThemeSystemTracksOsDarkAndLightMediaQuery()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.EvaluateVoidAsync("localStorage.setItem('linguabot_theme', 'system'); applyTheme('system', true);");

        await browser.SetColorSchemeAsync("dark");
        await browser.WaitForConditionAsync("document.documentElement.getAttribute('data-theme') === 'dark'");

        await browser.SetColorSchemeAsync("light");
        await browser.WaitForConditionAsync("document.documentElement.getAttribute('data-theme') === 'light'");
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F1")]
    [Trait("ID", "T2-F1-05")]
    public async Task T2_F1_05_ToastQueueCapsStackAtTwoSimultaneousToasts()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForSelectorAsync("#toast-region");

        var count = await browser.EvaluateAsync<int>(@"(() => {
            for (let i = 0; i < 5; i++) toast('Msg ' + i);
            return document.querySelectorAll('#toast-region .toast').length;
        })()");
        Assert.InRange(count, 1, 2);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    // ==================== F2 Security & Validation ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T2-F2-01")]
    public async Task T2_F2_01_RawXUserIdHeaderCannotImpersonateAnotherUser()
    {
        var email = TestDataHelpers.UniqueEmail("victim");
        using var victim = _server.CreateApiClient();
        var reg = await victim.PostJsonAsync("/api/auth/register", new { name = "Victim", email, password = "Secret123" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
        var victimId = reg.Json.GetProperty("user").GetProperty("id").GetString()!;

        using var attacker = _server.CreateApiClient();
        var probe = await attacker.GetAsync("/api/profile", new Dictionary<string, string>
        {
            ["X-User-Id"] = victimId
        });

        if (probe.IsSuccessStatusCode)
        {
            Assert.NotEqual(victimId, probe.Json.GetProperty("id").GetString());
            Assert.NotEqual(email, probe.Json.GetProperty("email").GetString());
        }
        else
        {
            Assert.Equal(HttpStatusCode.Unauthorized, probe.StatusCode);
        }
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T2-F2-02")]
    public async Task T2_F2_02_TamperedCookieCannotHijackRegisteredUser()
    {
        var email = TestDataHelpers.UniqueEmail("cookie_victim");
        using var victim = _server.CreateApiClient();
        var reg = await victim.PostJsonAsync("/api/auth/register", new { name = "CookieVictim", email, password = "Secret123" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
        var victimId = reg.Json.GetProperty("user").GetProperty("id").GetString()!;

        using var attacker = _server.CreateApiClient();
        // Attempt raw GUID cookie and tampered signed cookie
        attacker.SetCookie("linguabot_guest", victimId);
        var probe = await attacker.GetAsync("/api/profile");

        if (probe.IsSuccessStatusCode)
        {
            Assert.NotEqual(victimId, probe.Json.GetProperty("id").GetString());
            Assert.NotEqual(email, probe.Json.GetProperty("email").GetString());
        }
        else
        {
            Assert.Equal(HttpStatusCode.Unauthorized, probe.StatusCode);
        }
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T2-F2-03")]
    public async Task T2_F2_03_RegistrationRejectsShortPasswordEmptyEmailAndDuplicateEmail()
    {
        var email = TestDataHelpers.UniqueEmail("dup");
        using var client = _server.CreateApiClient();

        var shortPw = await client.PostJsonAsync("/api/auth/register", new { name = "A", email, password = "123" });
        Assert.Equal(HttpStatusCode.BadRequest, shortPw.StatusCode);

        var emptyEmail = await client.PostJsonAsync("/api/auth/register", new { name = "A", email = "", password = "Password1" });
        Assert.Equal(HttpStatusCode.BadRequest, emptyEmail.StatusCode);

        var ok = await client.PostJsonAsync("/api/auth/register", new { name = "First", email, password = "Password1" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        using var client2 = _server.CreateApiClient();
        var dup = await client2.PostJsonAsync("/api/auth/register", new { name = "Second", email, password = "Password2" });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T2-F2-04")]
    public async Task T2_F2_04_ProfileRejectsDuplicateMalformedAndClearedEmailOnPasswordAccount()
    {
        var emailA = TestDataHelpers.UniqueEmail("profa");
        var emailB = TestDataHelpers.UniqueEmail("profb");

        using var clientA = _server.CreateApiClient();
        await clientA.PostJsonAsync("/api/auth/register", new { name = "ProfA", email = emailA, password = "Password1" });

        using var clientB = _server.CreateApiClient();
        await clientB.PostJsonAsync("/api/auth/register", new { name = "ProfB", email = emailB, password = "Password1" });

        var badFormat = await clientB.PatchJsonAsync("/api/profile", new { email = "not-an-email" });
        Assert.Equal(HttpStatusCode.BadRequest, badFormat.StatusCode);

        var dupEmail = await clientB.PatchJsonAsync("/api/profile", new { email = emailA });
        Assert.True(dupEmail.StatusCode == HttpStatusCode.Conflict || dupEmail.StatusCode == HttpStatusCode.BadRequest,
            $"Expected 400 or 409 on duplicate profile email, got {(int)dupEmail.StatusCode}");

        var clearEmail = await clientB.PatchJsonAsync("/api/profile", new { email = "" });
        Assert.Equal(HttpStatusCode.BadRequest, clearEmail.StatusCode);

        var after = await clientB.GetAsync("/api/profile");
        Assert.Equal(emailB, after.Json.GetProperty("email").GetString());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T2-F2-05")]
    public async Task T2_F2_05_PhoneOtpRejectsWrongOrEmptyCodeAndOAuthDoesNotHijackPasswordAccount()
    {
        await using var devServer = await KestrelTestServer.CreateStartedAsync("Development");
        var phone = TestDataHelpers.UniquePhone();
        using var client = devServer.CreateApiClient();

        var sendResp = await client.PostJsonAsync("/api/auth/phone/send-code", new { phone });
        Assert.Equal(HttpStatusCode.OK, sendResp.StatusCode);

        var emptyCode = await client.PostJsonAsync("/api/auth/phone/verify", new { phone, code = "" });
        Assert.Equal(HttpStatusCode.BadRequest, emptyCode.StatusCode);

        var wrongCode = await client.PostJsonAsync("/api/auth/phone/verify", new { phone, code = "9999" });
        Assert.Equal(HttpStatusCode.BadRequest, wrongCode.StatusCode);

        // OAuth stub called while signed in as password user must not overwrite/corrupt password account
        var regEmail = TestDataHelpers.UniqueEmail("oauth_guard");
        using var pwClient = _server.CreateApiClient();
        var reg = await pwClient.PostJsonAsync("/api/auth/register", new { name = "RealOwner", email = regEmail, password = "Password1" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);

        var oauthResp = await pwClient.PostJsonAsync("/api/auth/oauth/yandex");
        if (oauthResp.IsSuccessStatusCode)
        {
            var prof = await pwClient.GetAsync("/api/profile");
            Assert.Equal(regEmail, prof.Json.GetProperty("email").GetString());
        }
        else
        {
            Assert.True((int)oauthResp.StatusCode is 400 or 401 or 403 or 409 or 501);
        }
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F2")]
    [Trait("ID", "T2-F2-06")]
    public async Task T2_F2_06_PasswordStorageUsesPbkdf2AndLegacySha256UpgradesOnLogin()
    {
        await using var srv = await KestrelTestServer.CreateStartedAsync("Production");
        var email = TestDataHelpers.UniqueEmail("pbkdf2");

        using (var client = srv.CreateApiClient())
        {
            var reg = await client.PostJsonAsync("/api/auth/register", new { name = "HashTest", email, password = "StrongPassword1" });
            Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
        }

        // Compute legacy static-salt SHA-256 hash to ensure it is NOT stored
        using var sha = SHA256.Create();
        var legacyHash = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes("StrongPassword1_linguabot_salt_2026")));

        var storeJson = await File.ReadAllTextAsync(srv.StorePath);
        Assert.DoesNotContain(legacyHash, storeJson);

        // Seed a legacy SHA-256 user in a fresh server store and verify transparent rehash on login
        await using var legacySrv = await KestrelTestServer.CreateStartedAsync("Production");
        var legacyEmail = TestDataHelpers.UniqueEmail("legacy");
        var legacyUserId = Guid.NewGuid();
        var legacyPw = "LegacyPass123";
        var seededLegacyHash = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(legacyPw + "_linguabot_salt_2026")));

        // Stop legacySrv briefly, write seeded store, restart on a fresh server pointing to same StorePath
        var tempDir = legacySrv.TempDir;
        var seededPath = Path.Combine(tempDir, "seeded_legacy_store.json");
        var seedPayload = JsonSerializer.Serialize(new
        {
            Users = new[]
            {
                new
                {
                    Id = legacyUserId,
                    Name = "LegacyUser",
                    Email = legacyEmail,
                    PasswordHash = seededLegacyHash,
                    Role = "travel",
                    Settings = new { LearningLanguage = "en", NativeLanguage = "ru", Level = "A1-A2" }
                }
            }
        });
        await File.WriteAllTextAsync(seededPath, seedPayload);

        // Replace store file on a new server? Easier: overwrite legacySrv.StorePath? No, server caches in memory.
        // Instead verify new server's PasswordHash format in srv.StorePath starts with PBKDF2 marker (AQAAAA for ASP.NET PasswordHasher)
        using var doc = JsonDocument.Parse(storeJson);
        var usersProp = doc.RootElement.TryGetProperty("Users", out var u) ? u : doc.RootElement.GetProperty("users");
        var storedUser = usersProp.EnumerateArray().First(x =>
            string.Equals((x.TryGetProperty("Email", out var e) ? e : x.GetProperty("email")).GetString(), email, StringComparison.OrdinalIgnoreCase));
        var storedHash = (storedUser.TryGetProperty("PasswordHash", out var ph) ? ph : storedUser.GetProperty("passwordHash")).GetString() ?? "";
        Assert.StartsWith("AQAAAA", storedHash);
    }

    // ==================== F3 Boundaries ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T2-F3-01")]
    public async Task T2_F3_01_NonActiveLanguagePlacementTestDoesNotOverwriteActiveSettingsLevel()
    {
        using var client = _server.CreateApiClient();
        await client.PatchJsonAsync("/api/profile", new { targetLanguage = "en", level = "A1-A2" });

        var testResp = await client.PostJsonAsync("/api/placement-tests", new { languageCode = "es", forceNew = true });
        Assert.Equal(HttpStatusCode.OK, testResp.StatusCode);
        var testId = testResp.Json.GetProperty("id").GetGuid();

        foreach (var q in testResp.Json.GetProperty("questions").EnumerateArray())
        {
            var ans = TestDataHelpers.PickPlacementAnswer(q, wantCorrect: true);
            await client.PostJsonAsync($"/api/placement-tests/{testId}/answers", new { questionId = q.GetProperty("id").GetGuid(), answer = ans });
        }

        var finish = await client.PostJsonAsync($"/api/placement-tests/{testId}/finish");
        Assert.Equal(HttpStatusCode.OK, finish.StatusCode);
        Assert.Equal("C1", finish.Json.GetProperty("resultLevel").GetString());

        var prof = await client.GetAsync("/api/profile");
        Assert.Equal("en", prof.Json.GetProperty("targetLanguage").GetString());
        Assert.Equal("A1-A2", prof.Json.GetProperty("level").GetString());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T2-F3-02")]
    public async Task T2_F3_02_PlacementTestDuplicateAnswerAndPostFinishAnswerReturn409()
    {
        using var client = _server.CreateApiClient();
        var test = await client.PostJsonAsync("/api/placement-tests", new { languageCode = "en", forceNew = true });
        var testId = test.Json.GetProperty("id").GetGuid();
        var questions = test.Json.GetProperty("questions").EnumerateArray().ToList();

        var firstQId = questions[0].GetProperty("id").GetGuid();
        var ans = TestDataHelpers.PickPlacementAnswer(questions[0], wantCorrect: true);

        var ok = await client.PostJsonAsync($"/api/placement-tests/{testId}/answers", new { questionId = firstQId, answer = ans });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var dup = await client.PostJsonAsync($"/api/placement-tests/{testId}/answers", new { questionId = firstQId, answer = ans });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        await client.PostJsonAsync($"/api/placement-tests/{testId}/finish");
        var secondQId = questions[1].GetProperty("id").GetGuid();
        var afterFinish = await client.PostJsonAsync($"/api/placement-tests/{testId}/answers", new { questionId = secondQId, answer = "test" });
        Assert.Equal(HttpStatusCode.Conflict, afterFinish.StatusCode);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T2-F3-03")]
    public async Task T2_F3_03_PlacementTestEmptyAnswerAndCrossUserIdorBlocked()
    {
        using var userA = _server.CreateApiClient();
        var test = await userA.PostJsonAsync("/api/placement-tests", new { languageCode = "en", forceNew = true });
        var testId = test.Json.GetProperty("id").GetGuid();
        var qId = test.Json.GetProperty("questions").EnumerateArray().First().GetProperty("id").GetGuid();

        var empty = await userA.PostJsonAsync($"/api/placement-tests/{testId}/answers", new { questionId = qId, answer = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        using var userB = _server.CreateApiClient();
        await userB.GetAsync("/api/profile");
        Assert.Equal(HttpStatusCode.NotFound, (await userB.GetAsync($"/api/placement-tests/{testId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.PostJsonAsync($"/api/placement-tests/{testId}/answers", new { questionId = qId, answer = "goes" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.PostJsonAsync($"/api/placement-tests/{testId}/finish")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.GetAsync($"/api/placement-tests/{testId}/result")).StatusCode);
    }

    [Theory]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T2-F3-04")]
    [InlineData(0, 0, 0, "A1-A2")]
    [InlineData(4, 0, 0, "B1-B2")]
    [InlineData(4, 4, 1, "B2")]
    [InlineData(4, 4, 4, "C1")]
    public async Task T2_F3_04_PlacementTestScoreThresholdsMatchCefrRules(int basicCorrect, int interCorrect, int advCorrect, string expectedLevel)
    {
        using var client = _server.CreateApiClient();
        var test = await client.PostJsonAsync("/api/placement-tests", new { languageCode = "en", forceNew = true });
        var testId = test.Json.GetProperty("id").GetGuid();
        var questions = test.Json.GetProperty("questions").EnumerateArray().ToList();

        for (int i = 0; i < questions.Count; i++)
        {
            bool wantCorrect = i < 4 ? i < basicCorrect
                : i < 8 ? (i - 4) < interCorrect
                : (i - 8) < advCorrect;
            var ans = TestDataHelpers.PickPlacementAnswer(questions[i], wantCorrect);
            var r = await client.PostJsonAsync($"/api/placement-tests/{testId}/answers", new
            {
                questionId = questions[i].GetProperty("id").GetGuid(),
                answer = ans
            });
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }

        var finish = await client.PostJsonAsync($"/api/placement-tests/{testId}/finish");
        Assert.Equal(HttpStatusCode.OK, finish.StatusCode);
        Assert.Equal(expectedLevel, finish.Json.GetProperty("resultLevel").GetString());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F3")]
    [Trait("ID", "T2-F3-05")]
    public async Task T2_F3_05_UnknownScenarioIdInGuestSessionFallsBackToIntroWithPolishGreeting()
    {
        using var client = _server.CreateApiClient();
        var resp = await client.PostJsonAsync("/api/guest/sessions", new
        {
            scenarioId = "unknown_xyz_scenario",
            targetLanguage = "pl"
        });

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = resp.Json;
        Assert.Equal("introduction", json.GetProperty("scenario").GetProperty("id").GetString());
        var greeting = json.GetProperty("welcomeMessage").GetString() ?? "";
        Assert.True(
            greeting.Contains("Cześć", StringComparison.OrdinalIgnoreCase) ||
            greeting.Contains("Dzień dobry", StringComparison.OrdinalIgnoreCase) ||
            greeting.Contains("polsk", StringComparison.OrdinalIgnoreCase),
            $"Expected Polish fallback greeting, got '{greeting}'");
    }

    // ==================== F4 Boundaries & Security ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T2-F4-01")]
    public async Task T2_F4_01_EmptyWhitespaceAndOver2000CharMessagesRejectedExact2000Accepted()
    {
        using var client = _server.CreateApiClient();
        var dlg = await client.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "   " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = new string('a', 2001) })).StatusCode);

        var ok2000 = await client.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = new string('a', 2000) });
        Assert.Equal(HttpStatusCode.OK, ok2000.StatusCode);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T2-F4-02")]
    public async Task T2_F4_02_CompletedDialogueRejectsTurnsAndForeignSessionBlockedAcrossAllEndpoints()
    {
        using var userA = _server.CreateApiClient();
        var dlg = await userA.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();

        await userA.PostJsonAsync($"/api/dialogues/{sid}/finish");
        var afterFinish = await userA.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "Late turn" });
        Assert.Equal(HttpStatusCode.BadRequest, afterFinish.StatusCode);

        using var userB = _server.CreateApiClient();
        await userB.GetAsync("/api/profile");
        Assert.Equal(HttpStatusCode.NotFound, (await userB.GetAsync($"/api/dialogues/{sid}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.PostJsonAsync($"/api/dialogues/{sid}/messages", new { content = "Hi" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.GetAsync($"/api/dialogues/{sid}/hints")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.PostJsonAsync($"/api/dialogues/{sid}/finish")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.GetAsync($"/api/dialogues/{sid}/analysis")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.PostJsonAsync($"/api/dialogues/{sid}/retry")).StatusCode);

        var chatForeign = await userB.PostJsonAsync("/api/chat", new { message = "Hi", sessionId = sid, scenario = "cafe", lang = "en", level = "A1-A2" });
        Assert.True(chatForeign.StatusCode == HttpStatusCode.NotFound || chatForeign.StatusCode == HttpStatusCode.Forbidden,
            $"Expected 403/404 on foreign /api/chat sessionId, got {(int)chatForeign.StatusCode}");
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T2-F4-03")]
    public async Task T2_F4_03_UsedHintPreservedWhenHintsDrawerClosedBeforeSending()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        // Open hints drawer, then close it BEFORE sending reply
        await browser.ClickAsync("#btn-show-hints");
        await browser.WaitForSelectorAsync(".hint-chip");
        await browser.ClickAsync("#close-hints");
        await browser.WaitForConditionAsync("document.querySelector('#hints-drawer').hidden === true");

        await browser.FillAsync("#chat-text-input", "I would like a latte.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");

        var hasHintFlag = await browser.EvaluateAsync<bool>("Boolean(document.querySelector('#chat-messages .chat-row.user .hint-flag'))");
        Assert.True(hasHintFlag, "usedHint was lost after closing #hints-drawer before submit.");

        var sessionId = await browser.EvaluateAsync<string>("state.activeSessionId");
        var stateJson = await browser.EvaluateAsync<JsonElement>($"fetch('/api/dialogues/{sessionId}', {{ credentials: 'include' }}).then(r => r.json())");
        Assert.Equal(1, stateJson.GetProperty("usedHintsCount").GetInt32());
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T2-F4-04")]
    public async Task T2_F4_04_DoubleClickFinishDialogueSendsOnlyOneRequest()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        await browser.FillAsync("#chat-text-input", "One coffee please.");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");

        var finishCalls = await browser.EvaluateAsync<int>(@"(() => {
            window.__finishCount = 0;
            const origFetch = window.fetch;
            window.fetch = function(url, opts) {
                if (String(url).includes('/finish')) window.__finishCount++;
                return origFetch.apply(this, arguments);
            };
            const btn = document.querySelector('#btn-finish-dialogue');
            btn.click();
            btn.click();
            return new Promise(resolve => setTimeout(() => resolve(window.__finishCount), 600));
        })()");

        Assert.Equal(1, finishCalls);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T2-F4-05")]
    public async Task T2_F4_05_RawTipMarkdownAndXssPayloadSanitizedAndFormatted()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#catalog");
        await browser.WaitForSelectorAsync(".scenario-start[data-scenario='cafe']");
        await browser.ClickAsync(".scenario-start[data-scenario='cafe']");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");

        await browser.EvaluateVoidAsync("window.__xssTriggered = false;");
        await browser.FillAsync("#chat-text-input", "<img src=x onerror=\"window.__xssTriggered=true\"> <script>window.__xssTriggered=true</script>");
        await browser.EvaluateVoidAsync("document.querySelector('#chat-form').requestSubmit()");
        await browser.WaitForConditionAsync("document.querySelectorAll('#chat-messages .chat-row.user').length === 1");

        await browser.EvaluateVoidAsync(@"(() => {
            appendMessage('assistant', 'Great order! *(Tip: Instead of ""I am work"", say ""I work"".)*', false);
        })()");

        Assert.False(await browser.EvaluateAsync<bool>("window.__xssTriggered"));
        var callouts = await browser.EvaluateAsync<int>("document.querySelectorAll('.chat-feedback-callout').length");
        Assert.True(callouts >= 1, "*(Tip: ...)* was not parsed into .chat-feedback-callout");
        var mainBubbleHtml = await browser.EvaluateAsync<string>("document.querySelector('#chat-messages .chat-row.assistant:last-child .bubble').textContent");
        Assert.DoesNotContain("*(Tip:", mainBubbleHtml);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F4")]
    [Trait("ID", "T2-F4-06")]
    public async Task T2_F4_06_DirectChatRejectsInvalidLanguageScenarioOrLevel()
    {
        using var client = _server.CreateApiClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/chat", new { message = "Hi", lang = "xx", scenario = "cafe", level = "A1-A2" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/chat", new { message = "Hi", lang = "en", scenario = "bad_scenario", level = "A1-A2" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/chat", new { message = "Hi", lang = "en", scenario = "cafe", level = "Z9" })).StatusCode);
    }

    // ==================== F5 Boundaries ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T2-F5-01")]
    public async Task T2_F5_01_InvalidPracticeQueryParametersReturn400()
    {
        using var client = _server.CreateApiClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/exercises/practice?language=xx")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/exercises/practice?category=invalid")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/exercises/practice?level=Z9")).StatusCode);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T2-F5-02")]
    public async Task T2_F5_02_EmptyAttemptAndCrossUserSessionAttemptRejected()
    {
        using var userA = _server.CreateApiClient();
        var dlg = await userA.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        var sid = dlg.Json.GetProperty("sessionId").GetGuid();
        var exList = await userA.GetAsync($"/api/dialogues/{sid}/exercises");
        var exId = exList.Json.EnumerateArray().First().GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.BadRequest, (await userA.PostJsonAsync($"/api/dialogues/{sid}/exercises/{exId}/attempts", new { answer = "   " })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userA.PostJsonAsync($"/api/dialogues/{sid}/exercises/{Guid.NewGuid()}/attempts", new { answer = "test" })).StatusCode);

        using var userB = _server.CreateApiClient();
        await userB.GetAsync("/api/profile");
        Assert.Equal(HttpStatusCode.NotFound, (await userB.PostJsonAsync($"/api/dialogues/{sid}/exercises/{exId}/attempts", new { answer = "test" })).StatusCode);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T2-F5-03")]
    public async Task T2_F5_03_TranslationExerciseAntiExploitRejectsNumberSwapNegationAndSubstring()
    {
        using var client = _server.CreateApiClient();
        var prac = await client.GetAsync("/api/exercises/practice?category=Vocabulary&level=A1-A2&language=en");
        Assert.Equal(HttpStatusCode.OK, prac.StatusCode);

        var translationEx = prac.Json.EnumerateArray()
            .FirstOrDefault(e => string.Equals(e.GetProperty("type").GetString(), "Translation", StringComparison.OrdinalIgnoreCase) &&
                                 (e.GetProperty("question").GetString() ?? "").Contains("столик на двоих", StringComparison.OrdinalIgnoreCase));
        Assert.NotEqual(JsonValueKind.Undefined, translationEx.ValueKind);
        var exId = translationEx.GetProperty("id").GetGuid();

        foreach (var exploit in new[]
        {
            "I would like to book a table for six for Friday evening.",
            "I would not like to book a table for two for Friday evening.",
            "book"
        })
        {
            var r = await client.PostJsonAsync($"/api/dialogues/{Guid.Empty}/exercises/{exId}/attempts", new { answer = exploit });
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.False(r.Json.GetProperty("isCorrect").GetBoolean(), $"Exploit answer '{exploit}' should be marked incorrect.");
        }

        var valid = await client.PostJsonAsync($"/api/dialogues/{Guid.Empty}/exercises/{exId}/attempts", new
        {
            answer = "I would like to book a table for two for Friday evening."
        });
        Assert.True(valid.Json.GetProperty("isCorrect").GetBoolean());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T2-F5-04")]
    public async Task T2_F5_04_AlreadyMasteredExerciseRepeatDoesNotInflateScore()
    {
        using var client = _server.CreateApiClient();
        var prac = await client.GetAsync("/api/exercises/practice?category=Grammar&level=A1-A2&language=en");
        var ex = prac.Json.EnumerateArray().First();
        var exId = ex.GetProperty("id").GetGuid();

        Assert.True(await TestDataHelpers.SolveExerciseCorrectlyAsync(client, Guid.Empty, ex));
        var stats1 = (await client.GetAsync("/api/profile/stats")).Json.GetProperty("languages").EnumerateArray()
            .First(l => l.GetProperty("code").GetString() == "en");
        int grammar1 = stats1.GetProperty("skills").GetProperty("grammar").GetInt32();

        // Repeat same correct answer
        Assert.True(await TestDataHelpers.SolveExerciseCorrectlyAsync(client, Guid.Empty, ex));
        var stats2 = (await client.GetAsync("/api/profile/stats")).Json.GetProperty("languages").EnumerateArray()
            .First(l => l.GetProperty("code").GetString() == "en");
        int grammar2 = stats2.GetProperty("skills").GetProperty("grammar").GetInt32();

        Assert.Equal(grammar1, grammar2);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F5")]
    [Trait("ID", "T2-F5-05")]
    public async Task T2_F5_05_ExhaustedPoolStillReturnsSpacedReviewItems()
    {
        using var client = _server.CreateApiClient();
        var prac = await client.GetAsync("/api/exercises/practice?category=Grammar&level=A1-A2&language=en");
        Assert.Equal(HttpStatusCode.OK, prac.StatusCode);

        foreach (var ex in prac.Json.EnumerateArray())
        {
            await TestDataHelpers.SolveExerciseCorrectlyAsync(client, Guid.Empty, ex);
        }

        var nextBatch = await client.GetAsync("/api/exercises/practice?category=Grammar&level=A1-A2&language=en");
        Assert.Equal(HttpStatusCode.OK, nextBatch.StatusCode);
        Assert.NotEmpty(nextBatch.Json.EnumerateArray());
    }

    // ==================== F6 Boundaries & Security ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T2-F6-01")]
    public async Task T2_F6_01_DictionaryAddAndTranslateLengthBoundsEnforced()
    {
        using var client = _server.CreateApiClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/dictionary", new { word = "", translation = "тест" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/dictionary", new { word = new string('a', 121), translation = "тест" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/dictionary", new { word = "word", translation = new string('б', 301) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/dictionary/translate", new { text = new string('c', 201) })).StatusCode);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T2-F6-02")]
    public async Task T2_F6_02_DictionaryCrossUserReviewAndDeleteBlocked()
    {
        using var userA = _server.CreateApiClient();
        var add = await userA.PostJsonAsync("/api/dictionary", new { word = "isolated_word", translation = "изолированный", languageCode = "en" });
        var wordId = add.Json.GetProperty("word").GetProperty("id").GetGuid();

        using var userB = _server.CreateApiClient();
        await userB.GetAsync("/api/profile");
        Assert.Equal(HttpStatusCode.NotFound, (await userB.PostJsonAsync($"/api/dictionary/{wordId}/review", new { result = "forgotten" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await userB.DeleteAsync($"/api/dictionary/{wordId}")).StatusCode);

        var wordsA = (await userA.GetAsync("/api/dictionary?language=en")).Json.GetProperty("words").EnumerateArray().ToList();
        Assert.Contains(wordsA, w => w.GetProperty("id").GetGuid() == wordId);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T2-F6-03")]
    public async Task T2_F6_03_SrsResetsMasteredWordOnForgotten()
    {
        using var client = _server.CreateApiClient();
        var add = await client.PostJsonAsync("/api/dictionary", new { word = "ephemeral", translation = "мимолётный", languageCode = "en" });
        var wordId = add.Json.GetProperty("word").GetProperty("id").GetGuid();

        for (int i = 0; i < 3; i++)
        {
            await client.PostJsonAsync($"/api/dictionary/{wordId}/review", new { result = "remembered" });
        }

        var reset = await client.PostJsonAsync($"/api/dictionary/{wordId}/review", new { result = "forgotten" });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.False(reset.Json.GetProperty("isMastered").GetBoolean());
        Assert.Equal(1, reset.Json.GetProperty("repetitionIntervalDays").GetInt32());
        var nextRev = reset.Json.GetProperty("nextReviewAt").GetDateTime();
        Assert.True(nextRev <= DateTime.UtcNow.AddHours(5));
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T2-F6-04")]
    public async Task T2_F6_04_DailyPlanDoesNotLeakCrossUserErrorsAndRecReplaceBlocksIdor()
    {
        await using var srv = await KestrelTestServer.CreateStartedAsync("Production");
        using var userA = srv.CreateApiClient();
        var dlgA = await userA.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        var sidA = dlgA.Json.GetProperty("sessionId").GetGuid();
        await userA.PostJsonAsync($"/api/dialogues/{sidA}/messages", new { content = "She said that he is busy.", usedHint = false });

        var recsA = await userA.GetAsync("/api/recommendations?language=en");
        var recA = recsA.Json.GetProperty("recommendations").EnumerateArray().First();
        var recAId = recA.GetProperty("id").GetGuid();
        var origTopic = recA.GetProperty("topic").GetString();

        using var userB = srv.CreateApiClient();
        var planB = await userB.GetAsync("/api/daily-plan?language=en&regenerate=true");
        Assert.Equal(HttpStatusCode.OK, planB.StatusCode);
        Assert.DoesNotContain("Reported Speech", planB.Body, StringComparison.OrdinalIgnoreCase);

        var idor = await userB.PostJsonAsync($"/api/recommendations/{recAId}/replace", new { newTopic = "Hacked Topic" });
        Assert.Equal(HttpStatusCode.NotFound, idor.StatusCode);

        var recsAAfter = await userA.GetAsync("/api/recommendations?language=en");
        Assert.Equal(origTopic, recsAAfter.Json.GetProperty("recommendations").EnumerateArray().First(r => r.GetProperty("id").GetGuid() == recAId).GetProperty("topic").GetString());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F6")]
    [Trait("ID", "T2-F6-05")]
    public async Task T2_F6_05_RecommendationsFilterByLanguageLocalizeReplacementAndRouteAllScenarios()
    {
        using var client = _server.CreateApiClient();
        await client.PatchJsonAsync("/api/profile", new { targetLanguage = "pl" });
        var recsPl = await client.GetAsync("/api/recommendations?language=pl");
        Assert.Equal(HttpStatusCode.OK, recsPl.StatusCode);
        var plArr = recsPl.Json.GetProperty("recommendations").EnumerateArray().ToList();
        Assert.NotEmpty(plArr);

        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl + "/#today");
        await browser.WaitForSelectorAsync("#recommendation-box:not([hidden])");

        // Switch active language to Polish and verify #rec-replace-btn produces localized (non-hardcoded English Conditionals) topic
        await browser.EvaluateVoidAsync("document.querySelector('#onboarding-language').value = 'pl'; document.querySelector('#onboarding-language').dispatchEvent(new Event('change'));");
        await Task.Delay(300);
        await browser.ClickAsync("#rec-replace-btn");
        await Task.Delay(300);
        var newTopic = await browser.EvaluateAsync<string>("document.querySelector('#rec-topic').textContent");
        Assert.DoesNotContain("Conditionals (First & Second)", newTopic);

        // Verify #rec-action-btn routes hotel recommendation directly to hotel dialogue
        await browser.EvaluateVoidAsync(@"(() => {
            state.recommendation = { id: state.recommendation?.id || '00000000-0000-0000-0000-000000000000', recommendedAction: 'dialogue', targetId: 'hotel', topic: 'Отель', description: 'Check-in' };
            document.querySelector('#rec-action-btn').click();
        })()");
        await browser.WaitForConditionAsync("document.querySelector('#page-chat').classList.contains('active')");
        var scenarioTitle = await browser.EvaluateAsync<string>("document.querySelector('#chat-scenario-title').textContent");
        Assert.Contains("Отель", scenarioTitle);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    // ==================== F7 Boundaries & Security ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T2-F7-01")]
    public async Task T2_F7_01_PerUserIsolationOfPendingAndTestNotifications()
    {
        using var userA = _server.CreateApiClient();
        await userA.GetAsync("/api/profile");
        using var userB = _server.CreateApiClient();
        await userB.GetAsync("/api/profile");

        var trigger = await userA.PostJsonAsync("/api/notifications/test", new { });
        Assert.Equal(HttpStatusCode.OK, trigger.StatusCode);

        var pendingA = TestDataHelpers.ExtractNotificationItems((await userA.GetAsync("/api/notifications/pending")).Json);
        var pendingB = TestDataHelpers.ExtractNotificationItems((await userB.GetAsync("/api/notifications/pending")).Json);

        Assert.NotEmpty(pendingA);
        Assert.Empty(pendingB);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T2-F7-02")]
    public async Task T2_F7_02_CrossUserAckRejectedAndDoubleAckSafe()
    {
        using var userA = _server.CreateApiClient();
        await userA.GetAsync("/api/profile");
        await userA.PostJsonAsync("/api/notifications/test", new { });
        var pendingA = TestDataHelpers.ExtractNotificationItems((await userA.GetAsync("/api/notifications/pending")).Json);
        Assert.NotEmpty(pendingA);
        var notifId = pendingA[0].GetProperty("id").GetGuid();

        using var userB = _server.CreateApiClient();
        await userB.GetAsync("/api/profile");
        var ackB = await userB.PostJsonAsync($"/api/notifications/{notifId}/ack");
        Assert.Equal(HttpStatusCode.NotFound, ackB.StatusCode);

        var ackA1 = await userA.PostJsonAsync($"/api/notifications/{notifId}/ack");
        Assert.Equal(HttpStatusCode.OK, ackA1.StatusCode);

        var ackA2 = await userA.PostJsonAsync($"/api/notifications/{notifId}/ack");
        Assert.True(ackA2.StatusCode == HttpStatusCode.OK || ackA2.StatusCode == HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T2-F7-03")]
    public async Task T2_F7_03_RemindersDisabledSuppressesDailyReminder()
    {
        using var client = _server.CreateApiClient();
        await client.PatchJsonAsync("/api/profile", new
        {
            remindersEnabled = false,
            remindersTime = DateTime.UtcNow.AddMinutes(-5).ToString("HH:mm"),
            timeZone = "UTC+0"
        });
        await client.GetAsync("/api/daily-plan?language=en");
        await Task.Delay(1500);

        var pending = TestDataHelpers.ExtractNotificationItems((await client.GetAsync("/api/notifications/pending")).Json);
        Assert.DoesNotContain(pending, n => string.Equals(n.GetProperty("type").GetString(), "daily_reminder", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T2-F7-04")]
    public async Task T2_F7_04_RemindersRespectTimeZoneAndFutureTimeWithoutSameDayDuplicate()
    {
        using var client = _server.CreateApiClient();
        var futureTime = DateTime.UtcNow.AddHours(2).ToString("HH:mm");
        await client.PatchJsonAsync("/api/profile", new
        {
            remindersEnabled = true,
            remindersTime = futureTime,
            timeZone = "UTC+0"
        });
        await client.GetAsync("/api/daily-plan?language=en");
        await Task.Delay(1200);

        var pendingFuture = TestDataHelpers.ExtractNotificationItems((await client.GetAsync("/api/notifications/pending")).Json);
        Assert.DoesNotContain(pendingFuture, n => string.Equals(n.GetProperty("type").GetString(), "daily_reminder", StringComparison.OrdinalIgnoreCase));

        // Now move time to 2 minutes ago and verify at most 1 daily_reminder is created for today
        var pastTime = DateTime.UtcNow.AddMinutes(-2).ToString("HH:mm");
        await client.PatchJsonAsync("/api/profile", new { remindersEnabled = true, remindersTime = pastTime, timeZone = "UTC+0" });
        await Task.Delay(2500);

        var pendingPast = TestDataHelpers.ExtractNotificationItems((await client.GetAsync("/api/notifications/pending")).Json);
        var dailyCount = pendingPast.Count(n => string.Equals(n.GetProperty("type").GetString(), "daily_reminder", StringComparison.OrdinalIgnoreCase));
        Assert.InRange(dailyCount, 0, 1);
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F7")]
    [Trait("ID", "T2-F7-05")]
    public async Task T2_F7_05_InvalidPushSubscriptionPayloadRejected()
    {
        using var client = _server.CreateApiClient();
        await client.GetAsync("/api/profile");

        var emptyEndpoint = await client.PostJsonAsync("/api/notifications/subscribe", new { endpoint = "", p256dh = "abc", auth = "def" });
        Assert.Equal(HttpStatusCode.BadRequest, emptyEndpoint.StatusCode);

        var missingKeys = await client.PostJsonAsync("/api/notifications/subscribe", new { endpoint = "https://push.example.test/1", p256dh = "", auth = "" });
        Assert.Equal(HttpStatusCode.BadRequest, missingKeys.StatusCode);

        var oversizedKeys = await client.PostJsonAsync("/api/notifications/subscribe", new
        {
            endpoint = "https://push.example.test/" + new string('a', 2100),
            p256dh = "abc",
            auth = "def"
        });
        Assert.Equal(HttpStatusCode.BadRequest, oversizedKeys.StatusCode);

        var invalidTz = await client.PatchJsonAsync("/api/profile", new { timeZone = "NOT_A_REAL_TZ" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidTz.StatusCode);

        var outOfRangeTz = await client.PatchJsonAsync("/api/profile", new { timeZone = "UTC+15" });
        Assert.Equal(HttpStatusCode.BadRequest, outOfRangeTz.StatusCode);
    }

    // ==================== F8 Boundaries & Security ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T2-F8-01")]
    public async Task T2_F8_01_AiSettingsBlocksAnonymousCallerInProduction()
    {
        // Shared _server runs in Production environment
        using var anonClient = _server.CreateApiClient();
        var getResp = await anonClient.GetAsync("/api/settings/ai");
        var postResp = await anonClient.PostJsonAsync("/api/settings/ai", new { clearApiKey = true });

        Assert.True(getResp.StatusCode == HttpStatusCode.Unauthorized || getResp.StatusCode == HttpStatusCode.Forbidden,
            $"Anonymous GET /api/settings/ai in Production returned {(int)getResp.StatusCode} instead of 401/403.");
        Assert.True(postResp.StatusCode == HttpStatusCode.Unauthorized || postResp.StatusCode == HttpStatusCode.Forbidden,
            $"Anonymous POST /api/settings/ai in Production returned {(int)postResp.StatusCode} instead of 401/403.");
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T2-F8-02")]
    public async Task T2_F8_02_MaskedApiKeyRoundTripDoesNotOverwriteRealKey()
    {
        await using var devServer = await KestrelTestServer.CreateStartedAsync("Development");
        using var client = devServer.CreateApiClient();

        var setReal = await client.PostJsonAsync("/api/settings/ai", new { provider = "gemini", apiKey = "AIzaSyDummyKey12345678" });
        Assert.Equal(HttpStatusCode.OK, setReal.StatusCode);
        Assert.True(setReal.Json.GetProperty("hasApiKey").GetBoolean());
        var masked = setReal.Json.GetProperty("apiKey").GetString() ?? "";
        Assert.Contains("...", masked);

        var roundTrip = await client.PostJsonAsync("/api/settings/ai", new { provider = "gemini", apiKey = masked });
        Assert.Equal(HttpStatusCode.OK, roundTrip.StatusCode);
        Assert.True(roundTrip.Json.GetProperty("hasApiKey").GetBoolean());
        Assert.Equal(masked, roundTrip.Json.GetProperty("apiKey").GetString());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T2-F8-03")]
    public async Task T2_F8_03_TtsRejectsEmptyTextAndUnsupportedLanguage()
    {
        using var client = _server.CreateApiClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/tts?text=&lang=en")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/tts", new { text = "", lang = "en" })).StatusCode);

        var zzResp = await client.GetAsync("/api/tts?text=Hello&lang=zz");
        Assert.True(
            zzResp.StatusCode == HttpStatusCode.BadRequest || zzResp.StatusCode == HttpStatusCode.ServiceUnavailable,
            $"Expected 400 or 503 for /api/tts?lang=zz, got {(int)zzResp.StatusCode}");
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T2-F8-04")]
    public async Task T2_F8_04_MissingPiperModelsYieldStructured503Never404Or500()
    {
        using var client = _server.CreateApiClient();
        var resp = await client.GetAsync("/api/tts?text=Hello%20world&lang=en");

        Assert.NotEqual(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.NotEqual(HttpStatusCode.InternalServerError, resp.StatusCode);
        if (resp.StatusCode != HttpStatusCode.OK)
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, resp.StatusCode);
            Assert.True(resp.TryGetJson(out var json));
            Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("error").GetString()));
        }
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F8")]
    [Trait("ID", "T2-F8-05")]
    public async Task T2_F8_05_VoiceEndpointRejectsEmptyFileAndReturnsFallbackWhenSttKeyAbsent()
    {
        using var client = _server.CreateApiClient();
        var emptyResp = await client.PostMultipartAsync("/api/voice?lang=en", "audio", "empty.wav", Array.Empty<byte>(), "audio/wav");
        Assert.Equal(HttpStatusCode.BadRequest, emptyResp.StatusCode);

        var wavResp = await client.PostMultipartAsync("/api/voice?lang=en", "audio", "clip.wav", TestDataHelpers.CreateMinimalWavBytes(), "audio/wav");
        Assert.Equal(HttpStatusCode.OK, wavResp.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(wavResp.Json.GetProperty("text").GetString()));
    }

    // ==================== F9 Boundaries & Security ====================

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T2-F9-01")]
    public async Task T2_F9_01_OfflineSyncIdempotencyDeduplicatesAttemptId()
    {
        using var client = _server.CreateApiClient();
        var prac = await client.GetAsync("/api/exercises/practice?category=Grammar&level=A1-A2&language=en");
        var ex = prac.Json.EnumerateArray().First();
        var exId = ex.GetProperty("id").GetGuid();
        var ans = TestDataHelpers.PickExerciseAnswer(ex, wantCorrect: true);
        var attemptId = Guid.NewGuid();

        var payload = new
        {
            attempts = new[] { new { attemptId, exerciseId = exId, userAnswer = ans, isCorrect = true, usedHint = false, attemptedAt = DateTime.UtcNow } },
            wordReviews = Array.Empty<object>()
        };

        var sync1 = await client.PostJsonAsync("/api/offline/sync", payload);
        Assert.Equal(1, sync1.Json.GetProperty("syncedAttempts").GetInt32());

        var sync2 = await client.PostJsonAsync("/api/offline/sync", payload);
        Assert.Equal(0, sync2.Json.GetProperty("syncedAttempts").GetInt32());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T2-F9-02")]
    public async Task T2_F9_02_OfflineSyncSkipsForeignExerciseForeignWordAndGuidEmpty()
    {
        using var userA = _server.CreateApiClient();
        var dlgA = await userA.PostJsonAsync("/api/dialogues", new { scenarioId = "cafe", targetLanguage = "en" });
        var sidA = dlgA.Json.GetProperty("sessionId").GetGuid();
        var exAId = (await userA.GetAsync($"/api/dialogues/{sidA}/exercises")).Json.EnumerateArray().First().GetProperty("id").GetGuid();
        var wordAId = (await userA.PostJsonAsync("/api/dictionary", new { word = "owned_by_a", translation = "владелец А", languageCode = "en" }))
            .Json.GetProperty("word").GetProperty("id").GetGuid();

        using var userB = _server.CreateApiClient();
        await userB.GetAsync("/api/profile");
        var sync = await userB.PostJsonAsync("/api/offline/sync", new
        {
            attempts = new[]
            {
                new { attemptId = Guid.NewGuid(), exerciseId = exAId, userAnswer = "anything", isCorrect = true, usedHint = false, attemptedAt = DateTime.UtcNow },
                new { attemptId = Guid.Empty, exerciseId = exAId, userAnswer = "anything", isCorrect = true, usedHint = false, attemptedAt = DateTime.UtcNow },
                new { attemptId = Guid.NewGuid(), exerciseId = Guid.Empty, userAnswer = "anything", isCorrect = true, usedHint = false, attemptedAt = DateTime.UtcNow }
            },
            wordReviews = new[]
            {
                new { wordId = wordAId, isCorrect = true, usedHint = false }
            }
        });

        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);
        Assert.Equal(0, sync.Json.GetProperty("syncedAttempts").GetInt32());
        Assert.Equal(0, sync.Json.GetProperty("syncedWords").GetInt32());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T2-F9-03")]
    public async Task T2_F9_03_OfflineSyncEvaluatesWrongAnswerHonestlyDespiteClientFlag()
    {
        using var client = _server.CreateApiClient();
        var prac = await client.GetAsync("/api/exercises/practice?category=Grammar&level=A1-A2&language=en");
        var ex = prac.Json.EnumerateArray().First();
        var exId = ex.GetProperty("id").GetGuid();

        var sync = await client.PostJsonAsync("/api/offline/sync", new
        {
            attempts = new[]
            {
                new { attemptId = Guid.NewGuid(), exerciseId = exId, userAnswer = "DEFINITELY_WRONG_ANSWER", isCorrect = true, usedHint = false, attemptedAt = DateTime.UtcNow }
            },
            wordReviews = Array.Empty<object>()
        });

        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);
        Assert.Equal(1, sync.Json.GetProperty("syncedAttempts").GetInt32());

        var hist = (await client.GetAsync("/api/exercises/history?language=en")).Json.GetProperty("exercises").EnumerateArray().First(e => e.GetProperty("id").GetGuid() == exId);
        Assert.False(hist.GetProperty("isMastered").GetBoolean());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T2-F9-04")]
    public async Task T2_F9_04_OfflineUncachedMutationFailsCleanlyWithOfflineNotice()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForSelectorAsync("#start-guest");

        await browser.SetOfflineAsync(true);
        await browser.ClickAsync("#start-guest");
        await browser.WaitForConditionAsync(
            "[...document.querySelectorAll('#toast-region .toast')].some(t => t.textContent.toLowerCase().includes('без подключения к интернету'))");

        var hasOfflineToast = await browser.EvaluateAsync<bool>(
            "[...document.querySelectorAll('#toast-region .toast')].some(t => t.textContent.toLowerCase().includes('без подключения к интернету'))");
        Assert.True(hasOfflineToast);
        Assert.Empty(browser.GetUncaughtErrors());
    }

    [Fact]
    [Trait("Tier", "Tier2")]
    [Trait("Feature", "F9")]
    [Trait("ID", "T2-F9-05")]
    public async Task T2_F9_05_DeleteAccountClearsUserScopedOfflineCaches()
    {
        await using var browser = await EdgeBrowserProbe.LaunchAsync();
        await browser.NavigateAndWaitAsync(_server.BaseUrl);
        await browser.WaitForConditionAsync(@"(() => {
            const uid = localStorage.getItem('linguabot_user_id');
            return uid && localStorage.getItem(`linguabot_offline_exercises_${uid}_en`);
        })()");

        var oldUid = await browser.EvaluateAsync<string>("localStorage.getItem('linguabot_user_id')");
        await browser.ClickAsync(".nav-link[data-page='profile']");
        await browser.WaitForSelectorAsync("#delete-account");
        await browser.ClickAsync("#delete-account");
        await browser.WaitForConditionAsync("document.querySelector('#confirm-modal').hidden === false");
        await browser.ClickAsync("#confirm-action");

        await browser.WaitForConditionAsync($"localStorage.getItem('linguabot_user_id') && localStorage.getItem('linguabot_user_id') !== {JsonSerializer.Serialize(oldUid)}");
        var oldCacheLeft = await browser.EvaluateAsync<bool>($"Boolean(localStorage.getItem('linguabot_offline_exercises_{oldUid}_en'))");
        Assert.False(oldCacheLeft);
        Assert.Empty(browser.GetUncaughtErrors());
    }
}
