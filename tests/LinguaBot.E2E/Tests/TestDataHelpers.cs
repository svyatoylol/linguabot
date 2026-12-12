using System.Text.Json;
using LinguaBot.E2E.Infrastructure;

namespace LinguaBot.E2E.Tests;

internal static class TestDataHelpers
{
    public static string UniqueEmail(string prefix = "e2e")
        => $"{prefix}_{Guid.NewGuid():N}@example.test";

    public static string UniquePhone()
    {
        var num = Math.Abs(BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0)) % 9000000 + 1000000;
        return $"+7999{num}";
    }

    public static byte[] CreateMinimalWavBytes()
    {
        // Valid 44-byte PCM WAV header + 160 bytes of silence
        var bytes = new byte[44 + 160];
        System.Text.Encoding.ASCII.GetBytes("RIFF").CopyTo(bytes, 0);
        BitConverter.GetBytes(bytes.Length - 8).CopyTo(bytes, 4);
        System.Text.Encoding.ASCII.GetBytes("WAVE").CopyTo(bytes, 8);
        System.Text.Encoding.ASCII.GetBytes("fmt ").CopyTo(bytes, 12);
        BitConverter.GetBytes(16).CopyTo(bytes, 16);
        BitConverter.GetBytes((short)1).CopyTo(bytes, 20);
        BitConverter.GetBytes((short)1).CopyTo(bytes, 22);
        BitConverter.GetBytes(16000).CopyTo(bytes, 24);
        BitConverter.GetBytes(32000).CopyTo(bytes, 28);
        BitConverter.GetBytes((short)2).CopyTo(bytes, 32);
        BitConverter.GetBytes((short)16).CopyTo(bytes, 34);
        System.Text.Encoding.ASCII.GetBytes("data").CopyTo(bytes, 36);
        BitConverter.GetBytes(160).CopyTo(bytes, 40);
        return bytes;
    }

    private static readonly Dictionary<string, string> KnownPlacementAnswers = new(StringComparer.OrdinalIgnoreCase)
    {
        // EN
        ["She ___ to the gym three times a week."] = "goes",
        ["Could you please give me a ___ with these heavy boxes?"] = "hand",
        ["I haven't seen David ___ last Christmas."] = "since",
        ["If it rains tomorrow, we ___ the picnic."] = "will cancel",
        ["The meeting was ___ until next Tuesday due to illness."] = "postponed",
        ["By the time we arrived at the cinema, the film ___."] = "had already started",
        ["She asked me where I ___ during my vacation."] = "had stayed",
        ["Read: 'Despite the economic downturn, the startup exceeded its quarterly targets.' What happened?"] = "The startup performed better than expected",
        ["Had I known about the road closure, I ___ a different route."] = "would have taken",
        ["The CEO gave a very ___ speech that motivated the whole team."] = "compelling",
        ["Scarcely ___ the office when the phone began to ring incessantly."] = "had he entered",
        ["His explanation was so ___ that even the novices understood."] = "lucid",
        // ES
        ["Hola, yo ___ María y soy estudiante de idiomas."] = "soy",
        ["¿Dónde se compra el pan en español?"] = "En la panadería",
        ["Ayer nosotros ___ al cine a ver una película española."] = "fuimos",
        ["¿Cómo se pide la cuenta educadamente en un restaurante?"] = "La cuenta, por favor",
        ["Cuando llegamos a la estación, el tren ya ___."] = "había salido",
        ["La reunión de negocios fue ___ para el próximo martes."] = "pospuesta",
        ["El director me preguntó dónde ___ los documentos del proyecto."] = "había guardado",
        ["Lee: 'A pesar de la incertidumbre económica, la empresa superó las previsiones trimestrales.' ¿Qué pasó?"] = "La empresa obtuvo mejores resultados de lo esperado",
        ["Si hubiera sabido del atasco en la autovía, ___ otra ruta."] = "habría tomado",
        ["El ponente pronunció un discurso sumamente ___ que motivó al equipo."] = "convincente",
        ["Apenas ___ a la oficina cuando sonó el teléfono con urgencia."] = "había entrado",
        ["La explicación del analista fue tan ___ que disipó todas las dudas."] = "diáfana",
        // PL
        ["Dzień dobry, mam ___ Anna i mieszkam w Warszawie."] = "na imię",
        ["Poproszę jedną czarną ___ bez cukru."] = "kawę",
        ["Wczoraj ___ z przyjaciółmi w nowej restauracji."] = "byliśmy",
        ["Gdzie mogę kupić ___ na pociąg do Krakowa?"] = "bilet",
        ["Jeśli jutro będzie ładna pogoda, ___ na wycieczkę do lasu."] = "pójdziemy",
        ["Spotkanie zostało ___ na przyszły wtorek z powodu choroby dyrektora."] = "przełożone",
        ["Gdybym miał więcej wolnego czasu, chętnie ___ języków obcych."] = "uczyłbym się",
        ["Przeczytaj: 'Pomimo trudnych warunków rynkowych, firma osiągnęła rekordowy zysk.' Co to oznacza?"] = "Firma poradziła sobie znakomicie",
        ["Gdybyśmy nie spóźnili się na lotnisko, nasz samolot nie ___ bez nas."] = "odleciałby",
        ["Jego wystąpienie na konferencji było niezwykle ___ i zainspirowało słuchaczy."] = "błyskotliwe",
        ["Zaledwie ___ do biura, gdy telefon zaczął nieustannie dzwonić."] = "wszedł",
        ["Wyjaśnienie problemu było tak ___, że nawet początkujący natychmiast wszystko zrozumieli."] = "przejrzyste",
        // RU
        ["Она каждый день ___ в университет на метро."] = "ездит",
        ["Какое слово обозначает утренний приём пищи?"] = "Завтрак",
        ["Вчера мы ___ новый интересный фильм в кинотеатре."] = "посмотрели",
        ["Как вежливо обратиться к официанту, чтобы оплатить заказ?"] = "Принесите счёт, пожалуйста",
        ["К тому моменту, когда мы пришли на вокзал, поезд уже ___."] = "ушёл",
        ["Рабочая встреча была ___ на следующую пятницу из-за командировки директора."] = "перенесена",
        ["Коллега поинтересовался, где мы ___ отчёт о продажах."] = "сохранили",
        ["Прочитайте: 'Несмотря на сложную рыночную конъюнктуру, стартап перевыполнил квартальный план.' Что произошло?"] = "Компания показала результаты выше ожидаемых",
        ["Если бы мы заранее знали о перекрытии дорог, мы ___ другой маршрут."] = "выбрали бы",
        ["Выступление спикера на конференции было настолько ___, что вызвало овации зала."] = "убедительным",
        ["Едва только поезд ___ к перрону, как встречающие замахали цветами."] = "подошёл",
        ["Формулировка нового технического регламента была исключительно ___, исключающей двоякое толкование."] = "недвусмысленной"
    };

    public static string PickPlacementAnswer(JsonElement question, bool wantCorrect)
    {
        var prompt = question.GetProperty("prompt").GetString() ?? "";
        var options = question.GetProperty("options").EnumerateArray().Select(o => o.GetString() ?? "").ToList();

        var expected = KnownPlacementAnswers.TryGetValue(prompt, out var ans)
            ? ans
            : (options.FirstOrDefault() ?? "unknown");

        if (wantCorrect)
        {
            return options.FirstOrDefault(o => string.Equals(o, expected, StringComparison.OrdinalIgnoreCase))
                   ?? expected;
        }

        return options.FirstOrDefault(o => !string.Equals(o, expected, StringComparison.OrdinalIgnoreCase))
               ?? "WRONG_OPTION";
    }

    public static string PickExerciseAnswer(JsonElement exercise, bool wantCorrect = true)
    {
        var type = exercise.GetProperty("type").GetString() ?? "MultipleChoice";
        var question = exercise.GetProperty("question").GetString() ?? "";
        var options = exercise.TryGetProperty("options", out var optsEl) && optsEl.ValueKind == JsonValueKind.Array
            ? optsEl.EnumerateArray().Select(o => o.GetString() ?? "").ToList()
            : new List<string>();

        if (!wantCorrect)
        {
            if (options.Count > 1) return options[1];
            return "COMPLETELY_INCORRECT_ANSWER_XYZ";
        }

        if (options.Count > 0)
        {
            // Domain-known first option in catalog exercises unless shuffled; if shuffled, tests that solve via API can try options
            return options[0];
        }

        // Translation / FillInTheBlank known domain answers
        if (question.Contains("столик на двоих", StringComparison.OrdinalIgnoreCase))
            return "I would like to book a table for two for Friday evening.";
        if (question.Contains("счет-фактуру", StringComparison.OrdinalIgnoreCase))
            return "Could you please send me the invoice by the end of the day?";
        if (question.Contains("быстрый ответ и помощь", StringComparison.OrdinalIgnoreCase))
            return "Thank you for your prompt response and help.";
        if (question.Contains("единогласно поддержал стратегию", StringComparison.OrdinalIgnoreCase))
            return "Despite the ambiguous metrics, the board unanimously endorsed the strategy.";
        if (question.Contains("I ___", StringComparison.OrdinalIgnoreCase))
            return "work";

        return "I work";
    }

    public static async Task<bool> SolveExerciseCorrectlyAsync(ApiClient client, Guid sessionId, JsonElement exercise)
    {
        var exId = exercise.GetProperty("id").GetGuid();
        var options = exercise.TryGetProperty("options", out var optsEl) && optsEl.ValueKind == JsonValueKind.Array
            ? optsEl.EnumerateArray().Select(o => o.GetString() ?? "").ToList()
            : new List<string>();

        if (options.Count > 0)
        {
            foreach (var opt in options)
            {
                var resp = await client.PostJsonAsync($"/api/dialogues/{sessionId}/exercises/{exId}/attempts", new
                {
                    answer = opt,
                    usedHint = false
                });
                if (resp.IsSuccessStatusCode && resp.Json.GetProperty("isCorrect").GetBoolean())
                {
                    return true;
                }
            }
            return false;
        }

        var guess = PickExerciseAnswer(exercise, wantCorrect: true);
        var res = await client.PostJsonAsync($"/api/dialogues/{sessionId}/exercises/{exId}/attempts", new
        {
            answer = guess,
            usedHint = false
        });
        return res.IsSuccessStatusCode && res.Json.GetProperty("isCorrect").GetBoolean();
    }

    public static List<JsonElement> ExtractNotificationItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root.EnumerateArray().Select(e => e.Clone()).ToList();
        }
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("notifications", out var arr) &&
            arr.ValueKind == JsonValueKind.Array)
        {
            return arr.EnumerateArray().Select(e => e.Clone()).ToList();
        }
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("items", out var itemsArr) &&
            itemsArr.ValueKind == JsonValueKind.Array)
        {
            return itemsArr.EnumerateArray().Select(e => e.Clone()).ToList();
        }
        return new List<JsonElement>();
    }

    public static string? ExtractOtpCodeFromMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return null;
        var match = System.Text.RegularExpressions.Regex.Match(message, @"\b(\d{4,6})\b");
        return match.Success ? match.Groups[1].Value : null;
    }
}
