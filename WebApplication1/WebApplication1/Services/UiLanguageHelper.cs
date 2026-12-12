namespace LinguaBot.Services;

public static class UiLanguageHelper
{
    public static string Normalize(string? lang)
    {
        return (lang ?? "").Trim().ToLowerInvariant() switch
        {
            "en" => "en",
            "es" => "es",
            "pl" => "pl",
            _ => "ru"
        };
    }

    public static string GetUiLang(HttpContext ctx)
    {
        if (ctx.Request.Headers.TryGetValue("X-Ui-Lang", out var v))
        {
            return Normalize(v.ToString());
        }
        return "ru";
    }

    public static string GetLanguageEnglishName(string uiLang) => Normalize(uiLang) switch
    {
        "en" => "English",
        "es" => "Spanish",
        "pl" => "Polish",
        _ => "Russian"
    };

    public static bool HasCyrillic(string? text) =>
        !string.IsNullOrEmpty(text) && text.Any(c => c >= '\u0400' && c <= '\u04FF');

    private static readonly (string RuPrefix, string En, string Es, string Pl)[] PromptPrefixes =
    {
        ("Заполните пропуск:", "Fill in the blank:", "Completa el espacio:", "Uzupełnij lukę:"),
        ("Выберите правильную форму даты:", "Choose the correct date form:", "Elige la forma correcta de la fecha:", "Wybierz poprawną formę daty:"),
        ("Выберите правильный вариант:", "Choose the correct option:", "Elige la opción correcta:", "Wybierz poprawną opcję:"),
        ("Выберите подходящее слово:", "Choose the appropriate word:", "Elige la palabra adecuada:", "Wybierz odpowiednie słowo:"),
        ("Выберите верный перевод:", "Choose the correct translation:", "Elige la traducción correcta:", "Wybierz poprawne tłumaczenie:"),
        ("Прослушайте и выберите:", "Listen and choose:", "Escucha y elige:", "Posłuchaj i wybierz:"),
        ("Переведите фразу:", "Translate the phrase:", "Traduce la frase:", "Przetłumacz zdanie:"),
        ("Переведите:", "Translate:", "Traduce:", "Przetłumacz:"),
        ("Как правильно сказать:", "How do you say:", "¿Cómo se dice correctamente?", "Jak poprawnie powiedzieć:"),
        ("Исправьте ошибку:", "Correct the mistake:", "Corrige el error:", "Popraw błąd:")
    };

    public static string TranslatePromptPrefix(string? question, string uiLang)
    {
        if (string.IsNullOrWhiteSpace(question)) return question ?? "";
        var lang = Normalize(uiLang);
        if (lang == "ru") return question;

        var trimmed = question.TrimStart();
        foreach (var (ru, en, es, pl) in PromptPrefixes)
        {
            if (trimmed.StartsWith(ru, StringComparison.OrdinalIgnoreCase))
            {
                var rest = trimmed[ru.Length..];
                var rep = lang switch { "en" => en, "es" => es, "pl" => pl, _ => ru };
                return rep + rest;
            }
        }
        return question;
    }

    public static (string Topic, string Description) TranslateRecommendation(
        string? topic, string? description, string targetLang, string uiLang)
    {
        var lang = Normalize(uiLang);
        if (lang == "ru") return (topic ?? "", description ?? "");

        string langName = (targetLang ?? "en").Trim().ToLowerInvariant() switch
        {
            "en" => lang switch { "es" => "Inglés", "pl" => "Angielski", _ => "English" },
            "es" => lang switch { "es" => "Español", "pl" => "Hiszpański", _ => "Spanish" },
            "pl" => lang switch { "es" => "Polaco", "pl" => "Polski", _ => "Polish" },
            "ru" => lang switch { "es" => "Ruso", "pl" => "Rosyjski", _ => "Russian" },
            _ => (targetLang ?? "EN").ToUpperInvariant()
        };

        string outTopic = topic ?? "";
        if (!string.IsNullOrWhiteSpace(topic) && HasCyrillic(topic))
        {
            if (topic.Contains("Стилистика и сложные конструкции", StringComparison.OrdinalIgnoreCase))
                outTopic = lang switch
                {
                    "es" => $"Estilo y estructuras complejas ({langName})",
                    "pl" => $"Stylistyka i złożone konstrukcje ({langName})",
                    _ => $"Style and complex structures ({langName})"
                };
            else if (topic.Contains("Базовая лексика", StringComparison.OrdinalIgnoreCase))
                outTopic = lang switch
                {
                    "es" => $"Vocabulario básico ({langName})",
                    "pl" => $"Podstawowe słownictwo ({langName})",
                    _ => $"Core vocabulary ({langName})"
                };
            else if (topic.Contains("Грамматика", StringComparison.OrdinalIgnoreCase))
                outTopic = lang switch
                {
                    "es" => $"Práctica de gramática ({langName})",
                    "pl" => $"Ćwiczenia gramatyczne ({langName})",
                    _ => $"Grammar practice ({langName})"
                };
            else if (topic.Contains("Разговорная практика", StringComparison.OrdinalIgnoreCase))
                outTopic = lang switch
                {
                    "es" => $"Práctica oral ({langName})",
                    "pl" => $"Praktyka konwersacyjna ({langName})",
                    _ => $"Speaking practice ({langName})"
                };
            else
                outTopic = lang switch
                {
                    "es" => $"Repaso recomendado ({langName})",
                    "pl" => $"Zalecana powtórka ({langName})",
                    _ => $"Recommended review ({langName})"
                };
        }

        string outDesc = description ?? "";
        if (!string.IsNullOrWhiteSpace(description) && HasCyrillic(description))
        {
            if (description.Contains("Потренируйте связки", StringComparison.OrdinalIgnoreCase))
                outDesc = lang switch
                {
                    "es" => "Practica conectores, marcadores discursivos y elección precisa de verbos.",
                    "pl" => "Ćwicz spójniki, wyrażenia wprowadzające i precyzyjny dobór czasowników.",
                    _ => "Practice connectors, discourse markers, and precise verb choices in dialogue."
                };
            else if (description.Contains("Повторите ключевые слова", StringComparison.OrdinalIgnoreCase))
                outDesc = lang switch
                {
                    "es" => "Repasa palabras y expresiones clave en contexto.",
                    "pl" => "Powtórz kluczowe słowa i zwroty w kontekście.",
                    _ => "Review key words and expressions in context."
                };
            else
                outDesc = lang switch
                {
                    "es" => "Practica este tema en un diálogo breve o ejercicio adaptativo.",
                    "pl" => "Przećwicz ten temat w krótkim dialogu lub zadaniu adaptacyjnym.",
                    _ => "Practice this topic in a short dialogue or adaptive exercise."
                };
        }

        return (outTopic, outDesc);
    }

    public static string GetDialogueTipPrefix(string original, string corrected, string uiLang) => Normalize(uiLang) switch
    {
        "en" => $"💡 Quick tip: Instead of \"{original}\", it sounds more natural to say \"{corrected}\".",
        "es" => $"💡 Consejo: En lugar de \"{original}\", es más natural decir \"{corrected}\".",
        "pl" => $"💡 Wskazówka: Zamiast \"{original}\" naturalniej brzmi \"{corrected}\".",
        _ => $"💡 Небольшая подсказка: Вместо «{original}» естественнее сказать «{corrected}»."
    };

    public static string GetGreatReplyText(string uiLang) => Normalize(uiLang) switch
    {
        "en" => "Great reply! The conversation flows smoothly without grammar issues.",
        "es" => "¡Excelente respuesta! La conversación fluye sin errores gramaticales.",
        "pl" => "Świetna odpowiedź! Rozmowa przebiega płynnie bez błędów gramatycznych.",
        _ => "Отличная реплика! Беседа продолжается без грамматических сбоев."
    };

    public static (string Title, string Body) GetNotificationText(string key, string uiLang, params object[] args)
    {
        var lang = Normalize(uiLang);
        return key switch
        {
            "daily_reminder" => lang switch
            {
                "en" => ("Time to practice in LinguaBot!", $"Scheduled for {args[0]}: {args[1]} daily plan step(s) left (15 min of practice)."),
                "es" => ("¡Hora de practicar en LinguaBot!", $"Programado para las {args[0]}: quedan {args[1]} paso(s) del plan diario (15 min de práctica)."),
                "pl" => ("Czas na ćwiczenia w LinguaBot!", $"Zaplanowano na {args[0]}: pozostało {args[1]} krok(ów) planu dnia (15 min praktyki)."),
                _ => ("Время практики в LinguaBot!", $"Запланировано на {args[0]}: осталось {args[1]} шага(ов) плана дня (15 минут практики).")
            },
            "srs_due" => lang switch
            {
                "en" => ("Word review (SRS)", $"You have {args[0]} word(s) ready for spaced repetition in your dictionary."),
                "es" => ("Repaso de palabras (SRS)", $"Tienes {args[0]} palabra(s) listas para repaso espaciado en tu diccionario."),
                "pl" => ("Powtórka słówek (SRS)", $"Masz {args[0]} słówek gotowych do powtórki interwałowej w słowniku."),
                _ => ("Повторение слов (SRS)", $"У вас {args[0]} слов(а) готовы к интервальному повторению в словаре.")
            },
            "streak" => lang switch
            {
                "en" => ($"🔥 Study streak: {args[0]} day(s) in a row!", "Great pace! Keep up daily practice to maintain your streak."),
                "es" => ($"🔥 Racha de estudio: ¡{args[0]} día(s) seguidos!", "¡Excelente ritmo! Sigue practicando cada día para no perder tu racha."),
                "pl" => ($"🔥 Seria nauki: {args[0]} dni z rzędu!", "Świetne tempo! Ćwicz codziennie, aby nie stracić serii."),
                _ => ($"🔥 Серия занятий: {args[0]} дн. подряд!", "Отличный темп! Продолжайте ежедневную практику, чтобы не потерять серию.")
            },
            _ => lang switch
            {
                "en" => ("LinguaBot notification", "Notifications are working!"),
                "es" => ("Notificación de LinguaBot", "¡Las notificaciones funcionan!"),
                "pl" => ("Powiadomienie LinguaBot", "Powiadomienia działają!"),
                _ => ("Уведомление LinguaBot", "Уведомления работают!")
            }
        };
    }
}
