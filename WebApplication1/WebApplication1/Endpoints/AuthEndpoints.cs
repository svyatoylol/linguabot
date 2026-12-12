using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LinguaBot.Models;
using LinguaBot.Services;
using Microsoft.AspNetCore.DataProtection;

namespace LinguaBot.Endpoints;

public static class AuthEndpoints
{
    public const string CookieName = "linguabot_guest";
    private const string CookiePurpose = "LinguaBot.SessionCookie.v1";
    private const string HttpContextUserKey = "LinguaBot.CurrentUser";
    private sealed record VkOAuthState(string CodeVerifier, string RedirectUri, DateTime ExpiresAt);
    private static readonly ConcurrentDictionary<string, DateTime> YandexOAuthStates = new();
    private static readonly ConcurrentDictionary<string, VkOAuthState> VkOAuthStates = new();

    private static readonly ConcurrentDictionary<string, OtpRecord> PhoneOtps = new(StringComparer.Ordinal);
    private static readonly object OtpLock = new();
    private sealed class LoginRateRecord
    {
        public int FailedCount { get; set; }
        public DateTime WindowStart { get; set; }
        public DateTime? LockedUntil { get; set; }
    }
    private static readonly ConcurrentDictionary<string, LoginRateRecord> LoginAttempts = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object LoginRateLock = new();

    private sealed class OtpRecord
    {
        public byte[] Salt { get; set; } = Array.Empty<byte>();
        public byte[] CodeHash { get; set; } = Array.Empty<byte>();
        public DateTime ExpiresAt { get; set; }
        public int FailedAttempts { get; set; }
        public List<DateTime> SendTimestamps { get; } = new();
    }

    public static void MapAuthEndpoints(this WebApplication app)
    {
        // Регистрация нового пользователя
        app.MapPost("/api/auth/register", (RegisterRequest req, HttpContext ctx, LinguaDataStore store) =>
        {
            if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
            {
                return Results.BadRequest(new { error = "Укажите Email и пароль." });
            }

            var email = req.Email.Trim().ToLowerInvariant();
            if (!IsValidEmail(email))
            {
                return Results.BadRequest(new { error = "Некорректный формат Email." });
            }

            var password = req.Password.Trim();
            if (password.Length < 4)
            {
                return Results.BadRequest(new { error = "Пароль должен содержать не менее 4 символов." });
            }

            var currentUser = TryGetCurrentUser(ctx, store);
            User targetUser;

            lock (store.SyncRoot)
            {
                bool canReuseCurrent = currentUser != null &&
                    string.IsNullOrEmpty(currentUser.PasswordHash) &&
                    string.IsNullOrEmpty(currentUser.Phone) &&
                    string.IsNullOrEmpty(currentUser.Email);

                targetUser = canReuseCurrent ? currentUser! : store.GetOrCreateUser(null);

                bool emailTaken = store.Users.Values.Any(u =>
                    u.Id != targetUser.Id &&
                    !string.IsNullOrWhiteSpace(u.Email) &&
                    u.Email.Equals(email, StringComparison.OrdinalIgnoreCase));

                if (emailTaken)
                {
                    return Results.Conflict(new { error = "Пользователь с таким Email уже зарегистрирован. Пожалуйста, перейдите на вкладку «Вход»." });
                }

                targetUser.Email = email;
                targetUser.Name = string.IsNullOrWhiteSpace(req.Name) ? email.Split('@')[0] : req.Name.Trim();
                targetUser.PasswordHash = LinguaDataStore.HashPassword(targetUser, password);

                store.Users[targetUser.Id] = targetUser;
                store.SaveToDisk();
            }

            ctx.Items[HttpContextUserKey] = targetUser;
            SetUserCookie(ctx, targetUser.Id);

            return Results.Ok(new
            {
                message = "Аккаунт успешно создан!",
                user = BuildUserProfile(targetUser)
            });
        });

        // Вход по имени пользователя или Email и паролю
        app.MapPost("/api/auth/login", (LoginRequest req, HttpContext ctx, LinguaDataStore store) =>
        {
            if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
            {
                return Results.BadRequest(new { error = "Укажите имя пользователя или Email и пароль." });
            }

            var identifier = req.Email.Trim();
            var password = req.Password.Trim();
            var clientIp = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var rateKey = $"{clientIp}:{identifier.ToLowerInvariant()}";
            var nowUtc = DateTime.UtcNow;

            lock (LoginRateLock)
            {
                if (LoginAttempts.Count > 1000)
                {
                    foreach (var kv in LoginAttempts.ToList())
                    {
                        if ((kv.Value.LockedUntil ?? kv.Value.WindowStart.AddMinutes(5)) < nowUtc)
                            LoginAttempts.TryRemove(kv.Key, out _);
                    }
                }
                if (LoginAttempts.TryGetValue(rateKey, out var rec) && rec.LockedUntil.HasValue && rec.LockedUntil.Value > nowUtc)
                {
                    return Results.Json(new { error = "Слишком много неудачных попыток входа. Попробуйте через несколько минут." }, statusCode: 429);
                }
            }

            void RecordFailedLogin()
            {
                lock (LoginRateLock)
                {
                    var now = DateTime.UtcNow;
                    if (!LoginAttempts.TryGetValue(rateKey, out var rec) || now - rec.WindowStart > TimeSpan.FromMinutes(5))
                    {
                        rec = new LoginRateRecord { FailedCount = 0, WindowStart = now };
                        LoginAttempts[rateKey] = rec;
                    }
                    rec.FailedCount++;
                    if (rec.FailedCount >= 10)
                    {
                        rec.LockedUntil = now.AddMinutes(5);
                    }
                }
            }

            User? user;

            lock (store.SyncRoot)
            {
                user = store.Users.Values.FirstOrDefault(u =>
                    !string.IsNullOrWhiteSpace(u.Email) &&
                    u.Email.Equals(identifier, StringComparison.OrdinalIgnoreCase));

                if (user == null && !identifier.Contains('@'))
                {
                    var nameMatches = store.Users.Values
                        .Where(u => !string.IsNullOrWhiteSpace(u.Name) &&
                                    u.Name.Equals(identifier, StringComparison.OrdinalIgnoreCase) &&
                                    !string.IsNullOrEmpty(u.PasswordHash))
                        .ToList();

                    if (nameMatches.Count > 1)
                    {
                        return Results.Conflict(new { error = "Найдено несколько аккаунтов с таким именем. Пожалуйста, войдите по Email." });
                    }

                    user = nameMatches.FirstOrDefault();
                }
            }

            if (user == null)
            {
                RecordFailedLogin();
                return Results.BadRequest(new { error = "Пользователь не найден. Проверьте логин/Email или зарегистрируйтесь на вкладке «Регистрация»." });
            }

            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                RecordFailedLogin();
                return Results.BadRequest(new { error = "Для этого аккаунта ещё не установлен пароль. Пожалуйста, перейдите на вкладку «Регистрация»." });
            }

            if (!LinguaDataStore.VerifyPassword(user, password, user.PasswordHash, out var needsRehash))
            {
                RecordFailedLogin();
                return Results.BadRequest(new { error = "Неверный пароль. Попробуйте ещё раз." });
            }

            LoginAttempts.TryRemove(rateKey, out _);

            if (needsRehash)
            {
                lock (store.SyncRoot)
                {
                    user.PasswordHash = LinguaDataStore.HashPassword(user, password);
                    store.Users[user.Id] = user;
                    store.SaveToDisk();
                }
            }

            ctx.Items[HttpContextUserKey] = user;
            SetUserCookie(ctx, user.Id);

            return Results.Ok(new
            {
                message = "Вход выполнен успешно!",
                user = BuildUserProfile(user)
            });
        });

        // Запрос на сброс пароля
        app.MapPost("/api/auth/password/reset", (PasswordResetRequest req, IConfiguration config) =>
        {
            if (string.IsNullOrWhiteSpace(req.Email) || !IsValidEmail(req.Email.Trim()))
            {
                return Results.BadRequest(new { error = "Укажите корректный Email." });
            }

            bool hasEmailTransport = !string.IsNullOrWhiteSpace(config["Smtp:Host"]) ||
                                     !string.IsNullOrWhiteSpace(config["Email:ApiKey"]);

            if (!hasEmailTransport)
            {
                return Results.Json(
                    new { error = "Сервис восстановления пароля по Email не настроен на сервере." },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            return Results.Json(
                new { error = "Отправка писем временно недоступна." },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        });

        // OAuth провайдеры (Yandex, VK и др.)
        app.MapPost("/api/auth/oauth/{provider}", (string provider, HttpContext ctx, IConfiguration config) =>
        {
            if (string.IsNullOrWhiteSpace(provider))
            {
                return Results.BadRequest(new { error = "Провайдер авторизации не указан." });
            }

            var providerCode = provider.Trim().ToLowerInvariant();
            if (providerCode == "yandex")
            {
                var (clientId, clientSecret, redirectUri) = ResolveYandexOAuthConfig(ctx, config);
                if (!string.IsNullOrWhiteSpace(clientId) && !string.IsNullOrWhiteSpace(clientSecret))
                {
                    var state = CreateYandexOAuthState();
                    var authorizeUrl =
                        $"https://oauth.yandex.ru/authorize?response_type=code" +
                        $"&client_id={Uri.EscapeDataString(clientId)}" +
                        $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                        $"&state={Uri.EscapeDataString(state)}";
                    return Results.Ok(new { redirectUrl = authorizeUrl });
                }
            }
            else if (providerCode == "vk")
            {
                var (clientId, redirectUri) = ResolveVkOAuthConfig(ctx, config);
                if (!string.IsNullOrWhiteSpace(clientId))
                {
                    var (state, codeChallenge) = CreateVkOAuthState(redirectUri);
                    var authorizeUrl =
                        $"https://id.vk.com/authorize?response_type=code" +
                        $"&client_id={Uri.EscapeDataString(clientId)}" +
                        $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                        $"&state={Uri.EscapeDataString(state)}" +
                        $"&code_challenge={Uri.EscapeDataString(codeChallenge)}" +
                        $"&code_challenge_method=S256" +
                        $"&scope=email";
                    return Results.Ok(new { redirectUrl = authorizeUrl });
                }
            }

            var providerTitle = providerCode switch
            {
                "yandex" => "Яндекс",
                "vk" => "VK",
                _ => char.ToUpper(providerCode[0]) + providerCode[1..]
            };

            return Results.Json(
                new { error = $"Авторизация через {providerTitle} временно недоступна (OAuth-провайдер не настроен). Используйте вход по Email и паролю." },
                statusCode: StatusCodes.Status501NotImplemented);
        });

        app.MapGet("/api/auth/oauth/yandex/start", (HttpContext ctx, IConfiguration config) =>
        {
            var (clientId, clientSecret, redirectUri) = ResolveYandexOAuthConfig(ctx, config);
            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            {
                return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Авторизация через Яндекс не настроена на сервере.") + "#today");
            }

            var state = CreateYandexOAuthState();
            var authorizeUrl =
                $"https://oauth.yandex.ru/authorize?response_type=code" +
                $"&client_id={Uri.EscapeDataString(clientId)}" +
                $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                $"&state={Uri.EscapeDataString(state)}";
            return Results.Redirect(authorizeUrl);
        });

        app.MapGet("/api/auth/oauth/yandex/callback", async (
            string? code,
            string? state,
            string? error,
            HttpContext ctx,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            LinguaDataStore store,
            CancellationToken ct) =>
        {
            if (!string.IsNullOrWhiteSpace(error) ||
                string.IsNullOrWhiteSpace(code) ||
                string.IsNullOrWhiteSpace(state) ||
                !YandexOAuthStates.TryRemove(state, out var exp) ||
                exp < DateTime.UtcNow)
            {
                return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Авторизация через Яндекс отменена или устарела.") + "#today");
            }

            var (clientId, clientSecret, _) = ResolveYandexOAuthConfig(ctx, config);
            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            {
                return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Авторизация через Яндекс не настроена на сервере.") + "#today");
            }

            try
            {
                var client = httpClientFactory.CreateClient();
                using var tokenReq = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["client_id"] = clientId,
                    ["client_secret"] = clientSecret
                });

                using var tokenResp = await client.PostAsync("https://oauth.yandex.ru/token", tokenReq, ct);
                if (!tokenResp.IsSuccessStatusCode)
                {
                    return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Не удалось получить токен от Яндекс ID.") + "#today");
                }

                using var tokenDoc = JsonDocument.Parse(await tokenResp.Content.ReadAsStringAsync(ct));
                string? accessToken = tokenDoc.RootElement.TryGetProperty("access_token", out var atEl) ? atEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Яндекс ID не вернул access_token.") + "#today");
                }

                using var infoReq = new HttpRequestMessage(HttpMethod.Get, "https://login.yandex.ru/info?format=json");
                infoReq.Headers.Authorization = new AuthenticationHeaderValue("OAuth", accessToken);
                using var infoResp = await client.SendAsync(infoReq, ct);
                if (!infoResp.IsSuccessStatusCode)
                {
                    return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Не удалось получить профиль из Яндекс ID.") + "#today");
                }

                using var infoDoc = JsonDocument.Parse(await infoResp.Content.ReadAsStringAsync(ct));
                var root = infoDoc.RootElement;

                string? yandexId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                string? email = root.TryGetProperty("default_email", out var emEl) ? emEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(email) &&
                    root.TryGetProperty("emails", out var emsEl) &&
                    emsEl.ValueKind == JsonValueKind.Array &&
                    emsEl.GetArrayLength() > 0)
                {
                    email = emsEl[0].GetString();
                }
                if (string.IsNullOrWhiteSpace(email))
                {
                    email = $"yandex_{yandexId ?? Guid.NewGuid().ToString("N")}@yandex.oauth";
                }

                string? displayName = null;
                foreach (var key in new[] { "display_name", "real_name", "first_name", "login" })
                {
                    if (root.TryGetProperty(key, out var valEl))
                    {
                        var val = valEl.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            displayName = val;
                            break;
                        }
                    }
                }
                displayName ??= "Пользователь Яндекс";

                User user;
                lock (store.SyncRoot)
                {
                    var existing = store.Users.Values.FirstOrDefault(u =>
                        !string.IsNullOrWhiteSpace(u.Email) &&
                        u.Email.Equals(email, StringComparison.OrdinalIgnoreCase));

                    if (existing != null)
                    {
                        user = existing;
                    }
                    else
                    {
                        user = new User
                        {
                            Name = displayName,
                            Email = email,
                            Settings = new UserSettings()
                        };
                        store.Users[user.Id] = user;
                        store.EnsureUserDictionaryWords(user.Id, user.Settings.LearningLanguage);
                    }
                    store.SaveToDisk();
                }

                SetUserCookie(ctx, user.Id);
                return Results.Redirect("/?oauth=yandex_ok#profile");
            }
            catch
            {
                return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Ошибка соединения с Яндекс ID.") + "#today");
            }
        });

        app.MapGet("/api/auth/oauth/vk/start", (HttpContext ctx, IConfiguration config) =>
        {
            var (clientId, redirectUri) = ResolveVkOAuthConfig(ctx, config);
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Авторизация через VK не настроена на сервере.") + "#today");
            }

            var (state, codeChallenge) = CreateVkOAuthState(redirectUri);
            var authorizeUrl =
                $"https://id.vk.com/authorize?response_type=code" +
                $"&client_id={Uri.EscapeDataString(clientId)}" +
                $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                $"&state={Uri.EscapeDataString(state)}" +
                $"&code_challenge={Uri.EscapeDataString(codeChallenge)}" +
                $"&code_challenge_method=S256" +
                $"&scope=email";
            return Results.Redirect(authorizeUrl);
        });

        app.MapGet("/api/auth/oauth/vk/callback", async (
            string? code,
            string? state,
            string? device_id,
            string? error,
            HttpContext ctx,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            LinguaDataStore store,
            CancellationToken ct) =>
        {
            if (!string.IsNullOrWhiteSpace(error) ||
                string.IsNullOrWhiteSpace(code) ||
                string.IsNullOrWhiteSpace(state) ||
                string.IsNullOrWhiteSpace(device_id) ||
                !VkOAuthStates.TryRemove(state, out var vkState) ||
                vkState.ExpiresAt < DateTime.UtcNow)
            {
                return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Авторизация через VK отменена или устарела.") + "#today");
            }

            var (clientId, _) = ResolveVkOAuthConfig(ctx, config);
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Авторизация через VK не настроена на сервере.") + "#today");
            }

            try
            {
                var client = httpClientFactory.CreateClient();
                using var tokenReq = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["code_verifier"] = vkState.CodeVerifier,
                    ["client_id"] = clientId,
                    ["device_id"] = device_id,
                    ["redirect_uri"] = vkState.RedirectUri,
                    ["state"] = state
                });

                using var tokenResp = await client.PostAsync("https://id.vk.com/oauth2/auth", tokenReq, ct);
                if (!tokenResp.IsSuccessStatusCode)
                {
                    return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Не удалось получить токен от VK ID.") + "#today");
                }

                using var tokenDoc = JsonDocument.Parse(await tokenResp.Content.ReadAsStringAsync(ct));
                string? accessToken = tokenDoc.RootElement.TryGetProperty("access_token", out var atEl) ? atEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("VK ID не вернул access_token.") + "#today");
                }

                string? tokenUserId = null;
                if (tokenDoc.RootElement.TryGetProperty("user_id", out var tUidEl))
                {
                    tokenUserId = tUidEl.ValueKind == JsonValueKind.String ? tUidEl.GetString() : tUidEl.ToString();
                }

                using var infoReq = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = clientId,
                    ["access_token"] = accessToken
                });
                using var infoResp = await client.PostAsync("https://id.vk.com/oauth2/user_info", infoReq, ct);
                if (!infoResp.IsSuccessStatusCode)
                {
                    return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Не удалось получить профиль из VK ID.") + "#today");
                }

                using var infoDoc = JsonDocument.Parse(await infoResp.Content.ReadAsStringAsync(ct));
                var userEl = infoDoc.RootElement.TryGetProperty("user", out var uObj) ? uObj : infoDoc.RootElement;

                string? vkUserId = tokenUserId;
                if (userEl.TryGetProperty("user_id", out var uidEl))
                {
                    vkUserId = uidEl.ValueKind == JsonValueKind.String ? uidEl.GetString() : uidEl.ToString();
                }

                string? email = userEl.TryGetProperty("email", out var emEl) ? emEl.GetString()?.Trim() : null;
                if (string.IsNullOrWhiteSpace(email))
                {
                    email = $"vk_{vkUserId ?? Guid.NewGuid().ToString("N")}@vk.oauth";
                }

                string firstName = userEl.TryGetProperty("first_name", out var fnEl) ? (fnEl.GetString()?.Trim() ?? "") : "";
                string lastName = userEl.TryGetProperty("last_name", out var lnEl) ? (lnEl.GetString()?.Trim() ?? "") : "";
                string displayName = $"{firstName} {lastName}".Trim();
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    displayName = "Пользователь VK";
                }

                User user;
                lock (store.SyncRoot)
                {
                    var existing = store.Users.Values.FirstOrDefault(u =>
                        !string.IsNullOrWhiteSpace(u.Email) &&
                        u.Email.Equals(email, StringComparison.OrdinalIgnoreCase));

                    if (existing != null)
                    {
                        user = existing;
                    }
                    else
                    {
                        user = new User
                        {
                            Name = displayName,
                            Email = email,
                            Settings = new UserSettings()
                        };
                        store.Users[user.Id] = user;
                        store.EnsureUserDictionaryWords(user.Id, user.Settings.LearningLanguage);
                    }
                    store.SaveToDisk();
                }

                SetUserCookie(ctx, user.Id);
                return Results.Redirect("/?oauth=vk_ok#profile");
            }
            catch
            {
                return Results.Redirect("/?oauth_error=" + Uri.EscapeDataString("Ошибка соединения с VK ID.") + "#today");
            }
        });

        // Вход по номеру телефона: отправка кода
        app.MapPost("/api/auth/phone/send-code", (PhoneCodeRequest req, IConfiguration config, IWebHostEnvironment env) =>
        {
            var normalizedPhone = NormalizePhone(req.Phone);
            if (normalizedPhone == null)
            {
                return Results.BadRequest(new { error = "Укажите корректный номер телефона (7–15 цифр)." });
            }

            bool hasSmsProvider = !string.IsNullOrWhiteSpace(config["Sms:ApiKey"]);
            bool allowDemoOtp = env.IsDevelopment() || config.GetValue<bool>("Auth:AllowDemoPhoneOtp");

            if (!hasSmsProvider && !allowDemoOtp)
            {
                return Results.Json(
                    new { error = "SMS-авторизация не настроена на сервере. Пожалуйста, войдите по Email и паролю." },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            var now = DateTime.UtcNow;
            var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
            var salt = RandomNumberGenerator.GetBytes(16);
            var codeHash = ComputeOtpHash(salt, code);

            lock (OtpLock)
            {
                var record = PhoneOtps.GetOrAdd(normalizedPhone, _ => new OtpRecord());
                record.SendTimestamps.RemoveAll(ts => ts < now.AddMinutes(-10));
                if (record.SendTimestamps.Count >= 5)
                {
                    return Results.Json(
                        new { error = "Слишком много запросов кода подтверждения. Попробуйте позже." },
                        statusCode: StatusCodes.Status429TooManyRequests);
                }

                record.SendTimestamps.Add(now);
                record.Salt = salt;
                record.CodeHash = codeHash;
                record.ExpiresAt = now.AddMinutes(5);
                record.FailedAttempts = 0;
            }

            if (hasSmsProvider)
            {
                return Results.Ok(new
                {
                    message = "Код подтверждения отправлен по SMS.",
                    expiresInSeconds = 300
                });
            }

            return Results.Ok(new
            {
                message = $"Код подтверждения отправлен (демо-код: {code}).",
                demoCode = code,
                expiresInSeconds = 300
            });
        });

        // Вход по номеру телефона: проверка кода
        app.MapPost("/api/auth/phone/verify", (PhoneVerifyRequest req, HttpContext ctx, LinguaDataStore store) =>
        {
            var normalizedPhone = NormalizePhone(req.Phone);
            if (normalizedPhone == null || string.IsNullOrWhiteSpace(req.Code))
            {
                return Results.BadRequest(new { error = "Укажите корректный телефон и код." });
            }

            var submittedCode = req.Code.Trim();
            var now = DateTime.UtcNow;

            lock (OtpLock)
            {
                if (!PhoneOtps.TryGetValue(normalizedPhone, out var record) || now > record.ExpiresAt)
                {
                    PhoneOtps.TryRemove(normalizedPhone, out _);
                    return Results.BadRequest(new { error = "Код подтверждения не найден или истёк. Запросите новый код." });
                }

                if (record.FailedAttempts >= 5)
                {
                    return Results.Json(
                        new { error = "Превышено число попыток ввода кода. Запросите новый код." },
                        statusCode: StatusCodes.Status429TooManyRequests);
                }

                var candidateHash = ComputeOtpHash(record.Salt, submittedCode);
                if (!CryptographicOperations.FixedTimeEquals(candidateHash, record.CodeHash))
                {
                    record.FailedAttempts++;
                    if (record.FailedAttempts >= 5)
                    {
                        return Results.Json(
                            new { error = "Превышено число попыток ввода кода. Запросите новый код." },
                            statusCode: StatusCodes.Status429TooManyRequests);
                    }

                    return Results.BadRequest(new { error = "Неверный код подтверждения." });
                }

                PhoneOtps.TryRemove(normalizedPhone, out _);
            }

            User targetUser;
            var currentUser = TryGetCurrentUser(ctx, store);

            lock (store.SyncRoot)
            {
                var existingPhoneUser = store.Users.Values.FirstOrDefault(u =>
                    !string.IsNullOrWhiteSpace(u.Phone) &&
                    NormalizePhone(u.Phone) == normalizedPhone);

                if (existingPhoneUser != null)
                {
                    targetUser = existingPhoneUser;
                }
                else
                {
                    bool canBindCurrent = currentUser != null &&
                        string.IsNullOrEmpty(currentUser.PasswordHash) &&
                        string.IsNullOrEmpty(currentUser.Email) &&
                        string.IsNullOrEmpty(currentUser.Phone);

                    targetUser = canBindCurrent ? currentUser! : store.GetOrCreateUser(null);
                    targetUser.Phone = normalizedPhone;
                    if (string.IsNullOrEmpty(targetUser.Name) || targetUser.Name == "Гость" || targetUser.Name == "Ученик LinguaBot")
                    {
                        targetUser.Name = $"Пользователь {normalizedPhone[^Math.Min(4, normalizedPhone.Length)..]}";
                    }
                    store.Users[targetUser.Id] = targetUser;
                    store.SaveToDisk();
                }
            }

            ctx.Items[HttpContextUserKey] = targetUser;
            SetUserCookie(ctx, targetUser.Id);

            return Results.Ok(new
            {
                message = "Номер телефона подтверждён.",
                user = BuildUserProfile(targetUser)
            });
        });

        // Выход
        app.MapPost("/api/auth/logout", (HttpContext ctx) =>
        {
            ctx.Items.Remove(HttpContextUserKey);
            ClearUserCookie(ctx);
            return Results.Ok(new { message = "Вы вышли из аккаунта." });
        });
    }

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var trimmed = email.Trim();
        if (trimmed.Length > 254 || trimmed.Any(char.IsWhiteSpace)) return false;

        if (!MailAddress.TryCreate(trimmed, out var addr)) return false;
        if (!addr.Address.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) return false;

        var host = addr.Host;
        var dotIndex = host.IndexOf('.');
        return dotIndex > 0 && dotIndex < host.Length - 1 && !host.EndsWith('.');
    }

    public static string? NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        if (digits.Length < 7 || digits.Length > 15) return null;
        return "+" + digits;
    }

    private static byte[] ComputeOtpHash(byte[] salt, string code)
    {
        var codeBytes = Encoding.UTF8.GetBytes(code);
        var combined = new byte[salt.Length + 1 + codeBytes.Length];
        Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
        combined[salt.Length] = (byte)':';
        Buffer.BlockCopy(codeBytes, 0, combined, salt.Length + 1, codeBytes.Length);
        return SHA256.HashData(combined);
    }

    public static string ProtectUserId(HttpContext ctx, Guid userId)
    {
        var provider = ctx.RequestServices.GetRequiredService<IDataProtectionProvider>();
        var protector = provider.CreateProtector(CookiePurpose);
        return protector.Protect($"v1:{userId:N}");
    }

    public static Guid? TryUnprotectCookieUserId(HttpContext ctx)
    {
        if (!ctx.Request.Cookies.TryGetValue(CookieName, out var token) || string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            var provider = ctx.RequestServices.GetRequiredService<IDataProtectionProvider>();
            var protector = provider.CreateProtector(CookiePurpose);
            var payload = protector.Unprotect(token);
            if (payload.StartsWith("v1:", StringComparison.Ordinal) &&
                Guid.TryParseExact(payload.AsSpan(3), "N", out var userId) &&
                userId != Guid.Empty)
            {
                return userId;
            }
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (FormatException)
        {
            return null;
        }

        return null;
    }

    public static User? TryGetCurrentUser(HttpContext ctx, LinguaDataStore store)
    {
        if (ctx.Items.TryGetValue(HttpContextUserKey, out var cached) && cached is User cachedUser)
        {
            return cachedUser;
        }

        var cookieUserId = TryUnprotectCookieUserId(ctx);
        if (cookieUserId.HasValue && store.Users.TryGetValue(cookieUserId.Value, out var existing))
        {
            ctx.Items[HttpContextUserKey] = existing;
            return existing;
        }

        return null;
    }

    public static User GetOrCreateCurrentUser(HttpContext ctx, LinguaDataStore store)
    {
        var existing = TryGetCurrentUser(ctx, store);
        if (existing != null)
        {
            return existing;
        }

        var newUser = store.GetOrCreateUser(null);
        ctx.Items[HttpContextUserKey] = newUser;
        SetUserCookie(ctx, newUser.Id);
        return newUser;
    }

    public static void SetUserCookie(HttpContext ctx, Guid userId)
    {
        var protectedToken = ProtectUserId(ctx, userId);
        ctx.Response.Cookies.Append(CookieName, protectedToken, new CookieOptions
        {
            Path = "/",
            HttpOnly = true,
            Secure = ctx.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = TimeSpan.FromDays(365),
            IsEssential = true
        });
    }

    public static void ClearUserCookie(HttpContext ctx)
    {
        ctx.Response.Cookies.Delete(CookieName, new CookieOptions
        {
            Path = "/",
            HttpOnly = true,
            Secure = ctx.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true
        });
    }

    public static object BuildUserProfile(User user)
    {
        return new
        {
            user.Id,
            name = user.Name,
            email = user.Email ?? "email не указан",
            phone = user.Phone,
            hasPassword = !string.IsNullOrEmpty(user.PasswordHash),
            nativeLanguage = user.Settings.NativeLanguage,
            targetLanguage = user.Settings.LearningLanguage,
            level = user.Settings.Level,
            role = user.Role,
            remindersEnabled = user.RemindersEnabled,
            remindersTime = user.RemindersTime,
            timeZone = user.TimeZone,
            streakDays = user.StreakDays,
            daysLearning = user.DaysLearning,
            settings = new
            {
                learningLanguage = user.Settings.LearningLanguage,
                nativeLanguage = user.Settings.NativeLanguage,
                level = user.Settings.Level
            }
        };
    }

    private static string CreateYandexOAuthState()
    {
        var now = DateTime.UtcNow;
        foreach (var kv in YandexOAuthStates)
        {
            if (kv.Value < now) YandexOAuthStates.TryRemove(kv.Key, out _);
        }

        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        YandexOAuthStates[state] = now.AddMinutes(10);
        return state;
    }

    private static (string? clientId, string? clientSecret, string redirectUri) ResolveYandexOAuthConfig(
        HttpContext ctx,
        IConfiguration config)
    {
        string? clientId = config["OAuth:Yandex:ClientId"] ?? Environment.GetEnvironmentVariable("YANDEX_CLIENT_ID");
        string? clientSecret = config["OAuth:Yandex:ClientSecret"] ?? Environment.GetEnvironmentVariable("YANDEX_CLIENT_SECRET");
        string? redirectUri = config["OAuth:Yandex:RedirectUri"];

        if (string.IsNullOrWhiteSpace(redirectUri))
        {
            string proto = ctx.Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? ctx.Request.Scheme;
            redirectUri = $"{proto}://{ctx.Request.Host}/api/auth/oauth/yandex/callback";
        }

        return (clientId, clientSecret, redirectUri);
    }

    private static (string state, string codeChallenge) CreateVkOAuthState(string redirectUri)
    {
        var now = DateTime.UtcNow;
        foreach (var kv in VkOAuthStates)
        {
            if (kv.Value.ExpiresAt < now) VkOAuthStates.TryRemove(kv.Key, out _);
        }

        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var codeVerifier = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var challengeBytes = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        var codeChallenge = Convert.ToBase64String(challengeBytes)
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        VkOAuthStates[state] = new VkOAuthState(codeVerifier, redirectUri, now.AddMinutes(10));
        return (state, codeChallenge);
    }

    private static (string? clientId, string redirectUri) ResolveVkOAuthConfig(
        HttpContext ctx,
        IConfiguration config)
    {
        string? clientId = config["OAuth:Vk:ClientId"] ?? Environment.GetEnvironmentVariable("VK_CLIENT_ID");
        string? redirectUri = config["OAuth:Vk:RedirectUri"];

        if (string.IsNullOrWhiteSpace(redirectUri))
        {
            string proto = ctx.Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? ctx.Request.Scheme;
            redirectUri = $"{proto}://{ctx.Request.Host}/api/auth/oauth/vk/callback";
        }

        return (clientId, redirectUri);
    }
}

public record RegisterRequest(string? Name, string? Email, string? Password);
public record LoginRequest(string? Email, string? Password);
public record PasswordResetRequest(string Email);
public record PhoneCodeRequest(string Phone);
public record PhoneVerifyRequest(string Phone, string Code);
