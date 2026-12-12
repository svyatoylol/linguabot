using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using LinguaBot.Models;

namespace LinguaBot.Services;

public class NotificationService
{
    private readonly LinguaDataStore _store;
    private readonly IConfiguration _config;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        LinguaDataStore store,
        IConfiguration config,
        ILogger<NotificationService> logger)
    {
        _store = store;
        _config = config;
        _logger = logger;
        EnsureVapidKeys();
    }

    public (bool Enabled, string PublicKey) GetVapidPublicKey()
    {
        EnsureVapidKeys();
        var pub = _store.VapidPublicKey ?? "";
        return (!string.IsNullOrWhiteSpace(pub), pub);
    }

    private void EnsureVapidKeys()
    {
        var cfgPub = _config["Vapid:PublicKey"] ?? Environment.GetEnvironmentVariable("VAPID_PUBLIC_KEY");
        var cfgPriv = _config["Vapid:PrivateKey"] ?? Environment.GetEnvironmentVariable("VAPID_PRIVATE_KEY");

        lock (_store.SyncRoot)
        {
            if (!string.IsNullOrWhiteSpace(cfgPub) && !string.IsNullOrWhiteSpace(cfgPriv))
            {
                _store.VapidPublicKey = cfgPub.Trim();
                _store.VapidPrivateKey = cfgPriv.Trim();
                return;
            }

            if (!string.IsNullOrWhiteSpace(_store.VapidPublicKey) &&
                !string.IsNullOrWhiteSpace(_store.VapidPrivateKey))
            {
                return;
            }

            using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var parameters = ecdsa.ExportParameters(includePrivateParameters: true);

            // Uncompressed EC point: 0x04 || X (32 bytes) || Y (32 bytes)
            var pubBytes = new byte[65];
            pubBytes[0] = 0x04;
            Buffer.BlockCopy(parameters.Q.X!, 0, pubBytes, 1 + (32 - parameters.Q.X!.Length), parameters.Q.X!.Length);
            Buffer.BlockCopy(parameters.Q.Y!, 0, pubBytes, 33 + (32 - parameters.Q.Y!.Length), parameters.Q.Y!.Length);

            _store.VapidPublicKey = ToBase64Url(pubBytes);
            _store.VapidPrivateKey = ToBase64Url(parameters.D!);
            _store.SaveToDisk();
            _logger.LogInformation("[Notifications] Generated ECDSA P-256 VAPID keypair.");
        }
    }

    public static string ToBase64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static TimeSpan ParseTimeZoneOffset(string? tz)
    {
        return TryParseTimeZoneOffset(tz, out var offset) ? offset : TimeSpan.Zero;
    }

    public static bool TryParseTimeZoneOffset(string? tz, out TimeSpan offset)
    {
        offset = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(tz)) return false;
        var clean = tz.Trim();

        if (clean.Equals("UTC", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("GMT", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("Z", StringComparison.OrdinalIgnoreCase))
        {
            offset = TimeSpan.Zero;
            return true;
        }

        // Matches UTC+3, UTC-5, UTC+0, UTC+05:30, GMT+3, +03:00
        var m = Regex.Match(clean, @"^(?:UTC|GMT)?\s*([+-])\s*(\d{1,2})(?::(\d{2}))?$", RegexOptions.IgnoreCase);
        if (m.Success)
        {
            int sign = m.Groups[1].Value == "-" ? -1 : 1;
            int hours = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            int mins = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
            int totalMinutes = sign * (hours * 60 + mins);
            if (mins < 60 && totalMinutes >= -12 * 60 && totalMinutes <= 14 * 60)
            {
                offset = TimeSpan.FromMinutes(totalMinutes);
                return true;
            }
            return false;
        }

        try
        {
            var tzi = TimeZoneInfo.FindSystemTimeZoneById(clean);
            offset = tzi.GetUtcOffset(DateTime.UtcNow);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public UserNotification EnqueueNotification(
        Guid userId,
        string type,
        string title,
        string body,
        string url = "/#today",
        string? dedupeKey = null,
        bool saveToDisk = true)
    {
        return TryEnqueueNotification(userId, type, title, body, url, dedupeKey, saveToDisk).Notification;
    }

    private (UserNotification Notification, bool Created) TryEnqueueNotification(
        Guid userId,
        string type,
        string title,
        string body,
        string url = "/#today",
        string? dedupeKey = null,
        bool saveToDisk = true)
    {
        lock (_store.SyncRoot)
        {
            if (!string.IsNullOrWhiteSpace(dedupeKey))
            {
                var existing = _store.Notifications.Values.FirstOrDefault(n =>
                    n.UserId == userId &&
                    string.Equals(n.DedupeKey, dedupeKey, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    return (existing, false);
                }
            }

            var notif = new UserNotification
            {
                UserId = userId,
                Type = type,
                Title = title,
                Body = body,
                Url = string.IsNullOrWhiteSpace(url) ? "/#today" : url,
                DedupeKey = dedupeKey,
                IsAcknowledged = false,
                CreatedAt = DateTime.UtcNow
            };

            _store.Notifications[notif.Id] = notif;
            if (saveToDisk)
            {
                _store.SaveToDisk();
            }
            return (notif, true);
        }
    }

    public void EvaluateAllUsers()
    {
        bool anyCreated = false;
        foreach (var userId in _store.Users.Keys.ToList())
        {
            try
            {
                if (EvaluateDueNotificationsForUser(userId, deferSave: true))
                {
                    anyCreated = true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Notifications] Failed evaluating user {UserId}", userId);
            }
        }

        if (anyCreated)
        {
            _store.SaveToDisk();
        }
    }

    public bool EvaluateDueNotificationsForUser(Guid userId, bool deferSave = false, string uiLang = "ru")
    {
        if (!_store.Users.TryGetValue(userId, out var user) || !user.RemindersEnabled) return false;

        bool anyCreated = false;
        var utcNow = DateTime.UtcNow;
        var offset = ParseTimeZoneOffset(user.TimeZone);
        var localNow = utcNow + offset;
        var localDate = localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var utcDate = utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // 1. Daily Practice Reminder (strictly opt-in, respects RemindersTime + TimeZone, at most 1/day)
        var timeStr = string.IsNullOrWhiteSpace(user.RemindersTime) ? "19:00" : user.RemindersTime.Trim();
        if (TimeSpan.TryParseExact(timeStr, @"hh\:mm", CultureInfo.InvariantCulture, out var reminderTime))
        {
            var scheduledLocal = localNow.Date.Add(reminderTime);
            if (localNow >= scheduledLocal)
            {
                var todayPlan = _store.DailyPlanItems.Values
                    .Where(p => p.UserId == userId && (p.DayDate == utcDate || p.DayDate == localDate))
                    .ToList();

                bool allCompleted = todayPlan.Count > 0 && todayPlan.All(p => p.IsCompleted);
                if (!allCompleted)
                {
                    int remaining = todayPlan.Count > 0 ? todayPlan.Count(p => !p.IsCompleted) : 4;
                    var (dailyTitle, dailyBody) = UiLanguageHelper.GetNotificationText("daily_reminder", uiLang, timeStr, remaining);
                    if (TryEnqueueNotification(
                        userId,
                        "daily_reminder",
                        dailyTitle,
                        dailyBody,
                        "/#today",
                        $"daily_reminder:{localDate}",
                        saveToDisk: !deferSave).Created)
                    {
                        anyCreated = true;
                    }
                }
            }
        }

        // 2. SRS Due Words reminder (at most 1/day when user has due words)
        var dueWordsCount = _store.DictionaryWords.Values.Count(w =>
            w.UserId == userId &&
            !w.IsMastered &&
            w.NextReviewAt <= utcNow);

        if (dueWordsCount > 0)
        {
            var (srsTitle, srsBody) = UiLanguageHelper.GetNotificationText("srs_due", uiLang, dueWordsCount);
            if (TryEnqueueNotification(
                userId,
                "srs_due",
                srsTitle,
                srsBody,
                "/#dictionary",
                $"srs_due:{utcDate}",
                saveToDisk: !deferSave).Created)
            {
                anyCreated = true;
            }
        }

        // 3. Streak milestone notification (for streaks >= 3 days)
        if (user.StreakDays >= 3)
        {
            var (streakTitle, streakBody) = UiLanguageHelper.GetNotificationText("streak", uiLang, user.StreakDays);
            if (TryEnqueueNotification(
                userId,
                "progress_streak",
                streakTitle,
                streakBody,
                "/#progress",
                $"progress_streak:{user.StreakDays}",
                saveToDisk: !deferSave).Created)
            {
                anyCreated = true;
            }
        }

        return anyCreated;
    }

    public List<UserNotification> GetPendingForUser(Guid userId)
    {
        EvaluateDueNotificationsForUser(userId);
        return _store.Notifications.Values
            .Where(n => n.UserId == userId && !n.IsAcknowledged)
            .OrderByDescending(n => n.CreatedAt)
            .ToList();
    }

    public bool Acknowledge(Guid userId, Guid notificationId)
    {
        lock (_store.SyncRoot)
        {
            if (!_store.Notifications.TryGetValue(notificationId, out var notif) || notif.UserId != userId)
            {
                return false;
            }

            if (!notif.IsAcknowledged)
            {
                notif.IsAcknowledged = true;
                notif.AcknowledgedAt = DateTime.UtcNow;
                _store.SaveToDisk();
            }

            return true;
        }
    }
}

public class NotificationSchedulerHostedService : BackgroundService
{
    private readonly NotificationService _notificationService;
    private readonly ILogger<NotificationSchedulerHostedService> _logger;

    public NotificationSchedulerHostedService(
        NotificationService notificationService,
        ILogger<NotificationSchedulerHostedService> logger)
    {
        _notificationService = notificationService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _notificationService.EvaluateAllUsers();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[NotificationScheduler] Tick failed");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken)) break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
