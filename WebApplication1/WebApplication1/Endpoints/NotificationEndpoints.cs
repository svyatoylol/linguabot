using LinguaBot.Models;
using LinguaBot.Services;

namespace LinguaBot.Endpoints;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        // 1. Публичный VAPID-ключ для подписки браузера на Web Push
        app.MapGet("/api/notifications/vapid-public-key", (NotificationService notifService) =>
        {
            var (enabled, publicKey) = notifService.GetVapidPublicKey();
            return Results.Ok(new
            {
                enabled,
                publicKey
            });
        });

        // 2. Регистрация Web Push подписки текущего пользователя
        app.MapPost("/api/notifications/subscribe", (PushSubscribeRequest? req, HttpContext ctx, LinguaDataStore store) =>
        {
            if (req == null)
            {
                return Results.BadRequest(new { error = "Некорректные данные подписки." });
            }

            string endpoint = (req.Endpoint ?? "").Trim();
            string p256dh = (req.P256dh ?? req.Keys?.P256dh ?? "").Trim();
            string auth = (req.Auth ?? req.Keys?.Auth ?? "").Trim();

            if (string.IsNullOrWhiteSpace(endpoint) ||
                endpoint.Length > 2048 ||
                !Uri.TryCreate(endpoint, UriKind.Absolute, out var epUri) ||
                (epUri.Scheme != Uri.UriSchemeHttps && epUri.Scheme != Uri.UriSchemeHttp))
            {
                return Results.BadRequest(new { error = "Некорректный endpoint Web Push подписки." });
            }

            if (string.IsNullOrWhiteSpace(p256dh) || string.IsNullOrWhiteSpace(auth) ||
                p256dh.Length > 512 || auth.Length > 256)
            {
                return Results.BadRequest(new { error = "Отсутствуют или некорректны ключи шифрования Web Push (p256dh, auth)." });
            }

            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            int userSubCount;

            lock (store.SyncRoot)
            {
                var existing = store.PushSubscriptions.Values.FirstOrDefault(s =>
                    s.UserId == user.Id &&
                    string.Equals(s.Endpoint, endpoint, StringComparison.Ordinal));

                if (existing != null)
                {
                    existing.P256dh = p256dh;
                    existing.Auth = auth;
                }
                else
                {
                    var sub = new PushSubscriptionEntity
                    {
                        UserId = user.Id,
                        Endpoint = endpoint,
                        P256dh = p256dh,
                        Auth = auth,
                        CreatedAt = DateTime.UtcNow
                    };
                    store.PushSubscriptions[sub.Id] = sub;
                }

                userSubCount = store.PushSubscriptions.Values.Count(s => s.UserId == user.Id);
                store.SaveToDisk();
            }

            return Results.Ok(new
            {
                message = "Подписка на push-уведомления сохранена.",
                subscribed = true,
                count = userSubCount
            });
        });

        // 3. Отписка от Web Push уведомлений
        app.MapPost("/api/notifications/unsubscribe", (PushUnsubscribeRequest? req, HttpContext ctx, LinguaDataStore store) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            string endpoint = (req?.Endpoint ?? "").Trim();
            int removed = 0;

            lock (store.SyncRoot)
            {
                var toRemove = store.PushSubscriptions.Values
                    .Where(s => s.UserId == user.Id &&
                                (string.IsNullOrWhiteSpace(endpoint) ||
                                 string.Equals(s.Endpoint, endpoint, StringComparison.Ordinal)))
                    .Select(s => s.Id)
                    .ToList();

                foreach (var id in toRemove)
                {
                    if (store.PushSubscriptions.TryRemove(id, out _)) removed++;
                }

                store.SaveToDisk();
            }

            return Results.Ok(new
            {
                message = "Подписка на push-уведомления отключена.",
                subscribed = false,
                removed
            });
        });

        // 4. Отправка тестового уведомления текущему пользователю
        app.MapPost("/api/notifications/test", (HttpContext ctx, LinguaDataStore store, NotificationService notifService) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var (testTitle, testBody) = UiLanguageHelper.GetNotificationText("test", UiLanguageHelper.GetUiLang(ctx));
            var notif = notifService.EnqueueNotification(
                user.Id,
                "test",
                testTitle,
                testBody,
                "/#today");

            return Results.Ok(new
            {
                message = "Тестовое уведомление поставлено в очередь.",
                notification = new
                {
                    notif.Id,
                    notif.Type,
                    notif.Title,
                    notif.Body,
                    notif.Url,
                    notif.CreatedAt
                }
            });
        });

        // 5. Получение списка ожидающих (неподтверждённых) уведомлений текущего пользователя
        app.MapGet("/api/notifications/pending", (HttpContext ctx, LinguaDataStore store, NotificationService notifService) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            var pending = notifService.GetPendingForUser(user.Id)
                .Select(n => new
                {
                    n.Id,
                    n.Type,
                    n.Title,
                    n.Body,
                    n.Url,
                    n.CreatedAt
                })
                .ToList();

            return Results.Ok(new
            {
                count = pending.Count,
                notifications = pending
            });
        });

        // 6. Подтверждение доставки/прочтения уведомления (строгая изоляция по пользователю)
        app.MapPost("/api/notifications/{id:guid}/ack", (Guid id, HttpContext ctx, LinguaDataStore store, NotificationService notifService) =>
        {
            var user = AuthEndpoints.GetOrCreateCurrentUser(ctx, store);
            if (!notifService.Acknowledge(user.Id, id))
            {
                return Results.NotFound(new { error = "Уведомление не найдено." });
            }

            return Results.Ok(new
            {
                id,
                acknowledged = true
            });
        });
    }
}

public record PushSubscribeKeys(string? P256dh, string? Auth);
public record PushSubscribeRequest(string? Endpoint, string? P256dh, string? Auth, PushSubscribeKeys? Keys);
public record PushUnsubscribeRequest(string? Endpoint);
