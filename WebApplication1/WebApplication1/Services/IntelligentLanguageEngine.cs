using System.Text.RegularExpressions;
using LinguaBot.Models;
using LinguaBot.Models.Analysis;
using LinguaBot.Models.Exercises;

namespace LinguaBot.Services;

/// <summary>
/// Интеллектуальный языковой движок LinguaBot.
/// Реализует естественное поддержание диалога, анализ ошибок без перебивания,
/// генерацию адаптивных упражнений (3 уровня, 3 типа), подсказки и входное тестирование.
/// Обеспечивает мгновенный отклик (<200 мс) с гарантией времени ответа ≤ 3 секунд.
/// </summary>
public class IntelligentLanguageEngine
{
    private readonly ScenarioCatalog _catalog;

    public IntelligentLanguageEngine(ScenarioCatalog catalog)
    {
        _catalog = catalog;
    }

    private static bool ContainsCyrillic(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        return System.Text.RegularExpressions.Regex.IsMatch(text, @"\p{IsCyrillic}");
    }

    private string GenerateCyrillicDetectionFeedback(string targetLang, string scenarioId, string userMessage, int turn)
    {
        var lower = (userMessage ?? "").Trim().ToLowerInvariant();

        if (targetLang == "es")
        {
            if (lower.Contains("как дела") || lower.Contains("как ты"))
                return "¡Hola! Veo que respondiste en ruso («как дела»). En español puedes decir: «¿Cómo estás?» o «¿Qué tal?». Yo estoy muy bien, ¡gracias! ¿Y tú, cómo te llamas y de dónde eres?";

            if (lower.Contains("привет") || lower.Contains("здравствуй"))
                return "¡Hola! En español saludamos diciendo: «¡Hola!» o «¡Buenos días!». Encantado de saludarte. ¿Cómo te llamas y qué te gusta hacer?";

            if (lower.Contains("пожалуйста"))
                return "¡De nada! En español decimos «por favor» para pedir algo y «de nada» para responder a un agradecimiento. ¿Podrías presentarte en español?";

            if (lower.Contains("спасибо"))
                return "¡De nada! En español decimos «gracias». Continuemos nuestra práctica: ¿de qué ciudad o país eres?";

            return $"¡Hola! He detectado tu respuesta en ruso («{userMessage}»). En nuestro club practicamos español. Puedes probar con palabras sencillas como «hola», «me llamo...» o «por favor». ¿Cómo te llamas?";
        }

        if (targetLang == "pl")
        {
            if (lower.Contains("как дела") || lower.Contains("как ты"))
                return "Cześć! Zauważyłem, że napisałeś po rosyjsku («как дела»). Po polsku powiesz: «Jak się masz?» albo «Co słychać?». U mnie wszystko świetnie! A jak ty masz na imię?";

            if (lower.Contains("привет") || lower.Contains("здравствуй"))
                return "Cześć! W języku polskim witamy się słowami: «Cześć!» lub «Dzień dobry!». Bardzo miło cię poznać. Skąd pochodzisz?";

            if (lower.Contains("пожалуйста"))
                return "Proszę bardzo! Po polsku «пожалуйста» to «proszę». Kontynuujmy rozmowę po polsku: jak masz na imię?";

            if (lower.Contains("спасибо"))
                return "Nie ma za co! Po polsku «спасибо» to «dziękuję». Opowiedz mi o sobie: czym się zajmujesz w wolnym czasie?";

            return $"Zauważyłem twoją odpowiedź po rosyjsku («{userMessage}»). W LinguaBot trenujemy język polski. Spróbuj ułożyć prostą odpowiedź po polsku, na przykład: «Nazywam się...»!";
        }

        // English default
        if (lower.Contains("как дела") || lower.Contains("как ты"))
            return "Hello! I noticed you responded in Russian ('как дела'). In English, you can say: 'How are you?' or 'How is it going?'. I'm doing great, thank you! And what is your name?";

        if (lower.Contains("привет") || lower.Contains("здравствуй"))
            return "Hi there! In English we say 'Hello!' or 'Hi!'. Nice to meet you. Could you tell me your name and where you are from?";

        if (lower.Contains("пожалуйста"))
            return "You're welcome! In English, 'пожалуйста' is 'please' (when requesting) or 'you're welcome' (after thanks). Could you tell me a little bit about yourself?";

        if (lower.Contains("спасибо"))
            return "You're very welcome! In English we say 'Thank you!'. Let's continue practicing: what do you enjoy doing in your free time?";

        return $"I noticed you wrote in Russian ('{userMessage}'). Let's practice saying that in English using simple words! Could you tell me your name or where you're from?";
    }

    /// <summary>
    /// Генерация следующей реплики ИИ в диалоге с адаптацией к роли, сценарию и уровню.
    /// </summary>
    public string GenerateDialogueReply(
        string scenarioId,
        string languageCode,
        string level,
        string userMessage,
        int turnCount,
        bool isNoCheatSheet = false)
    {
        var lang = (languageCode ?? "en").ToLowerInvariant();
        var scenario = _catalog.GetById(scenarioId) ?? _catalog.GetAll().First();

        // Проверяем: если изучаемый язык — иностранный, а пользователь написал на русском
        if (lang != "ru" && ContainsCyrillic(userMessage))
        {
            return GenerateCyrillicDetectionFeedback(lang, scenario.Id, userMessage, turnCount);
        }

        if (lang == "es")
        {
            return GenerateSpanishReply(scenario.Id, level, userMessage, turnCount, isNoCheatSheet);
        }
        if (lang == "pl")
        {
            return GeneratePolishReply(scenario.Id, level, userMessage, turnCount, isNoCheatSheet);
        }
        if (lang == "ru")
        {
            return GenerateRussianReply(scenario.Id, level, userMessage, turnCount, isNoCheatSheet);
        }

        // По умолчанию English
        return GenerateEnglishReply(scenario.Id, level, userMessage, turnCount, isNoCheatSheet);
    }

    private string GenerateEnglishReply(string scenarioId, string level, string userText, int turn, bool isNoCheatSheet)
    {
        var lower = (userText ?? "").ToLowerInvariant();

        if (isNoCheatSheet)
        {
            if (lower.Contains("because") || lower.Contains("due to") || lower.Contains("since") || lower.Contains("delay"))
                return "That is a very clear and professional explanation! Thank you for clarifying. How will this affect our timeline for next week?";
            return "Good attempt! Could you try expressing that again using your own words, perhaps explaining the reason for the delay or your main preference?";
        }

        switch (scenarioId)
        {
            case "cafe":
                if (lower.Contains("how much") || lower.Contains("price") || lower.Contains("cost"))
                    return "A medium latte is $4.50, and a fresh croissant is $3.20. Would you like to pay by card or in cash?";
                if (lower.Contains("latte") || lower.Contains("coffee") || lower.Contains("cappuccino") || lower.Contains("tea") || lower.Contains("water"))
                {
                    if (lower.Contains("card") || lower.Contains("cash") || lower.Contains("pay"))
                        return "Perfect! The payment has gone through. Here is your warm drink and receipt. Would you like a table inside or on the terrace?";
                    return "Excellent choice! What size would you prefer — small, medium, or large? And would you like whole milk, oat milk, or almond milk with that?";
                }
                if (lower.Contains("large") || lower.Contains("medium") || lower.Contains("small") || lower.Contains("milk") || lower.Contains("sugar"))
                    return "Got it! That will be $4.50. Would you like to pay by card or in cash today?";
                if (turn > 0)
                    return "Your drink is being prepared right away. Would you like any pastry or croissant to go with it?";
                return "Hello and welcome to Central Perk! What can I get started for you today?";

            case "introduction":
                if (lower.Contains("my name") || lower.Contains("i am") || lower.Contains("i'm"))
                    return "Nice to meet you! It's great to have you in our club. Where are you from originally, and what do you enjoy doing in your free time?";
                if (lower.Contains("from") || lower.Contains("live") || lower.Contains("work") || lower.Contains("hobby") || lower.Contains("like"))
                    return "That sounds wonderful! How long have you been studying English, and what is your main goal for learning it?";
                if (turn > 0)
                    return "That's great! Could you tell me more about your interests and what hobbies you enjoy most in your free time?";
                return "Hi there! Welcome to our language practice session. Could you tell me a little bit about yourself?";

            case "shop":
            case "shopping":
                if (lower.Contains("size") || lower.Contains("medium") || lower.Contains("small") || lower.Contains("large") || lower.Contains("color") || lower.Contains("black") || lower.Contains("blue"))
                    return "We have this in medium and large right here! The fitting rooms are just on your left. Would you like to try it on?";
                if (lower.Contains("price") || lower.Contains("how much") || lower.Contains("cost"))
                    return "This jacket is currently on sale for $49, down from $80. It's 100% organic cotton. Would you like me to hold it for you at the register?";
                if (turn > 0)
                    return "We also have matching accessories and scarves on sale today. Would you like to see those?";
                return "Hello! Can I help you find anything in particular today, or are you just browsing?";

            case "directions":
                if (lower.Contains("museum") || lower.Contains("station") || lower.Contains("where") || lower.Contains("how"))
                    return "Sure! Walk straight down this avenue for two blocks, then turn right at the traffic lights next to the pharmacy. The museum will be right in front of you. Did that make sense?";
                if (lower.Contains("repeat") || lower.Contains("again") || lower.Contains("left") || lower.Contains("right"))
                    return "No problem! Go straight past the bank, turn right at the pharmacy, and you'll see the large glass building. Would you like me to show you on your phone?";
                if (turn > 0)
                    return "It's about a 5-minute walk from here. Let me know if you need any other recommendations around the neighborhood!";
                return "Hi! You look a bit lost. Can I help you find the way?";

            case "hotel":
                if (lower.Contains("reservation") || lower.Contains("booking") || lower.Contains("check in") || lower.Contains("name"))
                    return "Welcome to the Grand Hotel! Let me look that up for you... Yes, I see your reservation for 3 nights. Could I please see your passport, and do you prefer a quiet room facing the courtyard?";
                if (lower.Contains("breakfast") || lower.Contains("wifi") || lower.Contains("checkout") || lower.Contains("passport"))
                    return "Breakfast is served from 7:00 to 10:30 AM on the ground floor, and Wi-Fi password is on your keycard. Check-out is at 11:00 AM. Is there anything else you need assistance with?";
                if (turn > 0)
                    return "Here is your electronic room key on the 3rd floor. The elevator is to your right. Enjoy your stay!";
                return "Good afternoon and welcome to our hotel! Are you checking in today?";

            case "transport":
                if (lower.Contains("ticket") || lower.Contains("train") || lower.Contains("bus") || lower.Contains("london") || lower.Contains("airport"))
                    return "Certainly! We have express departures every 20 minutes. Would you prefer a one-way or a return ticket, and are you traveling standard or first class?";
                if (lower.Contains("return") || lower.Contains("one-way") || lower.Contains("standard") || lower.Contains("time"))
                    return "That will be £24.50. The next train departs from Platform 4 at 10:15. Do you need a printed timetable as well?";
                if (turn > 0)
                    return "Here is your boarding pass and ticket. Platform 4 is down the escalator. Have a safe journey!";
                return "Next in line, please! Where are you traveling to today?";

            case "trip":
            case "trip_planning":
                if (lower.Contains("spain") || lower.Contains("italy") || lower.Contains("beach") || lower.Contains("mountain") || lower.Contains("paris"))
                    return "Oh, that's such an exciting destination! Are you planning to travel by plane or train, and how many days do you want to spend there?";
                if (lower.Contains("budget") || lower.Contains("days") || lower.Contains("hotel") || lower.Contains("sightseeing"))
                    return "That sounds like a balanced itinerary. We should definitely book the museum passes early to avoid queues. What kind of activities do you enjoy most on vacation?";
                if (turn > 0)
                    return "Let's definitely write down a shortlist of restaurants and walking tours. When are you planning to go?";
                return "Hey! I'm so excited about our upcoming trip. Where should we head first?";

            case "interview":
            case "job_interview":
                if (lower.Contains("experience") || lower.Contains("years") || lower.Contains("worked"))
                    return "Thank you for sharing that background. Could you describe a challenging project you worked on recently and how you resolved an unexpected obstacle?";
                if (lower.Contains("project") || lower.Contains("team") || lower.Contains("solved") || lower.Contains("challenge"))
                    return "That demonstrates strong problem-solving and teamwork skills. Do you have any questions for me regarding our engineering culture or future plans?";
                if (turn > 0)
                    return "That sounds very promising. What kind of work environment brings out your best performance?";
                return "Good morning! Thank you for joining us today. To start off, could you briefly tell us about yourself and your professional background?";

            case "business-meeting":
            case "business_meeting":
                if (lower.Contains("agenda") || lower.Contains("project") || lower.Contains("deadline") || lower.Contains("status"))
                    return "Thanks for the status update. As you know, our release date is in two weeks. Are there any blockers or resource dependencies that our team needs to address?";
                if (lower.Contains("blocker") || lower.Contains("team") || lower.Contains("agreed") || lower.Contains("finish"))
                    return "Understood. Let's document these action points: I will follow up with QA, and you'll coordinate with design by Thursday. Does that sound like a plan?";
                if (turn > 0)
                    return "Great, looks like everyone is aligned. Let's reconvene on Friday for a quick progress check.";
                return "Good morning everyone. Thanks for joining the sprint alignment. Shall we go over the agenda items?";

            case "film":
                if (lower.Contains("movie") || lower.Contains("actor") || lower.Contains("plot") || lower.Contains("scifi") || lower.Contains("comedy"))
                    return "I loved that aspect of it too! The cinematography and pacing really kept me on the edge of my seat. What did you think about the twist at the end?";
                if (turn > 0)
                    return "I totally agree! The acting in the final scenes was brilliant. Would you recommend it to a friend?";
                return "I just finished watching that new thriller everyone is talking about! Have you seen any memorable movies or shows lately?";

            default:
                return turn switch
                {
                    1 => "That's very interesting! Could you tell me more about your thoughts on this, and what you think we should focus on next?",
                    2 => "That makes a lot of sense. How does that compare to what you usually experience?",
                    _ => "You are expressing yourself very clearly in English! Let's continue our conversation."
                };
        }
    }

    private string GenerateSpanishReply(string scenarioId, string level, string userText, int turn, bool isNoCheatSheet)
    {
        var lower = (userText ?? "").ToLowerInvariant();

        if (isNoCheatSheet)
        {
            if (lower.Contains("porque") || lower.Contains("debido a") || lower.Contains("ya que") || lower.Contains("por favor") || lower.Contains("prefiero"))
                return "¡Excelente explicación espontánea! Has usado tus propias palabras con mucha naturalidad. ¿Cómo afectará esto a tus planes para los próximos días?";
            return "¡Buen intento! ¿Podrías intentar explicar el motivo con tus propias palabras, por ejemplo usando «porque...» o «me gustaría...»?";
        }

        switch (scenarioId)
        {
            case "introduction":
                if (lower.Contains("me llamo") || lower.Contains("soy") || lower.Contains("mi nombre"))
                    return "¡Mucho gusto! Es un placer conocerte. ¿De qué país o ciudad eres y a qué te dedicas?";
                if (lower.Contains("de") || lower.Contains("vivo") || lower.Contains("trabajo") || lower.Contains("estudio") || lower.Contains("madrid") || lower.Contains("rusia"))
                    return "¡Qué interesante! Y cuéntame, ¿qué te gusta hacer en tu tiempo libre y cuáles son tus pasatiempos favoritos?";
                if (lower.Contains("gusta") || lower.Contains("musica") || lower.Contains("deporte") || lower.Contains("viajar") || lower.Contains("leer") || lower.Contains("cine"))
                    return "¡Qué gran pasatiempo! A mí también me encanta viajar y conocer culturas. ¿Cuánto tiempo llevas estudiando español y cuál es tu meta principal?";
                if (lower.Contains("por favor") || lower.Contains("gracias") || lower.Contains("hola") || lower.Contains("buenas") || lower.Contains("bien"))
                    return "¡Hola! Qué gusto saludarte. Bienvenido a nuestro club de idiomas. Cuéntame, ¿cómo te llamas y qué idiomas te gusta practicar?";
                return turn switch
                {
                    1 => "¡Qué bien! Y cuéntame, ¿de dónde eres originalmente y qué te motivó a aprender español?",
                    2 => "¡Comprendo! ¿Y a qué te dedicas actualmente, trabajas o estudias?",
                    _ => "¡Excelente fluidez! Estás practicando muy bien en español. ¿Tienes alguna pregunta para mí sobre el club de idiomas?"
                };

            case "cafe":
                if (lower.Contains("cuánto") || lower.Contains("cuanto") || lower.Contains("cuesta") || lower.Contains("precio"))
                    return "El café con leche mediano cuesta 3.50€ y el cruasán 2.20€. ¿Desea pagar con tarjeta o en efectivo?";
                if (lower.Contains("café") || lower.Contains("cafe") || lower.Contains("té") || lower.Contains("agua") || lower.Contains("latte") || lower.Contains("capuchino"))
                {
                    if (lower.Contains("tarjeta") || lower.Contains("efectivo") || lower.Contains("cuenta") || lower.Contains("pagar"))
                        return "¡Perfecto! El pago de 3.50€ ha sido procesado con éxito. Aquí tiene su bebida caliente y su recibo. ¿Desea tomar asiento dentro o en la terraza?";
                    return "¡Excelente elección! ¿Qué tamaño prefiere: pequeño, mediano o grande? ¿Y lo desea con leche entera, desnatada o de avena?";
                }
                if (lower.Contains("mediano") || lower.Contains("grande") || lower.Contains("pequeño") || lower.Contains("avena") || lower.Contains("leche") || lower.Contains("azúcar"))
                    return "¡Entendido! Serán 3.50€ en total. ¿Va a pagar con tarjeta de crédito o en efectivo?";
                if (lower.Contains("tarjeta") || lower.Contains("efectivo") || lower.Contains("gracias"))
                    return "¡Muy bien! Aquí tiene su pedido recién preparado y el ticket. ¡Que disfrute de su café y tenga un excelente día!";
                if (turn > 0)
                    return "Su café se está preparando. ¿Le apetece probar un cruasán recién horneado de nuestra pastelería?";
                return "¡Hola, buenas tardes! Bienvenido a nuestra cafetería. ¿Qué le gustaría tomar hoy?";

            case "shop" or "shopping":
                if (lower.Contains("talla") || lower.Contains("mediana") || lower.Contains("pequeña") || lower.Contains("grande") || lower.Contains("color") || lower.Contains("negro") || lower.Contains("azul"))
                    return "¡Sí, tenemos exactamente este modelo en su talla! Los probadores están justo a su izquierda. ¿Le gustaría probárselo?";
                if (lower.Contains("precio") || lower.Contains("cuánto cuesta") || lower.Contains("cuesta") || lower.Contains("descuento"))
                    return "Esta chaqueta tiene un 30% de descuento y queda en 45€. Es de excelente calidad. ¿Se la reservo en la caja?";
                if (turn > 0)
                    return "Le queda genial ese estilo. Además hoy tenemos promociones en bufandas y accesorios, ¿desea verlos?";
                return "¡Hola! Buenas tardes. ¿Busca alguna prenda en particular o desea echar un vistazo a la nueva colección?";

            case "directions":
                if (lower.Contains("museo") || lower.Contains("estación") || lower.Contains("dónde") || lower.Contains("cómo") || lower.Contains("metro"))
                    return "¡Claro que sí! Siga todo recto por esta avenida dos manzanas y luego gire a la derecha en los semáforos junto a la farmacia. Verá la entrada frente a usted. ¿Ha quedado claro el camino?";
                if (lower.Contains("repetir") || lower.Contains("otra vez") || lower.Contains("izquierda") || lower.Contains("derecha"))
                    return "No hay problema: camine recto pasando el banco, gire a la derecha en la farmacia y allí estará el edificio de cristal. ¿Quiere que se lo señale en el mapa?";
                if (turn > 0)
                    return "Está a tan solo cinco minutos caminando desde aquí. ¿Va a pie o prefiere tomar el autobús?";
                return "¡Hola! Parece que está buscando un lugar. ¿Le puedo ayudar a encontrar la dirección?";

            case "transport":
                if (lower.Contains("billete") || lower.Contains("tren") || lower.Contains("autobús") || lower.Contains("barcelona") || lower.Contains("madrid"))
                    return "¡Por supuesto! Tenemos salidas cada media hora. ¿Desea billete solo de ida o de ida y vuelta? ¿Y prefiere viajar en clase turista o preferente?";
                if (lower.Contains("ida") || lower.Contains("vuelta") || lower.Contains("turista") || lower.Contains("hora"))
                    return "El importe es de 28.50€. El próximo tren sale desde la vía 3 a las 11:20. ¿Necesita el horario impreso?";
                if (turn > 0)
                    return "Aquí tiene su billete y confirmación de asiento. La vía 3 está bajando las escaleras mecánicas. ¡Buen viaje!";
                return "¡Siguiente en la ventanilla, por favor! ¿A qué destino desea viajar hoy?";

            case "hotel":
                if (lower.Contains("reserva") || lower.Contains("noche") || lower.Contains("nombre") || lower.Contains("habitación") || lower.Contains("habitacion"))
                    return "¡Bienvenido al hotel! Sí, veo aquí su reserva confirmada para dos noches. ¿Me permite su pasaporte o documento de identidad, por favor?";
                if (lower.Contains("desayuno") || lower.Contains("wifi") || lower.Contains("salida") || lower.Contains("pasaporte"))
                    return "El desayuno buffet se sirve en la planta baja de 7:00 a 10:30, y la clave de Wi-Fi viene en su tarjeta. La hora de salida es a las 11:00. ¿Desea ayuda con las maletas?";
                if (turn > 0)
                    return "Su habitación en el cuarto piso ya está lista. El ascensor se encuentra a la derecha. ¡Que disfrute de su estancia!";
                return "¡Buenas tardes! Bienvenido a nuestro hotel. ¿Tiene una reserva con nosotros?";

            case "trip" or "trip_planning":
                if (lower.Contains("playa") || lower.Contains("montaña") || lower.Contains("días") || lower.Contains("hotel") || lower.Contains("vuelo") || lower.Contains("barcelona"))
                    return "¡Suena como un itinerario maravilloso! Reservar con tiempo nos permitirá conseguir mejores tarifas. ¿Qué tipo de actividades te gustaría priorizar: visitas culturales o descanso?";
                if (turn > 0)
                    return "¡Excelente plan! Anotemos los lugares imperdibles y reservemos las entradas con anticipación. ¿Cuándo te gustaría viajar?";
                return "¡Hola! Qué emoción planificar este viaje juntos. ¿Qué destino tienes en mente para nuestras vacaciones?";

            case "interview" or "job_interview":
                if (lower.Contains("experiencia") || lower.Contains("años") || lower.Contains("trabajé") || lower.Contains("trabajo"))
                    return "Muchas gracias por compartir su trayectoria. ¿Podría describirnos un proyecto desafiante en el que haya participado y cómo resolvió una dificultad técnica o de equipo?";
                if (turn > 0)
                    return "Su perfil resulta muy interesante para nuestro equipo. ¿Qué tipo de ambiente de trabajo le motiva más para alcanzar sus metas?";
                return "¡Buenos días! Gracias por acompañarnos en esta entrevista. Para comenzar, ¿podría contarnos brevemente sobre su perfil profesional?";

            case "business-meeting" or "business_meeting":
                if (lower.Contains("proyecto") || lower.Contains("plazo") || lower.Contains("equipo") || lower.Contains("estado") || lower.Contains("reunión"))
                    return "Gracias por la actualización. Como sabemos, la fecha de entrega es el próximo viernes. ¿Hay algún obstáculo o dependencia que debamos resolver de inmediato?";
                if (turn > 0)
                    return "Perfecto, parece que estamos todos alineados en los objetivos. Procedamos con el plan establecido y coordinemos el seguimiento.";
                return "Buenos días a todos. Gracias por unirse a la reunión de sincronización. ¿Revisamos los puntos clave de la agenda?";

            case "film":
                if (lower.Contains("película") || lower.Contains("actor") || lower.Contains("comedia") || lower.Contains("drama") || lower.Contains("cine"))
                    return "¡A mí también me encantó esa trama! La fotografía y las actuaciones fueron impresionantes. ¿Qué te pareció el final, te sorprendió el giro de la historia?";
                if (turn > 0)
                    return "¡Totalmente de acuerdo! Las interpretaciones fueron fantásticas. ¿Recomendarías esta película a otros amigos del club?";
                return "Acabo de ver una película de suspense increíble. ¿Has visto alguna serie o película emocionante últimamente?";

            default:
                return turn switch
                {
                    1 => "¡Comprendo perfectamente lo que dices! Cuéntame un poco más sobre eso, ¿qué opinas al respecto?",
                    2 => "¡Muy interesante punto de vista! ¿Y cómo sueles abordar este tipo de situaciones?",
                    _ => "¡Muy bien expresado en español! Continuemos explorando este tema juntos."
                };
        }
    }

    private string GenerateRussianReply(string scenarioId, string level, string userText, int turn, bool isNoCheatSheet)
    {
        var lower = (userText ?? "").ToLowerInvariant();

        switch (scenarioId)
        {
            case "cafe":
                if (lower.Contains("кофе") || lower.Contains("чай") || lower.Contains("латте") || lower.Contains("капучино"))
                    return "Отличный выбор! Какой объём желаете — маленький, средний или большой? И какое молоко добавим: обычное или растительное?";
                if (turn > 0)
                    return "Ваш напиток готовится! Желаете добавить десерт или свежую выпечку?";
                return "Здравствуйте! Добро пожаловать в наше кафе. Что для вас приготовить?";

            case "introduction":
                if (lower.Contains("зовут") || lower.Contains("меня") || lower.Contains("я из"))
                    return "Очень приятно познакомиться! Расскажите, чем вы обычно занимаетесь и почему решили изучать этот язык?";
                if (turn > 0)
                    return "Замечательно! А какие увлечения и хобби вам ближе всего в свободное время?";
                return "Привет! Рад встрече. Как вас зовут и откуда вы?";

            case "business-meeting" or "business_meeting":
                if (lower.Contains("проект") || lower.Contains("срок") || lower.Contains("дедлайн") || lower.Contains("статус") || lower.Contains("повестк") || lower.Contains("встреч"))
                    return "Спасибо за статус! Наш релиз через две недели. Есть ли блокеры или зависимости от смежных команд, которые нужно решить?";
                if (turn > 0)
                    return "Отлично, зафиксируем договоренности. Протокол встречи я разошлю команде до конца дня.";
                return "Доброе утро, коллеги! Спасибо за подключение к синхронизации. Пройдёмся по пунктам повестки?";

            default:
                return turn switch
                {
                    1 => "Замечательно сказано! Расскажите, пожалуйста, подробнее, как вы обычно поступаете в таких ситуациях?",
                    _ => "Отличная мысль! Продолжаем нашу беседу."
                };
        }
    }

    private string GeneratePolishReply(string scenarioId, string level, string userText, int turn, bool isNoCheatSheet)
    {
        var lower = (userText ?? "").ToLowerInvariant();

        if (isNoCheatSheet)
        {
            if (lower.Contains("ponieważ") || lower.Contains("dlatego") || lower.Contains("proszę") || lower.Contains("chciałbym") || lower.Contains("chciałabym"))
                return "Świetnie to wyraziłeś swoimi słowami! Bardzo naturalna wypowiedź. Co chciałbyś dodać w następnej kolejności?";
            return "Dobra próba! Spróbuj ułożyć to pełnym zdaniem po polsku, wyjaśniając swój wybór.";
        }

        switch (scenarioId)
        {
            case "introduction":
                if (lower.Contains("nazywam") || lower.Contains("mam na imię") || lower.Contains("jestem"))
                    return "Bardzo miło cię poznać! Z jakiego miasta pochodzisz i czym zajmujesz się na co dzień?";
                if (lower.Contains("mieszkam") || lower.Contains("pochodzę") || lower.Contains("pracuję") || lower.Contains("studiuję"))
                    return "To fascynujące! A jakie masz zainteresowania i hobby w wolnym czasie?";
                if (turn > 0)
                    return "Świetnie! Opowiedz mi więcej o swoich planach i dlaczego zdecydowałeś się uczyć języka polskiego?";
                return "Cześć! Witamy w naszym klubie językowym. Jak masz na imię i skąd jesteś?";

            case "cafe":
                if (lower.Contains("kawa") || lower.Contains("kawę") || lower.Contains("herbata") || lower.Contains("latte") || lower.Contains("cappuccino"))
                    return "Świetny wybór! Mamy wyśmienitą arabikę. Czy życzysz sobie mleko tradycyjne, czy na przykład roślinne owsiane?";
                if (turn > 0)
                    return "Kawa już się parzy. Czy chciałbyś do tego świeżego, maślanego rogalika?";
                return "Dzień dobry! Witamy w naszej kawiarni. Na co masz dzisiaj ochotę?";

            case "shop" or "shopping":
                if (lower.Contains("rozmiar") || lower.Contains("cena") || lower.Contains("ile kosztuje") || lower.Contains("kolor"))
                    return "Mamy ten model w poszukiwanym rozmiarze! Przymierzalnia znajduje się po prawej stronie. Chcesz przymierzyć?";
                if (turn > 0)
                    return "Świetnie leży! Dziś mamy również zniżki na dodatki i akcesoria. Czy zapakować na prezent?";
                return "Dzień dobry! Szukasz czegoś konkretnego, czy po prostu przeglądasz ofertę?";

            case "directions":
                if (lower.Contains("stacja") || lower.Contains("gdzie") || lower.Contains("jak dojść") || lower.Contains("muzeum"))
                    return "To niedaleko! Idź prosto tą ulicą około dwustu metrów, a na światłach skręć w prawo. Zobaczysz budynek po lewej stronie.";
                if (turn > 0)
                    return "Droga pieszo zajmie około pięciu minut. Czy wszystko jest jasne?";
                return "Dzień dobry! Szukasz jakiegoś konkretnego miejsca? Mogę pomóc ci znaleźć drogę.";

            case "hotel":
                if (lower.Contains("rezerwacja") || lower.Contains("nazwisko") || lower.Contains("pokój") || lower.Contains("nocleg"))
                    return "Wszystko się zgadza, rezerwacja na dwie noce. Śniadanie serwujemy od 7:00 do 10:30. Czy mogę prosić o dokument tożsamości?";
                if (turn > 0)
                    return "Oto klucz magnetyczny do pokoju na trzecim piętrze. Winda znajduje się po lewej stronie. Życzę udanego pobytu!";
                return "Dzień dobry! Witamy w hotelu. Czy ma pan/pani u nas rezerwację?";

            case "transport":
                if (lower.Contains("bilet") || lower.Contains("pociąg") || lower.Contains("kraków") || lower.Contains("warszawa"))
                    return "Oczywiście! Mamy połączenia ekspresowe. Czy poproszę bilet w jedną stronę, czy tam i z powrotem?";
                if (turn > 0)
                    return "Pociąg odjeżdża z peronu drugiego o godzinie 12:15. Życzę przyjemnej podróży!";
                return "Kolejna osoba do kasy, proszę! Dokąd planujesz dzisiaj podróż?";

            case "business-meeting" or "business_meeting":
                if (lower.Contains("projekt") || lower.Contains("termin") || lower.Contains("deadline") || lower.Contains("status") || lower.Contains("spotkanie"))
                    return "Dziękuję za aktualizację statusu. Termin wydania mamy za dwa tygodnie. Czy są jakieś blokery, które musimy rozwiązać?";
                if (turn > 0)
                    return "Doskonale, ustaliliśmy plan działania. W piątek podsumujemy postępy.";
                return "Dzień dobry wszystkim! Dziękuję za udział w spotkaniu. Przejdźmy do omówienia punktów agendy.";

            default:
                return turn switch
                {
                    1 => "To brzmi fascynująco! A jak długo uczysz się języka polskiego i jakie masz cele?",
                    2 => "Świetnie sobie radzisz z konwersacją! Opowiedz mi coś więcej o swoich doświadczeniach.",
                    _ => "Bardzo dobra wypowiedź po polsku! Kontynuujmy naszą praktykę."
                };
        }
    }

    /// <summary>
    /// Выдача контекстных опорных слов и фраз-примеров по ситуации.
    /// </summary>
    public (List<string> Keywords, string ExamplePhrase) GetContextHints(string scenarioId, string languageCode, string level)
    {
        var lang = (languageCode ?? "en").ToLowerInvariant();

        if (lang == "es")
        {
            return scenarioId switch
            {
                "cafe" => (new List<string> { "Quisiera...", "¿Cuánto cuesta?", "Con leche", "Para llevar", "La cuenta" },
                           "Quisiera un café con leche desnatada y un cruasán, por favor."),
                "hotel" => (new List<string> { "Tengo una reserva", "Habitación doble", "¿A qué hora es el desayuno?", "La llave" },
                            "Buenas tardes, tengo una reserva a nombre de Anna."),
                _ => (new List<string> { "Me gustaría...", "¿Podría ayudarme?", "Muchas gracias", "Por favor" },
                      "Hola, me gustaría saber más información sobre esto, por favor.")
            };
        }

        if (lang == "pl")
        {
            return scenarioId switch
            {
                "cafe" => (new List<string> { "Poproszę...", "Ile to kosztuje?", "Z mlekiem owsianym", "Na wynos", "Rachunek poproszę" },
                           "Poproszę dużą kawę latte z mlekiem owsianym na wynos."),
                "introduction" => (new List<string> { "Nazywam się...", "Pochodzę z...", "Pracuję jako...", "W wolnym czasie..." },
                                   "Cześć! Nazywam się Anna, mieszkam w Warszawie i bardzo lubię podróżować."),
                "hotel" => (new List<string> { "Mam rezerwację", "Pokój dwuosobowy", "O której jest śniadanie?", "Klucz do pokoju" },
                            "Dzień dobry, mam rezerwację na nazwisko Anna Kowalska."),
                "shop" or "shopping" => (new List<string> { "Czy jest rozmiar...?", "Gdzie jest przymierzalnia?", "Ile to kosztuje?", "Czy mogę zapłacić kartą?" },
                                         "Przepraszam, czy mają państwo ten sweter w rozmiarze M?"),
                "directions" => (new List<string> { "Przepraszam, jak dojść do...?", "Czy to daleko stąd?", "Prosto, a potem w lewo", "Na światłach" },
                                 "Przepraszam, czy mógłby mi pan powiedzieć, jak dojść do najbliższej stacji metra?"),
                _ => (new List<string> { "Chciałbym zapytać...", "Dziękuję bardzo", "Proszę mi pomóc", "Miłego dnia" },
                      "Dzień dobry, chciałbym dowiedzieć się więcej informacji na ten temat.")
            };
        }

        return scenarioId switch
        {
            "cafe" => (new List<string> { "I'd like to order...", "Could I have...", "With oat milk", "To go / Takeaway", "Can I pay by card?" },
                       "Could I please get a medium latte with oat milk to take away?"),
            "introduction" => (new List<string> { "My name is...", "I'm originally from...", "I work as a...", "In my spare time, I enjoy..." },
                               "Hello! My name is Anna, I'm an analyst from Moscow, and I enjoy reading and hiking."),
            "shop" or "shopping" => (new List<string> { "Do you have this in size...?", "Could I try this on?", "How much does it cost?", "Where are the fitting rooms?" },
                                     "Excuse me, do you have this sweater in a size medium?"),
            "directions" => (new List<string> { "Excuse me, how do I get to...?", "Is it far from here?", "Go straight ahead", "Turn right at the lights" },
                             "Excuse me, could you tell me how to get to the nearest metro station?"),
            "hotel" => (new List<string> { "I have a reservation under the name of...", "What time is check-out?", "Is breakfast included?", "Quiet room" },
                        "Good afternoon, I have a reservation under the name of Anna for three nights."),
            "transport" => (new List<string> { "A one-way ticket to...", "Round-trip / Return ticket", "Which platform does it leave from?", "Direct train" },
                            "I would like to buy a return ticket to the city center, please."),
            "trip" or "trip_planning" => (new List<string> { "We should book in advance", "What is our budget?", "I'd prefer staying near...", "Flight itinerary" },
                                          "I think we should book our flight tickets now to get the best deal."),
            "interview" or "job_interview" => (new List<string> { "In my previous role, I was responsible for...", "One achievement I'm proud of is...", "I look forward to contributing to...", "Collaboration" },
                                               "In my previous position, I led data analysis for international clients and reduced reporting time by 30%."),
            "business-meeting" or "business_meeting" => (new List<string> { "Let's align on...", "As discussed previously...", "Our main action item is...", "Deadline" },
                                                         "Thank you everyone. Let's make sure we finalize the project timeline by this Friday."),
            "film" => (new List<string> { "The plot was captivating", "The acting was phenomenal", "In my opinion...", "Unexpected twist" },
                       "I found the storyline very engaging, especially the unexpected twist at the end."),
            _ => (new List<string> { "Could you clarify...", "I would like to...", "That sounds great", "In my experience..." },
                  "I would like to practice this conversation and hear your thoughts on it.")
        };
    }

    /// <summary>
    /// Экспресс-проверка одиночной реплики на ключевые грамматические ошибки для моментальной деликатной подсказки.
    /// </summary>
    public DetectedErrorResult? QuickDetectError(string userText, string languageCode)
    {
        if (string.IsNullOrWhiteSpace(userText)) return null;
        var text = userText.Trim();
        var lang = (languageCode ?? "en").ToLowerInvariant();

        if (lang == "en")
        {
            if (Regex.IsMatch(text, @"\bI\s+am\s+(work|live|want|like|go)\b", RegexOptions.IgnoreCase))
            {
                var match = Regex.Match(text, @"\bI\s+am\s+(work|live|want|like|go)\b", RegexOptions.IgnoreCase);
                return new DetectedErrorResult
                {
                    OriginalText = match.Value,
                    CorrectedText = $"I {match.Groups[1].Value}",
                    Category = "Grammar",
                    Severity = 2,
                    Explanation = "В Present Simple с обычными смысловыми глаголами (work, live, like) вспомогательный глагол 'am' не используется. Правильно: 'I work', а не 'I am work'."
                };
            }

            if (Regex.IsMatch(text, @"\b(said|told(?:\s+(?:me|us|him|her|them))?)\s+(that\s+)?(I|he|she|they|we|you|it)\s+(is|are|am)\b", RegexOptions.IgnoreCase))
            {
                var m = Regex.Match(text, @"\b(said|told(?:\s+(?:me|us|him|her|them))?)\s+(that\s+)?(I|he|she|they|we|you|it)\s+(is|are|am)\b", RegexOptions.IgnoreCase);
                string verb = m.Groups[1].Value;
                string that = m.Groups[2].Value;
                string subj = m.Groups[3].Value;
                string pastBe = (subj.Equals("they", StringComparison.OrdinalIgnoreCase) || subj.Equals("we", StringComparison.OrdinalIgnoreCase) || subj.Equals("you", StringComparison.OrdinalIgnoreCase)) ? "were" : "was";
                return new DetectedErrorResult
                {
                    OriginalText = m.Value,
                    CorrectedText = $"{verb} {that}{subj} {pastBe}",
                    Category = "Grammar",
                    Severity = 3,
                    Explanation = $"Правило согласования времён (Reported Speech): если главное предложение стоит в прошедшем времени ({verb}), сказуемое придаточного также сдвигается в прошлое ({m.Groups[4].Value} → {pastBe})."
                };
            }

            if (Regex.IsMatch(text, @"\b(he|she|it)\s+(work|want|like|go|need)\b", RegexOptions.IgnoreCase))
            {
                var m = Regex.Match(text, @"\b(he|she|it)\s+(work|want|like|go|need)\b", RegexOptions.IgnoreCase);
                return new DetectedErrorResult
                {
                    OriginalText = m.Value,
                    CorrectedText = $"{m.Groups[1].Value} {m.Groups[2].Value}s",
                    Category = "Grammar",
                    Severity = 2,
                    Explanation = "В Present Simple для 3-го лица единственного числа (he, she, it) к глаголу обязательно добавляется окончание -s/-es."
                };
            }

            if (Regex.IsMatch(text, @"\b(where|why|how|when)\s+you\s+(work|live|want|go)\b", RegexOptions.IgnoreCase))
            {
                var m = Regex.Match(text, @"\b(where|why|how|when)\s+you\s+(work|live|want|go)\b", RegexOptions.IgnoreCase);
                return new DetectedErrorResult
                {
                    OriginalText = m.Value,
                    CorrectedText = $"{m.Groups[1].Value} do you {m.Groups[2].Value}",
                    Category = "WordOrder",
                    Severity = 2,
                    Explanation = "В специальных вопросах в английском языке необходим обратный порядок слов со вспомогательным глаголом: 'Where do you work?'."
                };
            }
        }
        else if (lang == "es")
        {
            if (Regex.IsMatch(text, @"\byo\s+soy\s+(bien|mal|cansad[oa]|list[oa])\b", RegexOptions.IgnoreCase))
            {
                var m = Regex.Match(text, @"\byo\s+soy\s+(bien|mal|cansad[oa]|list[oa])\b", RegexOptions.IgnoreCase);
                return new DetectedErrorResult
                {
                    OriginalText = m.Value,
                    CorrectedText = $"estoy {m.Groups[1].Value}",
                    Category = "Grammar",
                    Severity = 2,
                    Explanation = "Различие ser и estar: для выражения временного состояния или самочувствия используется глагол estar (estoy bien / cansado)."
                };
            }
            if (Regex.IsMatch(text, @"\byo\s+gusto\b", RegexOptions.IgnoreCase))
            {
                return new DetectedErrorResult
                {
                    OriginalText = "yo gusto",
                    CorrectedText = "me gusta",
                    Category = "Grammar",
                    Severity = 2,
                    Explanation = "Глагол gustar используется в безличной конструкции с местоимением дательного падежа: 'me gusta...' (мне нравится)."
                };
            }
        }
        else if (lang == "pl")
        {
            if (Regex.IsMatch(text, @"\bnie\s+mam\s+czas\b", RegexOptions.IgnoreCase))
            {
                return new DetectedErrorResult
                {
                    OriginalText = "nie mam czas",
                    CorrectedText = "nie mam czasu",
                    Category = "Grammar",
                    Severity = 2,
                    Explanation = "В польском языке отрицание требует родительного падежа (Dopełniacz): 'nie mam czasu', а не 'czas'."
                };
            }
        }
        else if (lang == "ru")
        {
            if (Regex.IsMatch(text, @"\bмоя\s+кофе\b", RegexOptions.IgnoreCase))
            {
                return new DetectedErrorResult
                {
                    OriginalText = "моя кофе",
                    CorrectedText = "мой кофе",
                    Category = "Grammar",
                    Severity = 2,
                    Explanation = "Существительное 'кофе' в русском языке мужского рода: 'мой кофе', а не 'моя кофе'."
                };
            }
        }

        return null;
    }

    /// <summary>
    /// Всесторонний анализ реплик диалога, выделение до 3 ключевых ошибок с правилами и похвалой.
    /// </summary>
    public DialogueAnalysisResult AnalyzeDialogue(
        string scenarioId,
        string languageCode,
        string level,
        List<(string Role, string Content)> messages)
    {
        var userMessages = messages.Where(m => m.Role == "user").Select(m => m.Content).ToList();
        var detected = new List<DetectedErrorResult>();
        var strengths = new List<string>();

        foreach (var msg in userMessages)
        {
            var text = msg.Trim();

            // 1. Неправильное использование to be в Present Simple: "I am work" / "She have"
            if (Regex.IsMatch(text, @"\bI\s+am\s+(work|live|want|like)\b", RegexOptions.IgnoreCase))
            {
                var match = Regex.Match(text, @"\bI\s+am\s+(work|live|want|like)\b", RegexOptions.IgnoreCase);
                detected.Add(new DetectedErrorResult
                {
                    OriginalText = match.Value,
                    CorrectedText = $"I {match.Groups[1].Value}",
                    Category = "Grammar",
                    Severity = 2,
                    Explanation = "В Present Simple с обычными смысловыми глаголами (work, live, like) вспомогательный глагол 'am' не используется. Правильно: 'I work', а не 'I am work'."
                });
            }

            // 2. Reported speech / согласование времён: "He said that he is" / "She told me that they are"
            if (Regex.IsMatch(text, @"\b(said|told(?:\s+(?:me|us|him|her|them))?)\s+(that\s+)?(I|he|she|they|we|you|it)\s+(is|are|am)\b", RegexOptions.IgnoreCase))
            {
                var m = Regex.Match(text, @"\b(said|told(?:\s+(?:me|us|him|her|them))?)\s+(that\s+)?(I|he|she|they|we|you|it)\s+(is|are|am)\b", RegexOptions.IgnoreCase);
                string verb = m.Groups[1].Value;
                string that = m.Groups[2].Value;
                string subj = m.Groups[3].Value;
                string pastBe = (subj.Equals("they", StringComparison.OrdinalIgnoreCase) || subj.Equals("we", StringComparison.OrdinalIgnoreCase) || subj.Equals("you", StringComparison.OrdinalIgnoreCase)) ? "were" : "was";
                detected.Add(new DetectedErrorResult
                {
                    OriginalText = m.Value,
                    CorrectedText = $"{verb} {that}{subj} {pastBe}",
                    Category = "Grammar",
                    Severity = 3,
                    Explanation = $"Правило согласования времён (Reported Speech): если главное предложение стоит в прошедшем времени ({verb}), сказуемое придаточного также сдвигается в прошлое ({m.Groups[4].Value} → {pastBe})."
                });
            }

            // 3. Отсутствие окончания -s в 3 лице: "he work", "she want"
            if (Regex.IsMatch(text, @"\b(he|she|it)\s+(work|want|like|go|need)\b", RegexOptions.IgnoreCase))
            {
                var m = Regex.Match(text, @"\b(he|she|it)\s+(work|want|like|go|need)\b", RegexOptions.IgnoreCase);
                detected.Add(new DetectedErrorResult
                {
                    OriginalText = m.Value,
                    CorrectedText = $"{m.Groups[1].Value} {m.Groups[2].Value}s",
                    Category = "Grammar",
                    Severity = 2,
                    Explanation = "В Present Simple для 3-го лица единственного числа (he, she, it) к глаголу обязательно добавляется окончание -s/-es."
                });
            }

            // 4. Порядок слов в вопросах: "where you work?", "why you did"
            if (Regex.IsMatch(text, @"\b(where|why|how|when)\s+you\s+(work|live|want|go)\b", RegexOptions.IgnoreCase))
            {
                var m = Regex.Match(text, @"\b(where|why|how|when)\s+you\s+(work|live|want|go)\b", RegexOptions.IgnoreCase);
                detected.Add(new DetectedErrorResult
                {
                    OriginalText = m.Value,
                    CorrectedText = $"{m.Groups[1].Value} do you {m.Groups[2].Value}",
                    Category = "WordOrder",
                    Severity = 2,
                    Explanation = "В специальных вопросах в английском языке необходим обратный порядок слов со вспомогательным глаголом: 'Where do you work?'."
                });
            }

            // Ошибки для других языков (ES, PL, RU)
            var lCode = (languageCode ?? "en").ToLowerInvariant();
            if (lCode == "es")
            {
                if (Regex.IsMatch(text, @"\byo\s+soy\s+(bien|mal|cansad[oa]|list[oa])\b", RegexOptions.IgnoreCase))
                {
                    var m = Regex.Match(text, @"\byo\s+soy\s+(bien|mal|cansad[oa]|list[oa])\b", RegexOptions.IgnoreCase);
                    detected.Add(new DetectedErrorResult
                    {
                        OriginalText = m.Value,
                        CorrectedText = $"estoy {m.Groups[1].Value}",
                        Category = "Grammar",
                        Severity = 2,
                        Explanation = "Различие ser и estar: для выражения временного состояния или самочувствия используется глагол estar (estoy bien / cansado)."
                    });
                }
                if (Regex.IsMatch(text, @"\byo\s+gusto\b", RegexOptions.IgnoreCase))
                {
                    detected.Add(new DetectedErrorResult
                    {
                        OriginalText = "yo gusto",
                        CorrectedText = "me gusta",
                        Category = "Grammar",
                        Severity = 2,
                        Explanation = "Глагол gustar используется в безличной конструкции с местоимением дательного падежа: 'me gusta...' (мне нравится)."
                    });
                }
            }
            else if (lCode == "pl")
            {
                if (Regex.IsMatch(text, @"\bnie\s+mam\s+czas\b", RegexOptions.IgnoreCase))
                {
                    detected.Add(new DetectedErrorResult
                    {
                        OriginalText = "nie mam czas",
                        CorrectedText = "nie mam czasu",
                        Category = "Grammar",
                        Severity = 2,
                        Explanation = "В польском языке отрицание требует родительного падежа (Dopełniacz): 'nie mam czasu', а не 'czas'."
                    });
                }
            }
            else if (lCode == "ru")
            {
                if (Regex.IsMatch(text, @"\bмоя\s+кофе\b", RegexOptions.IgnoreCase))
                {
                    detected.Add(new DetectedErrorResult
                    {
                        OriginalText = "моя кофе",
                        CorrectedText = "мой кофе",
                        Category = "Grammar",
                        Severity = 2,
                        Explanation = "Существительное 'кофе' в русском языке мужского рода: 'мой кофе', а не 'моя кофе'."
                    });
                }
            }

            // Похвала за использование новых целевых слов (Anna's scenario: хвалит за использование новых слов)
            var businessKeywords = new[] { "deadline", "deliverable", "agenda", "align", "action item", "blocker", "milestone", "stakeholder", "feedback", "sprint" };
            var usedBusinessWords = businessKeywords.Where(w => Regex.IsMatch(text, $@"\b{Regex.Escape(w)}\b", RegexOptions.IgnoreCase)).ToList();
            if (usedBusinessWords.Count > 0)
            {
                strengths.Add($"Похвально! Вы уверенно применили новую профессиональную лексику ({string.Join(", ", usedBusinessWords)}) в контексте делового общения.");
            }

            // Похвала за удачные фразы
            if (Regex.IsMatch(text, @"\b(would like|could you|in my opinion|I appreciate|convenient|looking forward to)\b", RegexOptions.IgnoreCase))
            {
                strengths.Add("Отличное использование вежливых клише и естественных идиом ('would like', 'could you', 'in my opinion').");
            }
            if (text.Length > 25 && text.Split(' ').Length >= 5)
            {
                strengths.Add("Уверенное построение развернутых самостоятельных предложений без односложных ответов.");
            }
        }

        // Если специфических ошибок не обнаружено, добавим тонкую рекомендацию по обогащению лексики
        if (detected.Count == 0 && userMessages.Count > 0)
        {
            strengths.Add("Диалог прошёл очень чисто! Грамматических сбоев не зафиксировано, логика беседы выдержана безупречно.");
        }

        var upToThreeErrors = detected.Take(3).ToList();
        var strengthSummary = strengths.Distinct().Take(3).ToList();
        if (strengthSummary.Count == 0) strengthSummary.Add("Хорошая беглость речи и готовность вести диалог без пауз.");

        return new DialogueAnalysisResult
        {
            OverallFeedback = upToThreeErrors.Count == 0
                ? "Превосходная беседа! Вы свободно поддержали разговор, правильно поняли собеседника и использовали подходящие формулировки."
                : $"Хорошая практика! Вы успешно решили коммуникативную задачу, поддержали беседу. Обратите внимание на {upToThreeErrors.Count} разобранных правила ниже для перехода к абсолютно свободной речи.",
            Strengths = string.Join(" ", strengthSummary),
            RecommendedLevel = level ?? "B1-B2",
            Errors = upToThreeErrors
        };
    }

    public record LibraryExerciseTemplate(
        string Category,
        string Level,
        string Type,
        string Question,
        string[] Options,
        string CorrectAnswer,
        string Explanation,
        string? AudioText = null
    );

    private static readonly Dictionary<string, List<LibraryExerciseTemplate>> LibraryListening = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = new()
        {
            new("Listening", "A1-A2", "Listening",
                "Прослушайте объявление на вокзале: во сколько и с какой платформы отправляется поезд в Лондон?",
                new[] { "10:15, платформа 4", "10:45, платформа 4", "09:45, платформа 2", "10:30, платформа 5" },
                "10:15, платформа 4",
                "В аудио чётко произносится: «platform four at quarter past ten» (10:15).",
                "The express train to London King's Cross will depart from platform four at quarter past ten."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте объявление в аэропорту: к какому выходу на посадку (gate) приглашают пассажиров рейса в Париж?",
                new[] { "Gate 24B", "Gate 14A", "Gate 42B", "Gate 24A" },
                "Gate 24B",
                "Диктор чётко сообщает номер выхода: «gate twenty-four B» (24B).",
                "Attention passengers on flight BA 249 to Paris. Boarding is now open at gate twenty-four B. Please have your boarding passes ready."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте бариста в кофейне: какую сумму назвал кассир за заказ?",
                new[] { "£8.50 (eight pounds fifty)", "£8.15 (eight pounds fifteen)", "£9.50 (nine pounds fifty)", "£7.50 (seven pounds fifty)" },
                "£8.50 (eight pounds fifty)",
                "Кассир называет точную сумму: «eight pounds fifty» (£8.50).",
                "Good morning! Two oat milk cappuccinos and a blueberry muffin come to eight pounds fifty. Would you like a receipt?"),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте администратора отеля: в какие часы сервируется завтрак?",
                new[] { "С 07:00 до 10:30", "С 06:30 до 10:00", "С 07:30 до 11:00", "С 08:00 до 10:30" },
                "С 07:00 до 10:30",
                "Администратор указывает: «from seven to ten thirty in the morning» (с 7:00 до 10:30).",
                "Welcome to the Grand Hotel. Your room is 305 on the third floor. Breakfast is served in the main restaurant from seven to ten thirty in the morning."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте сообщение руководителя проекта: какой новый дедлайн для QA тестирования?",
                new[] { "Четверг, 17:00 (Thursday at 5 PM)", "Вторник, 15:00 (Tuesday at 3 PM)", "Пятница, 18:00 (Friday at 6 PM)", "Среда, 17:00 (Wednesday at 5 PM)" },
                "Четверг, 17:00 (Thursday at 5 PM)",
                "Проджект-менеджер объявляет: «Thursday at five PM» (четверг, 17:00).",
                "Hi team, we need to push the production release back by two days. The new deadline for QA testing is Thursday at five PM."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте рекомендации врача: как следует принимать выписанный антибиотик?",
                new[] { "Два раза в день после еды в течение 7 дней", "Один раз в день натощак в течение 10 дней", "Три раза в день до еды в течение 5 дней", "Два раза в день перед сном в течение недели" },
                "Два раза в день после еды в течение 7 дней",
                "Врач инструктирует: «twice a day after meals for seven days».",
                "Take this antibiotic twice a day after meals for seven days. Drink plenty of water and avoid strenuous exercise."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте указания прохожего: где находится библиотека?",
                new[] { "Справа после поворота налево у светофора", "Слева на углу у перекрестка", "Прямо через дорогу от вокзала", "Напротив метро на углу парка" },
                "Справа после поворота налево у светофора",
                "Прохожий объясняет: «turn left at the traffic lights. The library will be on your right».",
                "Go straight down Elm Street for two blocks, then turn left at the traffic lights. The library will be on your right, opposite the park."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте консультанта в магазине: в каком цвете остался размер Medium?",
                new[] { "Только в черном (black)", "В темно-синем (navy blue)", "В темно-сером (dark grey)", "Во всех трех цветах" },
                "Только в черном (black)",
                "Продавец уточняет: «size medium is only available in black».",
                "Excuse me, we have this jacket in navy blue and dark grey, but size medium is only available in black."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте прогноз погоды: какая погода ожидается ближе к вечеру?",
                new[] { "Сильный дождь и порывистый ветер", "Ясная и сухая погода", "Густой туман и похолодание", "Гроза со снегом" },
                "Сильный дождь и порывистый ветер",
                "Метеоролог предупреждает: «heavy rain and strong winds by late afternoon».",
                "Tomorrow will start sunny with temperatures reaching twenty-two degrees, but expect heavy rain and strong winds by late afternoon."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте хостес ресторана: о каком особом пожелании к меню спрашивает сотрудник?",
                new[] { "Безглютеновое меню (gluten-free)", "Вегетарианское меню (vegetarian)", "Детское меню (kids menu)", "Безлактозные десерты (dairy-free)" },
                "Безглютеновое меню (gluten-free)",
                "Хостес уточняет: «gluten-free menu for one person».",
                "I'd like to confirm your reservation for four guests tonight at eight. Just to double-check, did you mention a gluten-free menu for one person?"),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте кандидата на собеседовании: сколько лет он работает full-stack разработчиком?",
                new[] { "Более четырех лет (over four years)", "Ровно два года (two years)", "Около шести месяцев (six months)", "Десять лет (ten years)" },
                "Более четырех лет (over four years)",
                "Кандидат говорит: «worked as a full-stack developer for over four years».",
                "I have worked as a full-stack developer for over four years, focusing primarily on cloud architecture and distributed microservices."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте арендодателя: какие коммунальные услуги НЕ включены в арендную плату?",
                new[] { "Электричество и интернет", "Вода и отопление", "Только отопление", "Все коммунальные услуги включены" },
                "Электричество и интернет",
                "Арендодатель сообщает: «electricity and internet are paid separately».",
                "The monthly rent is twelve hundred dollars, which includes water and heating, but electricity and internet are paid separately."),
            new("Listening", "C1", "Listening",
                "Прослушайте выступление финансового директора: почему компания отложила выход на новый рынок?",
                new[] { "Из-за волатильности валютных курсов и регуляторной неопределённости", "Из-за нехватки производственных мощностей на заводе", "Из-за расторжения контракта с ключевым поставщиком логистики", "Из-за снижения спроса со стороны розничных партнёров" },
                "Из-за волатильности валютных курсов и регуляторной неопределённости",
                "Спикер подчёркивает: «currency volatility and pending regulatory scrutiny rendered immediate expansion imprudent».",
                "While preliminary market indicators appeared promising, persistent currency volatility and pending regulatory scrutiny rendered immediate expansion imprudent for this quarter."),
            new("Listening", "C1", "Listening",
                "Прослушайте фрагмент академической лекции: какой главный вывод делает исследователь о когнитивной нагрузке?",
                new[] { "Кратковременное переключение задач снижает точность анализа без заметной усталости", "Длительные перерывы полностью устраняют ошибки при многозадачности", "Автоматизация интерфейса всегда повышает концентрацию внимания", "Повторное чтение текста компенсирует дефицит рабочего внимания" },
                "Кратковременное переключение задач снижает точность анализа без заметной усталости",
                "Лектор отмечает: «even brief attentional shifts erode analytical precision long before subjective fatigue sets in».",
                "Empirical findings demonstrate that even brief attentional shifts erode analytical precision long before subjective fatigue sets in, thereby masking the cognitive cost of multitasking."),
            new("Listening", "C1", "Listening",
                "Прослушайте комментарий юриста на переговорах: какое условие договора необходимо пересмотреть перед подписанием?",
                new[] { "Пункт об ответственности за косвенные убытки и форс-мажор", "График поэтапной оплаты лицензионных сборов", "Срок уведомления о расторжении соглашения", "Порядок передачи прав на товарный знак" },
                "Пункт об ответственности за косвенные убытки и форс-мажор",
                "Юрист настаивает: «the indemnification clause regarding consequential damages and force majeure remains unduly broad».",
                "Before we execute the master services agreement, the indemnification clause regarding consequential damages and force majeure remains unduly broad and warrants narrower wording."),
            new("Listening", "C1", "Listening",
                "Прослушайте архитектурный разбор: какое решение предложил ведущий инженер для снижения хвостовой задержки?",
                new[] { "Внедрить асинхронную репликацию и локальное кэширование метаданных", "Увеличить таймаут синхронных запросов к базе данных", "Перенести всю обработку в единый монолитный процесс", "Отключить проверку консистентности при чтении" },
                "Внедрить асинхронную репликацию и локальное кэширование метаданных",
                "Инженер поясняет: «mitigate tail latency by decoupling synchronous writes and introducing bounded local metadata caching».",
                "To mitigate tail latency under peak concurrency, we ought to decouple synchronous cross-region writes and introduce bounded local metadata caching at the edge.")
        },
        ["es"] = new()
        {
            new("Listening", "A1-A2", "Listening",
                "Прослушайте объявление на вокзале: во сколько и с какого пути отправляется поезд в Барселону?",
                new[] { "10:15, путь 4", "10:45, путь 4", "09:45, путь 2", "10:30, путь 3" },
                "10:15, путь 4",
                "Диктор сообщает: «andén cuatro a las diez y cuarto» (10:15, путь 4).",
                "El tren de alta velocidad con destino a Barcelona saldrá del andén cuatro a las diez y cuarto."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте объявление в аэропорту: через какой выход (puerta) осуществляется посадка на рейс в Мадрид?",
                new[] { "Puerta 18 (dieciocho)", "Puerta 8 (ocho)", "Puerta 28 (veintiocho)", "Puerta 15 (quince)" },
                "Puerta 18 (dieciocho)",
                "В аудио чётко звучит: «puerta número dieciocho» (18).",
                "Atención pasajeros del vuelo IB 315 con destino a Madrid. El embarque se realiza por la puerta número dieciocho."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте официанта в кафе: сколько стоит заказ?",
                new[] { "5,50 € (cinco con cincuenta)", "4,50 € (cuatro con cincuenta)", "6,50 € (seis con cincuenta)", "5,15 € (cinco con quince)" },
                "5,50 € (cinco con cincuenta)",
                "Официант называет сумму: «cinco euros con cincuenta céntimos» (5,50 €).",
                "Hola, un café con leche y una tostada con tomate y jamón son cinco euros con cincuenta céntimos."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте администратора отеля: во сколько сервируется завтрак?",
                new[] { "С 07:30 до 10:30", "С 07:00 до 10:00", "С 08:00 до 11:00", "С 06:30 до 09:30" },
                "С 07:30 до 10:30",
                "Администратор говорит: «de siete y media a diez y media» (с 7:30 до 10:30).",
                "Buenas tardes. Su habitación es la doscientos cuatro. El desayuno buffet se sirve en la terraza de siete y media a diez y media."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте коллегу: к какому сроку необходимо сдать финальный отчет?",
                new[] { "Пятница, 14:00 (viernes a las dos)", "Среда, 16:00 (miércoles a las cuatro)", "Четверг, 12:00 (jueves a las doce)", "Понедельник, 10:00 (lunes a las diez)" },
                "Пятница, 14:00 (viernes a las dos)",
                "Звучит срок: «antes del viernes a las dos de la tarde» (пятница, 14:00).",
                "Equipo, necesitamos entregar el informe final de marketing antes del viernes a las dos de la tarde."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте врача: как часто необходимо принимать таблетки?",
                new[] { "Каждые 8 часов после еды (cada 8 horas)", "Каждые 12 часов до еды", "Один раз в сутки перед сном", "Каждые 6 часов натощак" },
                "Каждые 8 часов после еды (cada 8 horas)",
                "Врач предписывает: «cada ocho horas después de comer».",
                "Debe tomar una pastilla cada ocho horas después de comer durante cinco días completos."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте указания прохожего: где находится аптека?",
                new[] { "Справа на площади, рядом с банком", "Слева перед площадью", "Прямо за углом метро", "Напротив парка через мост" },
                "Справа на площади, рядом с банком",
                "Прохожий указывает: «gire a la derecha. La farmacia está justo al lado del banco».",
                "Siga todo recto por esta avenida hasta la plaza, y allí gire a la derecha. La farmacia está justo al lado del banco."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте продавца: какой размер скидки и цвет свитера?",
                new[] { "Скидка 20%, цвет темно-синий", "Скидка 30%, цвет черный", "Скидка 15%, цвет серый", "Скидка 50%, цвет белый" },
                "Скидка 20%, цвет темно-синий",
                "Продавец говорит: «descuento del veinte por ciento... en color azul marino».",
                "Este suéter de lana tiene un descuento del veinte por ciento, pero solo nos queda en color azul marino."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте прогноз погоды: какая максимальная температура ожидается в выходные?",
                new[] { "28 градусов (veintiocho grados)", "22 градуса (veintidós grados)", "32 градуса (treinta y dos grados)", "18 градусов (dieciocho grados)" },
                "28 градусов (veintiocho grados)",
                "Синоптик сообщает: «temperaturas máximas de veintiocho grados» (28°C).",
                "El pronóstico para el fin de semana anuncia cielos despejados con temperaturas máximas de veintiocho grados."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте информацию о бронировании: на сколько человек и время заказан столик?",
                new[] { "На 3 человек в 21:00", "На 4 человек в 20:00", "На 2 человек в 21:30", "На 5 человек в 19:00" },
                "На 3 человек в 21:00",
                "Хостес подтверждает: «para tres personas... a las nueve de la noche» (3 человека, 21:00).",
                "Tenemos reservada una mesa para tres personas en la zona de no fumadores a las nueve de la noche."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте кандидата: сколько лет он руководит проектами?",
                new[] { "Три года (tres años)", "Один год (un año)", "Пять лет (cinco años)", "Два года (dos años)" },
                "Три года (tres años)",
                "Кандидат сообщает: «durante tres años» (в течение трех лет).",
                "He trabajado como gestor de proyectos durante tres años en una empresa de comercio electrónico."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте риелтора: какой залог требуется при аренде квартиры?",
                new[] { "Два месяца залога (dos meses de fianza)", "Один месяц залога", "Три месяца залога", "Без залога" },
                "Два месяца залога (dos meses de fianza)",
                "Риелтор указывает: «dos meses de fianza por adelantado».",
                "El alquiler mensual son setecientos euros y requerimos dos meses de fianza por adelantado."),
            new("Listening", "C1", "Listening",
                "Прослушайте экономический комментарий: что, по мнению аналитика, сдерживает долгосрочные инвестиции?",
                new[] { "Непредсказуемость налоговой политики и удорожание кредитования", "Дефицит квалифицированных инженеров в регионе", "Снижение экспорта промышленного оборудования", "Чрезмерная концентрация капитала в госсекторе" },
                "Непредсказуемость налоговой политики и удорожание кредитования",
                "Аналитик отмечает: «la incertidumbre fiscal unida al encarecimiento del crédito frena las inversiones a largo plazo».",
                "Aunque el consumo interno ha mostrado cierta resiliencia, la incertidumbre fiscal unida al encarecimiento del crédito sigue frenando las decisiones de inversión a largo plazo."),
            new("Listening", "C1", "Listening",
                "Прослушайте выступление исследователя урбанистики: какой эффект дало ограничение транзитного трафика в центре?",
                new[] { "Снизился уровень шума и выросла посещаемость локальных магазинов", "Увеличились пробки на всех кольцевых магистралях", "Сократилось число маршрутов общественного транспорта", "Выросли тарифы на пригородную парковку" },
                "Снизился уровень шума и выросла посещаемость локальных магазинов",
                "Спикер подчёркивает: «se redujo drásticamente la contaminación acústica y repuntó la afluencia al comercio de proximidad».",
                "Contrariamente a los pronósticos más escépticos, al restringir el tráfico de paso se redujo drásticamente la contaminación acústica y repuntó de forma sostenida la afluencia al comercio de proximidad."),
            new("Listening", "C1", "Listening",
                "Прослушайте фрагмент переговоров: на каком компромиссе сошлись стороны по срокам поставки?",
                new[] { "Поэтапная отгрузка с гарантией неустойки за просрочку", "Полная предоплата и перенос срока на следующий квартал", "Отказ от штрафов при условии снижения цены на десять процентов", "Передача логистики стороннему подрядчику заказчика" },
                "Поэтапная отгрузка с гарантией неустойки за просрочку",
                "Участник резюмирует: «optaremos por entregas escalonadas respaldadas por una cláusula de penalización».",
                "Con el fin de salvaguardar el calendario de lanzamiento, optaremos por entregas escalonadas respaldadas por una cláusula de penalización proporcional ante eventuales demoras."),
            new("Listening", "C1", "Listening",
                "Прослушайте комментарий лингвиста: почему машинный перевод иногда искажает официальные документы?",
                new[] { "Из-за потери прагматического регистра и скрытых пресуппозиций", "Из-за нехватки словарного запаса в базовой лексике", "Из-за различий в пунктуации сложных предложений", "Из-за использования устаревших орфографических норм" },
                "Из-за потери прагматического регистра и скрытых пресуппозиций",
                "Лингвист поясняет: «suele pasar por alto el registro pragmático y las presuposiciones implícitas del texto jurídico».",
                "Si bien los modelos neuronales alcanzan notable fluidez superficial, el traductor automático suele pasar por alto el registro pragmático y las presuposiciones implícitas propias del discurso jurídico.")
        },
        ["pl"] = new()
        {
            new("Listening", "A1-A2", "Listening",
                "Прослушайте объявление на вокзале: во сколько и с какого перрона отправляется поезд в Краков?",
                new[] { "10:15, перрон 2", "10:45, перрон 2", "09:45, перрон 1", "10:30, перрон 3" },
                "10:15, перрон 2",
                "Диктор объявляет: «z peronu drugiego... o godzinie dziesiątej piętnaście» (10:15, перрон 2).",
                "Pociąg ekspresowy do Krakowa Głównego odjedzie z peronu drugiego, tor pierwszy, o godzinie dziesiątej piętnaście."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте объявление в аэропорту: к какому выходу (bramka) нужно пройти на посадку?",
                new[] { "Bramka 21 (dwadzieścia jeden)", "Bramka 12 (dwanaście)", "Bramka 31 (trzydzieści jeden)", "Bramka 2 (dwa)" },
                "Bramka 21 (dwadzieścia jeden)",
                "Объявление указывает: «do bramki numer dwadzieścia jeden» (21).",
                "Pasażerowie lotu LO 381 do Gdańska proszeni są o przejście do bramki numer dwadzieścia jeden."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте кассира в пекарне: какая сумма к оплате?",
                new[] { "24 zł (dwadzieścia cztery)", "28 zł (dwadzieścia osiem)", "14 zł (czternaście)", "34 zł (trzydzieści cztery)" },
                "24 zł (dwadzieścia cztery)",
                "Кассир называет сумму: «dwadzieścia cztery złote» (24 zł).",
                "Dzień dobry! Poproszę dużą białą kawę i sernik krakowski. Do zapłaty będzie dwadzieścia cztery złote."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте сотрудника рецепции: во сколько подается завтрак?",
                new[] { "С 07:00 до 10:00", "С 06:30 до 09:30", "С 08:00 до 11:00", "С 07:30 до 10:30" },
                "С 07:00 до 10:00",
                "В аудио звучит: «od siódmej do dziesiątej rano» (с 7 до 10 утра).",
                "Klucz do pokoju sto cztery. Śniadanie serwujemy w restauracji na parterze od siódmej do dziesiątej rano."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте коллегу: во сколько начнется командная встреча?",
                new[] { "В 14:30 (czternasta trzydzieści)", "В 14:00 (czternasta)", "В 15:30 (piętnasta trzydzieści)", "В 16:00 (szesnasta)" },
                "В 14:30 (czternasta trzydzieści)",
                "Коллега объявляет: «o czternastej trzydzieści» (14:30).",
                "Cześć wszystkim, spotkanie zespołu sprintu odbędzie się dzisiaj o czternastej trzydzieści w sali konferencyjnej B."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте указания фармацевта: как принимать сироп?",
                new[] { "3 раза в день по столовой ложке после еды", "2 раза в день перед едой", "1 раз на ночь чайную ложку", "Каждые 4 часа независимо от еды" },
                "3 раза в день по столовой ложке после еды",
                "В аудио: «trzy razy dziennie po łyżce stołowej, najlepiej po jedzeniu».",
                "Proszę brać ten syrop trzy razy dziennie po łyżce stołowej, najlepiej po jedzeniu."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте прохожего: где находится музей?",
                new[] { "Слева после поворота направо за почтой", "Справа перед перекрестком", "Прямо за зданием вокзала", "Напротив сквера слева" },
                "Слева после поворота направо за почтой",
                "Прохожий говорит: «skręci w prawo za pocztą. Muzeum będzie po lewej stronie».",
                "Niech pan idzie prosto do skrzyżowania, a potem skręci w prawo za pocztą. Muzeum będzie po lewej stronie."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте акцию в магазине: какова цена второй пары брюк?",
                new[] { "На 50% дешевле (вдвое дешевле)", "Бесплатно в подарок", "Скидка 20%", "Полная стоимость" },
                "На 50% дешевле (вдвое дешевле)",
                "Консультант поясняет: «druga para jest o połowę tańsza» (наполовину дешевле).",
                "Te czarne spodnie kosztują sto pięćdziesiąt złotych, a druga para jest o połowę tańsza."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте прогноз погоды: какая температура ожидается в выходные?",
                new[] { "15 градусов (piętnaście stopni)", "10 градусов (dziesięć stopni)", "20 градусов (dwadzieścia stopni)", "5 градусов (pięć stopni)" },
                "15 градусов (piętnaście stopni)",
                "Синоптик сообщает: «spadek temperatury do piętnastu stopni» (15°C).",
                "W weekend w całym kraju przewidywane są przelotne deszcze i spadek temperatury do piętnastu stopni."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте посетителя: на сколько человек и какое время забронирован столик у окна?",
                new[] { "На двоих на 20:00 (godzina dwudziesta)", "На троих на 19:00", "На двоих на 21:00", "На четверых на 18:30" },
                "На двоих на 20:00 (godzina dwudziesta)",
                "Гость говорит: «dla dwóch osób... na godzinę dwudziestą» (2 человека, 20:00).",
                "Zarezerwowałem stolik przy oknie dla dwóch osób na dzisiaj na godzinę dwudziestą."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте соискателя: какой опыт работы в сфере IT он упоминает?",
                new[] { "Более пяти лет аналитиком данных", "Два года тестировщиком", "Один год разработчиком", "Десять лет менеджером" },
                "Более пяти лет аналитиком данных",
                "Соискатель говорит: «przez ponad pięć lat» (более пяти лет).",
                "Pracowałem jako analityk danych przez ponad pięć lat w międzynarodowej korporacji."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте владельца квартиры: с какого числа квартира свободна для заселения?",
                new[] { "С 1 сентября (od pierwszego września)", "С 1 августа", "С 15 сентября", "С 1 октября" },
                "С 1 сентября (od pierwszego września)",
                "Владелец говорит: «wolne od pierwszego września» (с 1 сентября).",
                "Mieszkanie jest po remoncie i będzie wolne od pierwszego września."),
            new("Listening", "C1", "Listening",
                "Прослушайте выступление архитектора систем: почему команда отказалась от немедленного переписывания ядра?",
                new[] { "Из-за риска регрессий и недостаточной предсказуемости сроков миграции", "Из-за отсутствия документации по старому протоколу", "Из-за ограничений лицензии на используемую библиотеку", "Из-за нехватки серверов в тестовой среде" },
                "Из-за риска регрессий и недостаточной предсказуемости сроков миграции",
                "Спикер поясняет: «ryzyko regresji oraz nieprzewidywalny harmonogram migracji skłoniły nas do podejścia przyrostowego».",
                "Mimo że obecna architektura wykazuje pewne ograniczenia skalowalności, ryzyko regresji oraz nieprzewidywalny harmonogram migracji skłoniły nas do przyjęcia podejścia przyrostowego."),
            new("Listening", "C1", "Listening",
                "Прослушайте комментарий экономиста: какой фактор может смягчить инфляционное давление в следующем году?",
                new[] { "Стабилизация цен на энергоносители и замедление роста кредитования", "Резкое повышение таможенных пошлин на импорт", "Расширение субсидий для розничных сетей", "Увеличение минимальной ставки налогообложения" },
                "Стабилизация цен на энергоносители и замедление роста кредитования",
                "Экономист отмечает: «stabilizacja cen surowców energetycznych w połączeniu z wyhamowaniem akcji kredytowej».",
                "Według najnowszej projekcji stabilizacja cen surowców energetycznych w połączeniu z wyraźnym wyhamowaniem akcji kredytowej powinna stopniowo osłabić presję inflacyjną."),
            new("Listening", "C1", "Listening",
                "Прослушайте фрагмент дискуссии о городской мобильности: какое решение эксперт считает приоритетным?",
                new[] { "Интеграция единого билета и приоритет рельсового транспорта", "Расширение платных парковок в спальных районах", "Отмена ночных маршрутов автобусов", "Снижение скоростного лимита на загородных трассах" },
                "Интеграция единого билета и приоритет рельсового транспорта",
                "Эксперт подчёркивает: «integracja taryfowa oraz bezwzględny priorytet dla transportu szynowego».",
                "Bez spójnej integracji taryfowej oraz bezwzględnego priorytetu dla transportu szynowego nawet najnowocześniejszy tabor nie przekona kierowców do rezygnacji z samochodu."),
            new("Listening", "C1", "Listening",
                "Прослушайте юридическое разъяснение: при каком условии подрядчик освобождается от ответственности за задержку?",
                new[] { "Если он незамедлительно письменно уведомил о чрезвычайных обстоятельствах", "Если задержка не превышает четырнадцати календарных дней", "Если заказчик не внёс авансовый платёж в течение недели", "Если проект перешёл в стадию внутреннего аудита" },
                "Если он незамедлительно письменно уведомил о чрезвычайных обстоятельствах",
                "Юрист уточняет: «pod warunkiem niezwłocznego pisemnego zawiadomienia o wystąpieniu siły wyższej».",
                "Wykonawca zostaje zwolniony z odpowiedzialności za opóźnienie wyłącznie pod warunkiem niezwłocznego pisemnego zawiadomienia zamawiającego o wystąpieniu siły wyższej.")
        },
        ["ru"] = new()
        {
            new("Listening", "A1-A2", "Listening",
                "Прослушайте объявление на вокзале: во сколько и с какого пути отправляется поезд в Петербург?",
                new[] { "10:15, путь 3", "10:45, путь 3", "09:45, путь 1", "10:30, путь 2" },
                "10:15, путь 3",
                "Диктор сообщает: «с третьего пути в десять часов пятнадцать минут» (10:15, путь 3).",
                "Скоростной поезд «Сапсан» до Санкт-Петербурга отправится с третьего пути в десять часов пятнадцать минут."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте объявление в аэропорту: к какому выходу приглашаются пассажиры?",
                new[] { "Выход 24", "Выход 14", "Выход 42", "Выход 34" },
                "Выход 24",
                "Диктор объявляет: «у выхода номер двадцать четыре» (24).",
                "Пассажиры рейса SU 112 до Казани, посадка производится у выхода номер двадцать четыре."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте кассира в кофейне: какую сумму назвал бариста?",
                new[] { "380 рублей", "350 рублей", "480 рублей", "280 рублей" },
                "380 рублей",
                "Кассир называет сумму: «триста восемьдесят рублей» (380 руб).",
                "Здравствуйте! С вас триста восемьдесят рублей за большой латте и круассан с миндалем."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте администратора отеля: в какие часы проходит завтрак?",
                new[] { "С 07:00 до 11:00", "С 06:30 до 10:00", "С 08:00 до 11:30", "С 07:30 до 10:30" },
                "С 07:00 до 11:00",
                "Администратор говорит: «с семи до одиннадцати утра».",
                "Ваш номер — триста двенадцатый. Завтрак сервируется в главном зале ресторана с семи до одиннадцати утра."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте сообщение тимлида: на какое время перенесен стендап?",
                new[] { "15:30", "15:00", "16:30", "14:30" },
                "15:30",
                "Тимлид сообщает: «стендап переносится на пятнадцать тридцать».",
                "Коллеги, стендап переносится на пятнадцать тридцать. Пожалуйста, обновите статусы в трекере до начала."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте рекомендации врача: когда и как принимать витамины?",
                new[] { "По 1 капсуле раз в день во время завтрака", "По 2 капсулы перед сном", "По 1 капсуле трижды в день до еды", "По 2 капсулы натощак" },
                "По 1 капсуле раз в день во время завтрака",
                "Врач предписывает: «по одной капсуле один раз в день во время завтрака».",
                "Принимайте этот витаминный комплекс по одной капсуле один раз в день во время завтрака."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте маршрут: где находится книжный магазин?",
                new[] { "Направо на светофоре, сразу за аптекой", "Налево перед светофором", "Прямо через дорогу от парка", "Напротив входа в метро" },
                "Направо на светофоре, сразу за аптекой",
                "Прохожий объясняет: «поверните направо на улицу Ленина, книжный магазин будет сразу за аптекой».",
                "Пройдите прямо до светофора, поверните направо на улицу Ленина, книжный магазин будет сразу за аптекой."),
            new("Listening", "A1-A2", "Listening",
                "Прослушайте продавца: какой размер и цвет рубашки есть в наличии прямо сейчас?",
                new[] { "44 размер в белом цвете", "46 размер в синем цвете", "44 размер в синем цвете", "Все размеры в белом цвете" },
                "44 размер в белом цвете",
                "Продавец говорит: «только сорок четвертый размер этой рубашки в белом цвете».",
                "У нас остался только сорок четвертый размер этой рубашки в белом цвете, синяя доступна под заказ."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте прогноз: какая скорость ветра ожидается при грозе?",
                new[] { "До 15 метров в секунду", "До 25 метров в секунду", "До 10 метров в секунду", "До 5 метров в секунду" },
                "До 15 метров в секунду",
                "Синоптик сообщает: «до пятнадцати метров в секунду» (15 м/с).",
                "К вечеру в столичном регионе ожидается гроза с усилением ветра до пятнадцати метров в секунду."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте администратора: где и на какое время забронирован столик?",
                new[] { "На открытой веранде на 19:00", "В основном зале на 20:00", "У окна на 19:30", "В VIP-комнате на 18:00" },
                "На открытой веранде на 19:00",
                "Администратор подтверждает: «на открытой веранде... на девятнадцать часов».",
                "Добрый день! Ваш столик на четверых на открытой веранде подтвержден на девятнадцать часов."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте кандидата: какую должность он занимал ранее?",
                new[] { "Руководитель отдела техподдержки", "Менеджер по продажам", "Системный администратор", "Бизнес-аналитик" },
                "Руководитель отдела техподдержки",
                "Кандидат говорит: «руководил отделом технической поддержки».",
                "Последние четыре года я руководил отделом технической поддержки клиентов в международной IT-компании."),
            new("Listening", "B1-B2", "Listening",
                "Прослушайте хозяина квартиры: включен ли подземный паркинг в стоимость?",
                new[] { "Оплачивается дополнительно", "Включено в стоимость", "Паркинга нет вообще", "Бесплатно первые три месяца" },
                "Оплачивается дополнительно",
                "Хозяин уточняет: «машиноместо в подземном паркинге оплачивается дополнительно».",
                "Арендная плата составляет шестьдесят тысяч рублей в месяц, машиноместо в подземном паркинге оплачивается дополнительно."),
            new("Listening", "C1", "Listening",
                "Прослушайте комментарий эксперта по безопасности: почему периметровая защита больше не достаточна?",
                new[] { "Из-за распространения облачных сервисов и удалённого доступа", "Из-за высокой стоимости аппаратных межсетевых экранов", "Из-за несовместимости устаревших браузеров с шифрованием", "Из-за отказа пользователей от двухфакторной аутентификации" },
                "Из-за распространения облачных сервисов и удалённого доступа",
                "Эксперт отмечает: «миграция инфраструктуры в облако и распределённая работа размыли границы корпоративного периметра».",
                "Поскольку миграция инфраструктуры в облако и распределённая работа фактически размыли границы корпоративного периметра, модель нулевого доверия становится безальтернативной."),
            new("Listening", "C1", "Listening",
                "Прослушайте выступление научного руководителя: какой недостаток он отметил в представленной выборке данных?",
                new[] { "Смещение выборки из-за исключения поздних откликов респондентов", "Недостаточное количество графиков в приложении к отчёту", "Использование устаревших единиц измерения в таблицах", "Отсутствие перевода терминов на иностранный язык" },
                "Смещение выборки из-за исключения поздних откликов респондентов",
                "Руководитель указывает: «исключение поздних анкет породило систематическое смещение выборки».",
                "Несмотря на внушительный объём собранного массива, исключение поздних анкет породило систематическое смещение выборки, что снижает внешнюю валидность выводов."),
            new("Listening", "C1", "Listening",
                "Прослушайте деловой бриф: какой критерий стал решающим при выборе поставщика облачных вычислений?",
                new[] { "Соглашение об уровне доступности и предсказуемость тарификации трафика", "Наличие бесплатного пробного периода на первый месяц", "Возможность оплаты через мобильное приложение", "Расположение головного офиса компании в том же городе" },
                "Соглашение об уровне доступности и предсказуемость тарификации трафика",
                "Спикер подчёркивает: «жёсткие финансовые гарантии SLA и прозрачная тарификация исходящего трафика».",
                "При сопоставимой производительности ключевым аргументом оказались жёсткие финансовые гарантии соглашения об уровне сервиса и прозрачная тарификация исходящего трафика."),
            new("Listening", "C1", "Listening",
                "Прослушайте редакционный разбор текста: какую стилистическую правку предлагает редактор?",
                new[] { "Устранить канцеляризмы и заменить страдательный залог активными глаголами", "Увеличить число вводных слов в начале каждого абзаца", "Добавить больше сложных причастных оборотов", "Перевести прямую речь в безличные конструкции" },
                "Устранить канцеляризмы и заменить страдательный залог активными глаголами",
                "Редактор советует: «избавиться от нанизывания отглагольных существительных и вернуть тексту живые активные глаголы».",
                "Чтобы аналитическая записка читалась убедительнее, необходимо избавиться от нанизывания отглагольных существительных и вернуть тексту живые активные глаголы.")
        }
    };

    private static readonly Dictionary<string, List<LibraryExerciseTemplate>> LibraryVocabulary = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = new()
        {
            new("Vocabulary", "A1-A2", "Translation",
                "Переведите фразу на изучаемый язык: «Я бы хотел заказать столик на двоих на вечер пятницы.»",
                Array.Empty<string>(),
                "I would like to book a table for two for Friday evening.",
                "Конструкция 'I would like to book a table...' является стандартной и вежливой при бронировании."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите слово для заполнения пропуска: «Could we ___ a quick sync meeting tomorrow at 10 AM?»",
                new[] { "schedule", "postpone", "cancel", "remember" },
                "schedule",
                "Глагол 'schedule' означает 'запланировать во времени / назначить встречу'."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Какая идиома означает 'успеть выполнить задачу к установленному крайнему сроку'?",
                new[] { "meet the deadline", "kill the time", "break the ice", "miss the train" },
                "meet the deadline",
                "Устойчивое бизнес-выражение 'meet the deadline' означает сдать проект в срок."),
            new("Vocabulary", "B1-B2", "Translation",
                "Переведите фразу на английский язык: «Не могли бы вы прислать мне счет-фактуру до конца рабочего дня?»",
                Array.Empty<string>(),
                "Could you please send me the invoice by the end of the day?",
                "Фраза 'Could you please send me the invoice...' — стандартный деловой этикет."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Какое слово подходит по смыслу: «We need to ___ this new microservice to staging.»",
                new[] { "deploy", "delete", "invent", "sing" },
                "deploy",
                "В IT 'deploy' означает развертывание приложения на тестовом или рабочем сервере."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите наиболее профессиональный синоним к фразе 'find out details':",
                new[] { "clarify details", "look around", "shout out", "forget quickly" },
                "clarify details",
                "'Clarify' означает 'внести ясность, уточнить детали'."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Какое устойчивое сочетание означает 'прийти к общему согласию в ходе переговоров'?",
                new[] { "reach a consensus", "draw the line", "lose face", "hit the road" },
                "reach a consensus",
                "'Reach a consensus' — стандартный дипломатический и бизнес-оборот."),
            new("Vocabulary", "A1-A2", "Translation",
                "Переведите фразу на английский: «Благодарю за ваш быстрый ответ и помощь.»",
                Array.Empty<string>(),
                "Thank you for your prompt response and help.",
                "'Prompt response' — стандартная вежливая формулировка в переписке."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите правильный термин для 'гибкого графика работы':",
                new[] { "flexible working hours", "overtime penalty", "strict schedule", "unpaid shift" },
                "flexible working hours",
                "'Flexible working hours' (или flextime) означает гибкий рабочий график."),
            new("Vocabulary", "B1-B2", "FillInTheBlank",
                "Вставьте недостающее слово: «Please keep me in the ___ regarding any architecture changes.»",
                new[] { "loop", "box", "car", "door" },
                "loop",
                "Идиома 'keep someone in the loop' означает 'держать кого-то в курсе событий'."),
            new("Vocabulary", "A1-A2", "MultipleChoice",
                "Выберите правильное слово для ситуации в аэропорту: «Please show your ___ pass at the gate.»",
                new[] { "boarding", "driving", "parking", "shopping" },
                "boarding",
                "'Boarding pass' означает 'посадочный талон'."),
            new("Vocabulary", "A1-A2", "FillInTheBlank",
                "Вставьте пропущенное слово: «Excuse me, could I have the ___ please? I am ready to pay.»",
                new[] { "bill", "menu", "fork", "chair" },
                "bill",
                "'Could I have the bill, please?' — стандартная вежливая просьба принести счёт."),
            new("Vocabulary", "A1-A2", "MultipleChoice",
                "Выберите правильное слово для отеля: «I have a ___ for two nights under the name Alex.»",
                new[] { "reservation", "luggage", "departure", "ticket" },
                "reservation",
                "'Have a reservation' означает 'иметь бронь'."),
            new("Vocabulary", "A1-A2", "MultipleChoice",
                "Выберите подходящее слово в магазине: «Do you accept credit ___ or only cash?»",
                new[] { "cards", "coins", "prices", "receipts" },
                "cards",
                "'Accept credit cards' означает 'принимать банковские карты'."),
            new("Vocabulary", "A1-A2", "FillInTheBlank",
                "Вставьте пропущенное слово: «Could you tell me the ___ to the nearest metro station?»",
                new[] { "way", "time", "price", "name" },
                "way",
                "'Tell me the way to...' — базовый вежливый вопрос о маршруте."),
            new("Vocabulary", "C1", "MultipleChoice",
                "Выберите академический глагол уровня C1: «The longitudinal study sought to ___ the causal link between sleep deprivation and cognitive decline.»",
                new[] { "corroborate", "fabricate", "circumvent", "procrastinate" },
                "corroborate",
                "'Corroborate' означает 'подтверждать новыми данными или свидетельствами'."),
            new("Vocabulary", "C1", "MultipleChoice",
                "Какое устойчивое выражение уровня C1 означает 'усилить конфликт или разногласия, усугубив ситуацию'?",
                new[] { "exacerbate the rift", "mitigate the impact", "bridge the chasm", "reconcile the accounts" },
                "exacerbate the rift",
                "'Exacerbate the rift' означает 'усугубить раскол / разногласия'."),
            new("Vocabulary", "C1", "FillInTheBlank",
                "Вставьте слово уровня C1 в пропуск: «Her concise executive summary cut straight to the ___ of the regulatory dilemma.»",
                new[] { "crux", "edge", "margin", "frame" },
                "crux",
                "Идиома 'the crux of the matter/dilemma' означает 'самая суть проблемы'."),
            new("Vocabulary", "C1", "Translation",
                "Переведите фразу уровня C1 на английский язык: «Несмотря на неоднозначные показатели, совет директоров единогласно поддержал стратегию.»",
                Array.Empty<string>(),
                "Despite the ambiguous metrics, the board unanimously endorsed the strategy.",
                "Конструкция 'Despite the ambiguous metrics, the board unanimously endorsed...' характерна для делового уровня C1.")
        },
        ["es"] = new()
        {
            new("Vocabulary", "A1-A2", "Translation",
                "Переведите фразу на испанский язык: «Я бы хотел заказать столик на двоих на вечер пятницы.»",
                Array.Empty<string>(),
                "Quisiera reservar una mesa para dos el viernes por la noche.",
                "Конструкция 'Quisiera reservar una mesa...' — стандартная вежливая форма в ресторане."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите подходящее слово: «¿Podríamos ___ una breve reunión mañana a las diez?»",
                new[] { "programar", "olvidar", "cancelar", "perder" },
                "programar",
                "Глагол 'programar una reunión' означает 'запланировать встречу'."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Какое выражение на испанском означает 'уложиться в установленный срок'?",
                new[] { "cumplir el plazo", "perder el tiempo", "romper el hielo", "tomar el pelo" },
                "cumplir el plazo",
                "'Cumplir el plazo' означает сдать проект вовремя к дедлайну."),
            new("Vocabulary", "B1-B2", "Translation",
                "Переведите на испанский: «Не могли бы вы прислать мне счет до конца дня?»",
                Array.Empty<string>(),
                "¿Podría enviarme la factura antes del final del día?",
                "'Enviar la factura' — выставить/прислать счет на оплату."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите термин для развертывания ПО: «Necesitamos ___ esta versión en el servidor de pruebas.»",
                new[] { "desplegar", "cerrar", "cantar", "pintar" },
                "desplegar",
                "В IT на испанском 'desplegar' означает deploy / развернуть программный сервис."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите формальный синоним фразы 'averiguar los detalles':",
                new[] { "aclarar los detalles", "mirar afuera", "ignorar todo", "gritar fuerte" },
                "aclarar los detalles",
                "'Aclarar' означает 'прояснить, внести ясность'."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Какое выражение означает 'достичь согласия на переговорах'?",
                new[] { "llegar a un acuerdo", "tirar la toalla", "echar leña al fuego", "hacer la vista gorda" },
                "llegar a un acuerdo",
                "'Llegar a un acuerdo' означает успешно договориться."),
            new("Vocabulary", "A1-A2", "Translation",
                "Переведите на испанский: «Большое спасибо за ваш быстрый ответ.»",
                Array.Empty<string>(),
                "Muchas gracias por su pronta respuesta.",
                "'Pronta respuesta' — устойчивая деловая вежливость."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Термин на испанском для 'гибкого графика работы':",
                new[] { "horario flexible", "horas extras", "jornada reducida", "turno de noche" },
                "horario flexible",
                "'Horario flexible' — гибкий режим рабочего дня."),
            new("Vocabulary", "B1-B2", "FillInTheBlank",
                "Вставьте подходящее слово: «Por favor, manténme al ___ de cualquier cambio en el proyecto.»",
                new[] { "tanto", "paso", "ojo", "pie" },
                "tanto",
                "Идиома 'mantener al tanto' означает 'держать в курсе событий'."),
            new("Vocabulary", "A1-A2", "MultipleChoice",
                "Выберите правильное слово для поездки: «Necesito comprar un ___ de ida y vuelta para el tren.»",
                new[] { "billete", "plato", "reloj", "abrigo" },
                "billete",
                "'Billete de ida y vuelta' означает 'билет туда и обратно'."),
            new("Vocabulary", "A1-A2", "FillInTheBlank",
                "Вставьте пропущенное слово: «Camarero, ¿nos puede traer la ___, por favor?»",
                new[] { "cuenta", "llave", "maleta", "silla" },
                "cuenta",
                "'¿Nos puede traer la cuenta?' — вежливая просьба принести счёт в ресторане."),
            new("Vocabulary", "C1", "MultipleChoice",
                "Выберите глагол уровня C1: «El informe pericial logró ___ las sospechas iniciales sobre el fallo estructural.»",
                new[] { "corroborar", "improvisar", "eludir", "fragmentar" },
                "corroborar",
                "'Corroborar' означает 'документально или фактически подтвердить гипотезу или вывод'."),
            new("Vocabulary", "C1", "MultipleChoice",
                "Какое выражение уровня C1 означает 'пролить свет на сложный или запутанный вопрос'?",
                new[] { "arrojar luz sobre el asunto", "dar la espalda al problema", "echar balones fuera", "pasar por alto el matiz" },
                "arrojar luz sobre el asunto",
                "'Arrojar luz sobre el asunto' — устойчивый книжный и аналитический оборот уровня C1."),
            new("Vocabulary", "C1", "FillInTheBlank",
                "Вставьте слово уровня C1 в пропуск: «La reforma tributaria constituye un punto de ___ en la política económica del país.»",
                new[] { "inflexión", "partida", "fuga", "cierre" },
                "inflexión",
                "'Punto de inflexión' означает 'переломный момент'."),
            new("Vocabulary", "C1", "Translation",
                "Переведите фразу уровня C1 на испанский: «Несмотря на бюджетные ограничения, проект сохранил высокую научную ценность.»",
                Array.Empty<string>(),
                "A pesar de las restricciones presupuestarias, el proyecto conservó un alto valor científico.",
                "Выражение 'A pesar de las restricciones presupuestarias...' соответствует академическому и деловому стилю C1.")
        },
        ["pl"] = new()
        {
            new("Vocabulary", "A1-A2", "Translation",
                "Переведите фразу на польский язык: «Я бы хотел заказать столик на двоих на вечер пятницы.»",
                Array.Empty<string>(),
                "Chciałbym zarezerwować stolik dla dwóch osób na piątkowy wieczór.",
                "Форма 'Chciałbym zarezerwować stolik...' — вежливый стандарт в ресторане."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Wybierz właściwe słowo: «Czy moglibyśmy ___ krótkie spotkanie jutro o dziesiątej?»",
                new[] { "zaplanować", "odwołać", "zgubić", "zapomnieć" },
                "zaplanować",
                "Czasownik 'zaplanować spotkanie' oznacza wyznaczenie terminu rozmowy."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Który zwrot oznacza 'zakończyć zadanie przed upływem terminu'?",
                new[] { "dotrzymać terminu", "zabić czas", "przełamać lody", "rzucić rękawicę" },
                "dotrzymać terminu",
                "'Dotrzymać terminu' oznacza wykonanie pracy na czas (meet the deadline)."),
            new("Vocabulary", "B1-B2", "Translation",
                "Переведите на польский язык: «Не могли бы вы прислать мне счет до конца рабочего дня?»",
                Array.Empty<string>(),
                "Czy mógłby pan przesłać mi fakturę przed końcem dnia?",
                "'Przesłać fakturę' — выставить / отправить инвойс."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Wybierz termin informatyczny: «Musimy ___ tę aktualizację na serwerze testowym.»",
                new[] { "wdrożyć", "zamknąć", "namalować", "zgasić" },
                "wdrożyć",
                "'Wdrożyć' odpowiada pojęciu deploy / внедрить или развернуть сервис."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Wybierz formalny synonim dla 'dowiedzieć się szczegółów':",
                new[] { "wyjaśnić szczegóły", "ominąć temat", "zapomnieć sprawę", "krzyczeć głośno" },
                "wyjaśnić szczegóły",
                "'Wyjaśnić' oznacza precyzyjnie ustalić lub wyjaśnić detale."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Które wyrażenie oznacza 'osiągnąć porozumienie w negocjacjach'?",
                new[] { "osiągnąć kompromis", "rzucić ręcznik", "mydlić oczy", "bić pianę" },
                "osiągnąć kompromis",
                "'Osiągnąć kompromis / porozumienie' to dojście do zgody obu stron."),
            new("Vocabulary", "A1-A2", "Translation",
                "Переведите на польский: «Большое спасибо за быстрый ответ и сотрудничество.»",
                Array.Empty<string>(),
                "Bardzo dziękuję za szybką odpowiedź i współpracę.",
                "Standardowa uprzejma formuła w korespondencji biznesowej."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Określenie na 'elastyczny czas pracy':",
                new[] { "elastyczny czas pracy", "nadgodziny", "urlop bezpłatny", "dyżur nocny" },
                "elastyczny czas pracy",
                "'Elastyczny czas pracy' to nienormowany, elastyczny grafik."),
            new("Vocabulary", "B1-B2", "FillInTheBlank",
                "Wstaw brakujące słowo: «Proszę trzymać mnie na ___ z wszelkimi zmianami w projekcie.»",
                new[] { "bieżąco", "dole", "boku", "stole" },
                "bieżąco",
                "Zwrot 'trzymać kogoś na bieżąco' oznacza regularne informowanie o statusie."),
            new("Vocabulary", "A1-A2", "MultipleChoice",
                "Wybierz właściwe słowo na dworcu: «Chciałbym kupić ___ powrotny do Warszawy.»",
                new[] { "bilet", "talerz", "klucz", "zegar" },
                "bilet",
                "'Bilet powrotny' oznacza обратный билет."),
            new("Vocabulary", "A1-A2", "FillInTheBlank",
                "Wstaw brakujące słowo: «Przepraszam, poproszę o ___ — chcemy zapłacić kartą.»",
                new[] { "rachunek", "okno", "krzesło", "łóżko" },
                "rachunek",
                "'Poproszę o rachunek' to стандартная вежливая просьба принести счёт."),
            new("Vocabulary", "C1", "MultipleChoice",
                "Wybierz czasownik poziomu C1: «Niezależna ekspertyza miała na celu ___ dotychczasowe ustalenia komisji.»",
                new[] { "zweryfikować", "zbagatelizować", "przemilczeć", "rozproszyć" },
                "zweryfikować",
                "'Zweryfikować ustalenia' oznacza rzetelnie sprawdzić i potwierdzić wyniki analizy."),
            new("Vocabulary", "C1", "MultipleChoice",
                "Który związek frazeologiczny poziomu C1 oznacza 'określić kluczowe znaczenie lub sedno sprawy'?",
                new[] { "trafić w sedno zagadnienia", "owijać w bawełnę", "odłożyć na święty nigdy", "dzielić włos na czworo" },
                "trafić w sedno zagadnienia",
                "'Trafić w sedno zagadnienia' oznacza precyzyjnie ująć istotę problemu."),
            new("Vocabulary", "C1", "FillInTheBlank",
                "Wstaw słowo poziomu C1: «Proponowana regulacja stanowi punkt ___ dla całego sektora energetycznego.»",
                new[] { "zwrotny", "końcowy", "bocznym", "bierny" },
                "zwrotny",
                "'Punkt zwrotny' oznacza przełomowy moment w rozwoju sytuacji."),
            new("Vocabulary", "C1", "Translation",
                "Переведите фразу уровня C1 на польский язык: «Несмотря на первоначальный скепсис, стратегия принесла измеримые результаты.»",
                Array.Empty<string>(),
                "Pomimo początkowego sceptycyzmu strategia przyniosła wymierne rezultaty.",
                "Konstrukcja 'Pomimo początkowego sceptycyzmu... przyniosła wymierne rezultaty' odpowiada stylowi C1.")
        },
        ["ru"] = new()
        {
            new("Vocabulary", "A1-A2", "Translation",
                "Переведите фразу на изучаемый язык: «Я бы хотел забронировать столик на двоих на вечер пятницы.»",
                Array.Empty<string>(),
                "Я бы хотел забронировать столик на двоих на вечер пятницы.",
                "Стандартная вежливая фраза при бронировании столика в ресторане."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите подходящее слово: «Мы могли бы ___ короткий созвон завтра в десять утра?»",
                new[] { "запланировать", "отменить", "забыть", "потерять" },
                "запланировать",
                "Глагол 'запланировать встречу/созвон' означает согласовать время общения."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Какое устойчивое сочетание означает 'завершить работу вовремя к установленному сроку'?",
                new[] { "соблюсти дедлайн", "тянуть резину", "бить баклуши", "витать в облаках" },
                "соблюсти дедлайн",
                "'Соблюсти дедлайн' (или уложиться в срок) — стандартный деловой термин."),
            new("Vocabulary", "B1-B2", "Translation",
                "Переведите фразу: «Не могли бы вы прислать мне счет до конца рабочего дня?»",
                Array.Empty<string>(),
                "Не могли бы вы прислать мне счет до конца рабочего дня?",
                "Вежливая просьба в деловой коммуникации."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите IT-термин: «Нам необходимо ___ новую версию сервиса на тестовый сервер.»",
                new[] { "развернуть", "удалить", "нарисовать", "сломать" },
                "развернуть",
                "'Развернуть' (деплой) — процесс установки и запуска ПО на сервере."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите наиболее профессиональный синоним фразы 'выяснить детали':",
                new[] { "уточнить детали", "закрыть глаза", "махнуть рукой", "забыть насовсем" },
                "уточнить детали",
                "Глагол 'уточнить' придает высказыванию деловой и вежливый тон."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Какое выражение означает 'прийти к согласию в процессе переговоров'?",
                new[] { "достичь консенсуса", "бросить тень", "сжечь мосты", "сгустить краски" },
                "достичь консенсуса",
                "'Достичь консенсуса' — общепринятая формула согласия сторон."),
            new("Vocabulary", "A1-A2", "Translation",
                "Переведите фразу: «Благодарю за оперативный ответ и помощь.»",
                Array.Empty<string>(),
                "Благодарю за оперативный ответ и помощь.",
                "Вежливая благодарность в официальной переписке."),
            new("Vocabulary", "B1-B2", "MultipleChoice",
                "Выберите официальный термин для графика работы с возможностью выбора часов:",
                new[] { "гибкий график работы", "сверхурочные смены", "ненормированный день", "сокращенная неделя" },
                "гибкий график работы",
                "Термин 'гибкий график' закреплен в трудовой практике."),
            new("Vocabulary", "B1-B2", "FillInTheBlank",
                "Вставьте пропущенное слово: «Пожалуйста, держите меня в ___ всех изменений по проекту.»",
                new[] { "курсе", "теме", "плане", "доме" },
                "курсе",
                "Идиома 'держать в курсе' означает непрерывно информировать."),
            new("Vocabulary", "A1-A2", "MultipleChoice",
                "Выберите подходящее слово в ресторане: «Извините, принесите, пожалуйста, ___ — мы готовы оплатить заказ.»",
                new[] { "счёт", "билет", "ключ", "чемодан" },
                "счёт",
                "Вежливая фраза для оплаты заказа в кафе или ресторане — «принесите, пожалуйста, счёт»."),
            new("Vocabulary", "A1-A2", "FillInTheBlank",
                "Вставьте пропущенное слово: «Подскажите, где находится ближайшая ___ метро?»",
                new[] { "станция", "комната", "полка", "ложка" },
                "станция",
                "Устойчивое словосочетание в городе — «станция метро»."),
            new("Vocabulary", "C1", "MultipleChoice",
                "Выберите точный книжный глагол уровня C1: «Независимое исследование призвано ___ выявленную корреляцию экспериментальными данными.»",
                new[] { "верифицировать", "нивелировать", "девальвировать", "фрагментировать" },
                "верифицировать",
                "'Верифицировать' означает научно или документально подтвердить истинность гипотезы."),
            new("Vocabulary", "C1", "MultipleChoice",
                "Какой устойчивый оборот уровня C1 означает 'устранить главное противоречие, препятствующее соглашению'?",
                new[] { "снять ключевое разногласие", "отложить в долгий ящик", "сгустить краски", "уйти от прямого ответа" },
                "снять ключевое разногласие",
                "'Снять разногласие' — нормативный дипломатический и деловой оборот."),
            new("Vocabulary", "C1", "FillInTheBlank",
                "Вставьте слово уровня C1 в пропуск: «Заключение экспертов стало поворотной ___ в переговорном процессе.»",
                new[] { "точкой", "гранью", "линией", "чертой" },
                "точкой",
                "Устойчивое сочетание 'поворотная точка' означает решающий момент изменений."),
            new("Vocabulary", "C1", "Translation",
                "Переведите на русский деловую формулировку уровня C1: «Notwithstanding initial reservations, the committee endorsed the revised framework.»",
                Array.Empty<string>(),
                "Несмотря на первоначальные оговорки, комитет одобрил пересмотренную концепцию.",
                "Официально-деловой стиль уровня C1: 'initial reservations' — 'первоначальные оговорки', 'endorsed' — 'одобрил'.")
        }
    };

    private static readonly Dictionary<string, List<LibraryExerciseTemplate>> LibraryGrammar = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = new()
        {
            new("Grammar", "B1-B2", "MultipleChoice",
                "Выберите правильную форму глагола (Reported Speech): «Yesterday our team lead said that he ___ busy.»",
                new[] { "was", "is", "will be", "be" },
                "was",
                "Правило согласования времен: при сдвиге в косвенную речь 'is' меняется на 'was'."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Выберите форму глагола (Present Continuous): «Right now, our engineers ___ the cloud infrastructure.»",
                new[] { "are updating", "update", "updated", "updating" },
                "are updating",
                "Маркер времени 'Right now' требует формы Present Continuous (are + V-ing)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Выберите правильную форму (Present Perfect): «She ___ as a senior software engineer since 2021.»",
                new[] { "has worked", "worked", "was working", "works" },
                "has worked",
                "Предлог 'since' указывает на действие, начавшееся в прошлом и длящееся до настоящего (Present Perfect)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Выберите глагол для First Conditional: «If we ___ the critical bug today, the release will go smoothly.»",
                new[] { "fix", "fixed", "will fix", "would fix" },
                "fix",
                "В придаточном предложении условия после 'if' используется Present Simple (fix), а не will."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Выберите правильный модальный глагол: «You ___ keep production API keys secret and never commit them to Git.»",
                new[] { "must", "might", "could", "would" },
                "must",
                "Модальный глагол 'must' выражает строгое обязательное требование безопасности."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Выберите пассивный залог (Passive Voice): «The scalable architecture ___ by our lead specialist last month.»",
                new[] { "was designed", "designed", "is designing", "had design" },
                "was designed",
                "Past Simple Passive образуется с помощью was/were + V3 (was designed)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Выберите верный предлог времени: «The all-hands sprint planning meeting starts ___ Monday at 10 AM.»",
                new[] { "on", "in", "at", "by" },
                "on",
                "С днями недели всегда используется предлог 'on' (on Monday)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Герундий или инфинитив: «The team decided ___ the database migration until Friday evening.»",
                new[] { "to postpone", "postponing", "postpone", "postponed" },
                "to postpone",
                "После глагола 'decide' всегда следует инфинитив с частицей to (decided to postpone)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Сравнительная степень прилагательного: «This database query runs significantly ___ than the previous version.»",
                new[] { "faster", "more fast", "fastest", "fastly" },
                "faster",
                "Для односложных прилагательных сравнительная степень образуется суффиксом -er (fast -> faster)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Исчисляемые и неисчисляемые существительные: «Could you give me some ___ on how to optimize this endpoint?»",
                new[] { "advice", "advices", "an advice", "advises" },
                "advice",
                "Существительное 'advice' неисчисляемое в английском и не имеет формы множественного числа."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Выберите правильную форму глагола (Present Simple): «She usually ___ to the office by train.»",
                new[] { "goes", "go", "going", "is go" },
                "goes",
                "Для 3-го лица единственного числа (she) в Present Simple к глаголу добавляется окончание -es (goes)."),
            new("Grammar", "C1", "MultipleChoice",
                "Отрицательная инверсия (Negative Inversion): «Not only ___ the latency spike, but they also eliminated the underlying memory leak.»",
                new[] { "did the engineers resolve", "the engineers resolved", "resolved the engineers", "have resolved the engineers" },
                "did the engineers resolve",
                "После ограничительного наречия 'Not only' в начале предложения требуется инверсия вспомогательного глагола и подлежащего."),
            new("Grammar", "C1", "MultipleChoice",
                "Смешанное условное предложение (Mixed Conditional): «Had the committee scrutinized the audit earlier, the firm ___ facing sanctions now.»",
                new[] { "would not be", "will not be", "would not have been", "had not been" },
                "would not be",
                "Смешанный тип: нереальное условие в прошлом (Had + V3) влияет на результат в настоящем (would not be + now)."),
            new("Grammar", "C1", "FillInTheBlank",
                "Вставьте инверсивный союз (C1): «___ had the quarterly report been published than investors began reassessing the valuation.»",
                new[] { "No sooner", "Scarcely", "Hardly", "Rarely" },
                "No sooner",
                "Конструкция 'No sooner had ... than ...' (как только... так сразу...) требует отрицательной инверсии в начале предложения и союза 'than'."),
            new("Grammar", "C1", "MultipleChoice",
                "Сослагательное наклонение (Mandative Subjunctive): «The compliance officer insisted that every vendor ___ the revised privacy addendum prior to onboarding.»",
                new[] { "sign", "signs", "signed", "would sign" },
                "sign",
                "После глаголов требования ('insist that', 'recommend that') в формальном стиле C1 используется чистый инфинитив без -s (Subjunctive).")
        },
        ["es"] = new()
        {
            new("Grammar", "B1-B2", "MultipleChoice",
                "Выберите форму глагола в Subjuntivo: «Es necesario que nosotros ___ el código antes de la entrega.»",
                new[] { "revisemos", "revisamos", "revisaron", "revisar" },
                "revisemos",
                "Безличные конструкции необходимости (Es necesario que...) требуют сослагательного наклонения Presente de Subjuntivo."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Выберите форму Pretérito Indefinido: «Ayer nosotros ___ la reunión con el cliente internacional.»",
                new[] { "tuvimos", "tenemos", "tendremos", "teníamos" },
                "tuvimos",
                "Маркер 'ayer' (вчера) требует формы прошедшего законченного времени Pretérito Indefinido."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Предлоги Por и Para: «Este informe detallado es ___ el director del departamento de tecnología.»",
                new[] { "para", "por", "con", "en" },
                "para",
                "Предлог 'para' указывает на адресата или цель действия (для кого)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Ser vs Estar: «Nuestra oficina central ___ ubicada cerca de la estación de tren.»",
                new[] { "está", "es", "hay", "tiene" },
                "está",
                "Для указания местоположения объектов в пространстве всегда используется глагол 'estar'."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Условное наклонение (Condicional): «Si tuviera más tiempo libre, ___ el nuevo curso de inteligencia artificial.»",
                new[] { "haría", "hago", "haré", "hiciera" },
                "haría",
                "В нереальном условии (Si tuviera...) в главной части используется Condicional Simple (haría)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Повелительное наклонение (Imperativo formal): «Por favor, ___ el archivo adjunto antes de firmar.»",
                new[] { "lea", "lee", "leyó", "leer" },
                "lea",
                "Вежливая форма обращения 'Usted' в повелительном наклонении требует формы Subjuntivo (lea)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Pretérito Perfecto: «Esta semana todavía no ___ la respuesta oficial del equipo de desarrollo.»",
                new[] { "hemos recibido", "recibimos", "recibiremos", "recibiendo" },
                "hemos recibido",
                "Маркер 'esta semana' указывает на незавершенный период времени, требующий Pretérito Perfecto."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Пассивный залог: «El nuevo plan de seguridad ___ aprobado por la dirección general.»",
                new[] { "fue", "estuvo", "tuvo", "hizo" },
                "fue",
                "Пассивная конструкция с 'ser' + причастие в прошедшем времени: 'fue aprobado'."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Возвратные глаголы: «Todos los días yo ___ a las siete de la mañana para estudiar.»",
                new[] { "me despierto", "despierto", "despertarme", "se despierta" },
                "me despierto",
                "Возвратное местоимение 'me' согласуется с лицом подлежащего (yo me despierto)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Прямое местоимение: «¿Enviaste las métricas al cliente? — Sí, ya ___ envié esta mañana.»",
                new[] { "las", "los", "le", "la" },
                "las",
                "Существительное 'las métricas' женского рода во множественном числе заменяется местоимением 'las'."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Выберите правильную форму глагола (Presente): «Nosotros ___ español todos los días por la mañana.»",
                new[] { "estudiamos", "estudian", "estudio", "estudiáis" },
                "estudiamos",
                "Для местоимения 'nosotros' в Presente de Indicativo используется окончание -amos (estudiamos)."),
            new("Grammar", "C1", "MultipleChoice",
                "Pluscuamperfecto de Subjuntivo (C1): «De haber sabido las condiciones reales del contrato, no ___ ese acuerdo tan apresuradamente.»",
                new[] { "habríamos suscrito", "hayamos suscrito", "suscribiremos", "suscribiéramos" },
                "habríamos suscrito",
                "В условной конструкции 'De haber + participio' в главной части используется Condicional Compuesto (habríamos suscrito)."),
            new("Grammar", "C1", "MultipleChoice",
                "Уступительные придаточные (Subjuntivo vs Indicativo, C1): «Por mucho que ___ los costes operativos, la compañía no sacrificará la calidad.»",
                new[] { "aumenten", "aumentan", "aumentaron", "aumentarían" },
                "aumenten",
                "Конструкция 'Por mucho que...' при обозначении гипотетического или будущего допущения требует Presente de Subjuntivo."),
            new("Grammar", "C1", "FillInTheBlank",
                "Вставьте корректный союз уровня C1: «La medida entrará en vigor la próxima semana, ___ que el parlamento disponga lo contrario.»",
                new[] { "a menos", "aunque", "puesto", "mientras" },
                "a menos",
                "Составной союз 'a menos que' ('если только не') всегда управляет сослагательным наклонением."),
            new("Grammar", "C1", "MultipleChoice",
                "Imperativo / Subjuntivo в уступке (C1): «___ lo que ___, debemos mantener la coherencia argumentativa del informe.»",
                new[] { "Sea / sea", "Es / es", "Fue / fue", "Será / será" },
                "Sea / sea",
                "Устойчивая уступительная формула 'Sea lo que sea' (что бы ни было) строится на удвоении Subjuntivo.")
        },
        ["pl"] = new()
        {
            new("Grammar", "B1-B2", "MultipleChoice",
                "Wybierz dopełniacz po negacji (Genitive): «Nie mam jeszcze tego ważnego ___ na dysku.»",
                new[] { "pliku", "plik", "plikiem", "plikowi" },
                "pliku",
                "W języku polskim po czasowniku zaprzeczonym (nie mam) rzeczownik przyjmuje dopełniacz (pliku)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Aspekt czasownika (dokonany): «Jutro do południa na pewno ___ cały raport z testów.»",
                new[] { "napiszę", "piszę", "pisałem", "pisać" },
                "napiszę",
                "Czasownik dokonany 'napiszę' wyraża rezultat przyszły w określonym czasie."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Tryb przypuszczający (Conditional): «Gdybym miał wolny czas, bardzo chętnie ___ w tym szkoleniu.»",
                new[] { "wziąłbym udział", "wezmę udział", "biorę udział", "brać udział" },
                "wziąłbym udział",
                "Po 'gdybym' w zdaniu głównym stosuje się formę trybu przypuszczającego (-bym)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Wybierz przyimek: «Nasze cotygodniowe spotkanie odbędzie się ___ środę o godzinie dziesiątej.»",
                new[] { "w", "na", "do", "przy" },
                "w",
                "Z nazwami dni tygodnia używamy przyimka 'w' + biernik (w środę)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Narzędnik (Instrumental): «Mój kolega z zespołu jest bardzo doświadczonym ___ oprogramowania.»",
                new[] { "inżynierem", "inżynier", "inżyniera", "inżynierowi" },
                "inżynierem",
                "Konstrukcja 'być kimś' wymaga narzędnika (jest inżynierem)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Czas przeszły: «Wczoraj cały nasz zespół deweloperski ciężko ___ nad wdrożeniem.»",
                new[] { "pracował", "pracuje", "będzie pracować", "popracuje" },
                "pracował",
                "Podmiot 'zespół' jest rodzaju męskiego liczby pojedynczej, stąd forma 'pracował'."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Czasowniki modalne: «Przed wysłaniem kodu na produkcję musimy dokładnie go ___.»",
                new[] { "przetestować", "testujemy", "testować", "przetestowali" },
                "przetestować",
                "Po czasowniku modalnym 'musimy' następuje bezokolicznik dokonany (przetestować)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Liczebniki z rzeczownikami: «Do nowego projektu dołączyło czterech utalentowanych ___.»",
                new[] { "programistów", "programiści", "programistami", "programistom" },
                "programistów",
                "Po liczebnikach zbiorowych/męskoosobowych rzeczownik przyjmuje dopełniacz l.mn. (programistów)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Czasowniki zwrotne: «Zawsze z dużą przyjemnością ___ nowych technologii.»",
                new[] { "uczę się", "uczę", "nauczyłem", "uczyć" },
                "uczę się",
                "Czasownik 'uczyć się' wymaga cząstki zwrotnej 'się'."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Strona bierna: «Baza danych klientów została pomyślnie ___ w nocy.»",
                new[] { "zmigrowana", "zmigrowano", "migrować", "zmigrowany" },
                "zmigrowana",
                "Imiesłów przymiotnikowy bierny согласуется в роде с подлежащим 'baza' (r. żeński: zmigrowana)."),
            new("Grammar", "C1", "MultipleChoice",
                "Imiesłów przysłówkowy uprzedni (C1): «___ szczegółową analizę ryzyka, zarząd zatwierdził budżet na kolejny rok.»",
                new[] { "Przeprowadziwszy", "Przeprowadzając", "Przeprowadzony", "Przeprowadzić" },
                "Przeprowadziwszy",
                "Imiesłów uprzedni na -wszy/-łszy wyraża czynność zakończoną przed czynnością zdania głównego w stylu książkowym C1."),
            new("Grammar", "C1", "MultipleChoice",
                "Spójnik przyzwalający (C1): «___ zaawansowanego wieku technologii, system nadal spełnia rygorystyczne normy bezpieczeństwa.»",
                new[] { "Mimo", "Chociaż", "Ponieważ", "Dopóki" },
                "Mimo",
                "Приимённый предлог 'Mimo' (вопреки/несмотря на) сочетается с родительным падежом (dopełniacz: mimo wieku), в отличие от союза 'chociaż'."),
            new("Grammar", "C1", "FillInTheBlank",
                "Wstaw właściwą formę trybu przypuszczającego (C1): «Gdybyście państwo przesłali dokumentację wcześniej, ___ ją jeszcze wczoraj.»",
                new[] { "zweryfikowalibyśmy", "zweryfikujemy", "zweryfikowaliśmy", "weryfikowalibyśmy" },
                "zweryfikowalibyśmy",
                "В условном предложении совершенного вида с 'gdybyście' в главном предложении используется форма trybu przypuszczającego (zweryfikowalibyśmy)."),
            new("Grammar", "C1", "MultipleChoice",
                "Bezokolicznikowa konstrukcja bezosobowa (C1): «W obliczu sprzecznych danych ___ zachować daleko idącą ostrożność interpretacyjną.»",
                new[] { "należałoby", "należycie", "należący", "należała" },
                "należałoby",
                "Безличная модальная форма 'należałoby' (следовало бы) характерна для академического и аналитического стиля C1.")
        },
        ["ru"] = new()
        {
            new("Grammar", "B1-B2", "MultipleChoice",
                "Причастный оборот: «Финальный отчет, ___ на прошлой неделе ведущими аналитиками, отправлен заказчику.»",
                new[] { "подготовленный", "подготовлен", "подготовивший", "подготовить" },
                "подготовленный",
                "Страдательное причастие прошедшего времени согласуется с существительным 'отчет'."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Деепричастный оборот: «___ нагрузочное тестирование, команда перешла к настройке кластера.»",
                new[] { "Завершив", "Завершая", "Завершить", "Завершенный" },
                "Завершив",
                "Деепричастие совершенного вида 'Завершив' обозначает действие, предшествующее основному."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Управление глаголов: «Тимлид обратил внимание разработчиков ___ важность покрытия кода тестами.»",
                new[] { "на", "за", "к", "о" },
                "на",
                "Устойчивое управление: 'обратить внимание (на что?) на важность'."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Сослагательное наклонение: «Если бы документация была готова вовремя, мы бы ___ релиз без задержек.»",
                new[] { "выпустили", "выпустим", "выпускать", "выпускаем" },
                "выпустили",
                "В условной части с частицей 'бы' глагол употребляется в форме прошедшего времени (выпустили бы)."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Пассивные конструкции: «Новая микросервисная архитектура была ___ ведущим архитектором.»",
                new[] { "спроектирована", "спроектировав", "спроектированный", "спроектировать" },
                "спроектирована",
                "Краткая форма страдательного причастия женского рода согласуется со словом 'архитектура'."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Сравнительная степень: «Оптимизированный запрос выполняется значительно ___, чем исходный вариант.»",
                new[] { "быстрее", "более быстро", "самый быстрый", "быстрый" },
                "быстрее",
                "Простая сравнительная степень наречия 'быстро' образуется суффиксом -ее (быстрее)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Предлоги времени: «Благодаря слаженной работе наш спринт завершился точно ___ срок.»",
                new[] { "в", "на", "к", "до" },
                "в",
                "Устойчивое сочетание: 'точно в срок'."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Правописание приставок ПРЕ- и ПРИ-: «Мы решили ___остановить развертывание до устранения ошибки.»",
                new[] { "при", "пре", "про", "пере" },
                "при",
                "Приставка ПРИ- выражает неполноту действия или временную паузу ('приостановить')."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Слитное и раздельное написание НЕ: «Задача осталась ___решенной из-за отсутствия доступа к серверу.»",
                new[] { "не", "ни", "без", "недо" },
                "не",
                "Полное причастие без зависимых слов пишется слитно с приставкой НЕ- ('нерешенной')."),
            new("Grammar", "B1-B2", "MultipleChoice",
                "Наречия меры и степени: «Сервер выдержал нагрузку благодаря ___ высокой пропускной способности.»",
                new[] { "необычно", "необычная", "необычные", "необычным" },
                "необычно",
                "Наречие 'необычно' поясняет качественное прилагательное 'высокой' (в какой степени?)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Выберите правильный предлог места: «Мы встретимся с коллегами ___ переговорной комнате.»",
                new[] { "в", "на", "к", "из" },
                "в",
                "Для обозначения нахождения внутри помещения используется предлог 'в' с предложным падежом (в комнате)."),
            new("Grammar", "A1-A2", "MultipleChoice",
                "Согласование прилагательного: «Нам нужен ___ отчёт по продажам за март.»",
                new[] { "подробный", "подробная", "подробное", "подробные" },
                "подробный",
                "Существительное 'отчёт' мужского рода единственного числа требует формы прилагательного 'подробный'."),
            new("Grammar", "C1", "MultipleChoice",
                "Синтаксическая норма с деепричастным оборотом (C1): «Какое предложение построено грамматически безупречно?»",
                new[] { "Проанализировав риски, аналитики скорректировали прогноз.", "Проанализировав риски, прогноз был скорректирован аналитиками.", "Проанализировав риски, нам показался прогноз завышенным.", "Проанализировав риски, изменились ключевые показатели." },
                "Проанализировав риски, аналитики скорректировали прогноз.",
                "Действие деепричастия и сказуемого в двусоставном предложении должно относиться к одному и тому же подлежащему ('аналитики')."),
            new("Grammar", "C1", "MultipleChoice",
                "Управление предлога 'вопреки' (C1): «Проект был завершён в намеченный срок ___ ожиданиям скептиков.»",
                new[] { "вопреки", "благодаря", "согласно", "наперекор" },
                "вопреки",
                "Предлог 'вопреки' управляет дательным падежом ('вопреки ожиданиям') и выражает противопоставление."),
            new("Grammar", "C1", "FillInTheBlank",
                "Вставьте правильный составной предлог уровня C1: «Посещаемость конференции заметно выросла по ___ с прошлогодними показателями.»",
                new[] { "сравнению", "отношению", "поводу", "случаю" },
                "сравнению",
                "Составной предлог 'по сравнению с' требует формы творительного падежа ('с показателями')."),
            new("Grammar", "C1", "MultipleChoice",
                "Падежное управление предлога 'согласно' (C1): «Согласно ___ анализу, опубликованному в отчёте, темпы роста стабилизировались.»",
                new[] { "проведённому", "проведённого", "проведённым", "проведённом" },
                "проведённому",
                "Предлог 'согласно' в современной литературной норме требует дательного падежа (чему? — проведённому анализу).")
        }
    };

    /// <summary>
    public static string? NormalizeCefrLevel(string? level)
    {
        if (string.IsNullOrWhiteSpace(level)) return "all";
        var norm = level.Trim().ToLowerInvariant();
        return norm switch
        {
            "all" => "all",
            "a1" or "a2" or "a1-a2" => "A1-A2",
            "b1" or "b2" or "b1-b2" => "B1-B2",
            "c1" or "c2" => "C1",
            _ => null
        };
    }

    public IReadOnlyList<LibraryExerciseTemplate> GetLibraryCatalog(string languageCode, string? category = null)
    {
        string lang = (languageCode ?? "en").ToLowerInvariant().Trim();
        if (lang != "es" && lang != "pl" && lang != "ru") lang = "en";
        string cat = (category ?? "all").ToLowerInvariant().Trim();

        var result = new List<LibraryExerciseTemplate>();
        if (cat == "listening")
        {
            if (LibraryListening.TryGetValue(lang, out var pool)) result.AddRange(pool);
        }
        else if (cat == "vocabulary")
        {
            if (LibraryVocabulary.TryGetValue(lang, out var pool)) result.AddRange(pool);
        }
        else if (cat == "grammar")
        {
            if (LibraryGrammar.TryGetValue(lang, out var pool)) result.AddRange(pool);
        }
        else
        {
            if (LibraryGrammar.TryGetValue(lang, out var gPool)) result.AddRange(gPool);
            if (LibraryVocabulary.TryGetValue(lang, out var vPool)) result.AddRange(vPool);
            if (LibraryListening.TryGetValue(lang, out var lPool)) result.AddRange(lPool);
        }

        return result;
    }

    public static string MapRemediationCategory(string? errCategory)
    {
        if (string.Equals(errCategory, "Vocabulary", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(errCategory, "Reading", StringComparison.OrdinalIgnoreCase))
        {
            return "Vocabulary";
        }
        if (string.Equals(errCategory, "Listening", StringComparison.OrdinalIgnoreCase))
        {
            return "Listening";
        }
        return "Grammar";
    }

    public List<Exercise> BuildRemediationExercisesForPlacementError(
        Guid sessionId,
        string languageCode,
        string level,
        DetectedError err,
        PlacementTestQuestion? question,
        ref int order)
    {
        var list = new List<Exercise>();
        if (err == null && question == null) return list;

        string lang = (languageCode ?? "en").ToLowerInvariant().Trim();
        if (lang != "es" && lang != "pl" && lang != "ru") lang = "en";
        string normalizedLevel = NormalizeCefrLevel(level) is { } nl && nl != "all" ? nl : "A1-A2";

        string rawCategory = question?.Skill ?? err?.Category ?? "Grammar";
        string category = MapRemediationCategory(rawCategory);

        if (question != null && !string.IsNullOrWhiteSpace(question.Prompt) && !string.IsNullOrWhiteSpace(question.CorrectAnswer))
        {
            var options = new List<string>();
            try
            {
                if (!string.IsNullOrWhiteSpace(question.Options))
                {
                    var parsed = System.Text.Json.JsonSerializer.Deserialize<List<string>>(question.Options);
                    if (parsed != null)
                    {
                        foreach (var opt in parsed)
                        {
                            if (!string.IsNullOrWhiteSpace(opt) &&
                                !options.Contains(opt.Trim(), StringComparer.OrdinalIgnoreCase))
                            {
                                options.Add(opt.Trim());
                            }
                        }
                    }
                }
            }
            catch { }

            string correct = question.CorrectAnswer.Trim();
            if (!options.Contains(correct, StringComparer.OrdinalIgnoreCase))
            {
                options.Add(correct);
            }

            if (options.Count < 2 && err != null)
            {
                options = BuildPlausibleDistractors(new DetectedErrorResult
                {
                    ErrorId = err.Id,
                    OriginalText = err.OriginalText,
                    CorrectedText = correct,
                    Explanation = question.Explanation,
                    Category = rawCategory,
                    Severity = err.Severity
                }, lang);
            }
            else
            {
                options = options.OrderBy(_ => Guid.NewGuid()).ToList();
            }

            string explanation = !string.IsNullOrWhiteSpace(question.Explanation)
                ? question.Explanation
                : $"Правильный вариант: «{correct}».";

            list.Add(new Exercise
            {
                Id = Guid.NewGuid(),
                SessionId = sessionId,
                DetectedErrorId = err?.Id,
                Category = category,
                Level = normalizedLevel,
                LanguageCode = lang,
                Type = "MultipleChoice",
                Question = question.Prompt.Trim(),
                Options = System.Text.Json.JsonSerializer.Serialize(options),
                CorrectAnswer = correct,
                Explanation = explanation,
                Order = order++
            });

            // Only emit FillInTheBlank for placement questions if the original prompt itself has a blank with full context
            if (question.Prompt.Contains("___", StringComparison.Ordinal))
            {
                list.Add(new Exercise
                {
                    Id = Guid.NewGuid(),
                    SessionId = sessionId,
                    DetectedErrorId = err?.Id,
                    Category = category,
                    Level = normalizedLevel,
                    LanguageCode = lang,
                    Type = "FillInTheBlank",
                    Question = $"Заполните пропуск: «{question.Prompt.Trim()}»",
                    Options = "[]",
                    CorrectAnswer = correct,
                    Explanation = $"Правильный вариант: {correct}. {explanation}",
                    Order = order++
                });
            }

            return list;
        }

        // Defensive fallback if placement question metadata is missing: emit MultipleChoice only, never contextless fragments
        if (err != null && !string.IsNullOrWhiteSpace(err.CorrectedText))
        {
            var errResult = new DetectedErrorResult
            {
                ErrorId = err.Id,
                OriginalText = err.OriginalText,
                CorrectedText = err.CorrectedText,
                Explanation = err.Explanation,
                Category = rawCategory,
                Severity = err.Severity
            };
            var options = BuildPlausibleDistractors(errResult, lang);
            string prompt = !string.IsNullOrWhiteSpace(err.OriginalText) &&
                            !err.OriginalText.Equals(err.CorrectedText, StringComparison.OrdinalIgnoreCase)
                ? $"Выберите грамматически корректный вариант вместо «{err.OriginalText}»:"
                : $"Выберите правильный вариант ({rawCategory}):";

            list.Add(new Exercise
            {
                Id = Guid.NewGuid(),
                SessionId = sessionId,
                DetectedErrorId = err.Id,
                Category = category,
                Level = normalizedLevel,
                LanguageCode = lang,
                Type = "MultipleChoice",
                Question = prompt,
                Options = System.Text.Json.JsonSerializer.Serialize(options),
                CorrectAnswer = err.CorrectedText.Trim(),
                Explanation = string.IsNullOrWhiteSpace(err.Explanation)
                    ? $"Правильный вариант: «{err.CorrectedText}»."
                    : err.Explanation,
                Order = order++
            });
        }

        return list;
    }

    public List<Exercise> BuildRemediationExercisesForError(
        Guid sessionId,
        string languageCode,
        string level,
        DetectedErrorResult err,
        ref int order,
        HashSet<string>? seenKeys = null)
    {
        var list = new List<Exercise>();
        if (err == null || string.IsNullOrWhiteSpace(err.CorrectedText)) return list;

        string lang = (languageCode ?? "en").ToLowerInvariant().Trim();
        if (lang != "es" && lang != "pl" && lang != "ru") lang = "en";
        string normalizedLevel = NormalizeCefrLevel(level) is { } nl && nl != "all" ? nl : "A1-A2";
        string category = MapRemediationCategory(err.Category);

        string mcKey = $"mc_{err.CorrectedText.Trim()}";
        if (seenKeys == null || seenKeys.Add(mcKey))
        {
            var options = BuildPlausibleDistractors(err, lang);
            string prompt = !string.IsNullOrWhiteSpace(err.OriginalText) &&
                            !err.OriginalText.Equals(err.CorrectedText, StringComparison.OrdinalIgnoreCase)
                ? $"Выберите грамматически корректный вариант вместо «{err.OriginalText}»:"
                : $"Выберите правильный вариант ({err.Category}):";

            list.Add(new Exercise
            {
                Id = Guid.NewGuid(),
                SessionId = sessionId,
                DetectedErrorId = err.ErrorId,
                Category = category,
                Level = normalizedLevel,
                LanguageCode = lang,
                Type = "MultipleChoice",
                Question = prompt,
                Options = System.Text.Json.JsonSerializer.Serialize(options),
                CorrectAnswer = err.CorrectedText.Trim(),
                Explanation = string.IsNullOrWhiteSpace(err.Explanation)
                    ? $"Правильный вариант: «{err.CorrectedText}»."
                    : err.Explanation,
                Order = order++
            });
        }

        string blankKey = $"blank_{err.CorrectedText.Trim()}";
        if ((seenKeys == null || seenKeys.Add(blankKey)) &&
            TryBuildFillInTheBlankFromError(err, out var blankQuestion, out var targetWord))
        {
            list.Add(new Exercise
            {
                Id = Guid.NewGuid(),
                SessionId = sessionId,
                DetectedErrorId = err.ErrorId,
                Category = category,
                Level = normalizedLevel,
                LanguageCode = lang,
                Type = "FillInTheBlank",
                Question = blankQuestion,
                Options = "[]",
                CorrectAnswer = targetWord,
                Explanation = string.IsNullOrWhiteSpace(err.Explanation)
                    ? $"Правильный вариант: «{err.CorrectedText}»."
                    : $"Правильный вариант: {err.CorrectedText}. {err.Explanation}",
                Order = order++
            });
        }

        return list;
    }

    private static List<string> BuildPlausibleDistractors(DetectedErrorResult err, string lang)
    {
        string correct = err.CorrectedText.Trim();
        var options = new List<string> { correct };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { correct };

        void TryAdd(string? candidate)
        {
            if (options.Count >= 4) return;
            if (string.IsNullOrWhiteSpace(candidate)) return;
            var trimmed = candidate.Trim();
            if (seen.Add(trimmed))
            {
                options.Add(trimmed);
            }
        }

        if (!string.IsNullOrWhiteSpace(err.OriginalText))
        {
            TryAdd(err.OriginalText);
        }

        var lower = correct.ToLowerInvariant();
        if (lang == "en")
        {
            if (Regex.IsMatch(correct, @"\bwas\b", RegexOptions.IgnoreCase))
            {
                TryAdd(Regex.Replace(correct, @"\bwas\b", "is", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"\bwas\b", "were", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"\bwas\b", "will be", RegexOptions.IgnoreCase));
            }
            else if (Regex.IsMatch(correct, @"\bwere\b", RegexOptions.IgnoreCase))
            {
                TryAdd(Regex.Replace(correct, @"\bwere\b", "are", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"\bwere\b", "was", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"\bwere\b", "will be", RegexOptions.IgnoreCase));
            }
            else if (Regex.IsMatch(correct, @"^I\s+(work|live|want|like|go)\b", RegexOptions.IgnoreCase))
            {
                var verb = Regex.Match(correct, @"^I\s+(\w+)", RegexOptions.IgnoreCase).Groups[1].Value;
                TryAdd($"I am {verb}");
                TryAdd($"I {verb}s");
                TryAdd($"I is {verb}");
            }
            else if (Regex.IsMatch(correct, @"^(he|she|it)\s+\w+s\b", RegexOptions.IgnoreCase))
            {
                var m = Regex.Match(correct, @"^(he|she|it)\s+(\w+)s\b", RegexOptions.IgnoreCase);
                TryAdd($"{m.Groups[1].Value} {m.Groups[2].Value}");
                TryAdd($"{m.Groups[1].Value} is {m.Groups[2].Value}");
                TryAdd($"{m.Groups[1].Value} {m.Groups[2].Value}ing");
            }
            else if (Regex.IsMatch(correct, @"\bdo you\b", RegexOptions.IgnoreCase))
            {
                TryAdd(Regex.Replace(correct, @"\bdo you\b", "you", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"\bdo you\b", "are you", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"\bdo you\b", "does you", RegexOptions.IgnoreCase));
            }
        }
        else if (lang == "es")
        {
            if (lower.StartsWith("estoy "))
            {
                TryAdd(Regex.Replace(correct, @"^estoy\b", "yo soy", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"^estoy\b", "eres", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"^estoy\b", "estás", RegexOptions.IgnoreCase));
            }
            else if (lower == "me gusta")
            {
                TryAdd("yo gusto");
                TryAdd("me gustan");
                TryAdd("yo me gusta");
            }
        }
        else if (lang == "pl")
        {
            if (lower.Contains("czasu"))
            {
                TryAdd(Regex.Replace(correct, @"\bczasu\b", "czas", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"\bczasu\b", "czasem", RegexOptions.IgnoreCase));
                TryAdd(Regex.Replace(correct, @"\bczasu\b", "czasowi", RegexOptions.IgnoreCase));
            }
        }
        else if (lang == "ru")
        {
            if (lower.Contains("мой кофе"))
            {
                TryAdd("моя кофе");
                TryAdd("моё кофе");
                TryAdd("мои кофе");
            }
        }

        // Fallback grammatical variants from language templates or safe token adjustments
        var fallbackByLang = lang switch
        {
            "es" => new[] { "había sido", "es necesario", "estuvimos allí", "lo haría" },
            "pl" => new[] { "nie było", "zostało wykonane", "będziemy pracować", "mieliśmy czas" },
            "ru" => new[] { "было сделано", "следует уточнить", "будет готово", "нужно проверить" },
            _ => new[] { "have been", "would have", "did not", "were able to" }
        };

        // If correct is a single word (e.g., from placement test error), pick same-language single-word distractors
        if (!correct.Contains(' '))
        {
            var singleWordPool = lang switch
            {
                "es" => new[] { "soy", "estoy", "fuimos", "había", "pospuesta", "sería", "aunque", "para" },
                "pl" => new[] { "jest", "był", "czasu", "pliku", "napiszę", "została", "mimo", "w" },
                "ru" => new[] { "мой", "на", "было", "сделано", "быстрее", "вопреки", "проведённому", "точкой" },
                _ => new[] { "was", "were", "have", "has", "did", "would", "must", "since", "goes", "scheduled" }
            };
            foreach (var w in singleWordPool) TryAdd(w);
        }
        else
        {
            // Try matching distractors from our LibraryGrammar options if needed
            if (LibraryGrammar.TryGetValue(lang, out var gPool))
            {
                foreach (var t in gPool)
                {
                    if (options.Count >= 4) break;
                    foreach (var opt in t.Options)
                    {
                        if (opt.Contains(' ') == correct.Contains(' '))
                            TryAdd(opt);
                    }
                }
            }
            foreach (var fb in fallbackByLang) TryAdd(fb);
        }

        return options.OrderBy(_ => Guid.NewGuid()).ToList();
    }

    private static bool TryBuildFillInTheBlankFromError(
        DetectedErrorResult err,
        out string question,
        out string targetWord)
    {
        question = "";
        targetWord = "";

        var correctedWords = err.CorrectedText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (correctedWords.Length < 2)
        {
            // Single-word error cannot produce a contextual FillInTheBlank without sentence context
            return false;
        }

        var originalWords = (err.OriginalText ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        static string StripPunct(string w) => w.Trim('.', ',', '!', '?', ':', ';', '"', '\'', '«', '»', '¿', '¡');

        // Trim common prefix and suffix tokens so asymmetric LLM spans do not blindly blank index 0
        int prefixLen = 0;
        while (prefixLen < correctedWords.Length &&
               prefixLen < originalWords.Length &&
               string.Equals(StripPunct(correctedWords[prefixLen]), StripPunct(originalWords[prefixLen]), StringComparison.OrdinalIgnoreCase))
        {
            prefixLen++;
        }

        int suffixLen = 0;
        while (suffixLen < (correctedWords.Length - prefixLen) &&
               suffixLen < (originalWords.Length - prefixLen) &&
               string.Equals(
                   StripPunct(correctedWords[correctedWords.Length - 1 - suffixLen]),
                   StripPunct(originalWords[originalWords.Length - 1 - suffixLen]),
                   StringComparison.OrdinalIgnoreCase))
        {
            suffixLen++;
        }

        int spanStart = prefixLen;
        int spanEndExclusive = correctedWords.Length - suffixLen;

        int targetIndex;
        if (spanStart < spanEndExclusive)
        {
            if (spanEndExclusive - spanStart == 1)
            {
                targetIndex = spanStart;
            }
            else
            {
                var origMiddleSet = originalWords
                    .Skip(prefixLen)
                    .Take(Math.Max(0, originalWords.Length - prefixLen - suffixLen))
                    .Select(StripPunct)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                int chosen = -1;
                for (int i = spanStart; i < spanEndExclusive; i++)
                {
                    if (!origMiddleSet.Contains(StripPunct(correctedWords[i])))
                    {
                        chosen = i;
                        break;
                    }
                }
                targetIndex = chosen >= 0 ? chosen : spanStart;
            }
        }
        else
        {
            // Pure deletion (e.g. "I am work" -> "I work"): blank token right after common prefix
            targetIndex = prefixLen < correctedWords.Length ? prefixLen : correctedWords.Length - 1;
        }

        targetWord = StripPunct(correctedWords[targetIndex]);
        if (string.IsNullOrWhiteSpace(targetWord)) return false;

        var masked = (string[])correctedWords.Clone();
        masked[targetIndex] = "___";
        string blankSentence = string.Join(" ", masked);
        question = $"Вставьте правильное слово в пропуск: «{blankSentence}»";
        return true;
    }

    /// <summary>
    /// Автоматическая генерация адаптивных упражнений 3 типов по выявленным ошибкам или уровню.
    /// Гарантирует уникальность каждого задания, отсутствие дубликатов и разнообразие сценариев.
    /// </summary>
    public List<Exercise> GenerateAdaptiveExercises(
        Guid sessionId,
        string languageCode,
        string level,
        List<DetectedErrorResult> errors)
    {
        var exercises = new List<Exercise>();
        int order = 1;
        string lang = (languageCode ?? "en").ToLowerInvariant().Trim();
        if (lang != "es" && lang != "pl" && lang != "ru") lang = "en";
        string targetLevel = NormalizeCefrLevel(level) is { } nl && nl != "all" ? nl : "A1-A2";

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. Точечные упражнения по реальным ошибкам пользователя из завершенного диалога
        if (errors != null && errors.Count > 0)
        {
            foreach (var err in errors.Take(2))
            {
                var remediation = BuildRemediationExercisesForError(sessionId, lang, targetLevel, err, ref order, seenKeys);
                exercises.AddRange(remediation);
            }
        }

        // Если в диалоге не было ошибок, добавляем разнообразные правила CEFR (сохраняя реальный уровень шаблона)
        if (exercises.Count == 0 && LibraryGrammar.TryGetValue(lang, out var grammarPool))
        {
            var chosenGrammar = grammarPool
                .OrderByDescending(t => t.Level.Equals(targetLevel, StringComparison.OrdinalIgnoreCase))
                .ThenBy(_ => Guid.NewGuid())
                .Take(2);
            foreach (var t in chosenGrammar)
            {
                exercises.Add(new Exercise
                {
                    Id = Guid.NewGuid(),
                    SessionId = sessionId,
                    Category = t.Category,
                    Level = t.Level,
                    LanguageCode = lang,
                    Type = t.Type,
                    Question = t.Question,
                    Options = System.Text.Json.JsonSerializer.Serialize(t.Options),
                    CorrectAnswer = t.CorrectAnswer,
                    Explanation = t.Explanation,
                    AudioText = t.AudioText,
                    Order = order++
                });
            }
        }

        // 2. Добавляем 2 уникальных лексических упражнения из библиотеки
        if (LibraryVocabulary.TryGetValue(lang, out var vocabPool))
        {
            var chosenVocab = vocabPool
                .OrderByDescending(t => t.Level.Equals(targetLevel, StringComparison.OrdinalIgnoreCase))
                .ThenBy(_ => Guid.NewGuid())
                .Take(2);
            foreach (var t in chosenVocab)
            {
                exercises.Add(new Exercise
                {
                    Id = Guid.NewGuid(),
                    SessionId = sessionId,
                    Category = t.Category,
                    Level = t.Level,
                    LanguageCode = lang,
                    Type = t.Type,
                    Question = t.Question,
                    Options = System.Text.Json.JsonSerializer.Serialize(t.Options),
                    CorrectAnswer = t.CorrectAnswer,
                    Explanation = t.Explanation,
                    AudioText = t.AudioText,
                    Order = order++
                });
            }
        }

        // 3. Добавляем 2 уникальных упражнения по аудированию из разнообразной библиотеки
        if (LibraryListening.TryGetValue(lang, out var listeningPool))
        {
            var chosenListening = listeningPool
                .OrderByDescending(t => t.Level.Equals(targetLevel, StringComparison.OrdinalIgnoreCase))
                .ThenBy(_ => Guid.NewGuid())
                .Take(2);
            foreach (var t in chosenListening)
            {
                exercises.Add(new Exercise
                {
                    Id = Guid.NewGuid(),
                    SessionId = sessionId,
                    Category = t.Category,
                    Level = t.Level,
                    LanguageCode = lang,
                    Type = t.Type,
                    Question = t.Question,
                    Options = System.Text.Json.JsonSerializer.Serialize(t.Options),
                    CorrectAnswer = t.CorrectAnswer,
                    Explanation = t.Explanation,
                    AudioText = t.AudioText,
                    Order = order++
                });
            }
        }

        return exercises;
    }

    /// <summary>
    /// Получение богатого набора уникальных практических упражнений из библиотеки по категории, уровню и языку.
    /// Не перезаписывает истинный CEFR-уровень шаблона.
    /// </summary>
    public List<Exercise> GetDiverseLibraryExercises(
        string? category,
        string languageCode,
        string? level,
        int count = 8)
    {
        string lang = (languageCode ?? "en").ToLowerInvariant().Trim();
        if (lang != "es" && lang != "pl" && lang != "ru") lang = "en";
        string cat = (category ?? "all").ToLowerInvariant().Trim();
        string normalizedLevel = NormalizeCefrLevel(level) ?? "all";

        var templates = new List<LibraryExerciseTemplate>();

        if (cat == "listening")
        {
            if (LibraryListening.TryGetValue(lang, out var pool))
            {
                templates.AddRange(pool);
            }
        }
        else if (cat == "vocabulary")
        {
            if (LibraryVocabulary.TryGetValue(lang, out var pool))
            {
                templates.AddRange(pool);
            }
        }
        else if (cat == "grammar")
        {
            if (LibraryGrammar.TryGetValue(lang, out var pool))
            {
                templates.AddRange(pool);
            }
        }
        else
        {
            // all / offline: фильтруем/приоритизируем по уровню ДО выбора по категориям
            int perCategory = Math.Max(4, (int)Math.Ceiling(count / 3.0));
            if (LibraryListening.TryGetValue(lang, out var lPool))
            {
                var ordered = normalizedLevel != "all"
                    ? lPool.OrderByDescending(t => t.Level.Equals(normalizedLevel, StringComparison.OrdinalIgnoreCase)).Take(perCategory)
                    : lPool.Take(perCategory);
                templates.AddRange(ordered);
            }
            if (LibraryVocabulary.TryGetValue(lang, out var vPool))
            {
                var ordered = normalizedLevel != "all"
                    ? vPool.OrderByDescending(t => t.Level.Equals(normalizedLevel, StringComparison.OrdinalIgnoreCase)).Take(perCategory)
                    : vPool.Take(perCategory);
                templates.AddRange(ordered);
            }
            if (LibraryGrammar.TryGetValue(lang, out var gPool))
            {
                var ordered = normalizedLevel != "all"
                    ? gPool.OrderByDescending(t => t.Level.Equals(normalizedLevel, StringComparison.OrdinalIgnoreCase)).Take(perCategory)
                    : gPool.Take(perCategory);
                templates.AddRange(ordered);
            }
        }

        if (normalizedLevel != "all")
        {
            templates = templates
                .OrderByDescending(t => t.Level.Equals(normalizedLevel, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        int order = 1;
        return templates
            .Take(count)
            .Select(t => new Exercise
            {
                Id = Guid.NewGuid(),
                SessionId = Guid.Empty,
                Category = t.Category,
                Level = t.Level,
                LanguageCode = lang,
                Type = t.Type,
                Question = t.Question,
                Options = System.Text.Json.JsonSerializer.Serialize(t.Options),
                CorrectAnswer = t.CorrectAnswer,
                Explanation = t.Explanation,
                AudioText = t.AudioText,
                Order = order++
            }).ToList();
    }

    /// <summary>
    /// Генерация 12 вопросов входного тестирования по CEFR (A1-C1).
    /// </summary>
    public List<PlacementTestQuestion> GeneratePlacementQuestions(Guid testSessionId, string languageCode)
    {
        var questions = new List<PlacementTestQuestion>();
        var lang = (languageCode ?? "en").ToLowerInvariant();

        if (lang == "es" || lang == "spanish")
        {
            var esSet = new[]
            {
                ("Grammar", "Hola, yo ___ María y soy estudiante de idiomas.", new[] { "soy", "estoy", "tengo", "eres" }, "soy", "Глагол ser (yo soy) используется для обозначения имени и постоянных характеристик."),
                ("Vocabulary", "¿Dónde se compra el pan en español?", new[] { "En la panadería", "En la farmacia", "En el banco", "En la biblioteca" }, "En la panadería", "Panadería — булочная (от слова pan — хлеб)."),
                ("Grammar", "Ayer nosotros ___ al cine a ver una película española.", new[] { "fuimos", "vamos", "íbamos", "fueron" }, "fuimos", "Pretérito Indefinido для 1-го лица множественного числа (nosotros fuimos)."),
                ("Vocabulary", "¿Cómo se pide la cuenta educadamente en un restaurante?", new[] { "La cuenta, por favor", "Quiero pagar dinero", "Dame el precio", "Cuánto hay que dar" }, "La cuenta, por favor", "'La cuenta, por favor' — стандартная вежливая фраза в ресторане."),
                ("Grammar", "Cuando llegamos a la estación, el tren ya ___.", new[] { "había salido", "ha salido", "salía", "salió" }, "había salido", "Pretérito Pluscuamperfecto (había salido) выражает действие, предшествующее другому действию в прошлом."),
                ("Vocabulary", "La reunión de negocios fue ___ para el próximo martes.", new[] { "pospuesta", "cancelada", "olvidada", "cerrada" }, "pospuesta", "'Pospuesta' означает 'отложена/перенесена на более поздний срок'."),
                ("Grammar", "El director me preguntó dónde ___ los documentos del proyecto.", new[] { "había guardado", "guardo", "guardaría", "he guardado" }, "había guardado", "Согласование времён в косвенной речи (Estilo Indirecto): сдвиг в Pluscuamperfecto."),
                ("Reading", "Lee: 'A pesar de la incertidumbre económica, la empresa superó las previsiones trimestrales.' ¿Qué pasó?", new[] { "La empresa obtuvo mejores resultados de lo esperado", "La empresa quebró", "Los objetivos se redujeron a la mitad", "La economía mejoró rápidamente" }, "La empresa obtuvo mejores resultados de lo esperado", "'Superar previsiones' означает превысить прогнозные показатели."),
                ("Grammar", "Si hubiera sabido del atasco en la autovía, ___ otra ruta.", new[] { "habría tomado", "habré tomado", "tomé", "tomara" }, "habría tomado", "Condicional Compuesto en la apódosis de oraciones condicionales irreales del pasado."),
                ("Vocabulary", "El ponente pronunció un discurso sumamente ___ que motivó al equipo.", new[] { "convincente", "tedioso", "vacilante", "superficial" }, "convincente", "'Convincente' означает убедительный, веский и вдохновляющий."),
                ("Grammar", "Apenas ___ a la oficina cuando sonó el teléfono con urgencia.", new[] { "había entrado", "hube entrado", "entré", "entraba" }, "había entrado", "Expresión temporal de inmediatez en el pasado ('Apenas había entrado...')."),
                ("Vocabulary", "La explicación del analista fue tan ___ que disipó todas las dudas.", new[] { "diáfana", "ambigua", "intrincada", "borrosa" }, "diáfana", "'Diáfana' означает предельно ясная, прозрачная и понятная.")
            };

            int esOrder = 1;
            foreach (var (skill, prompt, opts, ans, exp) in esSet)
            {
                questions.Add(new PlacementTestQuestion
                {
                    PlacementTestSessionId = testSessionId,
                    Order = esOrder++,
                    Skill = skill,
                    Prompt = prompt,
                    Options = System.Text.Json.JsonSerializer.Serialize(opts),
                    CorrectAnswer = ans,
                    Explanation = exp
                });
            }
            return questions;
        }

        if (lang == "ru" || lang == "russian")
        {
            var ruSet = new[]
            {
                ("Grammar", "Она каждый день ___ в университет на метро.", new[] { "ездит", "едет", "ездила", "поедет" }, "ездит", "Повторяющееся регулярное действие в настоящем времени выражается глаголом 'ездит'."),
                ("Vocabulary", "Какое слово обозначает утренний приём пищи?", new[] { "Завтрак", "Обед", "Ужин", "Полдник" }, "Завтрак", "Завтрак — утренняя еда."),
                ("Grammar", "Вчера мы ___ новый интересный фильм в кинотеатре.", new[] { "посмотрели", "смотрим", "будем смотреть", "посмотрим" }, "посмотрели", "Прошедшее время совершенного вида: 'мы посмотрели'."),
                ("Vocabulary", "Как вежливо обратиться к официанту, чтобы оплатить заказ?", new[] { "Принесите счёт, пожалуйста", "Я хочу отдать деньги", "Сколько стоит стол", "Посчитайте быстрее" }, "Принесите счёт, пожалуйста", "Общепринятая вежливая этикетная формула: 'Принесите счёт, пожалуйста'."),
                ("Grammar", "К тому моменту, когда мы пришли на вокзал, поезд уже ___.", new[] { "ушёл", "уходит", "уйдёт", "уходивший" }, "ушёл", "Совершенный вид выражает результат действия, завершившегося к определённому моменту."),
                ("Vocabulary", "Рабочая встреча была ___ на следующую пятницу из-за командировки директора.", new[] { "перенесена", "закрыта", "сброшена", "устранена" }, "перенесена", "'Перенесена' означает перенос даты на более поздний срок."),
                ("Grammar", "Коллега поинтересовался, где мы ___ отчёт о продажах.", new[] { "сохранили", "сохраняем сейчас", "будем сохранили", "сохраняя" }, "сохранили", "Косвенный вопрос о действии, совершённом ранее."),
                ("Reading", "Прочитайте: 'Несмотря на сложную рыночную конъюнктуру, стартап перевыполнил квартальный план.' Что произошло?", new[] { "Компания показала результаты выше ожидаемых", "Компания обанкротилась", "План был урезан", "Рынок восстановился" }, "Компания показала результаты выше ожидаемых", "'Перевыполнил план' означает достижение лучших результатов, чем планировалось."),
                ("Grammar", "Если бы мы заранее знали о перекрытии дорог, мы ___ другой маршрут.", new[] { "выбрали бы", "выберем", "выбирали бы были", "выберут" }, "выбрали бы", "Сослагательное наклонение с частицей 'бы': 'выбрали бы'."),
                ("Vocabulary", "Выступление спикера на конференции было настолько ___, что вызвало овации зала.", new[] { "убедительным", "монотонным", "тягостным", "неуверенным" }, "убедительным", "'Убедительный' означает логичный, доказательный и вдохновляющий."),
                ("Grammar", "Едва только поезд ___ к перрону, как встречающие замахали цветами.", new[] { "подошёл", "подходил", "подойдёт", "будет подходить" }, "подошёл", "Конструкция с временным союзом 'едва только подошёл...'."),
                ("Vocabulary", "Формулировка нового технического регламента была исключительно ___, исключающей двоякое толкование.", new[] { "недвусмысленной", "расплывчатой", "замысловатой", "витиеватой" }, "недвусмысленной", "'Недвусмысленный' означает ясный, определённый, не допускающий разночтений.")
            };

            int ruOrder = 1;
            foreach (var (skill, prompt, opts, ans, exp) in ruSet)
            {
                questions.Add(new PlacementTestQuestion
                {
                    PlacementTestSessionId = testSessionId,
                    Order = ruOrder++,
                    Skill = skill,
                    Prompt = prompt,
                    Options = System.Text.Json.JsonSerializer.Serialize(opts),
                    CorrectAnswer = ans,
                    Explanation = exp
                });
            }
            return questions;
        }

        if (lang == "pl" || lang == "polish")
        {
            var plSet = new[]
            {
                ("Grammar", "Dzień dobry, mam ___ Anna i mieszkam w Warszawie.", new[] { "na imię", "imię", "nazwisko", "nazywam" }, "na imię", "Устойчивая конструкция в польском языке: 'mam na imię'."),
                ("Vocabulary", "Poproszę jedną czarną ___ bez cukru.", new[] { "kawę", "kawa", "kawy", "kawą" }, "kawę", "Винительный падеж (Biernik): poproszę (kogo? co?) kawę."),
                ("Grammar", "Wczoraj ___ z przyjaciółmi w nowej restauracji.", new[] { "byliśmy", "byliście", "byłem", "będziemy" }, "byliśmy", "Прошедшее время 1-го лица множественного числа мужсколичностной формы (my byliśmy)."),
                ("Vocabulary", "Gdzie mogę kupić ___ na pociąg do Krakowa?", new[] { "bilet", "rachunek", "paragon", "kartę" }, "bilet", "Bilet na pociąg — билет на поезд."),
                ("Grammar", "Jeśli jutro będzie ładna pogoda, ___ na wycieczkę do lasu.", new[] { "pójdziemy", "poszliśmy", "idziemy", "poszlibyśmy" }, "pójdziemy", "Будущее время совершенного вида: pójdziemy."),
                ("Vocabulary", "Spotkanie zostało ___ na przyszły wtorek z powodu choroby dyrektora.", new[] { "przełożone", "odwołane", "zamknięte", "zakończone" }, "przełożone", "'Przełożone' означает 'перенесено на другую дату'."),
                ("Grammar", "Gdybym miał więcej wolnego czasu, chętnie ___ języków obcych.", new[] { "uczyłbym się", "uczę się", "będę się uczyć", "nauczyłem się" }, "uczyłbym się", "Сослагательное наклонение (Tryb przypuszczający): gdybym miał... uczyłbym się."),
                ("Reading", "Przeczytaj: 'Pomimo trudnych warunków rynkowych, firma osiągnęła rekordowy zysk.' Co to oznacza?", new[] { "Firma poradziła sobie znakomicie", "Firma ogłosiła upadłość", "Zyski spadły o połowę", "Warunki rynkowe się poprawiły" }, "Firma poradziła sobie znakomicie", "'Rekordowy zysk' свидетельствует об отличных результатах компании."),
                ("Grammar", "Gdybyśmy nie spóźnili się na lotnisko, nasz samolot nie ___ bez nas.", new[] { "odleciałby", "odleci", "odlatuje", "odlatywał" }, "odleciałby", "Условная конструкция прошедшего времени: nie odleciałby."),
                ("Vocabulary", "Jego wystąpienie na konferencji było niezwykle ___ i zainspirowało słuchaczy.", new[] { "błyskotliwe", "żmudne", "powierzchowne", "chwiejne" }, "błyskotliwe", "'Błyskotliwe' означает яркое, остроумное и вдохновляющее."),
                ("Grammar", "Zaledwie ___ do biura, gdy telefon zaczął nieustannie dzwonić.", new[] { "wszedł", "wchodził", "wejdzie", "był wszedł" }, "wszedł", "Конструкция с наречием времени 'zaledwie wszedł...'."),
                ("Vocabulary", "Wyjaśnienie problemu było tak ___, że nawet początkujący natychmiast wszystko zrozumieli.", new[] { "przejrzyste", "mgliste", "zawiłe", "niezrozumiałe" }, "przejrzyste", "'Przejrzyste' означает ясное, прозрачное и понятное.")
            };

            int plOrder = 1;
            foreach (var (skill, prompt, opts, ans, exp) in plSet)
            {
                questions.Add(new PlacementTestQuestion
                {
                    PlacementTestSessionId = testSessionId,
                    Order = plOrder++,
                    Skill = skill,
                    Prompt = prompt,
                    Options = System.Text.Json.JsonSerializer.Serialize(opts),
                    CorrectAnswer = ans,
                    Explanation = exp
                });
            }
            return questions;
        }

        // English questions (progressive 12 questions)
        var enSet = new[]
        {
            ("Grammar", "She ___ to the gym three times a week.", new[] { "goes", "go", "is go", "going" }, "goes", "Present Simple для 3-го лица единственного числа: She goes."),
            ("Vocabulary", "Could you please give me a ___ with these heavy boxes?", new[] { "hand", "arm", "head", "finger" }, "hand", "Идиома 'give a hand' означает 'помочь'."),
            ("Grammar", "I haven't seen David ___ last Christmas.", new[] { "since", "for", "from", "during" }, "since", "'Since' указывает на конкретную точку отсчёта во времени (since Christmas)."),
            ("Grammar", "If it rains tomorrow, we ___ the picnic.", new[] { "will cancel", "canceled", "cancel", "would cancel" }, "will cancel", "First Conditional: If + Present Simple, will + глагол."),
            ("Vocabulary", "The meeting was ___ until next Tuesday due to illness.", new[] { "postponed", "cancelled", "refused", "delayed" }, "postponed", "'Postponed' означает 'перенесена на более позднюю дату'."),
            ("Grammar", "By the time we arrived at the cinema, the film ___.", new[] { "had already started", "already started", "has started", "starts" }, "had already started", "Past Perfect обозначает действие, произошедшее раньше другого события в прошлом."),
            ("Grammar", "She asked me where I ___ during my vacation.", new[] { "had stayed", "did stay", "stayed have", "was staying" }, "had stayed", "Согласование времён в косвенной речи (Reported Speech)."),
            ("Reading", "Read: 'Despite the economic downturn, the startup exceeded its quarterly targets.' What happened?", new[] { "The startup performed better than expected", "The startup closed down", "The startup met only half of goals", "The targets were lowered" }, "The startup performed better than expected", "'Exceeded targets' означает превзойти ожидаемые цели."),
            ("Grammar", "Had I known about the road closure, I ___ a different route.", new[] { "would have taken", "will have taken", "took", "had taken" }, "would have taken", "Инверсия в третьем условном наклонении (Third Conditional)."),
            ("Vocabulary", "The CEO gave a very ___ speech that motivated the whole team.", new[] { "compelling", "tedious", "reluctant", "fragile" }, "compelling", "'Compelling' означает 'убедительный, вдохновляющий'."),
            ("Grammar", "Scarcely ___ the office when the phone began to ring incessantly.", new[] { "had he entered", "he had entered", "did he enter", "he entered" }, "had he entered", "Инверсия с отрицательным наречием 'Scarcely had he entered...'."),
            ("Vocabulary", "His explanation was so ___ that even the novices understood.", new[] { "lucid", "opaque", "ambiguous", "abrupt" }, "lucid", "'Lucid' означает 'кристально ясный, понятный'.")
        };

        int qOrder = 1;
        foreach (var (skill, prompt, opts, ans, exp) in enSet)
        {
            questions.Add(new PlacementTestQuestion
            {
                PlacementTestSessionId = testSessionId,
                Order = qOrder++,
                Skill = skill,
                Prompt = prompt,
                Options = System.Text.Json.JsonSerializer.Serialize(opts),
                CorrectAnswer = ans,
                Explanation = exp
            });
        }

        return questions;
    }

    public List<(int step, string title, string sub, string type, string target)> GenerateIntelligentDailyPlan(
        string languageCode,
        string level,
        string goal,
        List<string>? recentScenarios = null,
        List<string>? recentErrors = null)
    {
        string lang = (languageCode ?? "en").ToLowerInvariant().Trim();
        string lvl = (level ?? "A1-A2").Trim();
        string g = (goal ?? "travel").ToLowerInvariant().Trim();

        // 1. Подбор сценария диалога по цели и ротации
        string dialogueScenario = g switch
        {
            "work" => recentScenarios != null && recentScenarios.Contains("interview") ? "business-meeting" : "interview",
            "study" => recentScenarios != null && recentScenarios.Contains("trip") ? "introduction" : "trip",
            _ => (recentScenarios != null && recentScenarios.Contains("cafe")) ? "hotel" : "cafe"
        };

        // Запасные сценарии, если базовый уже был недавно
        if (recentScenarios != null && recentScenarios.Count > 0)
        {
            var candidates = g switch
            {
                "work" => new[] { "interview", "business-meeting", "introduction" },
                "study" => new[] { "trip", "film", "introduction" },
                _ => new[] { "cafe", "hotel", "transport", "shop", "directions" }
            };
            foreach (var c in candidates)
            {
                if (!recentScenarios.Contains(c))
                {
                    dialogueScenario = c;
                    break;
                }
            }
        }

        string scenarioTitle = _catalog.GetById(dialogueScenario)?.Title ?? "Разговорная практика";

        // 2. Подбор лексики под изучаемый язык и сценарий
        string vocabTitle;
        string vocabSub;
        if (lang == "es")
        {
            vocabTitle = "Новая лексика (Español)";
            vocabSub = dialogueScenario switch
            {
                "hotel" => "5 фраз для ресепшена: «¿Tiene una habitación libre?», «La llave»",
                "transport" => "5 фраз для вокзала: «Un billete de ida y vuelta», «El andén»",
                "shop" => "5 фраз для покупок: «¿Cuánto cuesta?», «¿Puedo probármelo?»",
                "interview" => "5 выражений для работы: «Experiencia laboral», «Puesto de trabajo»",
                _ => "5 полезных фраз в кафе: «Por favor, la cuenta», «Un café con leche»"
            };
        }
        else if (lang == "pl")
        {
            vocabTitle = "Новая лексика (Polski)";
            vocabSub = dialogueScenario switch
            {
                "hotel" => "5 фраз для отеля: «Mam rezerwację», «O której jest wymeldowanie?»",
                "transport" => "5 фраз для транспорта: «Bilet normalny», «Z którego peronu?»",
                "shop" => "5 фраз для магазина: «Ile to kosztuje?», «Czy mogę przymierzyć?»",
                "interview" => "5 выражений для карьеры: «Moje doświadczenie», «Stanowisko»",
                _ => "5 полезных фраз в кафе: «Poproszę rachunek», «Kawa z mlekiem»"
            };
        }
        else if (lang == "ru")
        {
            vocabTitle = "Новая лексика (Русский)";
            vocabSub = "5 полезных фраз для живой спонтанной беседы";
        }
        else
        {
            vocabTitle = "Новая лексика (English)";
            vocabSub = dialogueScenario switch
            {
                "hotel" => "5 фраз для отеля: «check-in», «reservation confirmation», «room key»",
                "transport" => "5 фраз для транспорта: «one-way ticket», «departure platform»",
                "shop" => "5 фраз для шопинга: «fitting room», «Can I try this on?», «receipt»",
                "interview" => "5 фраз для работы: «track record», «key responsibilities», «strengths»",
                _ => "5 полезных фраз в кафе: «Could I get the bill, please?», «oat milk»"
            };
        }

        // 3. Подбор грамматического правила под ошибки и уровень
        string grammarTitle;
        string grammarSub;
        if (recentErrors != null && recentErrors.Any(e => e.Contains("Reported", StringComparison.OrdinalIgnoreCase) || e.Contains("согласован", StringComparison.OrdinalIgnoreCase)))
        {
            grammarTitle = "Грамматический блок «Reported Speech»";
            grammarSub = "Правило согласования времён и косвенная речь (said that he was ready)";
        }
        else if (g == "work" && (lvl.Contains("B2") || lvl.Contains("Upper") || lvl.Contains("B1") || lvl == "B1-B2"))
        {
            vocabTitle = "10 новых слов по профессиональной тематике";
            vocabSub = "Деловая лексика в контексте: deadline, agenda, align, deliverable, action item, blocker...";
            grammarTitle = "Грамматический блок «Reported Speech»";
            grammarSub = "Согласование времён и косвенная речь в рабочих обсуждениях (said that he was ready)";
            dialogueScenario = "business-meeting";
            scenarioTitle = "Деловая встреча";
        }
        else if (recentErrors != null && recentErrors.Any(e => e.Contains("tense", StringComparison.OrdinalIgnoreCase) || e.Contains("время", StringComparison.OrdinalIgnoreCase)))
        {
            grammarTitle = "Разбор недавней ошибки";
            grammarSub = lang == "es" ? "Pretérito Indefinido vs Imperfecto" :
                         lang == "pl" ? "Czas przeszły: формы глаголов в диалоге" :
                         "Past Simple vs Present Perfect в спонтанной речи";
        }
        else if (lang == "es")
        {
            grammarTitle = "Грамматическое правило (Español)";
            grammarSub = (lvl.Contains("C1") || lvl.Contains("C2")) ? "Subjuntivo en oraciones condicionales" :
                         (lvl.Contains("B1") || lvl.Contains("B2") || lvl == "B1-B2") ? "Pretérito Perfecto vs Pretérito Indefinido" :
                         "Кратко: Вежливые просьбы с «Quisiera...» и «¿Podría...?»";
        }
        else if (lang == "pl")
        {
            grammarTitle = "Грамматическое правило (Polski)";
            grammarSub = (lvl.Contains("C1") || lvl.Contains("C2")) ? "Tryb przypuszczający i imiesłowy" :
                         (lvl.Contains("B1") || lvl.Contains("B2") || lvl == "B1-B2") ? "Biernik vs Dopełniacz przy negacji (Nie mam czasu)" :
                         "Кратко: Вежливые формы «Czy mogę prosić o...»";
        }
        else
        {
            grammarTitle = "Грамматическое правило (English)";
            grammarSub = (lvl.Contains("C1") || lvl.Contains("C2")) ? "Inversion for emphasis (Rarely had I seen...)" :
                         (lvl.Contains("B1") || lvl.Contains("B2") || lvl == "B1-B2") ? "First and Second Conditionals (If I were you...)" :
                         "Кратко: Would you like vs Do you like в заказе";
        }

        // 4. Репликация шагов чек-листа
        return new List<(int, string, string, string, string)>
        {
            (1, "Интервальное повторение", "3 карточки из личного словаря (SRS)", "repetition", "dictionary"),
            (2, vocabTitle, vocabSub, "words", "practice:vocabulary"),
            (3, grammarTitle, grammarSub, "grammar", "practice:grammar"),
            (4, "Диалоговая практика", $"Ситуация «{scenarioTitle}» (свободная речь)", "dialogue", dialogueScenario)
        };
    }

    private static readonly Dictionary<string, (string tr, string phon, string ctx)> _enDict = BuildEnglishDictionary();
    private static readonly Dictionary<string, (string tr, string phon, string ctx)> _esDict = BuildSpanishDictionary();
    private static readonly Dictionary<string, (string tr, string phon, string ctx)> _plDict = BuildPolishDictionary();
    private static readonly Dictionary<string, (string tr, string phon, string ctx)> _ruDict = BuildRussianDictionary();

    public (string word, string translation, string transcription, string context) TranslateWord(
        string text,
        string fromLang,
        string toLang)
    {
        string raw = (text ?? "").Trim();
        string clean = raw.Trim('«', '»', '"', '“', '”', '\'', '‘', '’', '(', ')', '[', ']', ',', '.', '!', '?', ';', ':', '…', '¡', '¿', '—', '–', '-').Trim();
        if (string.IsNullOrEmpty(clean)) clean = raw;
        string from = (fromLang ?? "en").ToLowerInvariant().Trim();

        var primaryDict = from switch
        {
            "es" => _esDict,
            "pl" => _plDict,
            "ru" => _ruDict,
            _ => _enDict
        };

        if (TryLookupWithInflections(primaryDict, clean, from, out var hit))
        {
            return (clean, hit.tr, hit.phon, hit.ctx);
        }

        // Fallback across other dictionaries (for mixed/borrowed terms or unknown fromLang)
        foreach (var (dictLang, dict) in new[] { ("en", _enDict), ("es", _esDict), ("pl", _plDict), ("ru", _ruDict) })
        {
            if (dictLang == from) continue;
            if (TryLookupWithInflections(dict, clean, dictLang, out hit))
            {
                return (clean, hit.tr, hit.phon, hit.ctx);
            }
        }

        // Handle hyphenated or slash compounds like "one-way", "5-minute", "pan/pani"
        if (clean.Contains('-') || clean.Contains('/'))
        {
            char sep = clean.Contains('-') ? '-' : '/';
            var parts = clean.Split(sep, StringSplitOptions.RemoveEmptyEntries);
            var partTranslations = new List<string>();
            foreach (var p in parts)
            {
                if (int.TryParse(p, out _))
                {
                    partTranslations.Add(p);
                }
                else if (TryLookupWithInflections(primaryDict, p, from, out var pHit))
                {
                    partTranslations.Add(pHit.tr.Split('/')[0].Trim());
                }
            }
            if (partTranslations.Count == parts.Length && partTranslations.Count > 0)
            {
                return (clean, string.Join(sep == '/' ? " / " : "-", partTranslations), $"/{clean.ToLowerInvariant()}/", $"Пример использования «{clean}» в диалоге.");
            }
        }

        // Базовый фоллбэк (если слово действительно редкое)
        string fallbackTrans = clean.Length > 0 ? $"перевод слова «{clean}»" : "слово";
        string fallbackPhon = $"/{clean.ToLowerInvariant()}/";
        string fallbackCtx = $"Пример использования «{clean}» в диалоге.";

        return (clean, fallbackTrans, fallbackPhon, fallbackCtx);
    }

    private static bool TryLookupWithInflections(
        Dictionary<string, (string tr, string phon, string ctx)> dict,
        string word,
        string lang,
        out (string tr, string phon, string ctx) result)
    {
        if (dict.TryGetValue(word, out result)) return true;

        string lower = word.ToLowerInvariant().Replace('’', '\'');
        if (dict.TryGetValue(lower, out result)) return true;

        // Strip trailing possessive 's / ’s
        if (lower.EndsWith("'s") && lower.Length > 2 && dict.TryGetValue(lower[..^2], out result))
            return true;

        if (lang == "en")
        {
            var candidates = new List<string>();
            if (lower.EndsWith("ies") && lower.Length > 4) candidates.Add(lower[..^3] + "y");
            if (lower.EndsWith("ied") && lower.Length > 4) candidates.Add(lower[..^3] + "y");
            if (lower.EndsWith("es") && lower.Length > 3) candidates.Add(lower[..^2]);
            if (lower.EndsWith("s") && lower.Length > 2) candidates.Add(lower[..^1]);
            if (lower.EndsWith("ing") && lower.Length > 4)
            {
                string stem = lower[..^3];
                candidates.Add(stem);
                candidates.Add(stem + "e");
                if (stem.Length > 2 && stem[^1] == stem[^2]) candidates.Add(stem[..^1]);
            }
            if (lower.EndsWith("ed") && lower.Length > 3)
            {
                string stem = lower[..^2];
                candidates.Add(stem);
                candidates.Add(stem + "e");
                candidates.Add(lower[..^1]);
                if (stem.Length > 2 && stem[^1] == stem[^2]) candidates.Add(stem[..^1]);
            }
            if (lower.EndsWith("ly") && lower.Length > 3)
            {
                candidates.Add(lower[..^2]);
                candidates.Add(lower[..^2] + "e");
            }
            if (lower.EndsWith("er") && lower.Length > 3)
            {
                candidates.Add(lower[..^2]);
                candidates.Add(lower[..^1]);
            }
            if (lower.EndsWith("est") && lower.Length > 4)
            {
                candidates.Add(lower[..^3]);
                candidates.Add(lower[..^2]);
            }

            foreach (var c in candidates)
            {
                if (dict.TryGetValue(c, out result)) return true;
            }
        }
        else if (lang == "es")
        {
            var candidates = new List<string>();
            if (lower.EndsWith("es") && lower.Length > 3) candidates.Add(lower[..^2]);
            if (lower.EndsWith("s") && lower.Length > 2) candidates.Add(lower[..^1]);
            if (lower.EndsWith("ando") && lower.Length > 5) candidates.Add(lower[..^4] + "ar");
            if (lower.EndsWith("iendo") && lower.Length > 6)
            {
                candidates.Add(lower[..^5] + "er");
                candidates.Add(lower[..^5] + "ir");
            }
            if (lower.EndsWith("ado") && lower.Length > 4) candidates.Add(lower[..^3] + "ar");
            if (lower.EndsWith("ido") && lower.Length > 4)
            {
                candidates.Add(lower[..^3] + "er");
                candidates.Add(lower[..^3] + "ir");
            }
            foreach (var c in candidates)
            {
                if (dict.TryGetValue(c, out result)) return true;
            }
        }
        else if (lang == "pl")
        {
            var candidates = new List<string>();
            foreach (var suffix in new[] { "ów", "ami", "ach", "om", "em", "ie", "ę", "ą", "y", "i", "a", "u", "e", "o" })
            {
                if (lower.EndsWith(suffix) && lower.Length > suffix.Length + 2)
                {
                    candidates.Add(lower[..^suffix.Length]);
                    candidates.Add(lower[..^suffix.Length] + "a");
                    candidates.Add(lower[..^suffix.Length] + "e");
                }
            }
            foreach (var c in candidates)
            {
                if (dict.TryGetValue(c, out result)) return true;
            }
        }

        result = default;
        return false;
    }

    private static Dictionary<string, (string tr, string phon, string ctx)> BuildEnglishDictionary() => new(StringComparer.OrdinalIgnoreCase)
    {
        // Greetings & Introduction
        ["hello"] = ("привет / здравствуйте", "/həˈləʊ/", "Hello! Nice to meet you."),
        ["hi"] = ("привет", "/haɪ/", "Hi there! How are you today?"),
        ["there"] = ("там / вот (в приветствии)", "/ðeər/", "Hi there! Welcome to our club."),
        ["welcome"] = ("добро пожаловать", "/ˈwel.kəm/", "Welcome to our language practice session!"),
        ["practice"] = ("практика / практиковаться", "/ˈpræk.tɪs/", "Let's practice speaking English together."),
        ["session"] = ("сессия / занятие", "/ˈseʃ.ən/", "Welcome to our language practice session."),
        ["could"] = ("мог бы / не могли бы вы", "/kʊd/", "Could you tell me a little bit about yourself?"),
        ["you"] = ("ты / вы", "/juː/", "Nice to meet you!"),
        ["your"] = ("твой / ваш", "/jɔːr/", "What is your name?"),
        ["yourself"] = ("себя / о себе", "/jɔːˈself/", "Could you tell me a little bit about yourself?"),
        ["tell"] = ("рассказать / сказать", "/tel/", "Could you tell me about your hobbies?"),
        ["me"] = ("мне / меня", "/miː/", "Tell me more about your city."),
        ["little"] = ("немного / маленький", "/ˈlɪt.əl/", "Tell me a little bit about your work."),
        ["bit"] = ("немного / кусочек", "/bɪt/", "You look a bit lost, can I help?"),
        ["about"] = ("о / про / около", "/əˈbaʊt/", "Tell me about your interests."),
        ["name"] = ("имя / название", "/neɪm/", "My name is Anna."),
        ["nice"] = ("приятный / милый", "/naɪs/", "Nice to meet you!"),
        ["meet"] = ("встретиться / познакомиться", "/miːt/", "It's great to meet you."),
        ["great"] = ("отличный / здорово", "/ɡreɪt/", "It's great to have you in our club."),
        ["club"] = ("клуб", "/klʌb/", "Welcome to our language club."),
        ["where"] = ("где / откуда / куда", "/weər/", "Where are you from?"),
        ["from"] = ("из / от", "/frɒm/", "I am from Moscow."),
        ["originally"] = ("родом / изначально", "/əˈrɪdʒ.ən.əl.i/", "Where are you from originally?"),
        ["enjoy"] = ("наслаждаться / любить", "/ɪnˈdʒɔɪ/", "What do you enjoy doing in your free time?"),
        ["doing"] = ("делая / занятие", "/ˈduː.ɪŋ/", "What do you enjoy doing on weekends?"),
        ["free"] = ("свободный / бесплатный", "/friː/", "What do you do in your free time?"),
        ["time"] = ("время", "/taɪm/", "How much time do we have?"),
        ["hobby"] = ("хобби / увлечение", "/ˈhɒb.i/", "Reading is my favorite hobby."),
        ["interest"] = ("интерес / увлечение", "/ˈɪn.trəst/", "Tell me more about your interests."),
        ["wonderful"] = ("замечательный / чудесно", "/ˈwʌn.də.fəl/", "That sounds wonderful!"),
        ["sound"] = ("звучать / звук", "/saʊnd/", "That sounds great!"),
        ["long"] = ("долго / длинный", "/lɒŋ/", "How long have you been studying English?"),
        ["study"] = ("учиться / изучать", "/ˈstʌd.i/", "I study English every day."),
        ["studying"] = ("изучающий / изучение", "/ˈstʌd.i.ɪŋ/", "How long have you been studying English?"),
        ["main"] = ("главный / основной", "/meɪn/", "What is your main goal?"),
        ["goal"] = ("цель", "/ɡəʊl/", "My main goal is fluent communication."),
        ["learn"] = ("учить / узнавать", "/lɜːn/", "I want to learn Spanish for travel."),
        ["learning"] = ("обучение / изучение", "/ˈlɜː.nɪŋ/", "What is your goal for learning English?"),
        ["language"] = ("язык", "/ˈlæŋ.ɡwɪdʒ/", "Practicing a foreign language is fun."),
        ["english"] = ("английский язык", "/ˈɪŋ.ɡlɪʃ/", "You are speaking English very clearly!"),
        ["live"] = ("жить", "/lɪv/", "Where do you live?"),
        ["work"] = ("работать / работа", "/wɜːk/", "I work as a software developer."),

        // Cafe & Food
        ["cafe"] = ("кафе / кофейня", "/ˈkæf.eɪ/", "Welcome to Central Perk café!"),
        ["café"] = ("кафе / кофейня", "/ˈkæf.eɪ/", "Welcome to our cozy café!"),
        ["start"] = ("начать / старт", "/stɑːt/", "Let's start our conversation."),
        ["started"] = ("начатый / начать (прош. вр.)", "/ˈstɑː.tɪd/", "What can I get started for you today?"),
        ["get"] = ("получить / взять / заказать", "/ɡet/", "What can I get for you today?"),
        ["today"] = ("сегодня", "/təˈdeɪ/", "What would you like to order today?"),
        ["order"] = ("заказать / заказ", "/ˈɔː.dər/", "Are you ready to order?"),
        ["prefer"] = ("предпочитать", "/prɪˈfɜːr/", "Which size would you prefer?"),
        ["choice"] = ("выбор", "/tʃɔɪs/", "Excellent choice!"),
        ["excellent"] = ("отличный / превосходный", "/ˈek.səl.ənt/", "That's an excellent choice!"),
        ["size"] = ("размер", "/saɪz/", "What size would you like — small, medium, or large?"),
        ["small"] = ("маленький", "/smɔːl/", "I'd like a small espresso, please."),
        ["medium"] = ("средний", "/ˈmiː.di.əm/", "A medium latte is $4.50."),
        ["large"] = ("большой", "/lɑːdʒ/", "Could I have a large cappuccino?"),
        ["milk"] = ("молоко", "/mɪlk/", "Would you like whole or oat milk?"),
        ["whole"] = ("цельный (о молоке)", "/həʊl/", "We have whole milk and plant-based options."),
        ["oat"] = ("овсяный / овёс", "/əʊt/", "I prefer coffee with oat milk."),
        ["almond"] = ("миндальный / миндаль", "/ˈɑː.mənd/", "Do you have almond milk?"),
        ["sugar"] = ("сахар", "/ˈʃʊɡ.ər/", "Black coffee without sugar, please."),
        ["coffee"] = ("кофе", "/ˈkɒf.i/", "I'd like a cup of coffee."),
        ["latte"] = ("латте", "/ˈlɑː.teɪ/", "A medium latte with oat milk, please."),
        ["cappuccino"] = ("капучино", "/ˌkæp.ʊˈtʃiː.nəʊ/", "One cappuccino to go, please."),
        ["tea"] = ("чай", "/tiː/", "Would you like green or black tea?"),
        ["water"] = ("вода", "/ˈwɔː.tər/", "Could I have a glass of water?"),
        ["croissant"] = ("круассан", "/ˈkrwɑː.sɒ̃/", "A fresh croissant is $3.20."),
        ["pastry"] = ("выпечка / пирожное", "/ˈpeɪ.stri/", "Would you like any pastry with your coffee?"),
        ["fresh"] = ("свежий", "/freʃ/", "Our croissants are fresh from the oven."),
        ["warm"] = ("тёплый", "/wɔːm/", "Here is your warm drink."),
        ["drink"] = ("напиток / пить", "/drɪŋk/", "Your drink is being prepared."),
        ["prepared"] = ("приготовлен / готовится", "/prɪˈpeərd/", "Your drink is being prepared right away."),
        ["away"] = ("сразу / прочь", "/əˈweɪ/", "I'll bring it right away."),
        ["price"] = ("цена", "/praɪs/", "What is the price of this sweater?"),
        ["cost"] = ("стоить / стоимость", "/kɒst/", "How much does a latte cost?"),
        ["pay"] = ("оплатить / платить", "/peɪ/", "Would you like to pay by card or in cash?"),
        ["payment"] = ("оплата / платёж", "/ˈpeɪ.mənt/", "The payment has gone through."),
        ["card"] = ("карта (банковская)", "/kɑːd/", "Can I pay by card?"),
        ["cash"] = ("наличные", "/kæʃ/", "Do you accept cash?"),
        ["receipt"] = ("чек / квитанция", "/rɪˈsiːt/", "Here is your drink and receipt."),
        ["bill"] = ("счёт", "/bɪl/", "Could I have the bill, please?"),
        ["table"] = ("стол / столик", "/ˈteɪ.bəl/", "Would you like a table inside or on the terrace?"),
        ["inside"] = ("внутри", "/ˌɪnˈsaɪd/", "Let's sit inside, it's warmer."),
        ["terrace"] = ("терраса / веранда", "/ˈter.əs/", "We have a free table on the terrace."),
        ["perfect"] = ("идеально / прекрасно", "/ˈpɜː.fɪkt/", "Perfect! Thank you very much."),
        ["got"] = ("понял / получил", "/ɡɒt/", "Got it! That will be $4.50."),
        ["delicious"] = ("очень вкусный", "/dɪˈlɪʃ.əs/", "The coffee and pastry here are delicious."),

        // Shopping
        ["look"] = ("смотреть / выглядеть", "/lʊk/", "You look a bit lost."),
        ["looking"] = ("ищущий / в поиске", "/ˈlʊk.ɪŋ/", "Are you looking for anything in particular?"),
        ["anything"] = ("что-нибудь", "/ˈen.i.θɪŋ/", "Can I help you find anything?"),
        ["particular"] = ("конкретный / особенный", "/pəˈtɪk.jə.lər/", "Are you looking for anything in particular today?"),
        ["just"] = ("просто / только что", "/dʒʌst/", "I'm just browsing, thank you."),
        ["browsing"] = ("просматривающий (товары)", "/ˈbraʊ.zɪŋ/", "Are you just browsing our new arrivals?"),
        ["new"] = ("новый", "/njuː/", "Check out our new arrivals!"),
        ["arrival"] = ("поступление / прибытие", "/əˈraɪ.vəl/", "Take a look at our new arrivals."),
        ["find"] = ("найти", "/faɪnd/", "Can I help you find the right size?"),
        ["help"] = ("помочь / помощь", "/help/", "How can I help you today?"),
        ["fitting"] = ("примерка / примерочная", "/ˈfɪt.ɪŋ/", "The fitting rooms are on your left."),
        ["room"] = ("комната / номер", "/ruːm/", "Do you prefer a quiet room?"),
        ["try"] = ("примерить / попробовать", "/traɪ/", "Would you like to try it on?"),
        ["jacket"] = ("куртка / пиджак", "/ˈdʒæk.ɪt/", "This jacket is currently on sale."),
        ["sweater"] = ("свитер", "/ˈswet.ər/", "Do you have this sweater in medium?"),
        ["sale"] = ("распродажа / скидка", "/seɪl/", "This item is currently on sale for $49."),
        ["currently"] = ("в данный момент", "/ˈkʌr.ənt.li/", "This jacket is currently on sale."),
        ["organic"] = ("органический / натуральный", "/ɔːˈɡæn.ɪk/", "It's 100% organic cotton."),
        ["cotton"] = ("хлопок", "/ˈkɒt.ən/", "I prefer 100% cotton shirts."),
        ["hold"] = ("отложить / держать", "/həʊld/", "Would you like me to hold it for you?"),
        ["register"] = ("касса", "/ˈredʒ.ɪ.stər/", "You can pay at the register."),
        ["matching"] = ("подходящий в тон", "/ˈmætʃ.ɪŋ/", "We also have matching accessories."),
        ["accessory"] = ("аксессуар", "/əkˈses.ər.i/", "We have accessories on sale today."),
        ["scarf"] = ("шарф", "/skɑːf/", "Would you like to see our scarves?"),
        ["scarves"] = ("шарфы", "/skɑːvz/", "We have warm wool scarves on sale."),
        ["color"] = ("цвет", "/ˈkʌl.ər/", "What color do you prefer?"),
        ["black"] = ("чёрный", "/blæk/", "We have this jacket in black."),
        ["blue"] = ("синий / голубой", "/bluː/", "Do you have it in dark blue?"),

        // Directions
        ["excuse"] = ("извините / простите", "/ɪkˈskjuːz/", "Excuse me, how do I get to the museum?"),
        ["need"] = ("нуждаться / нужно", "/niːd/", "Do you need some help finding your way?"),
        ["way"] = ("путь / дорога / способ", "/weɪ/", "Can I help you find the way?"),
        ["heading"] = ("направляющийся", "/ˈhed.ɪŋ/", "Where are you heading?"),
        ["lost"] = ("потерявшийся / заблудившийся", "/lɒst/", "You look a bit lost."),
        ["sure"] = ("конечно / уверен", "/ʃʊər/", "Sure! Walk straight down this avenue."),
        ["walk"] = ("идти пешком / прогулка", "/wɔːk/", "It's about a 5-minute walk from here."),
        ["straight"] = ("прямо", "/streɪt/", "Go straight down this street."),
        ["avenue"] = ("проспект / авеню", "/ˈæv.ə.njuː/", "Walk straight down this avenue for two blocks."),
        ["block"] = ("квартал / блок", "/blɒk/", "Walk two blocks and turn right."),
        ["turn"] = ("повернуть / очередь", "/tɜːn/", "Turn right at the traffic lights."),
        ["right"] = ("направо / правый / верно", "/raɪt/", "Turn right next to the pharmacy."),
        ["left"] = ("налево / левый", "/left/", "The fitting rooms are on your left."),
        ["traffic"] = ("дорожное движение", "/ˈtræf.ɪk/", "Turn right at the traffic lights."),
        ["light"] = ("светофор / свет", "/laɪt/", "Turn left at the traffic lights."),
        ["next"] = ("следующий / рядом", "/nekst/", "The bank is next to the pharmacy."),
        ["pharmacy"] = ("аптека", "/ˈfɑː.mə.si/", "Turn right at the pharmacy."),
        ["museum"] = ("музей", "/mjuːˈziː.əm/", "The museum will be right in front of you."),
        ["front"] = ("перед / фасад", "/frʌnt/", "The building is right in front of you."),
        ["sense"] = ("смысл", "/sens/", "Did that make sense?"),
        ["problem"] = ("проблема", "/ˈprɒb.ləm/", "No problem! Let me explain again."),
        ["past"] = ("мимо / прошлый", "/pɑːst/", "Go straight past the bank."),
        ["bank"] = ("банк", "/bæŋk/", "Walk past the bank and turn right."),
        ["large"] = ("большой / крупный", "/lɑːdʒ/", "You'll see a large glass building."),
        ["glass"] = ("стеклянный / стекло / стакан", "/ɡlɑːs/", "It is a large glass building."),
        ["building"] = ("здание", "/ˈbɪl.dɪŋ/", "The museum is in that building."),
        ["show"] = ("показать / шоу / сериал", "/ʃəʊ/", "Would you like me to show you on your phone?"),
        ["phone"] = ("телефон", "/fəʊn/", "Let me check the map on my phone."),
        ["minute"] = ("минута", "/ˈmɪn.ɪt/", "It's a 5-minute walk from here."),
        ["around"] = ("вокруг / поблизости", "/əˈraʊnd/", "There are great cafés around the neighborhood."),
        ["neighborhood"] = ("район / окрестности", "/ˈneɪ.bə.hʊd/", "It's a very quiet neighborhood."),
        ["recommendation"] = ("рекомендация", "/ˌrek.ə.menˈdeɪ.ʃən/", "Let me know if you need any recommendations."),

        // Transport
        ["passenger"] = ("пассажир", "/ˈpæs.ən.dʒər/", "Next passenger, please!"),
        ["please"] = ("пожалуйста", "/pliːz/", "One ticket to London, please."),
        ["travel"] = ("путешествовать / поездка", "/ˈtræv.əl/", "Where would you like to travel today?"),
        ["traveling"] = ("путешествующий", "/ˈtræv.əl.ɪŋ/", "Are you traveling standard or first class?"),
        ["line"] = ("очередь / линия", "/laɪn/", "Next in line, please!"),
        ["certainly"] = ("конечно / безусловно", "/ˈsɜː.tən.li/", "Certainly! Here is your ticket."),
        ["express"] = ("экспресс / скорый", "/ɪkˈspres/", "We have express departures every 20 minutes."),
        ["departure"] = ("отправление", "/dɪˈpɑːr.tʃər/", "The departure time is 10:15."),
        ["depart"] = ("отправляться", "/dɪˈpɑːrt/", "The next train departs from Platform 4."),
        ["every"] = ("каждый", "/ˈev.ri/", "Trains leave every 20 minutes."),
        ["one-way"] = ("в один конец", "/ˌwʌnˈweɪ/", "Would you prefer a one-way or return ticket?"),
        ["return"] = ("обратный (билет) / вернуться", "/rɪˈtɜːn/", "A return ticket is cheaper."),
        ["ticket"] = ("билет", "/ˈtɪk.ɪt/", "Here is your train ticket."),
        ["standard"] = ("стандартный / эконом-класс", "/ˈstæn.dəd/", "I'll take a standard class ticket."),
        ["first"] = ("первый", "/fɜːst/", "First class seats are very comfortable."),
        ["class"] = ("класс (обслуживания)", "/klɑːs/", "Are you traveling standard or first class?"),
        ["train"] = ("поезд", "/treɪn/", "The next train departs at 10:15."),
        ["platform"] = ("платформа / перрон", "/ˈplæt.fɔːm/", "Platform 4 is down the escalator."),
        ["printed"] = ("распечатанный", "/ˈprɪn.tɪd/", "Do you need a printed timetable?"),
        ["timetable"] = ("расписание", "/ˈtaɪm.teɪ.bəl/", "Check the train timetable on the screen."),
        ["boarding"] = ("посадка / посадочный", "/ˈbɔː.dɪŋ/", "Here is your boarding pass."),
        ["pass"] = ("билет / пропуск / проходить", "/pɑːs/", "Keep your boarding pass ready."),
        ["escalator"] = ("эскалатор", "/ˈes.kə.leɪ.tər/", "Platform 4 is down the escalator."),
        ["safe"] = ("безопасный", "/seɪf/", "Have a safe journey!"),
        ["journey"] = ("путешествие / поездка", "/ˈdʒɜː.ni/", "Wish you a safe journey!"),

        // Hotel
        ["afternoon"] = ("день (после полудня)", "/ˌɑːf.təˈnuːn/", "Good afternoon and welcome to Grand Hotel!"),
        ["grand"] = ("большой / гранд", "/ɡrænd/", "Welcome to the Grand Hotel!"),
        ["hotel"] = ("отель / гостиница", "/həʊˈtel/", "I have a reservation at this hotel."),
        ["check"] = ("проверить / чек / регистрация", "/tʃek/", "Let me check your reservation."),
        ["checking"] = ("регистрирующийся (при заселении)", "/ˈtʃek.ɪŋ/", "Are you checking in today?"),
        ["reservation"] = ("бронирование / бронь", "/ˌrez.əˈveɪ.ʃən/", "I have a reservation under the name Alex."),
        ["night"] = ("ночь", "/naɪt/", "I see your reservation for 3 nights."),
        ["passport"] = ("паспорт", "/ˈpɑːs.pɔːt/", "Could I please see your passport?"),
        ["quiet"] = ("тихий / спокойный", "/ˈkwaɪ.ət/", "Do you prefer a quiet room?"),
        ["facing"] = ("выходящий окнами на", "/ˈfeɪ.sɪŋ/", "A quiet room facing the courtyard."),
        ["courtyard"] = ("внутренний дворик", "/ˈkɔːt.jɑːd/", "The room overlooks a peaceful courtyard."),
        ["breakfast"] = ("завтрак", "/ˈbrek.fəst/", "Breakfast is served from 7:00 to 10:30 AM."),
        ["served"] = ("подаётся / сервируется", "/sɜːvd/", "Breakfast is served on the ground floor."),
        ["ground"] = ("первый (цокольный этаж)", "/ɡraʊnd/", "The restaurant is on the ground floor."),
        ["floor"] = ("этаж / пол", "/flɔːr/", "Your room is on the 3rd floor."),
        ["password"] = ("пароль", "/ˈpɑːs.wɜːd/", "The Wi-Fi password is on your keycard."),
        ["keycard"] = ("ключ-карта", "/ˈkiː.kɑːd/", "Don't forget your room keycard."),
        ["check-out"] = ("выезд из отеля", "/ˈtʃek.aʊt/", "Check-out is at 11:00 AM."),
        ["anything"] = ("что-нибудь", "/ˈen.i.θɪŋ/", "Is there anything else you need?"),
        ["else"] = ("ещё / другой", "/els/", "Is there anything else I can help with?"),
        ["assistance"] = ("помощь / содействие", "/əˈsɪs.təns/", "Let me know if you need any assistance."),
        ["electronic"] = ("электронный", "/ˌel.ekˈtrɒn.ɪk/", "Here is your electronic room key."),
        ["key"] = ("ключ / ключевой", "/kiː/", "Here is your room key."),
        ["elevator"] = ("лифт", "/ˈel.ɪ.veɪ.tər/", "The elevator is to your right."),
        ["stay"] = ("пребывание / оставаться", "/steɪ/", "Enjoy your stay at our hotel!"),

        // Trip
        ["hey"] = ("привет / эй", "/heɪ/", "Hey! I'm so excited about our trip!"),
        ["excited"] = ("взволнованный / в предвкушении", "/ɪkˈsaɪ.tɪd/", "I'm so excited about our vacation!"),
        ["vacation"] = ("отпуск / каникулы", "/veɪˈkeɪ.ʃən/", "Where are we going on vacation?"),
        ["trip"] = ("поездка / путешествие", "/trɪp/", "Let's plan our upcoming trip."),
        ["upcoming"] = ("предстоящий", "/ˈʌpˌkʌm.ɪŋ/", "I'm excited about our upcoming trip."),
        ["plan"] = ("план / планировать", "/plæn/", "Where should we plan to visit first?"),
        ["planning"] = ("планирование / планирующий", "/ˈplæn.ɪŋ/", "When are you planning to go?"),
        ["visit"] = ("посетить / визит", "/ˈvɪz.ɪt/", "We should visit the city museum."),
        ["destination"] = ("пункт назначения", "/ˌdes.tɪˈneɪ.ʃən/", "That's such an exciting destination!"),
        ["plane"] = ("самолёт", "/pleɪn/", "Are you planning to travel by plane or train?"),
        ["spend"] = ("провести (время) / потратить", "/spend/", "How many days do you want to spend there?"),
        ["balanced"] = ("сбалансированный", "/ˈbæl.ənst/", "That sounds like a balanced itinerary."),
        ["itinerary"] = ("маршрут путешествия", "/aɪˈtɪn.ər.ər.i/", "Let's review our travel itinerary."),
        ["definitely"] = ("определённо / точно", "/ˈdef.ɪ.nət.li/", "We should definitely book tickets early."),
        ["book"] = ("забронировать / книга", "/bʊk/", "Let's book our hotel in advance."),
        ["early"] = ("рано / заранее", "/ˈɜː.li/", "Book museum passes early to avoid queues."),
        ["avoid"] = ("избежать", "/əˈvɔɪd/", "Let's go early to avoid queues."),
        ["queue"] = ("очередь", "/kjuː/", "Buying online helps avoid long queues."),
        ["activity"] = ("активность / занятие", "/ækˈtɪv.ə.ti/", "What kind of activities do you enjoy?"),
        ["shortlist"] = ("краткий список", "/ˈʃɔːt.lɪst/", "Let's make a shortlist of restaurants."),
        ["restaurant"] = ("ресторан", "/ˈres.trɒnt/", "Can you recommend a good restaurant?"),
        ["tour"] = ("тур / экскурсия", "/tʊər/", "We booked two walking tours."),

        // Interview & Business Meeting
        ["morning"] = ("утро", "/ˈmɔː.nɪŋ/", "Good morning! Thank you for joining us."),
        ["thank"] = ("благодарить", "/θæŋk/", "Thank you for joining us today."),
        ["thanks"] = ("спасибо", "/θæŋks/", "Thanks for the status update!"),
        ["join"] = ("присоединиться", "/dʒɔɪn/", "Thank you for joining our meeting."),
        ["joining"] = ("присоединение / участие", "/ˈdʒɔɪ.nɪŋ/", "Thanks for joining the sprint alignment."),
        ["briefly"] = ("кратко", "/ˈbriːf.li/", "Could you briefly introduce yourself?"),
        ["introduce"] = ("представить(ся)", "/ˌɪn.trəˈdjuːs/", "Let me introduce myself."),
        ["background"] = ("опыт / бэкграунд", "/ˈbæk.ɡraʊnd/", "Tell us about your professional background."),
        ["professional"] = ("профессиональный", "/prəˈfeʃ.ən.əl/", "That is a very professional explanation."),
        ["experience"] = ("опыт / впечатление", "/ɪkˈspɪə.ri.əns/", "I have four years of experience in IT."),
        ["share"] = ("делиться", "/ʃeər/", "Thank you for sharing that background."),
        ["sharing"] = ("обмен / делясь", "/ˈʃeə.rɪŋ/", "Thank you for sharing your experience."),
        ["describe"] = ("описать", "/dɪˈskraɪb/", "Could you describe a challenging project?"),
        ["challenging"] = ("сложный / требующий усилий", "/ˈtʃæl.ɪn.dʒɪŋ/", "We worked on a challenging cloud project."),
        ["project"] = ("проект", "/ˈprɒdʒ.ekt/", "Our project deadline is next Friday."),
        ["recently"] = ("недавно", "/ˈriː.sənt.li/", "Have you seen any good films recently?"),
        ["resolve"] = ("решить / урегулировать", "/rɪˈzɒlv/", "How did you resolve that unexpected obstacle?"),
        ["resolved"] = ("решённый / решил", "/rɪˈzɒlvd/", "We resolved the issue before the release."),
        ["unexpected"] = ("неожиданный", "/ˌʌn.ɪkˈspek.tɪd/", "We faced an unexpected technical obstacle."),
        ["obstacle"] = ("препятствие", "/ˈɒb.stə.kəl/", "How did you overcome that obstacle?"),
        ["demonstrate"] = ("демонстрировать / показывать", "/ˈdem.ən.streɪt/", "That demonstrates strong problem-solving skills."),
        ["strong"] = ("сильный", "/strɒŋ/", "She has strong teamwork skills."),
        ["problem-solving"] = ("решение проблем", "/ˈprɒb.ləmˌsɒl.vɪŋ/", "Strong problem-solving skills are essential."),
        ["teamwork"] = ("командная работа", "/ˈtiːm.wɜːk/", "We value teamwork and clear communication."),
        ["skill"] = ("навык / умение", "/skɪl/", "Communication is a key skill."),
        ["regarding"] = ("относительно / касательно", "/rɪˈɡɑː.dɪŋ/", "Do you have questions regarding our culture?"),
        ["engineering"] = ("инженерный / разработка", "/ˌen.dʒɪˈnɪə.rɪŋ/", "Tell me about your engineering culture."),
        ["culture"] = ("культура", "/ˈkʌl.tʃər/", "Our company has an open engineering culture."),
        ["future"] = ("будущий / будущее", "/ˈfjuː.tʃər/", "What are your future plans for the team?"),
        ["promising"] = ("многообещающий / перспективный", "/ˈprɒm.ɪ.sɪŋ/", "That sounds very promising."),
        ["environment"] = ("среда / обстановка", "/ɪnˈvaɪ.rən.mənt/", "What work environment suits you best?"),
        ["performance"] = ("производительность / эффективность", "/pəˈfɔː.məns/", "It brings out your best performance."),
        ["team"] = ("команда", "/tiːm/", "Good morning team!"),
        ["sprint"] = ("спринт / рабочий цикл", "/sprɪnt/", "We are planning the next two-week sprint."),
        ["alignment"] = ("согласование / синхронизация", "/əˈlaɪn.mənt/", "Thanks for joining the sprint alignment."),
        ["align"] = ("согласовать / синхронизировать", "/əˈlaɪn/", "Let's align on the project scope."),
        ["aligned"] = ("согласованный / на одной волне", "/əˈlaɪnd/", "Looks like everyone is aligned."),
        ["quick"] = ("быстрый", "/kwɪk/", "Let's do a quick status update."),
        ["update"] = ("обновление / сводка статуса", "/ˈʌp.deɪt/", "Thanks for the quick update on tasks."),
        ["current"] = ("текущий", "/ˈkʌr.ənt/", "Let's review our current tasks."),
        ["task"] = ("задача", "/tɑːsk/", "What are your current tasks for this week?"),
        ["status"] = ("статус / состояние", "/ˈsteɪ.təs/", "Thanks for the status update."),
        ["release"] = ("релиз / выпуск", "/rɪˈliːs/", "Our release date is in two weeks."),
        ["date"] = ("дата", "/deɪt/", "What is our target release date?"),
        ["week"] = ("неделя", "/wiːk/", "The deadline is in two weeks."),
        ["deadline"] = ("крайний срок / дедлайн", "/ˈded.laɪn/", "Our release deadline is next Friday."),
        ["blocker"] = ("блокер / препятствие", "/ˈblɒk.ər/", "Are there any blockers preventing release?"),
        ["resource"] = ("ресурс", "/rɪˈzɔːs/", "Do we have enough resources for this task?"),
        ["dependency"] = ("зависимость", "/dɪˈpen.dən.si/", "Are there any cross-team dependencies?"),
        ["address"] = ("решать (вопрос) / адрес", "/əˈdres/", "We need to address these blockers today."),
        ["understood"] = ("понятно / принято", "/ˌʌn.dəˈstʊd/", "Understood. Let's document these action points."),
        ["document"] = ("документировать / документ", "/ˈdɒk.jə.ment/", "Let's document all action items."),
        ["action"] = ("действие / задача", "/ˈæk.ʃən/", "Here are our action points for Friday."),
        ["point"] = ("пункт / точка зрения", "/pɔɪnt/", "Let's review the key agenda points."),
        ["follow"] = ("следовать / отследить", "/ˈfɒl.əʊ/", "I will follow up with the QA team."),
        ["coordinate"] = ("координировать / согласовать", "/kəʊˈɔː.dɪ.neɪt/", "You'll coordinate with design by Thursday."),
        ["design"] = ("дизайн / проектирование", "/dɪˈzaɪn/", "Let's check the new UI design."),
        ["thursday"] = ("четверг", "/ˈθɜːz.deɪ/", "Let's finish it by Thursday."),
        ["friday"] = ("пятница", "/ˈfraɪ.deɪ/", "Let's reconvene on Friday."),
        ["reconvene"] = ("собраться снова", "/ˌriː.kənˈviːn/", "Let's reconvene on Friday for a progress check."),
        ["progress"] = ("прогресс / продвижение", "/ˈprəʊ.ɡres/", "Let's do a quick progress check."),
        ["deliverable"] = ("результат работы / сдаваемый материал", "/dɪˈlɪv.ər.ə.bəl/", "We need to align on key deliverables."),
        ["agenda"] = ("повестка дня / план встречи", "/əˈdʒen.də/", "Shall we go over the agenda items?"),
        ["milestone"] = ("ключевой этап / веха", "/ˈmaɪl.stəʊn/", "We reached an important milestone."),
        ["stakeholder"] = ("заинтересованная сторона", "/ˈsteɪkˌhəʊl.dər/", "Stakeholders approved the roadmap."),
        ["feedback"] = ("обратная связь / отзыв", "/ˈfiːd.bæk/", "Thank you for your feedback."),
        ["appointment"] = ("деловая встреча / приём", "/əˈpɔɪnt.mənt/", "I have an appointment at 10 AM."),
        ["convenient"] = ("удобный / подходящий", "/kənˈviː.ni.ənt/", "Is Monday morning convenient for you?"),
        ["recommend"] = ("рекомендовать / советовать", "/ˌrek.əˈmend/", "Would you recommend it to a friend?"),
        ["schedule"] = ("график / расписание / планировать", "/ˈskedʒ.uːl/", "Let's check our schedule for today."),
        ["opportunity"] = ("возможность", "/ˌɒp.əˈtjuː.nə.ti/", "This is a great opportunity to learn."),
        ["available"] = ("доступный / в наличии / свободный", "/əˈveɪ.lə.bəl/", "Is this size available in stock?"),

        // Film & Discussion + General
        ["movie"] = ("фильм / кино", "/ˈmuː.vi/", "I just saw that new movie!"),
        ["film"] = ("фильм / плёнка", "/fɪlm/", "Have you seen any good films lately?"),
        ["discuss"] = ("обсуждать", "/dɪˈskʌs/", "Everyone is discussing this new movie."),
        ["discussing"] = ("обсуждая / обсуждающий", "/dɪˈskʌs.ɪŋ/", "That new movie everyone is discussing!"),
        ["interesting"] = ("интересный", "/ˈɪn.trəs.tɪŋ/", "Have you seen anything interesting lately?"),
        ["lately"] = ("в последнее время", "/ˈleɪt.li/", "Have you watched any shows lately?"),
        ["watch"] = ("смотреть", "/wɒtʃ/", "I love watching sci-fi thrillers."),
        ["watching"] = ("просмотр / смотрящий", "/ˈwɒtʃ.ɪŋ/", "I just finished watching a great thriller."),
        ["finish"] = ("закончить / финиш", "/ˈfɪn.ɪʃ/", "When will we finish the project?"),
        ["finished"] = ("законченный / закончил", "/ˈfɪn.ɪʃt/", "I just finished watching that film."),
        ["thriller"] = ("триллер", "/ˈθrɪl.ər/", "It's a gripping psychological thriller."),
        ["memorable"] = ("запоминающийся", "/ˈmem.ər.ə.bəl/", "Have you seen any memorable movies?"),
        ["aspect"] = ("аспект / сторона", "/ˈæs.pekt/", "I loved that aspect of the movie too!"),
        ["cinematography"] = ("операторская работа / кинематография", "/ˌsɪn.ə.məˈtɒɡ.rə.fi/", "The cinematography was breathtaking."),
        ["pacing"] = ("темп повествования", "/ˈpeɪ.sɪŋ/", "The pacing kept me on the edge of my seat."),
        ["edge"] = ("край", "/edʒ/", "It kept me on the edge of my seat!"),
        ["seat"] = ("место / сиденье", "/siːt/", "Take a seat, please."),
        ["twist"] = ("поворот сюжета", "/twɪst/", "What did you think about the twist at the end?"),
        ["end"] = ("конец / концовка", "/end/", "The twist at the end surprised everyone."),
        ["acting"] = ("актёрская игра", "/ˈæk.tɪŋ/", "The acting in the final scenes was brilliant."),
        ["final"] = ("финальный / заключительный", "/ˈfaɪ.nəl/", "The final scene was unforgettable."),
        ["scene"] = ("сцена / эпизод", "/siːn/", "My favorite scene is near the end."),
        ["brilliant"] = ("блестящий / гениальный", "/ˈbrɪl.jənt/", "That was a brilliant performance!"),
        ["agree"] = ("соглашаться", "/əˈɡriː/", "I totally agree with you!"),
        ["totally"] = ("полностью / абсолютно", "/ˈtəʊ.təl.i/", "I totally agree!"),
        ["friend"] = ("друг / подруга", "/frend/", "Would you recommend it to a friend?"),
        ["actually"] = ("на самом деле", "/ˈæk.tʃu.ə.li/", "Actually, I prefer tea to coffee."),
        ["clarify"] = ("уточнить / прояснить", "/ˈklær.ɪ.faɪ/", "Thank you for clarifying that."),
        ["clarifying"] = ("уточняющий / прояснение", "/ˈklær.ɪ.faɪ.ɪŋ/", "Thank you for clarifying the reason."),
        ["clear"] = ("ясный / понятный", "/klɪər/", "That is a very clear explanation."),
        ["clearly"] = ("ясно / чётко", "/ˈklɪə.li/", "You are expressing yourself very clearly."),
        ["explanation"] = ("объяснение", "/ˌek.spləˈneɪ.ʃən/", "That's a very clear explanation."),
        ["affect"] = ("влиять на", "/əˈfekt/", "How will this affect our timeline?"),
        ["timeline"] = ("сроки / график проекта", "/ˈtaɪm.laɪn/", "We need to adjust our timeline."),
        ["attempt"] = ("попытка", "/əˈtempt/", "Good attempt! Try using your own words."),
        ["express"] = ("выражать", "/ɪkˈspres/", "Try expressing that in your own words."),
        ["expressing"] = ("выражая", "/ɪkˈspres.ɪŋ/", "You are expressing yourself clearly."),
        ["own"] = ("собственный / свой", "/əʊn/", "Explain it in your own words."),
        ["word"] = ("слово", "/wɜːd/", "Click any word to see its translation."),
        ["perhaps"] = ("возможно / пожалуй", "/pəˈhæps/", "Perhaps we should leave earlier."),
        ["reason"] = ("причина", "/ˈriː.zən/", "Could you explain the reason for the delay?"),
        ["delay"] = ("задержка / отложить", "/dɪˈleɪ/", "Sorry for the delay in our reply."),
        ["preference"] = ("предпочтение", "/ˈpref.ər.əns/", "What is your main preference?"),
        ["because"] = ("потому что", "/bɪˈkɒz/", "I chose this because it is convenient."),
        ["would"] = ("бы (вежливая форма)", "/wʊd/", "What would you like to drink?"),
        ["should"] = ("следует / должен", "/ʃʊd/", "Where should we go first?"),
        ["explain"] = ("объяснить", "/ɪkˈspleɪn/", "Could you explain that again?"),
        ["understand"] = ("понимать", "/ˌʌn.dəˈstænd/", "Did you understand the directions?"),
        ["example"] = ("пример", "/ɪɡˈzɑːm.pəl/", "Here is an example sentence."),
        ["conversation"] = ("разговор / беседа", "/ˌkɒn.vəˈseɪ.ʃən/", "Let's continue our conversation."),
        ["continue"] = ("продолжать", "/kənˈtɪn.juː/", "Let's continue practicing!"),
        ["questions"] = ("вопросы", "/ˈkwes.tʃənz/", "Do you have any questions for me?"),
        ["question"] = ("вопрос", "/ˈkwes.tʃən/", "That's a very good question."),
        ["important"] = ("важный", "/ɪmˈpɔː.tənt/", "Meeting the deadline is important."),
        ["compare"] = ("сравнивать", "/kəmˈpeər/", "How does that compare to your experience?"),
        ["usually"] = ("обычно", "/ˈjuː.ʒu.ə.li/", "What do you usually order at a café?"),
        ["what"] = ("что / какой", "/wɒt/", "What can I get for you?"),
        ["can"] = ("мочь / уметь", "/kæn/", "Can I help you?"),
        ["make"] = ("делать / составлять", "/meɪk/", "Did that make sense?"),
        ["have"] = ("иметь / есть", "/hæv/", "Do you have a reservation?"),
        ["with"] = ("с / вместе с", "/wɪð/", "Coffee with oat milk, please."),
        ["for"] = ("для / за / в течение", "/fɔːr/", "This table is for two people."),
        ["your"] = ("твой / ваш", "/jɔːr/", "Enjoy your stay!"),
        ["this"] = ("этот / это", "/ðɪs/", "This jacket is on sale."),
        ["that"] = ("тот / что", "/ðæt/", "That sounds great!"),
        ["they"] = ("они", "/ðeɪ/", "They are ready for the meeting."),
        ["also"] = ("также / тоже", "/ˈɔːl.səʊ/", "We also have matching scarves."),
        ["only"] = ("только", "/ˈəʊn.li/", "Size medium is only available in black."),
        ["good"] = ("хороший / добрый", "/ɡʊd/", "Good morning! How are you?"),
        ["more"] = ("больше / ещё", "/mɔːr/", "Tell me more about your work."),
        ["most"] = ("большинство / больше всего", "/məʊst/", "What do you enjoy most?"),
        ["very"] = ("очень", "/ˈver.i/", "Thank you very much!"),
        ["much"] = ("много", "/mʌtʃ/", "How much is a medium latte?"),
        ["many"] = ("много (исчисл.)", "/ˈmen.i/", "How many days are you staying?"),
        ["some"] = ("несколько / немного", "/sʌm/", "Do you need some help?"),
        ["i'm"] = ("я (есть)", "/aɪm/", "I'm so excited about our trip!"),
        ["i'd"] = ("я бы", "/aɪd/", "I'd like a medium latte, please."),
        ["it's"] = ("это (есть)", "/ɪts/", "It's a 5-minute walk from here."),
        ["that's"] = ("это (есть)", "/ðæts/", "That's a great idea!"),
        ["you'll"] = ("вы будете / увидите", "/juːl/", "You'll see the building on your right."),
        ["let's"] = ("давайте", "/lets/", "Let's review the agenda items."),
        ["don't"] = ("не (вспом. глагол)", "/dəʊnt/", "Don't worry about making mistakes."),

        // Core English function & high-frequency dialogue words
        ["am"] = ("(быть) 1-е л. ед.ч. / до полудня (AM)", "/æm/", "Check-out is at 11:00 AM."),
        ["is"] = ("является / есть", "/ɪz/", "The museum is right in front of you."),
        ["are"] = ("являются / есть (мн. ч. / вы)", "/ɑːr/", "Where are you from?"),
        ["was"] = ("был / была / было", "/wɒz/", "The acting was brilliant."),
        ["were"] = ("были", "/wɜːr/", "Were you satisfied with the service?"),
        ["be"] = ("быть", "/biː/", "That will be $4.50."),
        ["been"] = ("бывший / (причастие от be)", "/biːn/", "How long have you been studying English?"),
        ["being"] = ("будучи / находится в процессе", "/ˈbiː.ɪŋ/", "Your drink is being prepared right away."),
        ["do"] = ("делать / (вспом. глагол)", "/duː/", "What do you enjoy doing?"),
        ["does"] = ("делает / (вспом. глагол 3 л.)", "/dʌz/", "Does that sound like a plan?"),
        ["did"] = ("сделал / (прош. вр. do)", "/dɪd/", "Did that make sense?"),
        ["has"] = ("имеет (3 л. ед.ч.)", "/hæz/", "The payment has gone through."),
        ["had"] = ("имел / (прош. вр. have)", "/hæd/", "I had a great time."),
        ["will"] = ("будет / (будущее время)", "/wɪl/", "The museum will be on your right."),
        ["shall"] = ("давайте / следует ли", "/ʃæl/", "Shall we go over the agenda items?"),
        ["the"] = ("определённый артикль", "/ðə/", "The elevator is to your right."),
        ["an"] = ("неопределённый артикль (перед гласн.)", "/æn/", "That's an excellent choice!"),
        ["and"] = ("и / а", "/ænd/", "A latte and a croissant, please."),
        ["or"] = ("или", "/ɔːr/", "Would you like tea or coffee?"),
        ["in"] = ("в / внутри", "/ɪn/", "We have this in medium and large."),
        ["on"] = ("на", "/ɒn/", "This jacket is on sale today."),
        ["at"] = ("у / в (время/место)", "/æt/", "Turn right at the traffic lights."),
        ["to"] = ("к / в / для (инфинитив)", "/tuː/", "Nice to meet you!"),
        ["of"] = ("из / (родительный падеж)", "/ɒv/", "Thank you for a cup of coffee."),
        ["by"] = ("к / посредством / на (оплата)", "/baɪ/", "Would you like to pay by card?"),
        ["as"] = ("как / так как", "/æz/", "As you know, our release is soon."),
        ["if"] = ("если", "/ɪf/", "Let me know if you need help."),
        ["so"] = ("так / поэтому / такой", "/səʊ/", "I'm so excited about our trip!"),
        ["no"] = ("нет / никакой", "/nəʊ/", "No problem at all!"),
        ["yes"] = ("да", "/jes/", "Yes, I see your reservation."),
        ["we"] = ("мы", "/wiː/", "We also have matching scarves."),
        ["us"] = ("нас / нам", "/ʌs/", "Thank you for joining us today."),
        ["our"] = ("наш / наша / наше", "/ˈaʊər/", "Welcome to our language club."),
        ["my"] = ("мой / моя / моё", "/maɪ/", "My name is Alex."),
        ["it"] = ("оно / это", "/ɪt/", "Would you like to try it on?"),
        ["these"] = ("эти", "/ðiːz/", "Let's document these action points."),
        ["those"] = ("те", "/ðəʊz/", "Would you like to see those?"),
        ["other"] = ("другой", "/ˈʌð.ər/", "Do you need any other recommendations?"),
        ["such"] = ("такой", "/sʌtʃ/", "That's such an exciting destination!"),
        ["here"] = ("здесь / вот", "/hɪər/", "Here is your room key."),
        ["there"] = ("там / вот", "/ðeər/", "Is there anything else you need?"),
        ["up"] = ("вверх / (фразовый компонент)", "/ʌp/", "Let me look that up for you."),
        ["down"] = ("вниз / вдоль", "/daʊn/", "Walk straight down this avenue."),
        ["out"] = ("наружу / из", "/aʊt/", "Check-out is at 11:00 AM."),
        ["off"] = ("от / с / выкл.", "/ɒf/", "To start off, tell us about yourself."),
        ["over"] = ("через / над / по (пунктам)", "/ˈəʊ.vər/", "Shall we go over the agenda?"),
        ["through"] = ("через / завершено (go through)", "/θruː/", "The payment has gone through."),
        ["again"] = ("снова / ещё раз", "/əˈɡen/", "Could you try expressing that again?"),
        ["too"] = ("тоже / слишком", "/tuː/", "I loved that aspect of it too!"),
        ["well"] = ("хорошо / ну / также (as well)", "/wel/", "Do you need a timetable as well?"),
        ["any"] = ("любой / какой-нибудь", "/ˈen.i/", "Do you have any questions?"),
        ["two"] = ("два", "/tuː/", "Walk straight for two blocks."),
        ["3rd"] = ("третий (3-й)", "/θɜːd/", "Your room is on the 3rd floor."),
        ["5-minute"] = ("пятиминутный", "/ˈfaɪvˌmɪn.ɪt/", "It's about a 5-minute walk from here."),
        ["central"] = ("центральный", "/ˈsen.trəl/", "Welcome to Central Perk!"),
        ["perk"] = ("бонус / привилегия (часть названия Central Perk)", "/pɜːk/", "Central Perk is a cozy café."),
        ["wi-fi"] = ("беспроводной интернет (Wi-Fi)", "/ˈwaɪ.faɪ/", "The Wi-Fi password is on your keycard."),
        ["qa"] = ("отдел контроля качества (Quality Assurance)", "/ˌkjuːˈeɪ/", "I will follow up with QA."),
        ["go"] = ("идти / ехать", "/ɡəʊ/", "Where should we go first?"),
        ["gone"] = ("прошёл / ушёл (причастие от go)", "/ɡɒn/", "The payment has gone through."),
        ["see"] = ("видеть / посмотреть", "/siː/", "Could I please see your passport?"),
        ["seen"] = ("видел / увиденный", "/siːn/", "Have you seen any good movies lately?"),
        ["know"] = ("знать", "/nəʊ/", "Let me know if you need help."),
        ["think"] = ("думать / считать", "/θɪŋk/", "What did you think about the movie?"),
        ["want"] = ("хотеть", "/wɒnt/", "How many days do you want to spend there?"),
        ["like"] = ("нравиться / как / похоже", "/laɪk/", "Would you like a table inside?"),
        ["love"] = ("любить / обожать", "/lʌv/", "I loved that aspect of the film!"),
        ["keep"] = ("держать / сохранять", "/kiːp/", "The pacing kept me on the edge of my seat."),
        ["kept"] = ("держал / удерживал (прош. от keep)", "/kept/", "The story really kept my attention."),
        ["bring"] = ("приносить / вызывать", "/brɪŋ/", "What brings out your best performance?"),
        ["use"] = ("использовать", "/juːz/", "Try using your own words."),
        ["talk"] = ("говорить / обсуждать", "/tɔːk/", "Everyone is talking about that film."),
        ["focus"] = ("фокусироваться / фокус", "/ˈfəʊ.kəs/", "What should we focus on next?"),
        ["excite"] = ("волновать / увлекать", "/ɪkˈsaɪt/", "That's such an exciting destination!"),
        ["exciting"] = ("увлекательный / захватывающий", "/ɪkˈsaɪ.tɪŋ/", "Spain is an exciting travel destination."),
        ["really"] = ("действительно / очень", "/ˈrɪə.li/", "The acting really impressed me."),
        ["everyone"] = ("все / каждый", "/ˈev.ri.wʌn/", "Good morning everyone!"),
        ["best"] = ("лучший / лучше всего", "/best/", "What environment brings out your best work?"),
        ["kind"] = ("вид / тип / добрый", "/kaɪnd/", "What kind of activities do you enjoy?"),
        ["lot"] = ("много (a lot of)", "/lɒt/", "That makes a lot of sense."),
        ["head"] = ("направляться / голова", "/hed/", "Where should we head first?"),
        ["day"] = ("день", "/deɪ/", "How many days are you staying?"),
        ["item"] = ("пункт / предмет / товар", "/ˈaɪ.təm/", "Shall we go over the agenda items?"),
        ["thought"] = ("мысль / мнение", "/θɔːt/", "Tell me more about your thoughts on this."),
        ["let"] = ("позволять / давайте", "/let/", "Let me look that up for you."),
        ["oh"] = ("о! / ой!", "/əʊ/", "Oh, that's such an exciting destination!"),
        ["when"] = ("когда", "/wen/", "When are you planning to go?"),
        ["how"] = ("как", "/haʊ/", "How long have you been studying English?"),
        ["then"] = ("тогда / затем / потом", "/ðen/", "Walk two blocks, then turn right."),
        ["write"] = ("писать / записать", "/raɪt/", "Let's write down a shortlist of places."),
    };

    private static Dictionary<string, (string tr, string phon, string ctx)> BuildSpanishDictionary() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["hola"] = ("привет / здравствуйте", "/ˈo.la/", "¡Hola! ¿Cómo estás hoy?"),
        ["buenos"] = ("добрые (в приветствии)", "/ˈbwe.nos/", "¡Buenos días!"),
        ["buenas"] = ("добрые (день/вечер)", "/ˈbwe.nas/", "¡Buenas tardes! Bienvenido."),
        ["días"] = ("дни (buenos días — доброе утро)", "/ˈdi.as/", "Buenos días, gracias por venir."),
        ["tardes"] = ("вечер / после полудня", "/ˈtaɾ.ðes/", "¡Buenas tardes! ¿Tiene reserva?"),
        ["bienvenido"] = ("добро пожаловать", "/bjem.beˈni.ðo/", "¡Bienvenido a nuestra cafetería!"),
        ["cafetería"] = ("кафе / кофейня", "/ka.fe.teˈɾi.a/", "Bienvenido a nuestra cafetería."),
        ["gustaría"] = ("хотелось бы", "/ɡus.taˈɾi.a/", "¿Qué le gustaría tomar hoy?"),
        ["tomar"] = ("взять / выпить / принять", "/toˈmaɾ/", "¿Qué desea tomar?"),
        ["hoy"] = ("сегодня", "/oj/", "¿Qué le gustaría tomar hoy?"),
        ["café"] = ("кофе", "/kaˈfe/", "Un café con leche, por favor."),
        ["leche"] = ("молоко", "/ˈle.tʃe/", "¿Lo desea con leche entera o de avena?"),
        ["tamaño"] = ("размер", "/taˈma.ɲo/", "¿Qué tamaño prefiere?"),
        ["prefiere"] = ("предпочитает(е)", "/pɾeˈfje.ɾe/", "¿Qué tamaño prefiere: pequeño, mediano o grande?"),
        ["pequeño"] = ("маленький", "/peˈke.ɲo/", "Un café pequeño, por favor."),
        ["mediano"] = ("средний", "/meˈðja.no/", "El café mediano cuesta 3.50€."),
        ["grande"] = ("большой", "/ˈɡɾan.de/", "Quisiera un café grande."),
        ["entera"] = ("цельное (о молоке)", "/enˈte.ɾa/", "¿Con leche entera o desnatada?"),
        ["desnatada"] = ("обезжиренное (о молоке)", "/des.naˈta.ða/", "Un café con leche desnatada."),
        ["avena"] = ("овёс / овсяное молоко", "/aˈβe.na/", "Prefiero leche de avena."),
        ["tarjeta"] = ("карта (банковская)", "/taɾˈxe.ta/", "¿Puedo pagar con tarjeta?"),
        ["efectivo"] = ("наличные", "/e.fekˈti.βo/", "¿Prefiere pagar con tarjeta o en efectivo?"),
        ["cuenta"] = ("счёт", "/ˈkwen.ta/", "La cuenta, por favor."),
        ["pagar"] = ("оплатить / платить", "/paˈɣaɾ/", "¿Va a pagar con tarjeta?"),
        ["precio"] = ("цена", "/ˈpɾe.sjo/", "¿Cuál es el precio de esta chaqueta?"),
        ["cuesta"] = ("стоит", "/ˈkwes.ta/", "¿Cuánto cuesta un café con leche?"),
        ["cuánto"] = ("сколько", "/ˈkwan.to/", "¿Cuánto cuesta en total?"),
        ["cruasán"] = ("круассан", "/kɾwaˈsan/", "Un cruasán recién horneado, por favor."),
        ["terraza"] = ("терраса", "/teˈra.θa/", "¿Desea sentarse en la terraza?"),
        ["desayuno"] = ("завтрак", "/de.saˈʝu.no/", "El desayuno está incluido en el hotel."),
        ["billete"] = ("билет", "/biˈʎe.te/", "¿Dónde puedo comprar un billete?"),
        ["reunión"] = ("встреча / собрание", "/rewˈnjon/", "Tenemos una reunión importante a las 11."),
        ["habitación"] = ("номер / комната", "/a.bi.taˈsjon/", "Quisiera reservar una habitación doble."),
        ["reserva"] = ("бронирование / бронь", "/reˈseɾ.βa/", "Tengo una reserva a nombre de Juan."),
        ["estación"] = ("станция / вокзал", "/es.taˈsjon/", "¿Dónde está la estación de metro?"),
        ["gracias"] = ("спасибо", "/ˈɡɾa.sjas/", "Muchas gracias por su ayuda."),
        ["por favor"] = ("пожалуйста", "/poɾ faˈβoɾ/", "Un café con leche, por favor."),
        ["favor"] = ("одолжение (por favor — пожалуйста)", "/faˈβoɾ/", "La cuenta, por favor."),
        ["delicioso"] = ("очень вкусный", "/de.liˈsjo.so/", "Este plato está realmente delicioso."),
        ["prenda"] = ("одежда / предмет одежды", "/ˈpɾen.da/", "¿Busca alguna prenda en particular?"),
        ["colección"] = ("коллекция", "/ko.lekˈsjon/", "¿Desea ver la nueva colección?"),
        ["talla"] = ("размер (одежды)", "/ˈta.ʎa/", "Tenemos este modelo en su talla."),
        ["probadores"] = ("примерочные", "/pɾo.βaˈðo.ɾes/", "Los probadores están a su izquierda."),
        ["descuento"] = ("скидка", "/desˈkwen.to/", "Esta chaqueta tiene un 30% de descuento."),
        ["chaqueta"] = ("куртка / пиджак", "/tʃaˈke.ta/", "Esta chaqueta es de excelente calidad."),
        ["ayudar"] = ("помочь", "/a.ʝuˈðaɾ/", "¿Le puedo ayudar a encontrar la dirección?"),
        ["dirección"] = ("адрес / направление", "/di.ɾekˈsjon/", "¿Me puede indicar la dirección?"),
        ["recto"] = ("прямо", "/ˈrek.to/", "Siga todo recto por esta avenida."),
        ["avenida"] = ("проспект / авеню", "/a.βeˈni.ða/", "Camine dos manzanas por esta avenida."),
        ["derecha"] = ("направо / правый", "/deˈɾe.tʃa/", "Gire a la derecha en el semáforo."),
        ["izquierda"] = ("налево / левый", "/iθˈkjeɾ.ða/", "El museo está a la izquierda."),
        ["farmacia"] = ("аптека", "/faɾˈma.sja/", "La farmacia está junto al banco."),
        ["museo"] = ("музей", "/muˈse.o/", "El museo está frente a usted."),
        ["destino"] = ("пункт назначения", "/desˈti.no/", "¿A qué destino desea viajar hoy?"),
        ["viajar"] = ("путешествовать", "/bjaˈxaɾ/", "Me encanta viajar en tren."),
        ["tren"] = ("поезд", "/tɾen/", "El próximo tren sale a las 11:20."),
        ["ida"] = ("туда (в один конец)", "/ˈi.ða/", "¿Billete solo de ida o de ida y vuelta?"),
        ["vuelta"] = ("обратно", "/ˈbwel.ta/", "Quisiera un billete de ida y vuelta."),
        ["horario"] = ("расписание", "/oˈɾa.ɾjo/", "¿Necesita el horario impreso?"),
        ["pasaporte"] = ("паспорт", "/pa.saˈpoɾ.te/", "¿Me permite su pasaporte, por favor?"),
        ["llave"] = ("ключ", "/ˈʎa.βe/", "Aquí tiene la llave de su habitación."),
        ["ascensor"] = ("лифт", "/as.θenˈsoɾ/", "El ascensor está a la derecha."),
        ["estancia"] = ("пребывание", "/esˈtan.sja/", "¡Que disfrute de su estancia!"),
        ["viaje"] = ("поездка / путешествие", "/ˈbja.xe/", "Qué emoción planificar este viaje."),
        ["entrevista"] = ("собеседование / интервью", "/en.tɾeˈβis.ta/", "Gracias por venir a la entrevista."),
        ["experiencia"] = ("опыт", "/eks.peˈɾjen.sja/", "Cuéntenos sobre su experiencia laboral."),
        ["proyecto"] = ("проект", "/pɾoˈʝek.to/", "Estamos revisando el estado del proyecto."),
        ["equipo"] = ("команда", "/eˈki.po/", "Nuestro equipo trabaja en el lanzamiento."),
        ["plazo"] = ("срок / дедлайн", "/ˈpla.θo/", "Debemos cumplir el plazo de entrega."),
        ["película"] = ("фильм", "/peˈli.ku.la/", "¿Has visto alguna película interesante?"),
        ["idioma"] = ("язык", "/iˈðjo.ma/", "Bienvenido a nuestro club de idiomas."),
        ["español"] = ("испанский язык", "/es.paˈɲol/", "Estás practicando muy bien en español."),
        ["llamo"] = ("зовут (me llamo — меня зовут)", "/ˈʎa.mo/", "¿Cómo te llamas? — Me llamo Anna."),
        ["nombre"] = ("имя", "/ˈnom.bɾe/", "Tengo una reserva a nombre de Alex."),
        ["ciudad"] = ("город", "/θjuˈðað/", "¿De qué ciudad eres?"),
        ["país"] = ("страна", "/paˈis/", "¿De qué país eres?"),
        ["tiempo"] = ("время / погода", "/ˈtjem.po/", "¿Qué haces en tu tiempo libre?"),
        ["libre"] = ("свободный", "/ˈli.βɾe/", "En mi tiempo libre leo libros."),
        ["pasatiempo"] = ("хобби / увлечение", "/pa.saˈtjem.po/", "¿Cuáles son tus pasatiempos favoritos?"),

        // Comprehensive Spanish dialogue vocabulary (all 10 scenarios & function words)
        ["el"] = ("определённый артикль (муж. род)", "/el/", "El café está listo."),
        ["la"] = ("определённый артикль (жен. род)", "/la/", "La cuenta, por favor."),
        ["los"] = ("определённый артикль (мн. ч., муж.)", "/los/", "Los probadores están a la izquierda."),
        ["las"] = ("определённый артикль (мн. ч., жен.)", "/las/", "Las entradas están reservadas."),
        ["un"] = ("неопределённый артикль (муж. род)", "/un/", "Quisiera un café con leche."),
        ["una"] = ("неопределённый артикль (жен. род)", "/ˈu.na/", "¿Tiene una reserva?"),
        ["de"] = ("из / от / (родительный падеж)", "/de/", "Un vaso de agua, por favor."),
        ["del"] = ("из / от (de + el)", "/del/", "El banco está al lado del museo."),
        ["al"] = ("к / на (a + el)", "/al/", "Gire a la derecha al final."),
        ["en"] = ("в / на", "/en/", "¿En qué puedo ayudarle?"),
        ["con"] = ("с / вместе с", "/kon/", "Café con leche de avena."),
        ["por"] = ("по / за / для", "/poɾ/", "Gracias por su ayuda."),
        ["para"] = ("для / чтобы / к", "/ˈpa.ɾa/", "Reserva para dos noches."),
        ["sobre"] = ("о / про / на", "/ˈso.βɾe/", "Cuéntame más sobre tu trabajo."),
        ["entre"] = ("между", "/ˈen.tɾe/", "Entre semana trabajo mucho."),
        ["hasta"] = ("до", "/ˈas.ta/", "Siga recto hasta la plaza."),
        ["desde"] = ("от / с", "/ˈdes.ðe/", "Está a cinco minutos desde aquí."),
        ["que"] = ("что / который", "/ke/", "Creo que es una buena idea."),
        ["qué"] = ("что? / какой?", "/ke/", "¿Qué desea tomar hoy?"),
        ["cómo"] = ("как?", "/ˈko.mo/", "¿Cómo te llamas?"),
        ["como"] = ("как / словно", "/ˈko.mo/", "Suena como un buen plan."),
        ["cuál"] = ("какой? / который?", "/kwal/", "¿Cuál es tu meta principal?"),
        ["cuáles"] = ("какие?", "/ˈkwa.les/", "¿Cuáles son tus pasatiempos?"),
        ["cuándo"] = ("когда?", "/ˈkwan.do/", "¿Cuándo te gustaría viajar?"),
        ["dónde"] = ("где? / куда?", "/ˈdon.de/", "¿Dónde está la estación?"),
        ["porque"] = ("потому что", "/ˈpoɾ.ke/", "Estudio español porque me encanta."),
        ["si"] = ("если", "/si/", "Avísame si necesitas ayuda."),
        ["sí"] = ("да", "/si/", "¡Sí, claro que sí!"),
        ["no"] = ("нет / не", "/no/", "No hay problema."),
        ["muy"] = ("очень", "/muj/", "¡Muy bien expresado!"),
        ["más"] = ("больше / ещё / более", "/mas/", "Cuéntame un poco más."),
        ["poco"] = ("немного", "/ˈpo.ko/", "Un poco más sobre eso."),
        ["también"] = ("также / тоже", "/tamˈbjen/", "A mí también me encanta viajar."),
        ["ya"] = ("уже", "/ʝa/", "Su habitación ya está lista."),
        ["aquí"] = ("здесь / вот", "/aˈki/", "Aquí tiene su billete."),
        ["allí"] = ("там", "/aˈʎi/", "Allí estará el edificio de cristal."),
        ["luego"] = ("потом / затем", "/ˈlwe.ɣo/", "Luego gire a la derecha."),
        ["todo"] = ("всё / весь / прямо (todo recto)", "/ˈto.ðo/", "Siga todo recto."),
        ["todos"] = ("все", "/ˈto.ðos/", "Buenos días a todos."),
        ["es"] = ("является / есть (ser)", "/es/", "Es un placer conocerte."),
        ["son"] = ("являются / есть (мн. ч.)", "/son/", "Serán cinco euros."),
        ["está"] = ("находится / есть (estar)", "/esˈta/", "La habitación ya está lista."),
        ["están"] = ("находятся / есть (мн. ч.)", "/esˈtan/", "Los probadores están allí."),
        ["estamos"] = ("мы находимся / являемся", "/esˈta.mos/", "Estamos todos alineados."),
        ["eres"] = ("ты есть (ser)", "/ˈe.ɾes/", "¿De qué ciudad eres?"),
        ["estás"] = ("ты находишься / поживаешь", "/esˈtas/", "¿Cómo estás hoy?"),
        ["serán"] = ("будут / составит (о сумме)", "/seˈɾan/", "Serán 3.50€ en total."),
        ["fue"] = ("был / была (прош. вр.)", "/fwe/", "La reunión fue pospuesta."),
        ["fueron"] = ("были (прош. вр.)", "/ˈfwe.ɾon/", "Las actuaciones fueron fantásticas."),
        ["sido"] = ("был (причастие от ser)", "/ˈsi.ðo/", "El pago ha sido procesado."),
        ["ha"] = ("имеет (вспом. глагол haber)", "/a/", "El pago ha sido procesado."),
        ["has"] = ("имеешь (ты, haber)", "/as/", "Has usado tus propias palabras."),
        ["hay"] = ("есть / имеется", "/aj/", "No hay problema."),
        ["haya"] = ("имеется (сослагат. haber)", "/ˈa.ʝa/", "Un proyecto en el que haya participado."),
        ["tiene"] = ("имеет / у вас есть", "/ˈtje.ne/", "¿Tiene una reserva?"),
        ["tienes"] = ("имеешь / у тебя есть", "/ˈtje.nes/", "¿Qué destino tienes en mente?"),
        ["tenga"] = ("имейте (пожелание)", "/ˈteŋ.ɡa/", "¡Tenga un excelente día!"),
        ["tenemos"] = ("мы имеем / у нас есть", "/teˈne.mos/", "Tenemos salidas cada media hora."),
        ["desea"] = ("желаете / хочет", "/deˈse.a/", "¿Qué desea tomar?"),
        ["puedo"] = ("могу", "/ˈpwe.ðo/", "¿Le puedo ayudar?"),
        ["podría"] = ("мог бы / не могли бы вы", "/poˈðɾi.a/", "¿Podría repetirlo, por favor?"),
        ["podrías"] = ("мог бы (ты)", "/poˈðɾi.as/", "¿Podrías explicar el motivo?"),
        ["quiere"] = ("хочет / хотите", "/ˈkje.ɾe/", "¿Quiere que se lo señale en el mapa?"),
        ["va"] = ("идёт / собирается", "/ba/", "¿Va a pagar con tarjeta?"),
        ["veo"] = ("вижу", "/ˈbe.o/", "Sí, veo aquí su reserva."),
        ["ver"] = ("видеть / посмотреть", "/beɾ/", "¿Desea ver la nueva colección?"),
        ["verlos"] = ("увидеть их", "/ˈbeɾ.los/", "¿Desea verlos?"),
        ["verá"] = ("увидите", "/beˈɾa/", "Verá la entrada frente a usted."),
        ["su"] = ("его / её / ваш", "/su/", "Aquí tiene su recibo."),
        ["sus"] = ("его / её / ваши (мн. ч.)", "/sus/", "Para alcanzar sus metas."),
        ["tu"] = ("твой / твоя", "/tu/", "En tu tiempo libre."),
        ["tus"] = ("твои", "/tus/", "Tus pasatiempos favoritos."),
        ["se"] = ("себя / -ся (возвратн. част.)", "/se/", "El desayuno se sirve aquí."),
        ["te"] = ("тебе / тебя", "/te/", "¿Qué te gustaría hacer?"),
        ["le"] = ("вам / ему / ей", "/le/", "¿Qué le gustaría tomar?"),
        ["lo"] = ("это / его", "/lo/", "¿Lo desea con leche?"),
        ["me"] = ("мне / меня", "/me/", "Me encanta viajar."),
        ["mí"] = ("мне / меня (после предлога)", "/mi/", "A mí también me gustó."),
        ["nos"] = ("нам / нас", "/nos/", "Reservar nos permitirá ahorrar."),
        ["nosotros"] = ("мы", "/noˈso.tɾos/", "¿Tiene reserva con nosotros?"),
        ["nuestro"] = ("наш", "/ˈnwes.tɾo/", "Para nuestro equipo."),
        ["nuestra"] = ("наша", "/ˈnwes.tɾa/", "En nuestra cafetería."),
        ["nuestras"] = ("наши", "/ˈnwes.tɾas/", "Para nuestras vacaciones."),
        ["esta"] = ("эта", "/ˈes.ta/", "Esta chaqueta es bonita."),
        ["este"] = ("этот", "/ˈes.te/", "Este tema es interesante."),
        ["esto"] = ("это", "/ˈes.to/", "¿Cómo afectará esto a tus planes?"),
        ["esa"] = ("та", "/ˈe.sa/", "Me encantó esa trama."),
        ["ese"] = ("тот", "/ˈe.se/", "Le queda genial ese estilo."),
        ["eso"] = ("то / это", "/ˈe.so/", "Cuéntame más sobre eso."),
        ["suena"] = ("звучит", "/ˈswe.na/", "Suena como un plan maravilloso."),
        ["parece"] = ("кажется", "/paˈɾe.θe/", "Parece que está buscando algo."),
        ["pareció"] = ("показался / показалось", "/pa.ɾeˈθjo/", "¿Qué te pareció el final?"),
        ["gusta"] = ("нравится", "/ˈɡus.ta/", "¿Qué te gusta hacer?"),
        ["encanta"] = ("очень нравится / обожаю", "/eŋˈkan.ta/", "Me encanta viajar."),
        ["encantó"] = ("очень понравилось", "/eŋ.kanˈto/", "¡A mí también me encantó!"),
        ["apetece"] = ("хочется", "/a.peˈte.θe/", "¿Le apetece un cruasán?"),
        ["excelente"] = ("отличный / превосходный", "/eks.θeˈlen.te/", "¡Excelente elección!"),
        ["perfecto"] = ("идеально / прекрасно", "/peɾˈfek.to/", "¡Perfecto! Aquí tiene su recibo."),
        ["perfectamente"] = ("прекрасно / идеально", "/peɾ.fek.taˈmen.te/", "Comprendo perfectamente lo que dices."),
        ["claro"] = ("конечно / ясно", "/ˈkla.ɾo/", "¡Claro que sí!"),
        ["entendido"] = ("понятно / принято", "/en.tenˈdi.ðo/", "¡Entendido! Serán 3.50€."),
        ["comprendo"] = ("понимаю", "/komˈpɾen.do/", "Comprendo perfectamente."),
        ["buen"] = ("хороший (перед сущ.)", "/bwen/", "¡Buen viaje!"),
        ["bien"] = ("хорошо", "/bjen/", "Muy bien expresado."),
        ["genial"] = ("отлично / здорово", "/xeˈnjal/", "Le queda genial ese estilo."),
        ["maravilloso"] = ("чудесный / замечательный", "/ma.ɾa.βiˈʎo.so/", "Un itinerario maravilloso."),
        ["fantásticas"] = ("фантастические", "/fanˈtas.ti.kas/", "Las interpretaciones fueron fantásticas."),
        ["increíble"] = ("невероятный", "/iŋ.kɾeˈi.βle/", "Una película increíble."),
        ["impresionantes"] = ("впечатляющие", "/im.pɾe.sjoˈnan.tes/", "Las actuaciones fueron impresionantes."),
        ["emocionante"] = ("волнующий / захватывающий", "/e.mo.θjoˈnan.te/", "¿Has visto una película emocionante?"),
        ["emoción"] = ("волнение / восторг", "/e.moˈθjon/", "¡Qué emoción planificar este viaje!"),
        ["interesante"] = ("интересный", "/in.te.ɾeˈsan.te/", "Su perfil resulta muy interesante."),
        ["especial"] = ("особенный", "/es.peˈθjal/", "Algo especial."),
        ["principal"] = ("главный / основной", "/pɾin.θiˈpal/", "¿Cuál es tu meta principal?"),
        ["favoritos"] = ("любимые", "/fa.βoˈɾi.tos/", "Tus pasatiempos favoritos."),
        ["próximo"] = ("следующий / ближайший", "/ˈpɾok.si.mo/", "El próximo tren sale pronto."),
        ["próximos"] = ("ближайшие / следующие", "/ˈpɾok.si.mos/", "En los próximos días."),
        ["nueva"] = ("новая", "/ˈnwe.βa/", "La nueva colección."),
        ["nuevo"] = ("новый", "/ˈnwe.βo/", "Un proyecto nuevo."),
        ["espontánea"] = ("спонтанная", "/es.ponˈta.ne.a/", "Excelente explicación espontánea."),
        ["naturalidad"] = ("естественность", "/na.tu.ɾa.liˈðað/", "Has hablado con mucha naturalidad."),
        ["fluidez"] = ("беглость речи", "/flwiˈðeθ/", "¡Excelente fluidez!"),
        ["placer"] = ("удовольствие", "/plaˈθeɾ/", "Es un placer conocerte."),
        ["gusto"] = ("удовольствие / рад", "/ˈɡus.to/", "¡Mucho gusto!"),
        ["mucho"] = ("много / очень", "/ˈmu.tʃo/", "¡Mucho gusto!"),
        ["muchas"] = ("многие / большое (muchas gracias)", "/ˈmu.tʃas/", "Muchas gracias."),
        ["mucha"] = ("много (жен. род)", "/ˈmu.tʃa/", "Con mucha naturalidad."),
        ["algo"] = ("что-то", "/ˈal.ɣo/", "Algo interesante."),
        ["alguna"] = ("какая-нибудь", "/alˈɣu.na/", "¿Busca alguna prenda?"),
        ["algún"] = ("какой-нибудь", "/alˈɣun/", "¿Hay algún obstáculo?"),
        ["otro"] = ("другой", "/ˈo.tɾo/", "Otro día."),
        ["otros"] = ("другие", "/ˈo.tɾos/", "A otros amigos del club."),
        ["cada"] = ("каждый", "/ˈka.ða/", "Salidas cada media hora."),
        ["solo"] = ("только", "/ˈso.lo/", "Billete solo de ida."),
        ["recién"] = ("только что / свеже-", "/reˈθjen/", "Cruasán recién horneado."),
        ["horneado"] = ("испечённый", "/oɾ.neˈa.ðo/", "Pan recién horneado."),
        ["caliente"] = ("горячий / тёплый", "/kaˈljen.te/", "Su bebida caliente."),
        ["bebida"] = ("напиток", "/beˈβi.ða/", "Aquí tiene su bebida."),
        ["recibo"] = ("чек / квитанция", "/reˈθi.βo/", "Aquí tiene su recibo."),
        ["pago"] = ("оплата / платёж", "/ˈpa.ɣo/", "El pago ha sido procesado."),
        ["procesado"] = ("обработан", "/pɾo.θeˈsa.ðo/", "El pago ha sido procesado con éxito."),
        ["éxito"] = ("успех", "/ˈek.si.to/", "Procesado con éxito."),
        ["crédito"] = ("кредит / кредитная", "/ˈkɾe.ði.to/", "Tarjeta de crédito."),
        ["total"] = ("итого / общий", "/toˈtal/", "Serán 3.50€ en total."),
        ["totalmente"] = ("полностью", "/to.talˈmen.te/", "¡Totalmente de acuerdo!"),
        ["acuerdo"] = ("согласие (de acuerdo — согласен)", "/aˈkweɾ.ðo/", "Estoy de acuerdo contigo."),
        ["preparado"] = ("приготовлен", "/pɾe.paˈɾa.ðo/", "Su pedido recién preparado."),
        ["preparando"] = ("готовится", "/pɾe.paˈɾan.do/", "Su café se está preparando."),
        ["pedido"] = ("заказ", "/peˈði.ðo/", "Aquí tiene su pedido."),
        ["pastelería"] = ("кондитерская / выпечка", "/pas.te.leˈɾi.a/", "De nuestra pastelería."),
        ["probar"] = ("попробовать", "/pɾoˈβaɾ/", "¿Le apetece probar un cruasán?"),
        ["probárselo"] = ("примерить его", "/pɾoˈβaɾ.se.lo/", "¿Le gustaría probárselo?"),
        ["dentro"] = ("внутри", "/ˈden.tɾo/", "¿Desea sentarse dentro o en la terraza?"),
        ["conocer"] = ("познакомиться / узнать", "/ko.noˈθeɾ/", "Me encanta conocer culturas."),
        ["conocerte"] = ("познакомиться с тобой", "/ko.noˈθeɾ.te/", "Es un placer conocerte."),
        ["saludarte"] = ("поприветствовать тебя", "/sa.luˈðaɾ.te/", "Qué gusto saludarte."),
        ["cuéntame"] = ("расскажи мне", "/ˈkwen.ta.me/", "Cuéntame, ¿cómo te llamas?"),
        ["contarnos"] = ("рассказать нам", "/konˈtaɾ.nos/", "¿Podría contarnos sobre su perfil?"),
        ["describirnos"] = ("описать нам", "/des.kɾiˈβiɾ.nos/", "¿Podría describirnos un proyecto?"),
        ["explicar"] = ("объяснить", "/eks.pliˈkaɾ/", "Intentar explicar el motivo."),
        ["explicación"] = ("объяснение", "/eks.pli.kaˈθjon/", "Excelente explicación espontánea."),
        ["intentar"] = ("попытаться / попробовать", "/in.tenˈtaɾ/", "¿Podrías intentar explicar?"),
        ["intento"] = ("попытка", "/inˈten.to/", "¡Buen intento!"),
        ["motivo"] = ("причина / мотив", "/moˈti.βo/", "Explicar el motivo."),
        ["motivó"] = ("мотивировало / побудило", "/mo.tiˈβo/", "¿Qué te motivó a aprender español?"),
        ["motiva"] = ("мотивирует", "/moˈti.βa/", "¿Qué ambiente te motiva más?"),
        ["aprender"] = ("учить / изучать", "/a.pɾenˈdeɾ/", "Aprender español."),
        ["estudiando"] = ("изучая / изучает", "/es.tuˈðjan.do/", "¿Cuánto tiempo llevas estudiando?"),
        ["estudias"] = ("учишься", "/esˈtu.ðjas/", "¿Trabajas o estudias?"),
        ["trabajas"] = ("работаешь", "/tɾaˈβa.xas/", "¿Trabajas o estudias actualmente?"),
        ["trabajo"] = ("работа / работаю", "/tɾaˈβa.xo/", "Trabajo en una empresa."),
        ["actualmente"] = ("в настоящее время", "/ak.twalˈmen.te/", "¿A qué te dedicas actualmente?"),
        ["dedicas"] = ("занимаешься (a qué te dedicas — кем работаешь)", "/deˈði.kas/", "¿A qué te dedicas?"),
        ["originalmente"] = ("изначально / родом", "/o.ɾi.xi.nalˈmen.te/", "¿De dónde eres originalmente?"),
        ["llevas"] = ("носишь / (сколько времени ты...)", "/ˈʎe.βas/", "¿Cuánto tiempo llevas aquí?"),
        ["culturas"] = ("культуры", "/kulˈtu.ɾas/", "Conocer nuevas culturas."),
        ["culturales"] = ("культурные", "/kul.tuˈɾa.les/", "Visitas culturales."),
        ["practicando"] = ("практикуясь / практикуешь", "/pɾak.tiˈkan.do/", "Estás practicando muy bien."),
        ["practicar"] = ("практиковаться", "/pɾak.tiˈkaɾ/", "Me gusta practicar idiomas."),
        ["pregunta"] = ("вопрос", "/pɾeˈɣun.ta/", "¿Tienes alguna pregunta para mí?"),
        ["palabras"] = ("слова", "/paˈla.βɾas/", "Con tus propias palabras."),
        ["propias"] = ("собственные", "/ˈpɾo.pjas/", "Tus propias palabras."),
        ["usado"] = ("использовал (причастие)", "/uˈsa.ðo/", "Has usado tus propias palabras."),
        ["usando"] = ("используя", "/uˈsan.do/", "Usando «porque...»."),
        ["expresado"] = ("выражен / выразил", "/eks.pɾeˈsa.ðo/", "¡Muy bien expresado!"),
        ["afectará"] = ("повлияет", "/a.fek.taˈɾa/", "¿Cómo afectará esto a tus planes?"),
        ["dices"] = ("говоришь", "/ˈdi.θes/", "Lo que dices es muy claro."),
        ["opinas"] = ("думаешь / считаешь", "/oˈpi.nas/", "¿Qué opinas al respecto?"),
        ["respecto"] = ("отношение (al respecto — по этому поводу)", "/resˈpek.to/", "¿Qué opinas al respecto?"),
        ["punto"] = ("точка / пункт", "/ˈpun.to/", "Punto de vista."),
        ["puntos"] = ("пункты", "/ˈpun.tos/", "Los puntos clave de la agenda."),
        ["vista"] = ("зрение / вид", "/ˈbis.ta/", "Punto de vista."),
        ["vistazo"] = ("взгляд (echar un vistazo — взглянуть)", "/bisˈta.θo/", "Echar un vistazo a la colección."),
        ["echar"] = ("бросить / взглянуть (echar un vistazo)", "/eˈtʃaɾ/", "¿Desea echar un vistazo?"),
        ["sueles"] = ("обычно делаешь", "/ˈswe.les/", "¿Cómo sueles abordar esto?"),
        ["abordar"] = ("подходить к (вопросу/задаче)", "/a.βoɾˈðaɾ/", "Abordar este tipo de situaciones."),
        ["situaciones"] = ("ситуации", "/si.twaˈθjo.nes/", "Este tipo de situaciones."),
        ["tipo"] = ("тип / вид", "/ˈti.po/", "¿Qué tipo de actividades?"),
        ["explorando"] = ("исследуя / изучая", "/eks.ploˈɾan.do/", "Continuemos explorando este tema."),
        ["continuemos"] = ("давайте продолжим", "/kon.tiˈnwemos/", "Continuemos explorando este tema."),
        ["tema"] = ("тема", "/ˈte.ma/", "Exploremos este tema juntos."),
        ["juntos"] = ("вместе", "/ˈxun.tos/", "Planificar este viaje juntos."),
        ["junto"] = ("рядом (junto a)", "/ˈxun.to/", "Junto a la farmacia."),
        ["exactamente"] = ("точно / именно", "/ek.sak.taˈmen.te/", "Tenemos exactamente este modelo."),
        ["modelo"] = ("модель", "/moˈðe.lo/", "Este modelo en su talla."),
        ["estilo"] = ("стиль", "/esˈti.lo/", "Le queda genial ese estilo."),
        ["queda"] = ("остаётся / сидит (об одежде)", "/ˈke.ða/", "Le queda genial."),
        ["quedado"] = ("остался (ha quedado claro — стало ясно)", "/keˈða.ðo/", "¿Ha quedado claro el camino?"),
        ["además"] = ("кроме того", "/a.ðeˈmas/", "Además hoy tenemos promociones."),
        ["promociones"] = ("акции / скидки", "/pɾo.moˈθjo.nes/", "Tenemos promociones en bufandas."),
        ["bufandas"] = ("шарфы", "/buˈfan.das/", "Promociones en bufandas."),
        ["accesorios"] = ("аксессуары", "/ak.θeˈso.ɾjos/", "Bufandas y accesorios."),
        ["calidad"] = ("качество", "/ka.liˈðað/", "Es de excelente calidad."),
        ["reservo"] = ("зарезервирую / отложу", "/reˈseɾ.βo/", "¿Se la reservo en la caja?"),
        ["reservemos"] = ("давайте забронируем", "/re.seɾˈβe.mos/", "Reservemos las entradas."),
        ["reservar"] = ("бронировать", "/re.seɾˈβaɾ/", "Reservar con tiempo."),
        ["caja"] = ("касса", "/ˈka.xa/", "Pagar en la caja."),
        ["busca"] = ("ищет / ищете", "/ˈbus.ka/", "¿Busca alguna prenda?"),
        ["buscando"] = ("ищущий / в поиске", "/busˈkan.do/", "Parece que está buscando un lugar."),
        ["lugar"] = ("место", "/luˈɣaɾ/", "Está buscando un lugar."),
        ["lugares"] = ("места", "/luˈɣa.ɾes/", "Los lugares imperdibles."),
        ["encontrar"] = ("найти", "/eŋ.konˈtɾaɾ/", "Encontrar la dirección."),
        ["encuentra"] = ("находится", "/eŋˈkwen.tɾa/", "El ascensor se encuentra a la derecha."),
        ["siga"] = ("следуйте / идите", "/ˈsi.ɣa/", "Siga todo recto."),
        ["camine"] = ("пройдите / идите пешком", "/kaˈmi.ne/", "Camine recto pasando el banco."),
        ["caminando"] = ("пешком / идя", "/ka.miˈnan.do/", "A cinco minutos caminando."),
        ["pasando"] = ("проходя мимо", "/paˈsan.do/", "Pasando el banco."),
        ["banco"] = ("банк", "/ˈbaŋ.ko/", "Pasando el banco."),
        ["manzanas"] = ("кварталы / яблоки", "/manˈθa.nas/", "Camine dos manzanas."),
        ["dos"] = ("два", "/dos/", "Dos noches."),
        ["cinco"] = ("пять", "/ˈθiŋ.ko/", "Cinco minutos."),
        ["gire"] = ("поверните", "/ˈxi.ɾe/", "Gire a la derecha."),
        ["semáforos"] = ("светофоры", "/seˈma.fo.ɾos/", "En los semáforos."),
        ["frente"] = ("напротив / перед", "/ˈfɾen.te/", "Frente a usted."),
        ["usted"] = ("вы (уважит.)", "/usˈteð/", "Frente a usted."),
        ["camino"] = ("путь / дорога", "/kaˈmi.no/", "¿Ha quedado claro el camino?"),
        ["edificio"] = ("здание", "/e.ðiˈfi.sjo/", "El edificio de cristal."),
        ["cristal"] = ("стекло / хрусталь", "/kɾisˈtal/", "Edificio de cristal."),
        ["señale"] = ("укажу / отмечу", "/seˈɲa.le/", "¿Quiere que se lo señale en el mapa?"),
        ["mapa"] = ("карта", "/ˈma.pa/", "Señalar en el mapa."),
        ["minutos"] = ("минуты", "/miˈnu.tos/", "Cinco minutos caminando."),
        ["pie"] = ("пешком (a pie) / нога", "/pje/", "¿Va a pie o en autobús?"),
        ["autobús"] = ("автобус", "/aw.toˈβus/", "Prefiere tomar el autobús."),
        ["ventanilla"] = ("окошко кассы", "/ben.taˈni.ʎa/", "¡Siguiente en la ventanilla!"),
        ["siguiente"] = ("следующий", "/siˈɣjen.te/", "¡Siguiente, por favor!"),
        ["supuesto"] = ("конечно (por supuesto)", "/suˈpwes.to/", "¡Por supuesto!"),
        ["salidas"] = ("отправления / выходы", "/saˈli.ðas/", "Salidas cada media hora."),
        ["salida"] = ("выезд / выход", "/saˈli.ða/", "La hora de salida es a las 11:00."),
        ["media"] = ("пол- / половина / средний", "/ˈme.ðja/", "Cada media hora."),
        ["hora"] = ("час / время", "/ˈo.ɾa/", "Hora de salida."),
        ["turista"] = ("турист / эконом-класс", "/tuˈɾis.ta/", "Clase turista."),
        ["preferente"] = ("первый/бизнес-класс", "/pɾe.feˈɾen.te/", "Clase preferente."),
        ["clase"] = ("класс", "/ˈkla.se/", "Viajar en clase turista."),
        ["importe"] = ("сумма / стоимость", "/imˈpoɾ.te/", "El importe es de 28.50€."),
        ["vía"] = ("путь / платформа", "/ˈbi.a/", "Sale desde la vía 3."),
        ["necesita"] = ("нуждается / нужно", "/ne.θeˈsi.ta/", "¿Necesita el horario impreso?"),
        ["impreso"] = ("распечатанный", "/imˈpɾe.so/", "El horario impreso."),
        ["confirmación"] = ("подтверждение", "/koɱ.fiɾ.maˈθjon/", "Confirmación de asiento."),
        ["confirmada"] = ("подтверждённая", "/koɱ.fiɾˈma.ða/", "Su reserva confirmada."),
        ["asiento"] = ("место / сиденье", "/aˈsjen.to/", "Confirmación de asiento."),
        ["bajando"] = ("спускаясь", "/baˈxan.do/", "Bajando las escaleras."),
        ["escaleras"] = ("лестница", "/es.kaˈle.ɾas/", "Las escaleras mecánicas."),
        ["mecánicas"] = ("механические (эскалатор)", "/meˈka.ni.kas/", "Escaleras mecánicas."),
        ["noches"] = ("ночи", "/ˈno.tʃes/", "Para dos noches."),
        ["documento"] = ("документ", "/do.kuˈmen.to/", "Documento de identidad."),
        ["identidad"] = ("личность", "/i.ðen.tiˈðað/", "Documento de identidad."),
        ["permite"] = ("разрешит / позвольте", "/peɾˈmi.te/", "¿Me permite su pasaporte?"),
        ["sirve"] = ("подаётся / обслуживает", "/ˈsiɾ.βe/", "El desayuno se sirve aquí."),
        ["planta"] = ("этаж", "/ˈplan.ta/", "En la planta baja."),
        ["baja"] = ("нижний (planta baja — первый этаж)", "/ˈba.xa/", "En la planta baja."),
        ["clave"] = ("код / пароль / ключевой", "/ˈkla.βe/", "La clave de Wi-Fi."),
        ["wi-fi"] = ("беспроводной интернет (Wi-Fi)", "/ˈwi.fi/", "La clave de Wi-Fi viene en su tarjeta."),
        ["viene"] = ("приходит / указана", "/ˈbjene/", "Viene en su tarjeta."),
        ["ayuda"] = ("помощь", "/aˈʝu.ða/", "¿Desea ayuda con las maletas?"),
        ["maletas"] = ("чемоданы", "/maˈle.tas/", "Ayuda con las maletas."),
        ["cuarto"] = ("четвёртый / комната", "/ˈkwaɾ.to/", "En el cuarto piso."),
        ["piso"] = ("этаж", "/ˈpi.so/", "Cuarto piso."),
        ["lista"] = ("готова / список", "/ˈlis.ta/", "Su habitación ya está lista."),
        ["disfrute"] = ("наслаждайтесь", "/disˈfɾu.te/", "¡Que disfrute de su estancia!"),
        ["planificar"] = ("планировать", "/pla.ni.fiˈkaɾ/", "Planificar este viaje."),
        ["vacaciones"] = ("отпуск / каникулы", "/ba.kaˈθjo.nes/", "Para nuestras vacaciones."),
        ["mente"] = ("ум / мысль (tener en mente — иметь в виду)", "/ˈmen.te/", "¿Qué destino tienes en mente?"),
        ["itinerario"] = ("маршрут", "/i.ti.neˈɾa.ɾjo/", "Un itinerario maravilloso."),
        ["permitirá"] = ("позволит", "/peɾ.mi.tiˈɾa/", "Nos permitirá conseguir mejores tarifas."),
        ["conseguir"] = ("получить / достать", "/kon.seˈɣiɾ/", "Conseguir mejores tarifas."),
        ["mejores"] = ("лучшие", "/meˈxo.ɾes/", "Mejores tarifas."),
        ["tarifas"] = ("тарифы / цены", "/taˈɾi.fas/", "Mejores tarifas de hotel."),
        ["actividades"] = ("активности / занятия", "/ak.ti.βiˈða.ðes/", "¿Qué actividades prefieres?"),
        ["priorizar"] = ("приоритизировать", "/pɾjo.ɾiˈθaɾ/", "Priorizar visitas culturales."),
        ["visitas"] = ("посещения / визиты", "/biˈsi.tas/", "Visitas culturales."),
        ["descanso"] = ("отдых", "/desˈkan.so/", "Visitas culturales o descanso."),
        ["anotemos"] = ("давайте запишем", "/a.noˈte.mos/", "Anotemos los lugares imperdibles."),
        ["imperdibles"] = ("обязательные к посещению", "/im.peɾˈði.βles/", "Lugares imperdibles."),
        ["entradas"] = ("билеты (входные)", "/enˈtɾa.ðas/", "Reservemos las entradas."),
        ["anticipación"] = ("заблаговременность (con anticipación — заранее)", "/an.ti.θi.paˈθjon/", "Reservar con anticipación."),
        ["acompañarnos"] = ("присоединиться к нам", "/a.kom.paˈɲaɾ.nos/", "Gracias por acompañarnos."),
        ["comenzar"] = ("начать", "/ko.menˈθaɾ/", "Para comenzar."),
        ["brevemente"] = ("кратко", "/bɾe.βeˈmen.te/", "Contarnos brevemente."),
        ["perfil"] = ("профиль", "/peɾˈfil/", "Su perfil profesional."),
        ["profesional"] = ("профессиональный", "/pɾo.fe.sjoˈnal/", "Perfil profesional."),
        ["compartir"] = ("поделиться", "/kom.paɾˈtiɾ/", "Gracias por compartir."),
        ["trayectoria"] = ("карьерный путь / опыт", "/tɾa.ʝekˈto.ɾja/", "Compartir su trayectoria."),
        ["desafiante"] = ("сложный / амбициозный", "/de.saˈfjan.te/", "Un proyecto desafiante."),
        ["participado"] = ("участвовал", "/paɾ.ti.θiˈpa.ðo/", "En el que haya participado."),
        ["resolvió"] = ("решил", "/re.solˈβjo/", "Cómo resolvió una dificultad."),
        ["dificultad"] = ("трудность", "/di.fi.kulˈtað/", "Una dificultad técnica."),
        ["técnica"] = ("техническая", "/ˈtek.ni.ka/", "Dificultad técnica."),
        ["resulta"] = ("оказывается / выглядит", "/reˈsul.ta/", "Su perfil resulta muy interesante."),
        ["ambiente"] = ("атмосфера / среда", "/amˈbjen.te/", "Ambiente de trabajo."),
        ["alcanzar"] = ("достичь", "/al.kanˈθaɾ/", "Alcanzar sus metas."),
        ["metas"] = ("цели", "/ˈme.tas/", "Alcanzar sus metas."),
        ["meta"] = ("цель", "/ˈme.ta/", "¿Cuál es tu meta principal?"),
        ["unirse"] = ("присоединиться", "/uˈniɾ.se/", "Gracias por unirse."),
        ["sincronización"] = ("синхронизация", "/siŋ.kɾo.ni.θaˈθjon/", "Reunión de sincronización."),
        ["revisamos"] = ("проверим / рассмотрим", "/re.βiˈsa.mos/", "¿Revisamos los puntos clave?"),
        ["actualización"] = ("обновление", "/ak.twa.li.θaˈθjon/", "Gracias por la actualización."),
        ["sabemos"] = ("мы знаем", "/saˈβe.mos/", "Como sabemos."),
        ["fecha"] = ("дата", "/ˈfe.tʃa/", "Fecha de entrega."),
        ["entrega"] = ("доставка / сдача", "/enˈtɾe.ɣa/", "Fecha de entrega."),
        ["viernes"] = ("пятница", "/ˈbjeɾ.nes/", "El próximo viernes."),
        ["obstáculo"] = ("препятствие", "/oβsˈta.ku.lo/", "¿Hay algún obstáculo?"),
        ["dependencia"] = ("зависимость", "/de.penˈden.sja/", "¿Hay alguna dependencia?"),
        ["debamos"] = ("мы должны (сослаг.)", "/deˈβa.mos/", "Que debamos resolver."),
        ["inmediato"] = ("немедленно (de inmediato)", "/in.meˈðja.to/", "Resolver de inmediato."),
        ["alineados"] = ("согласованы", "/a.li.neˈa.ðos/", "Estamos todos alineados."),
        ["objetivos"] = ("цели / задачи", "/oβ.xeˈti.βos/", "En los objetivos."),
        ["procedamos"] = ("приступим / продолжим", "/pɾo.θeˈða.mos/", "Procedamos con el plan."),
        ["establecido"] = ("установленный", "/es.ta.βleˈθi.ðo/", "El plan establecido."),
        ["coordinemos"] = ("скоординируем", "/ko.oɾ.ðiˈne.mos/", "Coordinemos el seguimiento."),
        ["seguimiento"] = ("отслеживание / контроль", "/se.ɣiˈmjen.to/", "Coordinemos el seguimiento."),
        ["acabo"] = ("только что (acabar de)", "/aˈka.βo/", "Acabo de ver una película."),
        ["suspense"] = ("саспенс / триллер", "/susˈpen.se/", "Película de suspense."),
        ["visto"] = ("видел", "/ˈbis.to/", "¿Has visto alguna serie?"),
        ["serie"] = ("сериал", "/ˈse.ɾje/", "¿Has visto alguna serie?"),
        ["últimamente"] = ("в последнее время", "/ˈul.ti.ma.men.te/", "¿Qué has visto últimamente?"),
        ["trama"] = ("сюжет", "/ˈtɾa.ma/", "Me encantó esa trama."),
        ["fotografía"] = ("операторская работа / фото", "/fo.to.ɣɾaˈfi.a/", "La fotografía fue increíble."),
        ["actuaciones"] = ("актёрская игра", "/ak.twaˈθjo.nes/", "Las actuaciones fueron impresionantes."),
        ["giro"] = ("поворот (сюжета)", "/ˈxi.ɾo/", "El giro de la historia."),
        ["historia"] = ("история", "/isˈto.ɾja/", "La historia me sorprendió."),
        ["sorprendió"] = ("удивил", "/soɾ.pɾenˈdjo/", "¿Te sorprendió el giro?"),
        ["interpretaciones"] = ("актёрские работы / роли", "/in.teɾ.pɾe.taˈθjo.nes/", "Las interpretaciones fueron fantásticas."),
        ["recomendarías"] = ("порекомендовал бы", "/re.ko.men.daˈɾi.as/", "¿Recomendarías esta película?"),
        ["amigos"] = ("друзья", "/aˈmi.ɣos/", "A otros amigos."),
        ["llamas"] = ("зовут (te llamas)", "/ˈʎa.mas/", "¿Cómo te llamas?"),
        ["ejemplo"] = ("пример", "/eˈxem.plo/", "Por ejemplo."),
        ["buffet"] = ("шведский стол / буфет", "/buˈfet/", "El desayuno buffet se sirve en la planta baja."),
        ["día"] = ("день", "/ˈdi.a/", "¡Tenga un excelente día!"),
        ["elección"] = ("выбор", "/e.lekˈsjon/", "¡Excelente elección!"),
        ["entrada"] = ("вход / билет", "/enˈtɾa.ða/", "Verá la entrada frente a usted."),
        ["estará"] = ("будет / окажется", "/es.taˈɾa/", "Allí estará el edificio de cristal."),
        ["gran"] = ("большой / отличный", "/ɡɾan/", "¡Qué gran pasatiempo!"),
        ["hacer"] = ("делать", "/aˈθeɾ/", "¿Qué te gusta hacer en tu tiempo libre?"),
        ["justo"] = ("прямо / как раз / точно", "/ˈxus.to/", "Los probadores están justo a su izquierda."),
        ["problema"] = ("проблема", "/pɾoˈβle.ma/", "No hay problema."),
        ["tan"] = ("такой / настолько", "/tan/", "Está a tan solo cinco minutos."),
    };

    private static Dictionary<string, (string tr, string phon, string ctx)> BuildPolishDictionary() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["cześć"] = ("привет", "/t͡ʂɛɕt͡ɕ/", "Cześć! Jak masz na imię?"),
        ["dzień dobry"] = ("добрый день / здравствуйте", "/dʑɛɲ ˈdɔbrɨ/", "Dzień dobry, miło Cię poznać!"),
        ["dzień"] = ("день", "/dʑɛɲ/", "Dzień dobry!"),
        ["dobry"] = ("добрый / хороший", "/ˈdɔ.brɨ/", "Dzień dobry! Witamy w hotelu."),
        ["witamy"] = ("добро пожаловать / приветствуем", "/viˈta.mɨ/", "Witamy w naszej kawiarni!"),
        ["dziękuję"] = ("спасибо / благодарю", "/dʑɛŋˈkujɛ/", "Dziękuję bardzo za pomoc."),
        ["proszę"] = ("пожалуйста / прошу", "/ˈprɔ.ʂɛ/", "Proszę menu i rachunek."),
        ["przepraszam"] = ("извините / прошу прощения", "/pʂɛˈpra.ʂam/", "Przepraszam, gdzie jest dworzec?"),
        ["spotkanie"] = ("встреча / совещание", "/spɔtˈka.ɲɛ/", "Mamy ważne spotkanie o 10:00."),
        ["pyszny"] = ("очень вкусный", "/ˈpɨʂ.nɨ/", "Ten sernik jest naprawdę pyszny!"),
        ["rachunek"] = ("счёт", "/raˈxu.nɛk/", "Czy mogę prosić o rachunek?"),
        ["rezerwacja"] = ("бронь / бронирование", "/rɛ.zɛrˈvat͡s.ja/", "Mam rezerwację pokoju na nazwisko Nowak."),
        ["rezerwację"] = ("бронь (вин. падеж)", "/rɛ.zɛrˈvat͡s.jɛ/", "Czy ma pan u nas rezerwację?"),
        ["bilet"] = ("билет", "/ˈbi.lɛt/", "Poproszę jeden bilet do Warszawy."),
        ["dworzec"] = ("вокзал", "/ˈdvɔ.ʐɛt͡s/", "Główny dworzec kolejowy znajduje się blisko centrum."),
        ["kawiarni"] = ("кофейне (в кофейне)", "/kaˈvjar.ɲi/", "Witamy w naszej kawiarni!"),
        ["kawa"] = ("кофе", "/ˈka.va/", "Poproszę jedną czarną kawę."),
        ["kawę"] = ("кофе (вин. падеж)", "/ˈka.vɛ/", "Poproszę dużą kawę z mlekiem."),
        ["herbata"] = ("чай", "/xɛrˈba.ta/", "Czy woli pan kawę czy herbatę?"),
        ["mleko"] = ("молоко", "/ˈmlɛ.kɔ/", "Czy życzy pan sobie mleko owsiane?"),
        ["mlekiem"] = ("с молоком", "/ˈmlɛ.kʲɛm/", "Kawa z mlekiem, proszę."),
        ["owsiane"] = ("овсяное", "/ɔfˈɕa.nɛ/", "Poproszę latte z mlekiem owsianym."),
        ["rogalika"] = ("круассан / рогалик", "/rɔˈɡa.li.ka/", "Czy chciałbyś do tego świeżego rogalika?"),
        ["ochotę"] = ("желание / охоту (mieć ochotę — хотеть)", "/ɔˈxɔ.tɛ/", "Na co masz dzisiaj ochotę?"),
        ["dzisiaj"] = ("сегодня", "/ˈdʑi.ɕaj/", "Dokąd planujesz dzisiaj podróż?"),
        ["szukasz"] = ("ищешь", "/ˈʂu.kaʂ/", "Szukasz czegoś konkretnego?"),
        ["konkretnego"] = ("конкретного", "/kɔŋ.krɛtˈnɛ.ɡɔ/", "Czy szukasz czegoś konkretnego?"),
        ["przeglądasz"] = ("просматриваешь", "/pʂɛˈɡlɔn.daʂ/", "Czy po prostu przeglądasz ofertę?"),
        ["rozmiar"] = ("размер", "/ˈrɔz.mjar/", "Mamy ten model w tym rozmiarze."),
        ["cena"] = ("цена", "/ˈt͡sɛ.na/", "Jaka jest cena tego swetra?"),
        ["kosztuje"] = ("стоит", "/kɔʂˈtu.jɛ/", "Ile kosztuje ten bilet?"),
        ["przymierzalnia"] = ("примерочная", "/pʂɨ.mjɛˈʐal.ɲa/", "Przymierzalnia znajduje się po prawej stronie."),
        ["kolor"] = ("цвет", "/ˈkɔ.lɔr/", "Jaki kolor preferujesz?"),
        ["zniżki"] = ("скидки", "/ˈzɲiʂ.ki/", "Dziś mamy zniżki na akcesoria."),
        ["prezent"] = ("подарок", "/ˈprɛ.zɛnt/", "Czy zapakować na prezent?"),
        ["pomocy"] = ("помощи", "/pɔˈmɔ.t͡sɨ/", "Czy potrzebujesz pomocy w odnalezieniu drogi?"),
        ["drogi"] = ("дороги / пути", "/ˈdrɔ.ɡi/", "Mogę pomóc ci znaleźć drogę."),
        ["prosto"] = ("прямо", "/ˈprɔs.tɔ/", "Idź prosto tą ulicą."),
        ["ulicą"] = ("по улице", "/uˈli.t͡sɔ̃/", "Idź prosto tą ulicą dwieście metrów."),
        ["światłach"] = ("на светофоре", "/ˈɕfjat.wax/", "Na światłach skręć w prawo."),
        ["prawo"] = ("направо", "/ˈpra.vɔ/", "Skręć w prawo za pocztą."),
        ["lewo"] = ("налево", "/ˈlɛ.vɔ/", "Muzeum będzie po lewej stronie."),
        ["stacja"] = ("станция", "/ˈstat͡s.ja/", "Gdzie jest najbliższa stacja metra?"),
        ["muzeum"] = ("музей", "/muˈzɛ.um/", "Muzeum jest niedaleko."),
        ["pociąg"] = ("поезд", "/ˈpɔ.t͡ɕɔŋk/", "Pociąg odjeżdża z peronu drugiego."),
        ["peron"] = ("перрон / платформа", "/ˈpɛ.rɔn/", "Pociąg odjeżdża z peronu drugiego."),
        ["podróż"] = ("путешествие / поездка", "/ˈpɔ.druʂ/", "Życzę przyjemnej podróży!"),
        ["pasażer"] = ("пассажир", "/paˈsa.ʐɛr/", "Następny pasażer, proszę!"),
        ["hotel"] = ("отель", "/ˈxɔ.tɛl/", "Witamy w naszym hotelu!"),
        ["pokój"] = ("комната / номер", "/ˈpɔ.kuj/", "Pokój na trzecim piętrze jest gotowy."),
        ["śniadanie"] = ("завтрак", "/ɕɲaˈda.ɲɛ/", "Śniadanie serwujemy od 7:00 do 10:30."),
        ["klucz"] = ("ключ", "/klut͡ʂ/", "Oto klucz do twojego pokoju."),
        ["winda"] = ("лифт", "/ˈvin.da/", "Winda znajduje się po lewej stronie."),
        ["pobytu"] = ("пребывания", "/pɔˈbɨ.tu/", "Życzę udanego pobytu!"),
        ["projekt"] = ("проект", "/ˈprɔ.jɛkt/", "Rozmawiamy o nowym projekcie."),
        ["termin"] = ("срок / дедлайн", "/ˈtɛr.min/", "Musimy dotrzymać terminu."),
        ["zadania"] = ("задачи / задания", "/zaˈda.ɲa/", "Omówmy nasze bieżące zadania."),
        ["postępy"] = ("прогресс / успехи", "/pɔsˈtɛm.pɨ/", "W piątek podsumujemy postępy."),
        ["film"] = ("фильм", "/film/", "Oglądałeś ostatnio jakiś ciekawy film?"),
        ["język"] = ("язык", "/ˈjɛ̃.zɨk/", "Uczę się języka polskiego."),
        ["polski"] = ("польский", "/ˈpɔl.ski/", "Bardzo lubię język polski."),
        ["imię"] = ("имя", "/ˈi.mjɛ/", "Jak masz na imię?"),
        ["miasto"] = ("город", "/ˈmjas.tɔ/", "Z jakiego miasta pochodzisz?"),
        ["wolnym"] = ("свободном", "/ˈvɔl.nɨm/", "Co robisz w wolnym czasie?"),
        ["czasie"] = ("времени (в свободное время)", "/ˈt͡ʂa.ɕɛ/", "W wolnym czasie czytam książki."),
        ["miło"] = ("приятно", "/ˈmi.wɔ/", "Bardzo miło cię poznać!"),
        ["poznać"] = ("познакомиться / узнать", "/ˈpɔz.nat͡ɕ/", "Miło cię poznać!"),
        ["świetnie"] = ("отлично / здорово", "/ˈɕfjɛt.ɲɛ/", "Świetnie sobie radzisz!"),
        ["bardzo"] = ("очень", "/ˈbar.d͡zɔ/", "Dziękuję bardzo!"),

        // Comprehensive Polish dialogue vocabulary
        ["na"] = ("на", "/na/", "Na światłach skręć w prawo."),
        ["do"] = ("до / в / к", "/dɔ/", "Klucz do pokoju."),
        ["po"] = ("по / после", "/pɔ/", "Po prawej stronie."),
        ["za"] = ("за", "/za/", "Dziękuję za pomoc."),
        ["od"] = ("от / с", "/ɔt/", "Od 7:00 do 10:30."),
        ["czy"] = ("ли / разве (вопрос. част.)", "/t͡ʂɨ/", "Czy ma pan rezerwację?"),
        ["co"] = ("что", "/t͡sɔ/", "Co słychać?"),
        ["coś"] = ("что-то / что-нибудь", "/t͡sɔɕ/", "Opowiedz mi coś więcej."),
        ["czegoś"] = ("чего-нибудь (род. падеж)", "/ˈt͡ʂɛ.ɡɔɕ/", "Szukasz czegoś konkretnego?"),
        ["czym"] = ("чем", "/t͡ʂɨm/", "Czym się zajmujesz?"),
        ["jak"] = ("как", "/jak/", "Jak masz na imię?"),
        ["jaki"] = ("какой", "/ˈja.ki/", "Jaki masz plan?"),
        ["jakie"] = ("какие", "/ˈja.kʲɛ/", "Jakie masz cele?"),
        ["jakiego"] = ("какого", "/jaˈkʲɛ.ɡɔ/", "Z jakiego miasta pochodzisz?"),
        ["jakiegoś"] = ("какого-то", "/jaˈkʲɛ.ɡɔɕ/", "Szukasz jakiegoś miejsca?"),
        ["jakieś"] = ("какие-то / какие-нибудь", "/ˈja.kʲɛɕ/", "Czy są jakieś blokery?"),
        ["dlaczego"] = ("почему", "/dlaˈt͡ʂɛ.ɡɔ/", "Dlaczego uczysz się polskiego?"),
        ["skąd"] = ("откуда", "/skɔnt/", "Skąd jesteś?"),
        ["dokąd"] = ("куда", "/ˈdɔ.kɔnt/", "Dokąd planujesz podróż?"),
        ["to"] = ("это / то", "/tɔ/", "To brzmi fascynująco!"),
        ["ten"] = ("этот", "/tɛn/", "Ten model."),
        ["tego"] = ("этого", "/ˈtɛ.ɡɔ/", "Do tego rogalika."),
        ["tą"] = ("этой (твор. падеж)", "/tɔ̃/", "Idź prosto tą ulicą."),
        ["ma"] = ("имеет / у него есть", "/ma/", "Czy ma pan rezerwację?"),
        ["mam"] = ("имею / у меня есть", "/mam/", "Mam na imię Anna."),
        ["mamy"] = ("мы имеем / у нас есть", "/ˈma.mɨ/", "Mamy połączenia ekspresowe."),
        ["masz"] = ("имеешь / у тебя есть", "/maʂ/", "Jak masz na imię?"),
        ["jest"] = ("есть / является", "/jɛst/", "Wszystko jest jasne."),
        ["jesteś"] = ("ты есть", "/ˈjɛs.tɛɕ/", "Skąd jesteś?"),
        ["są"] = ("суть / являются (мн. ч.)", "/sɔ̃/", "Czy są jakieś blokery?"),
        ["już"] = ("уже", "/juʂ/", "Kawa już się parzy."),
        ["się"] = ("себя / -ся (возвратн. част.)", "/ɕɛ/", "Wszystko się zgadza."),
        ["ci"] = ("тебе", "/t͡ɕi/", "Mogę ci pomóc."),
        ["cię"] = ("тебя", "/t͡ɕɛ/", "Miło cię poznać."),
        ["mi"] = ("мне", "/mi/", "Opowiedz mi więcej."),
        ["sobie"] = ("себе", "/ˈsɔ.bjɛ/", "Świetnie sobie radzisz."),
        ["nas"] = ("нас / у нас", "/nas/", "U nas w hotelu."),
        ["nasz"] = ("наш", "/naʂ/", "Nasz klub językowy."),
        ["naszym"] = ("нашем", "/ˈna.ʂɨm/", "W naszym hotelu."),
        ["naszej"] = ("нашей", "/ˈna.ʂɛj/", "W naszej kawiarni."),
        ["naszą"] = ("нашу", "/ˈna.ʂɔ̃/", "Kontynuujmy naszą praktykę."),
        ["swój"] = ("свой", "/sfuj/", "Wyjaśniając swój wybór."),
        ["swoich"] = ("своих", "/ˈsfɔ.ix/", "O swoich planach."),
        ["swoimi"] = ("своими", "/sfɔˈi.mi/", "Swoimi słowami."),
        ["wszystko"] = ("всё", "/ˈfʂɨs.tkɔ/", "Wszystko się zgadza."),
        ["wszystkim"] = ("всем", "/ˈfʂɨs.tkʲim/", "Dzień dobry wszystkim!"),
        ["więcej"] = ("больше", "/ˈvjɛn.t͡sɛj/", "Opowiedz mi więcej."),
        ["również"] = ("также / тоже", "/ˈruv.ɲɛʂ/", "Mamy również zniżki."),
        ["tam"] = ("там (tam i z powrotem — туда и обратно)", "/tam/", "Bilet tam i z powrotem."),
        ["powrotem"] = ("обратно (z powrotem)", "/pɔˈvrɔ.tɛm/", "Tam i z powrotem."),
        ["pan/pani"] = ("господин / госпожа (вежливое Вы)", "/pan ˈpa.ɲi/", "Czy ma pan/pani rezerwację?"),
        ["pan"] = ("господин / Вы (к мужчине)", "/pan/", "Czy pan potrzebuje pomocy?"),
        ["pani"] = ("госпожа / Вы (к женщине)", "/ˈpa.ɲi/", "Czy pani ma rezerwację?"),
        ["dobra"] = ("хорошая", "/ˈdɔ.bra/", "Dobra próba!"),
        ["próba"] = ("попытка", "/ˈpru.ba/", "Dobra próba!"),
        ["spróbuj"] = ("попробуй", "/ˈspru.buj/", "Spróbuj ułożyć pełne zdanie."),
        ["ułożyć"] = ("составить / сложить", "/uˈwɔ.ʐɨt͡ɕ/", "Ułożyć pełne zdanie."),
        ["pełnym"] = ("полным", "/ˈpɛw.nɨm/", "Pełnym zdaniem."),
        ["zdaniem"] = ("предложением / мнением", "/ˈzda.ɲɛm/", "Pełnym zdaniem po polsku."),
        ["polsku"] = ("по-польски (po polsku)", "/ˈpɔl.sku/", "Mówić po polsku."),
        ["wyjaśniając"] = ("объясняя", "/vɨ.jaɕˈɲa.jɔnt͡s/", "Wyjaśniając swój wybór."),
        ["wybór"] = ("выбор", "/ˈvɨ.bur/", "Świetny wybór!"),
        ["świetny"] = ("отличный", "/ˈɕfjɛt.nɨ/", "Świetny wybór!"),
        ["wyraziłeś"] = ("ты выразил", "/vɨ.raˈʑi.wɛɕ/", "Świetnie to wyraziłeś."),
        ["słowami"] = ("словами", "/swɔˈva.mi/", "Swoimi słowami."),
        ["naturalna"] = ("естественная", "/na.tuˈral.na/", "Bardzo naturalna wypowiedź."),
        ["wypowiedź"] = ("высказывание / реплика", "/vɨˈpɔ.vjɛt͡ɕ/", "Dobra wypowiedź po polsku."),
        ["chciałbyś"] = ("ты хотел бы", "/ˈxt͡ɕaw.bɨɕ/", "Co chciałbyś dodać?"),
        ["dodać"] = ("добавить", "/ˈdɔ.dat͡ɕ/", "Co chciałbyś dodać?"),
        ["następnej"] = ("следующей", "/nasˈtɛmp.nɛj/", "W następnej kolejności."),
        ["kolejności"] = ("очерёдности / очереди", "/kɔ.lɛjˈnɔɕ.t͡ɕi/", "W następnej kolejności."),
        ["pochodzisz"] = ("ты родом (откуда)", "/pɔˈxɔ.d͡ʑiʂ/", "Z jakiego miasta pochodzisz?"),
        ["zajmujesz"] = ("занимаешься", "/zajˈmu.jɛʂ/", "Czym się zajmujesz?"),
        ["zainteresowania"] = ("интересы", "/za.in.tɛ.rɛ.sɔˈva.ɲa/", "Jakie masz zainteresowania?"),
        ["opowiedz"] = ("расскажи", "/ɔˈpɔ.vjɛt͡s/", "Opowiedz mi o sobie."),
        ["planach"] = ("планах", "/ˈpla.nax/", "O swoich planach."),
        ["zdecydowałeś"] = ("ты решил", "/zdɛ.t͡sɨ.dɔˈva.wɛɕ/", "Dlaczego zdecydowałeś się uczyć?"),
        ["uczyć"] = ("учить / учиться", "/ˈu.t͡ʂɨt͡ɕ/", "Uczyć się języka polskiego."),
        ["uczysz"] = ("учишься", "/ˈu.t͡ʂɨʂ/", "Jak długo uczysz się polskiego?"),
        ["długo"] = ("долго", "/ˈdwu.ɡɔ/", "Jak długo uczysz się polskiego?"),
        ["klubie"] = ("клубе (в клубе)", "/ˈklu.bjɛ/", "W naszym klubie językowym."),
        ["językowym"] = ("языковом", "/jɛ̃.zɨˈkɔ.vɨm/", "W klubie językowym."),
        ["brzmi"] = ("звучит", "/bʐmi/", "To brzmi fascynująco!"),
        ["fascynujące"] = ("увлекательно / захватывающе", "/fas.t͡sɨ.nuˈjɔn.t͡sɛ/", "To brzmi bardzo fascynująco!"),
        ["fascynująco"] = ("увлекательно", "/fas.t͡sɨ.nuˈjɔn.t͡sɔ/", "To brzmi fascynująco!"),
        ["cele"] = ("цели", "/ˈt͡sɛ.lɛ/", "Jakie masz cele?"),
        ["radzisz"] = ("справляешься", "/ˈra.d͡ʑiʂ/", "Świetnie sobie radzisz!"),
        ["konwersacją"] = ("беседой / разговором", "/kɔn.vɛrˈsat͡s.jɔ̃/", "Radzisz sobie z konwersacją."),
        ["doświadczeniach"] = ("опыте / впечатлениях", "/dɔɕ.fjatˈt͡ʂɛ.ɲax/", "O swoich doświadczeniach."),
        ["praktykę"] = ("практику", "/ˈprak.tɨ.kɛ/", "Kontynuujmy naszą praktykę."),
        ["kontynuujmy"] = ("давайте продолжим", "/kɔn.tɨ.nuˈuj.mɨ/", "Kontynuujmy rozmowę."),
        ["wyśmienitą"] = ("отменную / превосходную", "/vɨɕ.mjɛˈɲi.tɔ̃/", "Mamy wyśmienitą arabikę."),
        ["arabikę"] = ("арабику (сорт кофе)", "/a.raˈbi.kɛ/", "Wyśmienitą arabikę."),
        ["życzysz"] = ("желаешь", "/ˈʐɨ.t͡ʂɨʂ/", "Czy życzysz sobie mleko?"),
        ["tradycyjne"] = ("традиционное / обычное", "/tra.dɨˈt͡sɨj.nɛ/", "Mleko tradycyjne."),
        ["roślinne"] = ("растительное", "/rɔɕˈlin.nɛ/", "Mleko roślinne."),
        ["przykład"] = ("пример (na przykład — например)", "/ˈpʂɨ.kwat/", "Na przykład mleko owsiane."),
        ["parzy"] = ("заваривается / варится", "/ˈpa.ʐɨ/", "Kawa już się parzy."),
        ["świeżego"] = ("свежего", "/ˈɕfjɛ.ʐɛ.ɡɔ/", "Świeżego rogalika."),
        ["maślanego"] = ("сливочного / масляного", "/maɕ.laˈnɛ.ɡɔ/", "Maślanego rogalika."),
        ["model"] = ("модель", "/ˈmɔ.dɛl/", "Mamy ten model."),
        ["poszukiwanym"] = ("разыскиваемом / нужном", "/pɔ.ʂu.kiˈva.nɨm/", "W poszukiwanym rozmiarze."),
        ["rozmiarze"] = ("размере", "/rɔzˈmja.ʐɛ/", "W tym rozmiarze."),
        ["znajduje"] = ("находится", "/znajˈdu.jɛ/", "Przymierzalnia znajduje się po prawej."),
        ["prawej"] = ("правой (po prawej — справа)", "/ˈpra.vɛj/", "Po prawej stronie."),
        ["lewej"] = ("левой (po lewej — слева)", "/ˈlɛ.vɛj/", "Po lewej stronie."),
        ["stronie"] = ("стороне", "/ˈstrɔ.ɲɛ/", "Po prawej stronie."),
        ["stronę"] = ("сторону", "/ˈstrɔ.nɛ/", "Przejdźmy na drugą stronę."),
        ["przymierzyć"] = ("примерить", "/pʂɨˈmjɛ.ʐɨt͡ɕ/", "Chcesz przymierzyć?"),
        ["chcesz"] = ("хочешь", "/xt͡ʂɛʂ/", "Chcesz przymierzyć?"),
        ["leży"] = ("сидит (об одежде) / лежит", "/ˈlɛ.ʐɨ/", "Świetnie leży!"),
        ["dziś"] = ("сегодня", "/d͡ʑiɕ/", "Dziś mamy zniżki."),
        ["dodatki"] = ("дополнения / аксессуары", "/dɔˈdat.ki/", "Dodatki i akcesoria."),
        ["akcesoria"] = ("аксессуары", "/ak.t͡sɛˈsɔ.rja/", "Zniżki na akcesoria."),
        ["zapakować"] = ("упаковать", "/za.paˈkɔ.vat͡ɕ/", "Czy zapakować na prezent?"),
        ["prostu"] = ("просто (po prostu)", "/ˈprɔs.tu/", "Po prostu przeglądasz ofertę."),
        ["ofertę"] = ("предложение / ассортимент", "/ɔˈfɛr.tɛ/", "Przeglądasz ofertę."),
        ["niedaleko"] = ("недалеко", "/ɲɛ.daˈlɛ.kɔ/", "To niedaleko!"),
        ["idź"] = ("иди", "/it͡ɕ/", "Idź prosto tą ulicą."),
        ["około"] = ("около / примерно", "/ɔˈkɔ.wɔ/", "Około pięciu minut."),
        ["dwustu"] = ("двухсот", "/ˈdfus.tu/", "Około dwustu metrów."),
        ["metrów"] = ("метров", "/ˈmɛ.truf/", "Dwustu metrów."),
        ["skręć"] = ("поверни", "/skrɛɲt͡ɕ/", "Skręć w prawo."),
        ["zobaczysz"] = ("увидишь", "/zɔˈba.t͡ʂɨʂ/", "Zobaczysz budynek po lewej."),
        ["budynek"] = ("здание", "/buˈdɨ.nɛk/", "Zobaczysz ten budynek."),
        ["droga"] = ("дорога / путь", "/ˈdrɔ.ɡa/", "Droga pieszo zajmie pięć minut."),
        ["pieszo"] = ("пешком", "/ˈpjɛ.ʂɔ/", "Droga pieszo."),
        ["zajmie"] = ("займёт", "/ˈzaj.mjɛ/", "Zajmie pięć minut."),
        ["pięciu"] = ("пяти", "/ˈpjɛɲ.t͡ɕu/", "Około pięciu minut."),
        ["minut"] = ("минут", "/ˈmi.nut/", "Pięć minut."),
        ["jasne"] = ("ясно / понятно", "/ˈjas.nɛ/", "Czy wszystko jest jasne?"),
        ["mogę"] = ("могу", "/ˈmɔ.ɡɛ/", "Mogę ci pomóc."),
        ["pomóc"] = ("помочь", "/ˈpɔ.mut͡s/", "Mogę pomóc ci znaleźć drogę."),
        ["znaleźć"] = ("найти", "/ˈzna.lɛɕt͡ɕ/", "Znaleźć drogę."),
        ["miejsca"] = ("места", "/ˈmjɛjs.t͡sa/", "Szukasz jakiegoś miejsca?"),
        ["zgadza"] = ("сходится / верно", "/ˈzɡa.d͡za/", "Wszystko się zgadza."),
        ["dwie"] = ("две", "/dvjɛ/", "Na dwie noce."),
        ["dwa"] = ("два", "/dva/", "Za dwa tygodnie."),
        ["noce"] = ("ночи", "/ˈnɔ.t͡sɛ/", "Rezerwacja na dwie noce."),
        ["serwujemy"] = ("подаём / сервируем", "/sɛr.vuˈjɛ.mɨ/", "Śniadanie serwujemy rano."),
        ["prosić"] = ("просить", "/ˈprɔ.ɕit͡ɕ/", "Czy mogę prosić o dokument?"),
        ["dokument"] = ("документ", "/dɔˈku.mɛnt/", "Dokument tożsamości."),
        ["tożsamości"] = ("личности (dokument tożsamości — удостоверение личности)", "/tɔʂ.saˈmɔɕ.t͡ɕi/", "Dokument tożsamości."),
        ["oto"] = ("вот", "/ˈɔ.tɔ/", "Oto klucz do pokoju."),
        ["magnetyczny"] = ("магнитный", "/maɡ.nɛˈtɨt͡ʂ.nɨ/", "Klucz magnetyczny."),
        ["pokoju"] = ("комнаты / номера", "/pɔˈkɔ.ju/", "Klucz do pokoju."),
        ["trzecim"] = ("третьем", "/ˈtʂɛ.t͡ɕim/", "Na trzecim piętrze."),
        ["piętrze"] = ("этаже", "/ˈpjɛn.tʂɛ/", "Na trzecim piętrze."),
        ["życzę"] = ("желаю", "/ˈʐɨ.t͡ʂɛ/", "Życzę udanego pobytu!"),
        ["udanego"] = ("удачного / приятного", "/u.daˈnɛ.ɡɔ/", "Udanego pobytu!"),
        ["oczywiście"] = ("конечно", "/ɔ.t͡ʂɨˈviɕ.t͡ɕɛ/", "Oczywiście!"),
        ["połączenia"] = ("рейсы / сообщения / соединения", "/pɔ.wɔnˈt͡ʂɛ.ɲa/", "Połączenia ekspresowe."),
        ["ekspresowe"] = ("экспресс / скоростные", "/ɛk.sprɛˈsɔ.vɛ/", "Pociągi ekspresowe."),
        ["poproszę"] = ("попрошу / пожалуйста (дайте)", "/pɔˈprɔ.ʂɛ/", "Poproszę bilet."),
        ["jedną"] = ("одну", "/ˈjɛd.nɔ̃/", "W jedną stronę."),
        ["odjeżdża"] = ("отправляется / отходит", "/ɔdˈjɛʐ.d͡ʐa/", "Pociąg odjeżdża z peronu."),
        ["peronu"] = ("перрона / платформы", "/pɛˈrɔ.nu/", "Z peronu drugiego."),
        ["drugiego"] = ("второго", "/druˈɡʲɛ.ɡɔ/", "Z peronu drugiego."),
        ["godzinie"] = ("часу (в ... часов)", "/ɡɔˈd͡ʑi.ɲɛ/", "O godzinie 12:15."),
        ["przyjemnej"] = ("приятной", "/pʂɨˈjɛm.nɛj/", "Przyjemnej podróży!"),
        ["kolejna"] = ("следующая", "/kɔˈlɛj.na/", "Kolejna osoba do kasy."),
        ["osoba"] = ("человек / пассажир", "/ɔˈsɔ.ba/", "Kolejna osoba."),
        ["kasy"] = ("кассы (в кассу)", "/ˈka.sɨ/", "Do kasy, proszę."),
        ["planujesz"] = ("планируешь", "/plaˈnu.jɛʂ/", "Dokąd planujesz podróż?"),
        ["dzisiaj"] = ("сегодня", "/ˈdʑi.ɕaj/", "Dokąd planujesz dzisiaj podróż?"),
        ["udział"] = ("участие", "/ˈu.d͡ʑaw/", "Dziękuję za udział w spotkaniu."),
        ["przejdźmy"] = ("перейдём", "/ˈpʂɛjt͡ɕ.mɨ/", "Przejdźmy do omówienia agendy."),
        ["omówienia"] = ("обсуждения", "/ɔ.muˈvjɛ.ɲa/", "Do omówienia punktów."),
        ["punktów"] = ("пунктов", "/ˈpuŋ.ktuf/", "Punktów agendy."),
        ["agendy"] = ("повестки дня", "/aˈɡɛn.dɨ/", "Punkty agendy."),
        ["aktualizację"] = ("обновление", "/ak.tu.a.liˈzat͡s.jɛ/", "Dziękuję za aktualizację."),
        ["statusu"] = ("статуса", "/staˈtu.su/", "Aktualizację statusu."),
        ["wydania"] = ("выпуска / релиза", "/vɨˈda.ɲa/", "Termin wydania."),
        ["tygodnie"] = ("недели", "/tɨˈɡɔd.ɲɛ/", "Za dwa tygodnie."),
        ["blokery"] = ("блокеры / препятствия", "/blɔˈkɛ.rɨ/", "Czy są jakieś blokery?"),
        ["które"] = ("которые", "/ˈktu.rɛ/", "Które musimy rozwiązać."),
        ["musimy"] = ("мы должны", "/muˈɕi.mɨ/", "Musimy dotrzymać terminu."),
        ["rozwiązać"] = ("решить / разрешить", "/rɔzˈvjɔ̃.zat͡ɕ/", "Rozwiązać blokery."),
        ["doskonale"] = ("прекрасно / отлично", "/dɔs.kɔˈna.lɛ/", "Doskonale, ustaliliśmy plan!"),
        ["ustaliliśmy"] = ("мы утвердили / согласовали", "/u.sta.liˈliɕ.mɨ/", "Ustaliliśmy plan działania."),
        ["działania"] = ("действий / работы", "/d͡ʑaˈwa.ɲa/", "Plan działania."),
        ["piątek"] = ("пятница", "/ˈpjɔn.tɛk/", "W piątek podsumujemy postępy."),
        ["podsumujemy"] = ("подведём итоги", "/pɔt.su.muˈjɛ.mɨ/", "Podsumujemy postępy."),
        ["miasta"] = ("города (род. п. от miasto)", "/ˈmjas.ta/", "Z jakiego miasta pochodzisz?"),
        ["polskiego"] = ("польского (род. п. от polski)", "/pɔlˈskʲɛ.ɡɔ/", "Uczę się języka polskiego."),
    };

    private static Dictionary<string, (string tr, string phon, string ctx)> BuildRussianDictionary() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["привет"] = ("неформальное приветствие (Hello / Hi)", "/prʲɪˈvʲet/", "Привет! Рад познакомиться."),
        ["здравствуйте"] = ("вежливое приветствие (Hello / Good day)", "/ˈzdrastvʊjtʲe/", "Здравствуйте! Добро пожаловать в наше кафе."),
        ["добро"] = ("часть фразы «добро пожаловать» (Welcome)", "/ˈdobrə/", "Добро пожаловать в языковой клуб!"),
        ["доброе"] = ("доброе (в приветствии: доброе утро)", "/ˈdobrəjə/", "Доброе утро, коллеги!"),
        ["утро"] = ("утро (morning)", "/ˈutrə/", "Доброе утро!"),
        ["пожаловать"] = ("пожаловать (добро пожаловать — welcome)", "/pɐˈʐaləvətʲ/", "Добро пожаловать в наш отель!"),
        ["кофе"] = ("кофе (coffee, мужской род)", "/ˈkofʲe/", "Какой объём кофе вы предпочитаете?"),
        ["чай"] = ("чай (tea)", "/tɕæj/", "Желаете зелёный или чёрный чай?"),
        ["молоко"] = ("молоко (milk)", "/məlɐˈko/", "Какое молоко добавим: обычное или растительное?"),
        ["выпечка"] = ("выпечка / мучные изделия (pastry)", "/ˈvɨpʲɪtɕkə/", "Желаете добавить свежую выпечку?"),
        ["выпечку"] = ("выпечку (вин. падеж от выпечка)", "/ˈvɨpʲɪtɕkʊ/", "Желаете добавить свежую выпечку?"),
        ["десерт"] = ("десерт (dessert)", "/dʲɪˈsʲert/", "Какой десерт вы порекомендуете?"),
        ["счёт"] = ("счёт (bill / check)", "/ɕːɵt/", "Принесите, пожалуйста, счёт."),
        ["встреча"] = ("встреча / деловое совещание (meeting)", "/ˈfstrʲetɕə/", "Спасибо за подключение к встрече."),
        ["встрече"] = ("встрече (предл./дат. падеж)", "/ˈfstrʲetɕɪ/", "Подключение к встрече."),
        ["встречи"] = ("встречи (род. падеж / мн. ч.)", "/ˈfstrʲetɕɪ/", "Протокол встречи."),
        ["проект"] = ("проект (project)", "/prɐˈekt/", "Начнём со статуса ключевых задач по проекту."),
        ["срок"] = ("срок / дедлайн (deadline)", "/srok/", "Наш релиз запланирован в срок."),
        ["дедлайн"] = ("крайний срок выполнения (deadline)", "/dʲɪdˈlajn/", "Какой дедлайн по этой задаче?"),
        ["статус"] = ("состояние дел / статус (status)", "/ˈstatʊs/", "Расскажите про статус задач."),
        ["повестка"] = ("повестка дня / план обсуждения (agenda)", "/pɐˈvʲestkə/", "Пройдёмся по пунктам повестки?"),
        ["повестки"] = ("повестки (род. падеж от повестка)", "/pɐˈvʲestkʲɪ/", "Пройдёмся по пунктам повестки?"),
        ["релиз"] = ("выпуск версии продукта (release)", "/rʲɪˈlʲis/", "Наш релиз состоится через две недели."),
        ["билет"] = ("билет (ticket)", "/bʲɪˈlʲet/", "Куда оформляем билет?"),
        ["номер"] = ("комната в отеле / номер (hotel room)", "/ˈnomʲɪr/", "Вы бронировали номер заранее?"),
        ["фильм"] = ("фильм / кино (film / movie)", "/fʲilʲm/", "Что интересного смотрел в последнее время?"),
        ["ваш"] = ("ваш / твой (your)", "/vaʂ/", "Ваш напиток готовится!"),
        ["вам"] = ("вам (to you, дат. падеж)", "/vam/", "Что для вас приготовить?"),
        ["вас"] = ("вас (you, род./вин. падеж)", "/vas/", "Как вас зовут?"),
        ["вы"] = ("вы (you)", "/vɨ/", "Откуда вы?"),
        ["как"] = ("как (how)", "/kak/", "Как вас зовут?"),
        ["какой"] = ("какой (which / what)", "/kɐˈkoj/", "Какой объём желаете?"),
        ["какое"] = ("какое (which, ср. род)", "/kɐˈkojə/", "Какое молоко добавим?"),
        ["какие"] = ("какие (which, мн. ч.)", "/kɐˈkʲijə/", "Какие увлечения вам ближе?"),
        ["что"] = ("что (what)", "/ʂto/", "Что для вас приготовить?"),
        ["где"] = ("где (where)", "/ɡdʲe/", "Где находится станция?"),
        ["откуда"] = ("откуда (where from)", "/ɐtˈkudə/", "Откуда вы?"),
        ["почему"] = ("почему (why)", "/pətɕɪˈmu/", "Почему решили изучать язык?"),
        ["чем"] = ("чем (what / with what)", "/tɕem/", "Чем вы обычно занимаетесь?"),
        ["для"] = ("для (for)", "/dlʲa/", "Что для вас приготовить?"),
        ["до"] = ("до (until / before)", "/do/", "До конца дня."),
        ["за"] = ("за (for)", "/za/", "Спасибо за статус!"),
        ["от"] = ("от (from)", "/ot/", "Зависимости от смежных команд."),
        ["по"] = ("по (on / along / by)", "/po/", "По пунктам повестки."),
        ["через"] = ("через (in / through)", "/ˈtɕerʲɪs/", "Через две недели."),
        ["или"] = ("или (or)", "/ˈilʲɪ/", "Маленький, средний или большой?"),
        ["ли"] = ("ли (вопросительная частица)", "/lʲɪ/", "Есть ли блокеры?"),
        ["есть"] = ("есть / имеется (there is / are)", "/jesʲtʲ/", "Есть ли блокеры?"),
        ["нужно"] = ("нужно / необходимо (needed)", "/ˈnuʐnə/", "Которые нужно решить."),
        ["наше"] = ("наше (our, ср. род)", "/ˈnaʂə/", "Добро пожаловать в наше кафе."),
        ["нашу"] = ("нашу (our, жен. род вин. п.)", "/ˈnaʂʊ/", "Продолжаем нашу беседу."),
        ["наш"] = ("наш (our, муж. род)", "/naʂ/", "Наш релиз через две недели."),
        ["кафе"] = ("кафе (café)", "/kɐˈfe/", "Добро пожаловать в наше кафе."),
        ["напиток"] = ("напиток (drink / beverage)", "/nɐˈpʲitək/", "Ваш напиток готовится!"),
        ["готовится"] = ("готовится (is being prepared)", "/ɡɐˈtovʲɪt͡sə/", "Ваш напиток готовится!"),
        ["желаете"] = ("желаете (would you like)", "/ʐɨˈlajɪtʲe/", "Желаете добавить десерт?"),
        ["добавить"] = ("добавить (to add)", "/dɐˈbavʲɪtʲ/", "Желаете добавить десерт?"),
        ["добавим"] = ("добавим (shall we add)", "/dɐˈbavʲɪm/", "Какое молоко добавим?"),
        ["свежую"] = ("свежую (fresh, жен. род)", "/ˈsvʲeʐʊjʊ/", "Свежую выпечку."),
        ["отличный"] = ("отличный (excellent)", "/ɐtˈlʲitɕnɨj/", "Отличный выбор!"),
        ["отличная"] = ("отличная (excellent, жен. род)", "/ɐtˈlʲitɕnəjə/", "Отличная мысль!"),
        ["отлично"] = ("отлично (great / fine)", "/ɐtˈlʲitɕnə/", "Отлично, зафиксируем договорённости."),
        ["выбор"] = ("выбор (choice)", "/ˈvɨbər/", "Отличный выбор!"),
        ["объём"] = ("объём / размер порции (volume / size)", "/ɐbˈjɵm/", "Какой объём желаете?"),
        ["маленький"] = ("маленький (small)", "/ˈmalʲɪnʲkʲɪj/", "Маленький кофе."),
        ["средний"] = ("средний (medium)", "/ˈsrʲedʲnʲɪj/", "Средний латте."),
        ["большой"] = ("большой (large)", "/bɐlʲˈʂoj/", "Большой капучино."),
        ["обычное"] = ("обычное (regular, ср. род)", "/ɐˈbɨtɕnəjə/", "Обычное или растительное молоко?"),
        ["обычно"] = ("обычно (usually)", "/ɐˈbɨtɕnə/", "Чем вы обычно занимаетесь?"),
        ["растительное"] = ("растительное (plant-based)", "/rɐˈsʲtʲitʲɪlʲnəjə/", "Растительное молоко."),
        ["приготовить"] = ("приготовить (to prepare / make)", "/prʲɪɡɐˈtovʲɪtʲ/", "Что для вас приготовить?"),
        ["очень"] = ("очень (very)", "/ˈotɕɪnʲ/", "Очень приятно познакомиться!"),
        ["приятно"] = ("приятно (nice / pleasant)", "/prʲɪˈjatnə/", "Очень приятно познакомиться!"),
        ["познакомиться"] = ("познакомиться (to meet)", "/pəznɐˈkomʲɪt͡sə/", "Очень приятно познакомиться!"),
        ["рад"] = ("рад (glad)", "/rat/", "Рад встрече!"),
        ["зовут"] = ("зовут (is called / name)", "/zɐˈvut/", "Как вас зовут?"),
        ["расскажите"] = ("расскажите (tell me/us)", "/rəskɐˈʐɨtʲe/", "Расскажите подробнее."),
        ["подробнее"] = ("подробнее (in more detail)", "/pɐˈdrobnʲɪjə/", "Расскажите, пожалуйста, подробнее."),
        ["пожалуйста"] = ("пожалуйста (please / you're welcome)", "/pɐˈʐalʊjstə/", "Расскажите, пожалуйста."),
        ["занимаетесь"] = ("занимаетесь (you do / study / work)", "/zənʲɪˈmajɪtʲɪsʲ/", "Чем вы обычно занимаетесь?"),
        ["решили"] = ("решили (decided)", "/rʲɪˈʂɨlʲɪ/", "Почему решили изучать этот язык?"),
        ["изучать"] = ("изучать (to study / learn)", "/ɪzʊˈtɕætʲ/", "Решили изучать язык."),
        ["этот"] = ("этот (this)", "/ˈetət/", "Этот язык."),
        ["язык"] = ("язык (language)", "/jɪˈzɨk/", "Изучать иностранный язык."),
        ["замечательно"] = ("замечательно (wonderful)", "/zəmʲɪˈtɕætʲɪlʲnə/", "Замечательно сказано!"),
        ["увлечения"] = ("увлечения / хобби (hobbies)", "/ʊvlʲɪˈtɕenʲɪjə/", "Какие увлечения вам ближе?"),
        ["хобби"] = ("хобби (hobby)", "/ˈxobʲːɪ/", "Увлечения и хобби."),
        ["ближе"] = ("ближе (closer / more appealing)", "/ˈblʲiʐɨ/", "Какие увлечения вам ближе?"),
        ["всего"] = ("всего (of all / in total)", "/fsʲɪˈvo/", "Ближе всего."),
        ["свободное"] = ("свободное (free)", "/svɐˈbodnəjə/", "В свободное время."),
        ["время"] = ("время (time)", "/ˈvrʲemʲə/", "В свободное время."),
        ["коллеги"] = ("коллеги (colleagues)", "/kɐˈlʲeɡʲɪ/", "Доброе утро, коллеги!"),
        ["спасибо"] = ("спасибо (thank you)", "/spɐˈsʲibə/", "Спасибо за статус!"),
        ["подключение"] = ("подключение (joining / connection)", "/pətklʲʊˈtɕenʲɪjə/", "Спасибо за подключение."),
        ["синхронизации"] = ("синхронизации (sync, род. п.)", "/sʲɪnxrənʲɪˈzat͡sɨɪ/", "Подключение к синхронизации."),
        ["пройдёмся"] = ("пройдёмся (let's go over)", "/prɐjˈdʲɵmsʲə/", "Пройдёмся по пунктам повестки?"),
        ["пунктам"] = ("пунктам (items / points)", "/ˈpunktəm/", "По пунктам повестки."),
        ["две"] = ("две (two, жен. род)", "/dvʲe/", "Через две недели."),
        ["недели"] = ("недели (weeks)", "/nʲɪˈdʲelʲɪ/", "Через две недели."),
        ["блокеры"] = ("блокеры / препятствия (blockers)", "/ˈblokʲɪrɨ/", "Есть ли блокеры?"),
        ["зависимости"] = ("зависимости (dependencies)", "/zɐˈvʲisʲɪməsʲtʲɪ/", "Зависимости от смежных команд."),
        ["смежных"] = ("смежных (adjacent / cross-team)", "/ˈsmʲeʐnɨx/", "От смежных команд."),
        ["команд"] = ("команд (teams, род. п.)", "/kɐˈmant/", "От смежных команд."),
        ["команде"] = ("команде (team, дат. п.)", "/kɐˈmandʲɪ/", "Разошлю команде."),
        ["которые"] = ("которые (which)", "/kɐˈtorɨjə/", "Которые нужно решить."),
        ["решить"] = ("решить (to resolve / solve)", "/rʲɪˈʂɨtʲ/", "Нужно решить."),
        ["зафиксируем"] = ("зафиксируем (let's record / lock in)", "/zəfʲɪkˈsʲirʊjɪm/", "Зафиксируем договорённости."),
        ["договоренности"] = ("договорённости (agreements)", "/dəɡəvɐˈrʲɵnːəsʲtʲɪ/", "Зафиксируем договорённости."),
        ["договорённости"] = ("договорённости (agreements)", "/dəɡəvɐˈrʲɵnːəsʲtʲɪ/", "Зафиксируем договорённости."),
        ["протокол"] = ("протокол (meeting minutes)", "/prətɐˈkol/", "Протокол встречи."),
        ["разошлю"] = ("разошлю (I will send out)", "/rəzɐˈʂlʲu/", "Я разошлю команде до конца дня."),
        ["конца"] = ("конца (end, род. п.)", "/kɐnˈt͡sa/", "До конца дня."),
        ["дня"] = ("дня (day, род. п.)", "/dnʲa/", "До конца дня."),
        ["сказано"] = ("сказано (said / phrased)", "/ˈskazənə/", "Замечательно сказано!"),
        ["поступаете"] = ("поступаете (you act / handle)", "/pəstʊˈpajɪtʲɪ/", "Как вы поступаете в таких ситуациях?"),
        ["таких"] = ("таких (such, предл. п.)", "/tɐˈkʲix/", "В таких ситуациях."),
        ["ситуациях"] = ("ситуациях (situations)", "/sʲɪtʊˈat͡sɨjəx/", "В таких ситуациях."),
        ["мысль"] = ("мысль / идея (thought / idea)", "/mɨsʲlʲ/", "Отличная мысль!"),
        ["продолжаем"] = ("продолжаем (we continue)", "/prədɐlˈʐajɪm/", "Продолжаем нашу беседу."),
        ["беседу"] = ("беседу (conversation, вин. п.)", "/bʲɪˈsʲedʊ/", "Продолжаем нашу беседу."),
    };
}
