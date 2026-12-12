'use strict';

(function () {
  const STORAGE_KEY = 'linguabot_ui_lang';

  const EXACT = {
    // Topbar & Navigation
    'Онлайн': 'Online',
    'Офлайн': 'Offline',
    'НАВИГАЦИЯ': 'NAVIGATION',
    'Сегодня': 'Today',
    'Диалоги (10)': 'Dialogues (10)',
    'Чат-тренажёр': 'Chat Trainer',
    'Практика': 'Practice',
    'Словарь (SRS)': 'Dictionary (SRS)',
    'Прогресс': 'Progress',
    'Профиль': 'Profile',
    'Тёмная тема': 'Dark theme',
    'Светлая тема': 'Light theme',
    'Ваш темп — регулярная практика без стресса': 'Your pace — regular practice without stress',
    'Открыть навигацию': 'Open navigation',
    'Сменить тему оформления': 'Toggle color theme',
    'Светлая / Тёмная тема': 'Light / Dark theme',
    'Открыть профиль или войти': 'Open profile or sign in',

    // Footer
    '© 2026 LinguaBot · Дипломный проект «Разработка ИИ-тренера для изучения иностранных языков»': '© 2026 LinguaBot · AI Language Learning Coach',
    'Учитесь говорить — шаг за шагом': 'Learn to speak — step by step',
    'Вход в аккаунт': 'Sign in',

    // Page 1: Today / Onboarding
    'ИНТЕЛЛЕКТУАЛЬНЫЙ ЯЗЫКОВОЙ АССИСТЕНТ': 'INTELLIGENT LANGUAGE ASSISTANT',
    'Практикуйте язык': 'Practice a language',
    'без страха ошибки': 'without fear of mistakes',
    'Говорите с чутким ИИ-собеседником на реальные темы. Система не перебивает, подробно объясняет правила после разговора и тренирует спонтанную речь без заготовок.':
      'Speak with an empathetic AI partner on real-life topics. The system never interrupts, explains rules clearly after the conversation, and trains spontaneous speech without scripts.',
    'Начать диалог без регистрации': 'Start dialogue without sign-up',
    'Начать диалог': 'Start dialogue',
    'Продолжить занятие': 'Continue session',
    '📊 Полный тест (12 вопросов)': '📊 Full test (12 questions)',
    'ПЛАН ДНЯ (5–20 МИНУТ)': 'DAILY PLAN (5–20 MIN)',
    'Шаги сегодняшнего прогресса': "Today's progress steps",
    '✨ План от Gemini': '✨ Gemini Plan',
    '0 / 20 мин': '0 / 20 min',
    'РЕКОМЕНДУЕМ ПОВТОРИТЬ': 'RECOMMENDED REVIEW',
    'Повторить': 'Review',
    'Заменить': 'Replace',
    'БЫСТРЫЙ СТАРТ': 'QUICK START',
    'Определим ваш уровень': "Let's check your level",
    'Ответьте на 3 вопроса, чтобы ИИ-тренер адаптировал лексику и темп речи под вас.':
      'Answer 3 quick questions so the AI coach can adapt vocabulary and pace to you.',
    '≈ 2 мин': '≈ 2 min',
    'Изучаемый язык': 'Target language',
    'Цель обучения': 'Learning goal',
    'Путешествия': 'Travel',
    'Работа и карьера': 'Work & Career',
    'Учёба и экзамены': 'Study & Exams',
    'Пройти позже': 'Skip for now',
    'Ответить': 'Next',
    'Тест пройден': 'Test completed',
    'Пройти ещё раз': 'Retake test',
    'Можно начать без регистрации. Уровень можно изменить в профиле в любой момент.':
      'You can start without signing up. Your level can be changed in your profile anytime.',
    'Уровень можно изменить в профиле в любой момент.':
      'Your level can be changed in your profile anytime.',
    'Перейти →': 'Go →',
    'Живые диалоги': 'Live dialogues',
    '10 прикладных сценариев для жизни и работы': '10 practical scenarios for life and work',
    'Мягкая обратная связь': 'Gentle feedback',
    'Бот не перебивает, разбор до 3 ошибок': 'Bot never interrupts, up to 3 errors reviewed',
    'Режим «Без заготовки»': 'Unscripted mode',
    'Тренировка спонтанной речи своими словами': 'Practice spontaneous speech in your own words',
    'ВЫБЕРИТЕ СИТУАЦИЮ': 'CHOOSE A SITUATION',
    'Каталог диалогов': 'Dialogue catalog',
    'ЗАКРЕПЛЕНИЕ МАТЕРИАЛА': 'PRACTICE & REVIEW',
    '↻ Новые задания': '↻ New exercises',
    'Все типы': 'All types',
    'История и офлайн': 'History & offline',
    'НАСТРОЙКИ ПРОФИЛЯ': 'PROFILE SETTINGS',
    'Личные данные и обучение': 'Personal info & learning',
    '🔔 Проверить уведомление': '🔔 Test notification',
    '🔄 Режим «Без заготовки» (Новая попытка)': '🔄 Unscripted mode (New attempt)',

    // Assessment questions
    'Как вы обычно представитесь на изучаемом языке?': 'How do you usually introduce yourself in the target language?',
    'Мне пока сложно': 'Still difficult for me',
    'Я знаю только отдельные слова': 'I only know a few isolated words',
    'Могу назвать своё имя и город': 'I can say my name and city',
    'Могу составить простую базовую фразу': 'I can form a simple basic phrase',
    'Свободно рассказываю о себе': 'I can talk freely about myself',
    'Использую развёрнутые предложения': 'I use detailed sentences',
    'Как вы воспринимаете речь носителя на слух?': 'How well do you understand native speakers by ear?',
    'Понимаю только знакомые слова': 'I only understand familiar words',
    'Если говорят медленно — улавливаю суть': 'If they speak slowly, I get the gist',
    'Понимаю общую идею большинства фраз': 'I understand the general idea of most phrases',
    'Понимаю почти всё, включая нюансы': 'I understand almost everything, including nuances',
    'Что происходит, когда вам нужно ответить спонтанно без подготовки?': 'What happens when you need to reply spontaneously without preparation?',
    'Теряюсь и перехожу на русский': 'I get lost and switch to Russian',
    'Подбираю фразы с паузами, но отвечаю': 'I find phrases with pauses, but I answer',
    'Могу поддержать диалог на знакомую тему': 'I can keep up a conversation on a familiar topic',

    // Benefit strip
    '10 живых сценариев': '10 real-life scenarios',
    'От кафе и отеля до деловых переговоров': 'From cafés & hotels to business meetings',
    'Деликатная обратная связь': 'Gentle feedback',
    'Бот не перебивает и объясняет ошибки после': 'Never interrupts & explains mistakes afterward',
    'Адаптивная практика': 'Adaptive practice',
    'Грамматика, лексика и аудирование под ваш уровень': 'Grammar, vocabulary & listening for your level',
    'Личный словарь (SRS)': 'Personal dictionary (SRS)',
    'Интервальное повторение слов в контексте': 'Spaced repetition of words in context',

    // Page 2: Catalog
    'КАТАЛОГ ДИАЛОГОВ': 'DIALOGUE CATALOG',
    'Выберите ситуацию для практики': 'Choose a situation to practice',
    'Поиск сценария (кафе, отель, работа...)': 'Search scenarios (café, hotel, work...)',
    'Все (10)': 'All (10)',
    'Повседневное': 'Everyday',
    'Путешествия': 'Travel',
    'Работа': 'Work',
    'Свободная тема': 'Free talk',
    'Начать диалог →': 'Start dialogue →',

    // Scenario titles & descriptions
    'Знакомство': 'Introduction',
    'Представьтесь, расскажите о себе и задайте первые вопросы.': 'Introduce yourself, talk about yourself, and ask first questions.',
    'В кафе': 'At a Café',
    'Закажите еду и напитки, уточните состав и оплатите счёт.': 'Order food and drinks, ask about ingredients, and pay the bill.',
    'В магазине': 'Shopping',
    'Уточните размер, цвет, цену и попросите оформить покупку.': 'Ask about size, color, price, and complete a purchase.',
    'Как пройти?': 'Asking for Directions',
    'Спросите дорогу до музея или метро и уточните ориентиры.': 'Ask how to get to a museum or subway station and confirm landmarks.',
    'В транспорте': 'Public Transport',
    'Купите билет на поезд или автобус, уточните платформу и время.': 'Buy a train or bus ticket and check the platform and departure time.',
    'В отеле': 'At a Hotel',
    'Заселитесь в номер, уточните время завтрака и пароль от Wi-Fi.': 'Check into your room, ask about breakfast hours and Wi-Fi.',
    'Планирование поездки': 'Trip Planning',
    'Обсудите маршрут отпуска, бюджет и интересные места.': 'Discuss your vacation itinerary, budget, and places to visit.',
    'Собеседование': 'Job Interview',
    'Расскажите о своём опыте, сильных сторонах и мотивации.': 'Talk about your experience, strengths, and motivation.',
    'Деловая встреча': 'Business Meeting',
    'Обсудите статус проекта, сроки, задачи и договорённости.': 'Discuss project status, deadlines, action items, and agreements.',
    'Обсуждение фильма': 'Discussing a Movie',
    'Поделитесь впечатлениями о фильме, сюжете и актёрах.': 'Share your impressions of a movie, its plot, and actors.',

    // Page 3: Chat
    '← К каталогу': '← To catalog',
    '💡 Подсказка': '💡 Hint',
    '🎙️ Голосовой чат': '🎙️ Voice call',
    'Завершить диалог': 'Finish dialogue',
    '▶ Озвучить': '▶ Listen',
    '🌐 Перевести': '🌐 Translate',
    'Скрыть перевод': 'Hide translation',
    'Переводим…': 'Translating…',
    'с подсказкой': 'with hint',
    'Напишите ответ на изучаемом языке...': 'Write your reply in the target language...',
    'Отправить': 'Send',
    'Опорные слова и фразы': 'Helpful words & phrases',
    'Подсказки подгружаются…': 'Loading hints…',
    'Нажмите на любое слово в реплике ИИ, чтобы перевести и добавить в словарь.':
      'Click any word in the AI reply to translate and save it to your dictionary.',
    'Голосовой звонок': 'Voice Call',
    'Завершить звонок': 'End call',
    'Здесь появятся ваши реплики и ответы LinguaBot': 'Your speech and LinguaBot replies will appear here',

    // Page 4: Practice
    'АДАПТИВНАЯ ПРАКТИКА': 'ADAPTIVE PRACTICE',
    'Тренировка грамматики, лексики и аудирования': 'Grammar, vocabulary & listening practice',
    'Все': 'All',
    'Грамматика': 'Grammar',
    'Лексика': 'Vocabulary',
    'Аудирование': 'Listening',
    'Офлайн': 'Offline',
    '🃏 По одному': '🃏 One by one',
    '📋 Списком': '📋 List view',
    '✨ Подобрать новые задания': '✨ Generate new exercises',
    '← Назад': '← Back',
    'Дальше →': 'Next →',
    'Проверить': 'Check',
    'Введите ваш ответ...': 'Enter your answer...',
    '▶ Прослушать аудио': '▶ Play audio',
    'Загрузка упражнений…': 'Loading exercises…',
    'ИИ подбирает новые задания…': 'AI is generating new exercises…',
    'Упражнения временно недоступны.': 'Exercises are temporarily unavailable.',

    // Page 5: Dictionary
    'ЛИЧНЫЙ СЛОВАРЬ (SRS)': 'PERSONAL DICTIONARY (SRS)',
    'Слова и интервальное повторение': 'Words & Spaced Repetition',
    '+ Добавить слово': '+ Add word',
    'Поиск слова или перевода...': 'Search word or translation...',
    'На повторение': 'Due for review',
    'Изучено': 'Mastered',
    'Новое': 'New',
    'На изучении': 'Learning',
    'Помню': 'Remember',
    'Повторить позже': 'Review later',
    'Удалить слово': 'Delete word',
    'В этой категории пока нет слов.': 'No words in this category yet.',

    // Page 6: Progress
    'ВАШ ПРОГРЕСС': 'YOUR PROGRESS',
    'Аналитика и достижения': 'Analytics & Achievements',
    'Дней подряд (Streak)': 'Day streak',
    'Завершённых диалогов': 'Completed dialogues',
    'Слов в словаре': 'Dictionary words',
    'Снижение ошибок': 'Error reduction',
    'Самостоятельность речи': 'Speech independence',
    'Достижения': 'Achievements',
    'Открыто': 'Unlocked',
    'В процессе': 'In progress',
    'Завершённые диалоги и разборы': 'Completed dialogues & reviews',
    'У вас пока нет завершённых диалогов. Завершите диалог в каталоге, чтобы увидеть разбор.':
      'You have no completed dialogues yet. Finish a dialogue to see its review.',
    'Разбор': 'Review',

    // Page 7: Profile
    'Назад': 'Back',
    'Изменить': 'Edit',
    'Статистика': 'Statistics',
    'ВАША АКТИВНОСТЬ': 'YOUR ACTIVITY',
    'Наведите на точку диаграммы, чтобы увидеть точный балл': 'Hover over a chart point to see the exact score',
    'Дней изучения': 'Days learning',
    'Выполнено заданий': 'Tasks completed',
    'До следующего уровня': 'To next level',
    'Имя пользователя': 'Username',
    'Ваше имя': 'Your name',
    'Родной язык': 'Native language',
    'Уровень': 'Level',
    'Цель / роль обучения': 'Learning goal / role',
    'Тема оформления': 'Color theme',
    'Язык интерфейса': 'Interface language',
    '🌓 Системная (авто)': '🌓 System (auto)',
    '☀️ Светлая': '☀️ Light',
    '🌙 Тёмная': '🌙 Dark',
    'A1–A2 · Начальный': 'A1–A2 · Beginner',
    'B1–B2 · Средний': 'B1–B2 · Intermediate',
    'C1 · Продвинутый': 'C1 · Advanced',
    'Учёба': 'Study',
    'Сохранить изменения': 'Save changes',
    'Отмена': 'Cancel',
    'Ежедневные напоминания о практике': 'Daily practice reminders',
    'Включаются только по вашему согласию (opt-in) с учетом часового пояса.':
      'Enabled only with your consent (opt-in) respecting your time zone.',
    'Время:': 'Time:',
    'Часовой пояс:': 'Time zone:',
    'Войти или зарегистрироваться, чтобы сохранить прогресс →': 'Sign in or register to save your progress →',
    '🚪 Выйти из аккаунта': '🚪 Sign out',
    'КОНТРОЛЬ ДАННЫХ': 'DATA CONTROL',
    'Данные и безопасность': 'Data & Security',
    'Вы можете удалить историю обучения или стереть аккаунт. Перед удалением потребуется подтверждение.':
      'You can clear your learning history or delete your account. Confirmation is required.',
    'Удалить историю': 'Clear history',
    'Реплики, разборы и попытки': 'Messages, reviews & attempts',
    'Удалить аккаунт': 'Delete account',
    'Профиль и связанные данные': 'Profile & all associated data',
    'Аутентификация безопасна. Пароли хранятся строго в виде криптографического хеша на стороне сервера.':
      'Authentication is secure. Passwords are stored strictly as cryptographic hashes on the server.',

    // Modals
    'Рады вас видеть!': 'Welcome back!',
    'Создайте аккаунт': 'Create an account',
    'Вход': 'Sign in',
    'Регистрация': 'Sign up',
    'Имя пользователя или Email': 'Username or Email',
    'Логин или name@example.com': 'Username or name@example.com',
    'Пароль': 'Password',
    'Войти': 'Sign in',
    'Зарегистрироваться': 'Sign up',
    'Забыли пароль?': 'Forgot password?',
    'или продолжить через': 'or continue with',
    'Подтвердите действие': 'Confirm action',
    'Это действие нельзя отменить.': 'This action cannot be undone.',
    'Подтвердить': 'Confirm',
    'Добавить слово в словарь': 'Add word to dictionary',
    'Сохранить слово': 'Save word',
    'Разбор диалога': 'Dialogue Review',
    'Закрыть': 'Close',
    'Полный тест уровня (12 вопросов)': 'Full Placement Test (12 questions)',
    'Следующий вопрос →': 'Next question →',
    'Завершить тест ✓': 'Finish test ✓',
    'Загрузка вопросов…': 'Loading questions…'
  };

  const PATTERNS = [
    [/^Задание\s+(\d+)\s+из\s+(\d+)$/, 'Exercise $1 of $2'],
    [/^Стр\.\s*(\d+)\s+из\s+(\d+)\s*·\s*(\d+)[–-](\d+)\s+из\s+(\d+)$/, 'Page $1 of $2 · $3–$4 of $5'],
    [/^Вопрос\s+(\d+)\s+из\s+(\d+)$/, 'Question $1 of $2'],
    [/^Вопрос\s+(\d+)\s*\/\s*(\d+)$/, 'Question $1 / $2'],
    [/^Уровень:\s*(.+)$/, 'Level: $1'],
    [/^Уровень\s+(.+)$/, 'Level $1'],
    [/^Офлайн-кэш:\s*(\d+)$/, 'Offline cache: $1'],
    [/^Все\s*\((\d+)\)$/, 'All ($1)'],
    [/^Несделанные\s*\((\d+)\)$/, 'To do ($1)'],
    [/^Сделанные\s*\((\d+)\)$/, 'Done ($1)'],
    [/^Реплик:\s*(\d+)\s*·\s*Ошибок:\s*(\d+)$/, 'Turns: $1 · Errors: $2'],
    [/^(\d+)\s*\/\s*20\s*мин$/, '$1 / 20 min'],
    [/^(\d+)\s*\/\s*20\s*мин\s*\((\d+%)\)$/, '$1 / 20 min ($2)'],
    [/^Задание\s*#(\d+)$/, 'Exercise #$1'],
    [/^Продолжить:\s*(.+)$/, (_, s) => 'Continue: ' + (EXACT[s.trim()] || s)],
    [/^(\d+)\s+(?:день|дня|дней)$/, '$1 d'],
    [/^(\d+)\s+(?:слово|слова|слов)$/, '$1 words'],
    [/^Изучено\s*\(SRS\):\s*(\d+)$/, 'Mastered (SRS): $1'],
    [/^Уровень определён:\s*(.+)$/, 'Level determined: $1'],
    [/^(\d+)\s+своими словами\s*\((\d+%)\)\s*\/\s*(\d+)\s+с подсказкой$/, '$1 on your own ($2) / $3 with hint']
  ];

  const origTextMap = new WeakMap();
  const origAttrMap = new WeakMap();
  let isApplying = false;

  const SUPPORTED = ['ru', 'en', 'es', 'pl'];
  function normalizeLang(lang) {
    const v = String(lang || '').trim().toLowerCase();
    return SUPPORTED.includes(v) ? v : 'ru';
  }

  function getUiLang() {
    try {
      return normalizeLang(localStorage.getItem(STORAGE_KEY));
    } catch {
      return 'ru';
    }
  }

  const EXACT_ES = {
    'Онлайн': 'En línea',
    'Офлайн': 'Sin conexión',
    'НАВИГАЦИЯ': 'NAVEGACIÓN',
    'Сегодня': 'Hoy',
    'Диалоги (10)': 'Diálogos (10)',
    'Чат-тренажёр': 'Chat tutor',
    'Практика': 'Práctica',
    'Словарь (SRS)': 'Diccionario (SRS)',
    'Прогресс': 'Progreso',
    'Профиль': 'Perfil',
    'Тёмная тема': 'Tema oscuro',
    'Светлая тема': 'Tema claro',
    'Ваш темп — регулярная практика без стресса': 'Tu ritmo — práctica regular sin estrés',
    'Вход в аккаунт': 'Iniciar sesión',
    'ИНТЕЛЛЕКТУАЛЬНЫЙ ЯЗЫКОВОЙ АССИСТЕНТ': 'ASISTENTE INTELIGENTE DE IDIOMAS',
    'Практикуйте язык': 'Practica un idioma',
    'без страха ошибки': 'sin miedo a equivocarte',
    'Говорите с чутким ИИ-собеседником на реальные темы. Система не перебивает, подробно объясняет правила после разговора и тренирует спонтанную речь без заготовок.':
      'Habla con un compañero de IA empático sobre temas reales. El sistema nunca interrumpe, explica las reglas después y entrena el habla espontánea.',
    'Начать диалог без регистрации': 'Iniciar diálogo sin registro',
    'Начать диалог': 'Iniciar diálogo',
    'Продолжить занятие': 'Continuar sesión',
    '📊 Полный тест (12 вопросов)': '📊 Test completo (12 preguntas)',
    'ПЛАН ДНЯ (5–20 МИНУТ)': 'PLAN DIARIO (5–20 MIN)',
    'Шаги сегодняшнего прогресса': 'Pasos de progreso de hoy',
    '✨ План от Gemini': '✨ Plan de Gemini',
    'РЕКОМЕНДУЕМ ПОВТОРИТЬ': 'RECOMENDADO REPASAR',
    'Повторить': 'Repasar',
    'Заменить': 'Cambiar',
    'БЫСТРЫЙ СТАРТ': 'INICIO RÁPIDO',
    'Определим ваш уровень': 'Comprobemos tu nivel',
    'Ответьте на 3 вопроса, чтобы ИИ-тренер адаптировал лексику и темп речи под вас.':
      'Responde 3 preguntas rápidas para que el tutor de IA adapte el vocabulario y el ritmo.',
    'Изучаемый язык': 'Idioma objetivo',
    'Цель обучения': 'Objetivo',
    'Путешествия': 'Viajes',
    'Работа и карьера': 'Trabajo y carrera',
    'Учёба и экзамены': 'Estudios y exámenes',
    'Пройти позже': 'Omitir por ahora',
    'Ответить': 'Siguiente',
    'Перейти →': 'Ir →',
    'Живые диалоги': 'Diálogos reales',
    '10 прикладных сценариев для жизни и работы': '10 escenarios prácticos para la vida y el trabajo',
    'Мягкая обратная связь': 'Feedback amable',
    'Бот не перебивает и объясняет ошибки после': 'No interrumpe y explica hasta 3 errores',
    'Режим «Без заготовки»': 'Modo espontáneo',
    'Тренировка спонтанной речи своими словами': 'Practica hablar con tus propias palabras',
    'ВЫБЕРИТЕ СИТУАЦИЮ': 'ELIGE UNA SITUACIÓN',
    'Каталог диалогов': 'Catálogo de diálogos',
    'ЗАКРЕПЛЕНИЕ МАТЕРИАЛА': 'PRÁCTICA Y REPASO',
    '↻ Новые задания': '↻ Nuevos ejercicios',
    'Все типы': 'Todos',
    'История и офлайн': 'Historial y offline',
    'Проверить': 'Comprobar',
    'Введите ответ...': 'Escribe tu respuesta...',
    'НАСТРОЙКИ ПРОФИЛЯ': 'AJUSTES DEL PERFIL',
    'Личные данные и обучение': 'Datos personales y aprendizaje',
    'Язык интерфейса': 'Idioma de la interfaz',
    'Сохранить настройки': 'Guardar ajustes',
    '🔔 Проверить уведомление': '🔔 Probar notificación'
  };

  const EXACT_PL = {
    'Онлайн': 'Online',
    'Офлайн': 'Offline',
    'НАВИГАЦИЯ': 'NAWIGACJA',
    'Сегодня': 'Dziś',
    'Диалоги (10)': 'Dialogi (10)',
    'Чат-тренажёр': 'Czat z AI',
    'Практика': 'Praktyka',
    'Словарь (SRS)': 'Słownik (SRS)',
    'Прогресс': 'Postępy',
    'Профиль': 'Profil',
    'Тёмная тема': 'Ciemny motyw',
    'Светлая тема': 'Jasny motyw',
    'Ваш темп — регулярная практика без стресса': 'Twoje tempo — regularna praktyka bez stresu',
    'Вход в аккаунт': 'Zaloguj się',
    'ИНТЕЛЛЕКТУАЛЬНЫЙ ЯЗЫКОВОЙ АССИСТЕНТ': 'INTELIGENTNY ASYSTENT JĘZYKOWY',
    'Практикуйте язык': 'Ćwicz język',
    'без страха ошибки': 'bez strachu przed błędami',
    'Говорите с чутким ИИ-собеседником на реальные темы. Система не перебивает, подробно объясняет правила после разговора и тренирует спонтанную речь без заготовок.':
      'Rozmawiaj z empatycznym partnerem AI na życiowe tematy. System nie przerywa, wyjaśnia zasady po rozmowie i trenuje spontaniczną mowę.',
    'Начать диалог без регистрации': 'Rozpocznij dialog bez rejestracji',
    'Начать диалог': 'Rozpocznij dialog',
    'Продолжить занятие': 'Kontynuuj sesję',
    '📊 Полный тест (12 вопросов)': '📊 Pełny test (12 pytań)',
    'ПЛАН ДНЯ (5–20 МИНУТ)': 'PLAN DNIA (5–20 MIN)',
    'Шаги сегодняшнего прогресса': 'Dzisiejsze kroki',
    '✨ План от Gemini': '✨ Plan Gemini',
    'РЕКОМЕНДУЕМ ПОВТОРИТЬ': 'ZALECANA POWTÓRKA',
    'Повторить': 'Powtórz',
    'Заменить': 'Zmień',
    'БЫСТРЫЙ СТАРТ': 'SZYBKI START',
    'Определим ваш уровень': 'Sprawdźmy Twój poziom',
    'Ответьте на 3 вопроса, чтобы ИИ-тренер адаптировал лексику и темп речи под вас.':
      'Odpowiedz na 3 krótkie pytania, aby trener AI dopasował słownictwo i tempo.',
    'Изучаемый язык': 'Język docelowy',
    'Цель обучения': 'Cel nauki',
    'Путешествия': 'Podróże',
    'Работа и карьера': 'Praca i kariera',
    'Учёба и экзамены': 'Nauka i egzaminy',
    'Пройти позже': 'Pomiń na razie',
    'Ответить': 'Dalej',
    'Перейти →': 'Przejdź →',
    'Живые диалоги': 'Żywe dialogi',
    '10 прикладных сценариев для жизни и работы': '10 praktycznych scenariuszy z życia i pracy',
    'Мягкая обратная связь': 'Łagodny feedback',
    'Бот не перебивает и объясняет ошибки после': 'Bot nie przerywa i omawia do 3 błędów',
    'Режим «Без заготовки»': 'Tryb spontaniczny',
    'Тренировка спонтанной речи своими словами': 'Ćwicz spontaniczną mowę własnymi słowami',
    'ВЫБЕРИТЕ СИТУАЦИЮ': 'WYBIERZ SYTUACJĘ',
    'Каталог диалогов': 'Katalog dialogów',
    'ЗАКРЕПЛЕНИЕ МАТЕРИАЛА': 'PRAKTYKA I POWTÓRKA',
    '↻ Новые задания': '↻ Nowe zadania',
    'Все типы': 'Wszystkie',
    'История и офлайн': 'Historia i offline',
    'Проверить': 'Sprawdź',
    'Введите ответ...': 'Wpisz odpowiedź...',
    'НАСТРОЙКИ ПРОФИЛЯ': 'USTAWIENIA PROFILU',
    'Личные данные и обучение': 'Dane osobowe i nauka',
    'Язык интерфейса': 'Język interfejsu',
    'Сохранить настройки': 'Zapisz ustawienia',
    '🔔 Проверить уведомление': '🔔 Sprawdź powiadomienie'
  };

  function translateString(str, lang) {
    if (!str || lang === 'ru') return str;
    const trimmed = str.trim();
    if (!trimmed) return str;

    const dict = lang === 'es' ? EXACT_ES : (lang === 'pl' ? EXACT_PL : EXACT);
    let out = dict[trimmed] || (lang !== 'en' ? EXACT[trimmed] : undefined);
    if (!out) {
      for (const [re, rep] of PATTERNS) {
        if (re.test(trimmed)) {
          out = trimmed.replace(re, rep);
          break;
        }
      }
    }
    if (!out) return str;
    const lead = str.match(/^\s*/)[0];
    const trail = str.match(/\s*$/)[0];
    return lead + out + trail;
  }

  function shouldSkipElement(el) {
    if (!el || el.nodeType !== 1) return false;
    const tag = el.tagName;
    if (tag === 'SCRIPT' || tag === 'STYLE' || tag === 'NOSCRIPT' || tag === 'TEXTAREA' || tag === 'CODE') {
      return true;
    }
    if (el.classList && (
      el.classList.contains('interactive-word') ||
      el.classList.contains('voice-transcript-text') ||
      el.classList.contains('lang-toggle')
    )) {
      return true;
    }
    return false;
  }

  function processTextNode(node, lang) {
    const parent = node.parentElement;
    if (!parent || shouldSkipElement(parent)) return;
    if (parent.closest('.interactive-word, .dict-word-col b, .voice-transcript-text, .lang-toggle')) return;

    if (!origTextMap.has(node)) {
      origTextMap.set(node, node.nodeValue);
    }
    const orig = origTextMap.get(node);
    const target = lang !== 'ru' ? translateString(orig, lang) : orig;
    if (node.nodeValue !== target) {
      node.nodeValue = target;
    }
  }

  function processAttributes(el, lang) {
    if (!el || el.nodeType !== 1 || shouldSkipElement(el)) return;
    const attrs = ['placeholder', 'title', 'aria-label'];
    let saved = origAttrMap.get(el);
    if (!saved) {
      saved = {};
      for (const a of attrs) {
        if (el.hasAttribute(a)) saved[a] = el.getAttribute(a);
      }
      origAttrMap.set(el, saved);
    }
    for (const a of attrs) {
      if (saved[a] === undefined) continue;
      const target = lang !== 'ru' ? translateString(saved[a], lang) : saved[a];
      if (el.getAttribute(a) !== target) {
        el.setAttribute(a, target);
      }
    }
  }

  function applyTree(root, lang) {
    if (!root) return;
    if (root.nodeType === 3) {
      processTextNode(root, lang);
      return;
    }
    if (root.nodeType !== 1 || shouldSkipElement(root)) return;

    processAttributes(root, lang);
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT);
    let cur = walker.currentNode;
    while (cur) {
      if (cur.nodeType === 3) {
        processTextNode(cur, lang);
      } else if (cur.nodeType === 1) {
        processAttributes(cur, lang);
      }
      cur = walker.nextNode();
    }
  }

  function updateControls(lang) {
    document.documentElement.lang = lang;
    document.title = lang === 'en'
      ? 'LinguaBot — AI Language Learning Coach'
      : lang === 'es'
        ? 'LinguaBot — Entrenador de idiomas con IA'
        : lang === 'pl'
          ? 'LinguaBot — Trener językowy AI'
          : 'LinguaBot — ИИ-тренер иностранных языков';

    const topSel = document.getElementById('ui-lang-toggle');
    if (topSel && topSel.value !== lang) {
      topSel.value = lang;
    }
    const navSel = document.getElementById('nav-lang-select');
    if (navSel && navSel.value !== lang) {
      navSel.value = lang;
    }
    const profSel = document.getElementById('profile-ui-lang');
    if (profSel && profSel.value !== lang) {
      profSel.value = lang;
    }
  }

  function setUiLang(lang) {
    const normalized = normalizeLang(lang);
    try {
      localStorage.setItem(STORAGE_KEY, normalized);
    } catch {}
    isApplying = true;
    try {
      applyTree(document.body, normalized);
      updateControls(normalized);
    } finally {
      isApplying = false;
    }
    window.dispatchEvent(new CustomEvent('linguabot:uilangchange', { detail: { lang: normalized } }));
  }

  function init() {
    const lang = getUiLang();
    isApplying = true;
    try {
      if (lang !== 'ru') {
        applyTree(document.body, lang);
      }
      updateControls(lang);
    } finally {
      isApplying = false;
    }

    document.getElementById('ui-lang-toggle')?.addEventListener('change', e => {
      setUiLang(e.target.value);
    });
    document.getElementById('nav-lang-select')?.addEventListener('change', e => {
      setUiLang(e.target.value);
    });
    document.getElementById('profile-ui-lang')?.addEventListener('change', e => {
      setUiLang(e.target.value);
    });

    const observer = new MutationObserver(mutations => {
      const curLang = getUiLang();
      if (isApplying || curLang === 'ru') return;
      isApplying = true;
      try {
        for (const m of mutations) {
          if (m.type === 'characterData') {
            applyTree(m.target, curLang);
          } else if (m.type === 'childList') {
            for (const n of m.addedNodes) applyTree(n, curLang);
          }
        }
      } finally {
        isApplying = false;
      }
    });
      isApplying = true;
      try {
        for (const m of mutations) {
          if (m.type === 'characterData') {
            processTextNode(m.target, 'en');
          } else if (m.type === 'childList') {
            for (const n of m.addedNodes) {
              applyTree(n, 'en');
            }
          }
        }
      } finally {
        isApplying = false;
      }
    });

    observer.observe(document.body, { childList: true, subtree: true, characterData: true });
  }

  window.LinguaI18n = { getUiLang, setUiLang };

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
