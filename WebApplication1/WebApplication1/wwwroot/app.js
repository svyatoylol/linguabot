'use strict';

/**
 * LinguaBot — Интеллектуальный ИИ-тренер для изучения иностранных языков.
 * Полная реализация всех 15 обязательных функций MVP:
 * 1. Гостевой диалог без регистрации
 * 2. Аккаунт и безопасность (крипто-хеш, OAuth, телефон, удаление истории и аккаунта)
 * 3. Профиль и выбор уровня (RU, EN, ES / A1-A2, B1-B2, C1)
 * 4. 10 диалоговых сценариев
 * 5. Гибридный ввод (текст + микрофон с ASR превью и правкой)
 * 6. Режим «Без заготовки» (тренировка спонтанной речи своими словами)
 * 7. Контекстные подсказки (опорные слова и фразы с фиксацией использования)
 * 8. Мгновенная обратная связь (бот не перебивает, разбор до 3 ошибок, отклик ≤ 3 сек)
 * 9. Адаптивные упражнения (грамматика, лексика, аудирование)
 * 10. Личный словарь с интервальным повторением (SRS) и карточками
 * 11. Персональные рекомендации («Рекомендуем повторить»)
 * 12. Дашборд прогресса (стрик, шкала самостоятельности «Своими словами vs С подсказкой», радарная диаграмма)
 * 13. Раздел «Сегодня» (чек-лист из 4 шагов, дневная цель)
 * 14. Мотивация и напоминания (бейджи достижений, opt-in уведомления)
 * 15. Офлайн-режим (PWA Service Worker, идемпотентная синхронизация)
 */

const CONFIG = {
  apiBase: (window.LINGUABOT_CONFIG && window.LINGUABOT_CONFIG.apiBase) || '/api',
  credentials: 'include'
};

const scenarios = [
  {id:'introduction',title:'Знакомство',description:'Представьтесь, расскажите о себе и задайте первые вопросы.',category:'everyday',tag:'Повседневное',icon:'👋',tone:'blue',botRole:'участник языкового клуба',userGoal:'познакомиться и рассказать о себе'},
  {id:'cafe',title:'В кафе',description:'Закажите еду и напитки, уточните состав и оплатите счёт.',category:'everyday',tag:'Повседневное',icon:'☕',tone:'peach',botRole:'официант в уютном кафе',userGoal:'заказать латте и круассан, оплатить счет'},
  {id:'shop',title:'Магазин',description:'Найдите нужную вещь, спросите размер и узнайте цену.',category:'everyday',tag:'Повседневное',icon:'🛍️',tone:'mint',botRole:'консультант магазина одежды',userGoal:'выбрать свитер подходящего размера'},
  {id:'directions',title:'Дорога',description:'Спросите, как пройти к нужному месту, и поймите ответ.',category:'travel',tag:'Путешествия',icon:'🧭',tone:'violet',botRole:'прохожий на улице',userGoal:'узнать путь до ближайшей станции метро'},
  {id:'transport',title:'Транспорт',description:'Купите билет, уточните маршрут и время отправления.',category:'travel',tag:'Путешествия',icon:'🚆',tone:'sky',botRole:'кассир на вокзале',userGoal:'купить билет на утренний экспресс'},
  {id:'hotel',title:'Отель',description:'Заселитесь, уточните бронирование и задайте вопросы о номере.',category:'travel',tag:'Путешествия',icon:'🛎️',tone:'pink',botRole:'администратор ресепшена',userGoal:'заселиться в номер с видом на город'},
  {id:'trip',title:'Поездка',description:'Обсудите планы, впечатления и полезные детали путешествия.',category:'travel',tag:'Путешествия',icon:'✈️',tone:'blue',botRole:'друг-путешественник',userGoal:'спланировать экскурсии на выходные'},
  {id:'interview',title:'Собеседование',description:'Расскажите об опыте, навыках и задайте вопросы работодателю.',category:'work',tag:'Работа',icon:'💼',tone:'violet',botRole:'HR-менеджер международной компании',userGoal:'пройти интервью на позицию разработчика'},
  {id:'business-meeting',title:'Деловая встреча',description:'Познакомьтесь с коллегами, обсудите задачу и договорённости.',category:'work',tag:'Работа',icon:'🤝',tone:'mint',botRole:'руководитель проекта',userGoal:'обсудить спринт и распределение задач'},
  {id:'film',title:'Обсуждение фильма',description:'Поделитесь впечатлениями, мнением и любимыми сценами.',category:'everyday',tag:'Повседневное',icon:'🎬',tone:'peach',botRole:'друг-киноман',userGoal:'обсудить впечатления от новой кинопремьеры'}
];

const assessmentQuestions = [
  {
    id: 'self_intro',
    prompt: 'Как вы обычно представитесь на изучаемом языке?',
    options: [
      {value:'beginner',title:'Мне пока сложно',detail:'Я знаю только отдельные слова'},
      {value:'basic',title:'Могу назвать своё имя и город',detail:'Могу составить простую базовую фразу'},
      {value:'confident',title:'Свободно рассказываю о себе',detail:'Использую развернутые предложения'}
    ]
  },
  {
    id: 'listening',
    prompt: 'Как вы воспринимаете речь носителя на слух?',
    options: [
      {value:'beginner',title:'Почти ничего без перевода',detail:'Теряюсь при быстрой речи'},
      {value:'basic',title:'Понимаю знакомые слова и суть',detail:'Улавливаю общий смысл темы'},
      {value:'confident',title:'Понимаю детали без затруднений',detail:'Могу переспросить при необходимости'}
    ]
  },
  {
    id: 'spontaneous',
    prompt: 'Что происходит, когда вам нужно ответить спонтанно без подготовки?',
    options: [
      {value:'beginner',title:'Испытываю ступор и страх ошибки',detail:'Трудно начать фразу'},
      {value:'basic',title:'Делаю паузы, но формулирую ответ',detail:'Иногда путаю грамматику'},
      {value:'confident',title:'Говорю бегло своими словами',detail:'Легко перефразирую мысль'}
    ]
  }
];

const state = {
  page: 'today',
  previousPage: 'catalog',
  authMode: 'login',
  assessmentIndex: 0,
  assessmentAnswers: [],
  activeFilter: 'all',
  activePracticeCategory: 'all',
  practiceIndex: 0,
  practiceViewMode: 'list',
  practicePageSize: 6,
  practiceStatusFilter: 'all',
  practiceAnswers: {},
  activeSessionId: null,
  activeDialogue: null,
  startingDialogue: false,
  hintUsedForCurrentTurn: false,
  isFinishingDialogue: false,
  pendingMessagePromise: null,
  isRecording: false,
  speechRecognition: null,
  voiceSocket: null,
  voiceRecorder: null,
  voiceStream: null,
  voiceChunks: [],
  voiceModeActive: false,
  voicePlayback: null,
  voiceRecognition: null,
  voiceLiveTranscript: '',
  profile: {
    name: 'Гость',
    email: 'email не указан',
    nativeLanguage: 'ru',
    targetLanguage: 'en',
    level: 'A1-A2',
    role: 'travel',
    remindersEnabled: false,
    remindersTime: '19:00',
    timeZone: 'UTC+3'
  },
  dictionary: [],
  flashcardsQueue: [],
  currentFlashcardIndex: 0,
  dailyPlan: [],
  exercises: [],
  pendingWordToSave: null,
  placementTest: {
    testId: null,
    questions: [],
    currentIndex: 0,
    answers: {},
    correctCount: 0
  },
  dialogueHistory: [],
  recommendation: null,
  phoneStep: 1
};

const $ = (sel, root = document) => root.querySelector(sel);
const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];

function escapeHTML(str) {
  return String(str ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
}

async function apiRequest(path, { method = 'GET', body, headers = {} } = {}) {
  const url = `${CONFIG.apiBase.replace(/\/$/, '')}${path}`;
  const uiLang = (window.LinguaI18n && window.LinguaI18n.getUiLang()) || 'ru';
  const requestHeaders = { 'Accept': 'application/json', 'X-Ui-Lang': uiLang, ...headers };
  const options = { method, headers: requestHeaders, credentials: CONFIG.credentials };

  if (body !== undefined) {
    requestHeaders['Content-Type'] = 'application/json';
    options.body = JSON.stringify(body);
  }

  let response;
  try {
    response = await fetch(url, options);
  } catch (err) {
    return handleOfflineRequest(path, method, body);
  }

  let payload = null;
  if (response.status !== 204) {
    const contentType = response.headers.get('content-type') || '';
    if (contentType.includes('application/json')) {
      payload = await response.json().catch(() => null);
    } else {
      const text = await response.text().catch(() => '');
      payload = text ? { message: text } : null;
    }
  }

  if (!response.ok) {
    const error = new Error(payload?.error || payload?.message || `Ошибка сервера (${response.status})`);
    error.status = response.status;
    throw error;
  }

  return payload;
}

function saveOfflineSnapshot(key, value) {
  try {
    localStorage.setItem(key, JSON.stringify(value));
  } catch {}
}

function loadOfflineSnapshot(key, fallback = null) {
  try {
    const raw = localStorage.getItem(key);
    if (!raw) return fallback;
    return JSON.parse(raw);
  } catch {
    return fallback;
  }
}

function handleOfflineRequest(path, method, body) {
  console.warn('[Offline Mode] Serving from local cache:', method, path);
  const upperMethod = (method || 'GET').toUpperCase();
  if (upperMethod !== 'GET') {
    const offlineErr = new Error('Действие недоступно без подключения к интернету.');
    offlineErr.isOffline = true;
    throw offlineErr;
  }

  const uid = getCurrentUserCacheId();
  const activeLang = (state.profile?.targetLanguage || getActiveLanguage() || 'en').toLowerCase();

  if (path.includes('/profile/stats')) {
    return { languages: [] };
  }
  if (path.includes('/profile')) {
    const cachedProfile = loadOfflineSnapshot(`linguabot_offline_profile_${uid}`, null);
    return cachedProfile || state.profile;
  }
  if (path.includes('/daily-plan')) {
    let lang = activeLang;
    try {
      const parsed = new URL(path, window.location.origin);
      lang = (parsed.searchParams.get('language') || activeLang).toLowerCase();
    } catch {}
    const cachedPlan = loadOfflineSnapshot(`linguabot_offline_daily_plan_${uid}_${lang}`, null);
    if (cachedPlan && Array.isArray(cachedPlan.items)) return cachedPlan;
    return { items: state.dailyPlan || [] };
  }
  if (path.includes('/dictionary')) {
    let lang = activeLang;
    try {
      const parsed = new URL(path, window.location.origin);
      lang = (parsed.searchParams.get('language') || activeLang).toLowerCase();
    } catch {}
    const cachedDict = loadOfflineSnapshot(`linguabot_offline_dictionary_${uid}_${lang}`, null)
      || loadOfflineSnapshot(`linguabot_offline_dictionary_${uid}_all`, null);
    if (cachedDict && Array.isArray(cachedDict.words)) return cachedDict;
    return { words: state.dictionary || [] };
  }
  if (path.includes('/exercises')) {
    try {
      const parsed = new URL(path, window.location.origin);
      const lang = (parsed.searchParams.get('language') || activeLang).toLowerCase();
      const cat = (parsed.searchParams.get('category') || 'offline').trim();
      const cached = getCachedOfflineExercises(lang);
      if (path.includes('/exercises/history')) {
        const filtered = (cat && cat.toLowerCase() !== 'all' && cat.toLowerCase() !== 'offline')
          ? cached.filter(e => (e.category || '').toLowerCase() === cat.toLowerCase())
          : cached;
        return {
          language: lang,
          total: filtered.length,
          aiCount: filtered.filter(e => e.isAiGenerated).length,
          masteredCount: filtered.filter(e => e.isMastered).length,
          exercises: filtered
        };
      }
      if (cat && cat.toLowerCase() !== 'all' && cat.toLowerCase() !== 'offline') {
        const byCat = cached.filter(e => (e.category || '').toLowerCase() === cat.toLowerCase());
        return byCat;
      }
      return cached;
    } catch {}
    return [];
  }
  if (path.includes('/recommendations')) {
    let lang = activeLang;
    try {
      const parsed = new URL(path, window.location.origin);
      lang = (parsed.searchParams.get('language') || activeLang).toLowerCase();
    } catch {}
    const cachedRecs = loadOfflineSnapshot(`linguabot_offline_recommendations_${uid}_${lang}`, null);
    if (cachedRecs && Array.isArray(cachedRecs.recommendations)) return cachedRecs;
    return { recommendations: state.recommendation ? [state.recommendation] : [] };
  }
  const offlineErr = new Error('Действие недоступно без подключения к интернету.');
  offlineErr.isOffline = true;
  throw offlineErr;
}

function toast(message, type = '') {
  const region = $('#toast-region');
  if (!region) return;

  // Prevent excessive stack: maximum 2 toasts at a time
  const existing = region.querySelectorAll('.toast');
  if (existing.length >= 2) {
    existing[0].remove();
  }

  const item = document.createElement('div');
  item.className = `toast${type ? ` ${type}` : ''}`;
  item.textContent = message;
  region.append(item);

  const timer = window.setTimeout(() => {
    item.classList.add('toast-out');
    setTimeout(() => item.remove(), 250);
  }, 2200);

  item.addEventListener('click', () => {
    clearTimeout(timer);
    item.remove();
  });
}

/* ======================================================== */
/* THEME MANAGEMENT (Light / Dark / System)                 */
/* ======================================================== */
function initTheme() {
  const savedTheme = localStorage.getItem('linguabot_theme') || 'system';
  applyTheme(savedTheme, false);

  if (window.matchMedia) {
    window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', () => {
      if ((localStorage.getItem('linguabot_theme') || 'system') === 'system') {
        applyTheme('system', false);
      }
    });
  }
}

function applyTheme(theme, save = true) {
  if (save) {
    localStorage.setItem('linguabot_theme', theme);
  }
  let effectiveTheme = theme;
  if (theme === 'system') {
    const prefersDark = window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches;
    effectiveTheme = prefersDark ? 'dark' : 'light';
  }

  document.documentElement.setAttribute('data-theme', effectiveTheme);
  if (document.body) {
    document.body.setAttribute('data-theme', effectiveTheme);
  }

  const isDark = effectiveTheme === 'dark';
  const label = isDark ? 'Светлая тема' : 'Тёмная тема';

  const navIcon = $('#nav-theme-icon');
  if (navIcon) navIcon.textContent = isDark ? '☀️' : '🌙';

  const navLabel = $('#nav-theme-label');
  if (navLabel) navLabel.textContent = label;

  const profileSelect = $('#profile-theme-select');
  if (profileSelect && profileSelect.value !== theme) {
    profileSelect.value = theme;
  }
}

function toggleTheme() {
  const current = document.documentElement.getAttribute('data-theme') || 'light';
  const next = current === 'dark' ? 'light' : 'dark';
  applyTheme(next, true);

  // Clear existing theme toasts to prevent stacking on rapid clicks
  const region = $('#toast-region');
  if (region) {
    region.querySelectorAll('.toast').forEach(t => {
      if (t.textContent.includes('тема')) t.remove();
    });
  }

  toast(next === 'dark' ? '🌙 Включена тёмная тема' : '☀️ Включена светлая тема');
}

function setBusy(btn, busy, text = 'Обработка…') {
  if (!btn) return;
  if (busy) {
    btn.dataset.origText = btn.innerHTML;
    btn.disabled = true;
    btn.textContent = text;
  } else {
    btn.disabled = false;
    if (btn.dataset.origText) {
      btn.innerHTML = btn.dataset.origText;
      delete btn.dataset.origText;
    }
  }
}

function setMessage(el, text = '', type = '') {
  if (!el) return;
  el.textContent = text;
  el.className = `form-message${type ? ` ${type}` : ''}`;
}

/* ======================================================== */
/* ROUTING & NAVIGATION                                    */
/* ======================================================== */

function openMenu() {
  const menu = $('#main-nav'), toggle = $('#menu-toggle');
  if (!menu || !toggle) return;
  menu.hidden = false;
  menu.classList.add('open');
  toggle.setAttribute('aria-expanded', 'true');
}

function closeMenu() {
  const menu = $('#main-nav'), toggle = $('#menu-toggle');
  if (!menu || !toggle) return;
  menu.hidden = true;
  menu.classList.remove('open');
  toggle.setAttribute('aria-expanded', 'false');
}

function toggleMenu() {
  const menu = $('#main-nav');
  if (!menu) return;
  const isClosed = menu.hidden || !menu.classList.contains('open');
  if (isClosed) openMenu();
  else closeMenu();
}

async function resumeActiveSession(sessionId, fallbackToIntro = true) {
  if (!sessionId || state.startingDialogue) return;
  state.startingDialogue = true;
  try {
    const data = await apiRequest(`/dialogues/${sessionId}`);
    state.activeDialogue = {
      sessionId: data.id || sessionId,
      scenarioId: data.scenario?.id || data.scenarioId || data.scenario || 'introduction',
      scenario: data.scenario,
      mode: data.mode || 'Standard',
      languageCode: data.languageCode || getActiveLanguage(),
      targetLanguage: data.languageCode || getActiveLanguage(),
      level: data.level || state.profile.level,
      messages: data.messages || []
    };
    state.activeSessionId = state.activeDialogue.sessionId;
    openChatScreen(state.activeDialogue);
  } catch (err) {
    state.activeSessionId = null;
    state.activeDialogue = null;
    if (fallbackToIntro) {
      state.startingDialogue = false;
      await startDialogue('introduction');
    } else {
      toast(err.message || 'Не удалось загрузить диалог.', 'error');
    }
  } finally {
    state.startingDialogue = false;
  }
}

function navigate(page, { skipProfileLoad = false } = {}) {
  const valid = ['today', 'catalog', 'chat', 'practice', 'dictionary', 'progress', 'profile'];
  if (!valid.includes(page)) page = 'today';

  if (state.page === 'chat' && page !== 'chat' && (state.voiceModeActive || state.voiceSocket)) {
    toggleVoicePanel(false);
  }

  state.previousPage = state.page;
  state.page = page;

  $$('.page').forEach(sec => sec.classList.toggle('active', sec.id === `page-${page}`));
  $$('.nav-link').forEach(btn => btn.classList.toggle('active', btn.dataset.page === page));

  if (window.location.hash !== `#${page}`) {
    window.location.hash = page;
  }
  closeMenu();
  window.scrollTo({ top: 0, behavior: 'smooth' });

  if (page === 'today') loadDailyPlan();
  if (page === 'catalog') renderScenarios();
  if (page === 'chat' && !state.startingDialogue) {
    if (!state.activeSessionId) {
      startDialogue('introduction');
      return;
    }
    const needsLoad = !state.activeDialogue ||
      state.activeDialogue.sessionId !== state.activeSessionId ||
      $('#chat-messages')?.children.length === 0;
    if (needsLoad) {
      resumeActiveSession(state.activeSessionId, true);
      return;
    }
  }
  if (page === 'practice') loadPracticeExercises(state.activePracticeCategory);
  if (page === 'dictionary') loadDictionary();
  if (page === 'progress') loadProgressDashboard();
  if (page === 'profile' && !skipProfileLoad) loadProfile();
}

function showModal(id) {
  const m = typeof id === 'string' ? $(`#${id}`) : id;
  if (m) {
    m.hidden = false;
    document.body.classList.add('modal-open');
  }
}

function hideModal(id) {
  const m = typeof id === 'string' ? $(`#${id}`) : id;
  if (m) {
    m.hidden = true;
    if (!$$('.modal-backdrop:not([hidden])').length) {
      document.body.classList.remove('modal-open');
    }
  }
}

/* ======================================================== */
/* 1. TODAY & ONBOARDING ASSESSMENT                        */
/* ======================================================== */

let _dailyPlanPromise = null;
let _dailyPlanPromiseLang = null;

async function loadDailyPlan(lang) {
  const activeLang = lang || getActiveLanguage();
  if (_dailyPlanPromise && _dailyPlanPromiseLang === activeLang) {
    return _dailyPlanPromise;
  }
  _dailyPlanPromiseLang = activeLang;
  _dailyPlanPromise = (async () => {
    try {
      const data = await apiRequest(`/daily-plan?language=${encodeURIComponent(activeLang)}`);
      if (data?.items) {
        state.dailyPlan = data.items;
        if (navigator.onLine) {
          saveOfflineSnapshot(`linguabot_offline_daily_plan_${getCurrentUserCacheId()}_${activeLang.toLowerCase()}`, data);
        }
        renderDailyPlan(data);
      }
      if (data?.activeSessionId) {
        state.activeSessionId = data.activeSessionId;
        $('#resume-daily-dialogue').textContent = `Продолжить: ${data.activeScenario || 'Диалог'}`;
        $('#resume-daily-dialogue').hidden = false;
      } else {
        $('#resume-daily-dialogue').hidden = true;
      }
      await loadRecommendations();
    } catch (err) {
      console.error('Daily plan error:', err);
    } finally {
      _dailyPlanPromise = null;
      _dailyPlanPromiseLang = null;
    }
  })();
  return _dailyPlanPromise;
}

async function regenerateDailyPlan() {
  const btn = $('#btn-regenerate-daily-plan');
  setBusy(btn, true, 'Генерация…');
  try {
    const activeLang = getActiveLanguage();
    const data = await apiRequest(`/daily-plan/regenerate?language=${encodeURIComponent(activeLang)}`, { method: 'POST' });
    if (data?.items) {
      state.dailyPlan = data.items;
      renderDailyPlan(data);
      toast('Персональный план дня составлен Gemini AI!', 'success');
      await loadProfile();
      await loadProgressDashboard();
    }
  } catch (err) {
    toast(err.message, 'error');
  } finally {
    setBusy(btn, false);
  }
}

function renderDailyPlan(data) {
  const container = $('#daily-steps-list');
  if (!container) return;

  if (data.progressPercent !== undefined) {
    const mins = data.completedMinutes !== undefined ? data.completedMinutes : 0;
    const goal = data.goalMinutes || 20;
    $('#daily-goal-pill').textContent = `${mins} / ${goal} мин (${data.progressPercent}%)`;
  }

  container.innerHTML = data.items.map(item => `
    <div class="daily-step-item ${item.isCompleted ? 'completed' : ''}" data-step-id="${item.id}">
      <input type="checkbox" ${item.isCompleted ? 'checked' : ''} aria-label="Отметить шаг">
      <div class="step-info">
        <div class="step-title-row">
          <b>${escapeHTML(item.title)}</b>
          <span class="badge-gemini">✨ ${escapeHTML(item.source || 'LinguaBot Engine')}</span>
        </div>
        <small>${escapeHTML(item.subtitle)}</small>
      </div>
      <button class="step-btn" data-target="${escapeHTML(item.actionTarget)}" type="button">Перейти →</button>
    </div>
  `).join('');
}

async function loadRecommendations(lang) {
  try {
    const activeLang = (lang || state.profile?.targetLanguage || getActiveLanguage() || 'en').toLowerCase();
    const res = await apiRequest(`/recommendations?language=${encodeURIComponent(activeLang)}`);
    if (res?.recommendations?.length) {
      if (navigator.onLine) {
        saveOfflineSnapshot(`linguabot_offline_recommendations_${getCurrentUserCacheId()}_${activeLang}`, res);
      }
      state.recommendation = res.recommendations[0];
      $('#rec-topic').textContent = state.recommendation.topic;
      $('#rec-desc').textContent = state.recommendation.description;
      $('#recommendation-box').hidden = false;
    }
  } catch {}
}

function renderAssessmentQuestion() {
  const q = assessmentQuestions[state.assessmentIndex];
  if (!q) return;

  const footer = $('.assessment-footer', $('#assessment-form'));
  if (footer) footer.hidden = false;
  $('#assessment-step-label').textContent = `Вопрос ${state.assessmentIndex + 1} из ${assessmentQuestions.length}`;
  const pct = Math.round(((state.assessmentIndex + 1) / assessmentQuestions.length) * 100);
  $('#assessment-percent').textContent = `${pct}%`;
  $('#assessment-progress').style.width = `${pct}%`;

  $('#assessment-question').innerHTML = `
    <h3>${escapeHTML(q.prompt)}</h3>
    <div class="answer-list">
      ${q.options.map((opt, i) => `
        <label class="answer-option">
          <input type="radio" name="assessmentAnswer" value="${opt.value}" ${i === 1 ? 'checked' : ''}>
          <span class="answer-radio"></span>
          <span><b>${escapeHTML(opt.title)}</b><small>${escapeHTML(opt.detail)}</small></span>
        </label>
      `).join('')}
    </div>
  `;
}

async function handleNextAssessment() {
  const checked = $('input[name="assessmentAnswer"]:checked', $('#assessment-form'));
  if (!checked) return;

  const val = checked.value;
  state.assessmentAnswers.push(val);

  if (state.assessmentIndex < assessmentQuestions.length - 1) {
    state.assessmentIndex++;
    renderAssessmentQuestion();
  } else {
    const nextBtn = $('#next-assessment');
    setBusy(nextBtn, true, 'Расчёт уровня…');
    try {
      const res = await apiRequest('/onboarding/assessment/complete', {
        method: 'POST',
        body: {
          answers: state.assessmentAnswers,
          targetLanguage: $('#onboarding-language').value,
          goal: $('#onboarding-goal').value
        }
      });
      state.profile.level = res.level || 'A1-A2';
      toast(`Ваш уровень определён как ${state.profile.level}! Сложность настроена.`, 'success');
      state.assessmentIndex = 0;
      state.assessmentAnswers = [];
      const footer = $('.assessment-footer', $('#assessment-form'));
      if (footer) footer.hidden = true;
      if ($('#assessment-step-label')) $('#assessment-step-label').textContent = 'Тест пройден';
      const qBox = $('#assessment-question');
      if (qBox) {
        qBox.innerHTML = `
          <div class="assessment-complete-summary">
            <h3>Уровень определён: ${escapeHTML(state.profile.level)}</h3>
            <p class="muted small">Сложность диалогов и упражнений настроена. Вы можете пройти тест повторно в любой момент.</p>
            <button class="button button-quiet button-small" id="restart-assessment" type="button">Пройти ещё раз</button>
          </div>
        `;
        $('#restart-assessment')?.addEventListener('click', renderAssessmentQuestion);
      }
      navigate('catalog');
    } catch (err) {
      toast(err.message, 'error');
    } finally {
      setBusy(nextBtn, false);
    }
  }
}

/* ======================================================== */
/* 1.1 FULL PLACEMENT TEST (12 QUESTIONS CEFR)              */
/* ======================================================== */

async function openPlacementTestModal() {
  showModal('placement-modal');
  $('#placement-question-body').hidden = false;
  $('#placement-result-body').hidden = true;
  $('#placement-feedback-box').hidden = true;
  $('#btn-placement-next').disabled = true;
  $('#placement-prompt-text').textContent = 'Подготовка вопросов адаптивного тестирования…';
  $('#placement-options-list').innerHTML = '<div class="muted small">Загрузка вопросов…</div>';

  try {
    const res = await apiRequest('/placement-tests', {
      method: 'POST',
      body: { languageCode: state.profile.targetLanguage || 'en' }
    });

    state.placementTest = {
      testId: res.id,
      questions: res.questions || [],
      currentIndex: 0,
      answers: {},
      correctCount: res.correctAnswers || 0
    };

    const firstUnanswered = state.placementTest.questions.findIndex(q => !q.isAnswered);
    state.placementTest.currentIndex = firstUnanswered >= 0 ? firstUnanswered : 0;

    renderCurrentPlacementQuestion();
  } catch (err) {
    toast('Ошибка загрузки теста: ' + err.message, 'error');
    hideModal('placement-modal');
  }
}

function renderCurrentPlacementQuestion() {
  const pt = state.placementTest;
  const q = pt.questions[pt.currentIndex];
  if (!q) return;

  const total = pt.questions.length || 12;
  const curNum = pt.currentIndex + 1;
  const pct = Math.round((curNum / total) * 100);

  const levelTag = curNum <= 4 ? 'A1–A2' : (curNum <= 8 ? 'B1–B2' : 'C1');
  $('#placement-skill-kicker').textContent = `${(q.skill || 'GRAMMAR').toUpperCase()} · СЛОЖНОСТЬ: ${levelTag}`;
  $('#placement-q-counter').textContent = `Вопрос ${curNum} / ${total}`;
  $('#placement-progress-bar').style.width = `${pct}%`;
  $('#placement-prompt-text').textContent = q.prompt;
  $('#placement-score-live').textContent = `Правильных ответов: ${pt.correctCount} из ${total}`;

  $('#placement-feedback-box').hidden = true;
  $('#btn-placement-next').disabled = !q.isAnswered;
  $('#btn-placement-next').innerHTML = curNum === total ? 'Завершить тест <span>✓</span>' : 'Следующий вопрос <span>→</span>';

  const list = $('#placement-options-list');
  list.innerHTML = (q.options || []).map(opt => {
    let classes = 'placement-opt-btn';
    if (q.isAnswered && q.userAnswer === opt) {
      classes += ' selected';
    }
    return `<button class="${classes}" data-opt="${escapeHTML(opt)}" type="button" ${q.isAnswered ? 'disabled' : ''}>${escapeHTML(opt)}</button>`;
  }).join('');
}

async function handlePlacementOptionSelect(optBtn) {
  const pt = state.placementTest;
  const q = pt.questions[pt.currentIndex];
  if (!q || q.isAnswered) return;

  const selectedAnswer = optBtn.dataset.opt;
  setBusy(optBtn, true, 'Проверка…');

  try {
    const res = await apiRequest(`/placement-tests/${pt.testId}/answers`, {
      method: 'POST',
      body: {
        questionId: q.id,
        answer: selectedAnswer
      }
    });

    q.isAnswered = true;
    q.userAnswer = selectedAnswer;

    if (res.isCorrect) {
      pt.correctCount++;
      optBtn.className = 'placement-opt-btn correct';
    } else {
      optBtn.className = 'placement-opt-btn incorrect';
      $$('.placement-opt-btn', $('#placement-options-list')).forEach(b => {
        if (b.dataset.opt.trim().toLowerCase() === (res.correctAnswer || '').trim().toLowerCase()) {
          b.className = 'placement-opt-btn correct';
        }
      });
    }

    $$('.placement-opt-btn', $('#placement-options-list')).forEach(b => b.disabled = true);

    const fb = $('#placement-feedback-box');
    fb.hidden = false;
    fb.innerHTML = `
      <b>${res.isCorrect ? '✓ Верно!' : '✗ Неверно'}</b>
      <p style="margin:4px 0 0; color:var(--muted)">${escapeHTML(res.explanation || (res.isCorrect ? 'Отличный ответ!' : 'Правильный вариант: ' + res.correctAnswer))}</p>
    `;

    $('#placement-score-live').textContent = `Правильных ответов: ${pt.correctCount} из ${pt.questions.length}`;
    $('#btn-placement-next').disabled = false;
  } catch (err) {
    toast(err.message, 'error');
    setBusy(optBtn, false);
  }
}

async function handleNextPlacementQuestion() {
  const pt = state.placementTest;
  if (pt.currentIndex < pt.questions.length - 1) {
    pt.currentIndex++;
    renderCurrentPlacementQuestion();
  } else {
    const btn = $('#btn-placement-next');
    setBusy(btn, true, 'Анализ уровня…');

    try {
      const res = await apiRequest(`/placement-tests/${pt.testId}/finish`, { method: 'POST' });
      $('#placement-question-body').hidden = true;
      $('#placement-feedback-box').hidden = true;
      $('#placement-result-body').hidden = false;

      const level = res.resultLevel || res.currentLevel || res.CurrentLevel || 'A1-A2';
      state.profile.level = level;
      $('#placement-result-level').textContent = `Ваш уровень: ${res.levelTitle || level}`;
      $('#placement-result-desc').textContent = `${res.recommendation || ''} Результат: ${res.score}% (${res.correctAnswers} из ${res.totalQuestions}).`;

      toast(`Тест завершён! Уровень ${level} установлен в профиле. План дня перестроен под ваш уровень!`, 'success');
      await loadProfile();
      await loadDailyPlan();
    } catch (err) {
      toast(err.message, 'error');
    } finally {
      setBusy(btn, false);
    }
  }
}

/* ======================================================== */
/* OFFLINE QUEUE & IDEMPOTENT SYNC                          */
/* ======================================================== */

function generateClientGuid() {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, ch => {
    const r = Math.random() * 16 | 0;
    const v = ch === 'x' ? r : (r & 0x3 | 0x8);
    return v.toString(16);
  });
}

function getOfflineQueueStorageKey() {
  const uid = (state.profile && state.profile.id) || localStorage.getItem('linguabot_user_id') || 'guest';
  return `linguabot_offline_queue_${uid}`;
}

function queueOfflineAction(action) {
  try {
    const key = getOfflineQueueStorageKey();
    const q = JSON.parse(localStorage.getItem(key) || '[]');
    q.push(action);
    localStorage.setItem(key, JSON.stringify(q));
    toast('Действие сохранено в локальном хранилище (офлайн).', 'info');
  } catch {}
}

let _isSyncingOfflineQueue = false;

async function syncOfflineQueue() {
  if (!navigator.onLine || _isSyncingOfflineQueue) return;
  _isSyncingOfflineQueue = true;
  try {
    const key = getOfflineQueueStorageKey();
    const raw = localStorage.getItem(key);
    const q = JSON.parse(raw || '[]');
    if (!q.length) return;

    const syncedCount = q.length;
    const attempts = q.filter(i => i.type === 'attempt').map(i => i.payload);
    const reviews = q.filter(i => i.type === 'word_review').map(i => i.payload);

    const res = await apiRequest('/offline/sync', {
      method: 'POST',
      body: { attempts, wordReviews: reviews }
    });

    const latestQueue = JSON.parse(localStorage.getItem(key) || '[]');
    const remaining = latestQueue.slice(syncedCount);
    if (remaining.length > 0) {
      localStorage.setItem(key, JSON.stringify(remaining));
    } else {
      localStorage.removeItem(key);
    }
    toast(`Офлайн-синхронизация: передано ${res.syncedAttempts || 0} заданий и ${res.syncedWords || 0} слов!`, 'success');
    if (res.syncedAttempts > 0) {
      const lang = state.profile?.targetLanguage || getActiveLanguage() || 'en';
      if (state.page === 'practice') {
        await loadPracticeExercises(state.activePracticeCategory || 'all');
      } else {
        await preloadUserExerciseHistoryToOfflineCache(lang);
      }
    }
  } catch (err) {
    console.warn('Sync failed:', err);
  } finally {
    _isSyncingOfflineQueue = false;
  }
}

/* ======================================================== */
/* 2. CATALOG OF 10 SCENARIOS                               */
/* ======================================================== */

function renderScenarios() {
  const query = ($('#scenario-search')?.value || '').trim().toLowerCase();
  const visible = scenarios.filter(item => {
    const matchesCategory = state.activeFilter === 'all' || item.category === state.activeFilter;
    const matchesQuery = `${item.title} ${item.description} ${item.tag}`.toLowerCase().includes(query);
    return matchesCategory && matchesQuery;
  });

  const grid = $('#scenario-grid');
  if (!grid) return;

  grid.innerHTML = visible.length ? visible.map(item => `
    <article class="scenario-card">
      <div class="scenario-card-top">
        <span class="scenario-icon ${item.tone}">${item.icon}</span>
        <span class="scenario-tag">${escapeHTML(item.tag)}</span>
      </div>
      <h3>${escapeHTML(item.title)}</h3>
      <p>${escapeHTML(item.description)}</p>
      <div class="scenario-card-bottom">
        <span class="scenario-level">${escapeHTML(state.profile.level || 'A1–A2')}</span>
        <button class="scenario-start" data-scenario="${escapeHTML(item.id)}" type="button" title="Начать диалог">➔</button>
      </div>
    </article>
  `).join('') : '<div class="empty-state">По вашему запросу сценариев не найдено.</div>';

  const curLang = getActiveLanguage();
  $('#catalog-level').textContent = `Уровень: ${state.profile.level || 'A1-A2'} · ${getLanguageName(curLang)}`;
}

function getActiveLanguage() {
  return state.profile.targetLanguage || localStorage.getItem('linguabot_target_lang') || $('#catalog-language-select')?.value || $('#onboarding-language')?.value || 'en';
}

function getLanguageName(code) {
  switch (code) {
    case 'pl': return 'Polski';
    case 'es': return 'Español';
    case 'ru': return 'Русский';
    default: return 'English';
  }
}

async function setLearningLanguage(lang, syncServer = true, reloadPractice = true) {
  if (!lang) return;
  const code = lang.toLowerCase().trim();
  const prevLang = (state.profile.targetLanguage || '').toLowerCase().trim();
  state.profile.targetLanguage = code;
  localStorage.setItem('linguabot_target_lang', code);

  // Sync DOM dropdowns
  const onb = $('#onboarding-language');
  if (onb && onb.value !== code) onb.value = code;

  const cat = $('#catalog-language-select');
  if (cat && cat.value !== code) cat.value = code;

  const prof = $('#profile-language');
  if (prof && prof.value !== code) prof.value = code;

  const dictFilter = $('#dict-lang-filter');
  if (dictFilter && dictFilter.value !== code) {
    dictFilter.value = code;
  }

  const manualLang = $('#manual-lang-select');
  if (manualLang && manualLang.value !== code) {
    manualLang.value = code;
  }

  const lvlEl = $('#catalog-level');
  if (lvlEl) {
    lvlEl.textContent = `Уровень: ${state.profile.level || 'A1-A2'} · ${getLanguageName(code)}`;
  }

  if (reloadPractice && state.page === 'practice' && (syncServer || prevLang !== code)) {
    loadPracticeExercises(state.activePracticeCategory || 'all');
  }

  if (syncServer) {
    try {
      await apiRequest('/profile', {
        method: 'PATCH',
        body: { targetLanguage: code }
      });
      await loadDailyPlan(code);
      await loadDictionary(code);
      await loadProfile();
      await loadProgressDashboard();
      if (state.page === 'practice') {
        await loadPracticeExercises(state.activePracticeCategory || 'all');
      }
    } catch (e) {
      console.warn('Language server sync error:', e);
    }
  }
}

async function startDialogue(scenarioId, mode = 'Standard') {
  state.startingDialogue = true;
  try {
    const targetLanguage = getActiveLanguage();
    state.profile.targetLanguage = targetLanguage;
    toast(`Запуск диалога (${getLanguageName(targetLanguage)})…`);
    const result = await apiRequest('/dialogues', {
      method: 'POST',
      body: {
        scenarioId,
        targetLanguage,
        level: state.profile.level || 'A1-A2',
        goal: state.profile.role || 'travel',
        mode
      }
    });

    state.activeSessionId = result.sessionId || result.dialogueId;
    state.activeDialogue = result;
    openChatScreen(result);
  } catch (err) {
    toast(err.message, 'error');
  } finally {
    state.startingDialogue = false;
  }
}

/* ======================================================== */
/* 3. INTERACTIVE CHAT & VOICE                             */
/* ======================================================== */

function openChatScreen(dialogueData) {
  const scenario = dialogueData.scenario || scenarios.find(s => s.id === dialogueData.scenarioId) || scenarios[0];

  $('#chat-scenario-title').textContent = scenario.title;
  $('#chat-bot-role').textContent = `Собеседник: ${scenario.botRole || 'ИИ-собеседник'}`;
  const curLang = dialogueData.language || dialogueData.languageCode || getActiveLanguage();
  $('#chat-level-badge').textContent = `${state.profile.level || 'A1-A2'} · ${getLanguageName(curLang)}`;
  $('#chat-mode-badge').textContent = dialogueData.mode === 'NoCheatSheet' ? 'Без заготовки' : 'Стандартный';

  const messagesBox = $('#chat-messages');
  messagesBox.innerHTML = '';

  if (Array.isArray(dialogueData.messages) && dialogueData.messages.length > 0) {
    dialogueData.messages.forEach(m => {
      appendMessage(m.role || 'assistant', m.content || '', Boolean(m.usedHint));
    });
  } else if (dialogueData.welcomeMessage) {
    appendMessage('assistant', dialogueData.welcomeMessage);
  }

  toggleVoicePanel(false);
  const transcriptEl = $('#voice-transcript');
  if (transcriptEl) {
    transcriptEl.innerHTML = '<div class="voice-transcript-empty" id="voice-transcript-empty">Здесь появятся ваши реплики и ответы LinguaBot</div>';
  }
  $('#hints-drawer').hidden = true;
  state.hintUsedForCurrentTurn = false;
  $('#speech-preview-bar').hidden = true;
  $('#chat-text-input').value = '';

  navigate('chat');
}

function appendMessage(role, text, usedHint = false) {
  const box = $('#chat-messages');
  if (!box) return;

  const row = document.createElement('div');
  row.className = `chat-row ${role}`;

  let speechText = String(text ?? '');
  let tipText = '';
  if (role === 'assistant') {
    const tipRegex = /\*\(\s*(?:Tip|Совет|Подсказка)\s*:\s*([\s\S]*?)\)\*/i;
    const tipMatch = speechText.match(tipRegex);
    if (tipMatch) {
      tipText = `💡 ${tipMatch[1].trim()}`;
      speechText = speechText.replace(tipRegex, '').trim();
    } else if (speechText.includes('💡')) {
      const tipIdx = speechText.indexOf('💡');
      tipText = speechText.substring(tipIdx).trim();
      speechText = speechText.substring(0, tipIdx).trim();
    }
  }

  let contentHtml = escapeHTML(speechText);
  if (role === 'assistant') {
    contentHtml = speechText.split(/\s+/).map(word => {
      const clean = word.replace(/^[«"“'‘(\[¡¿]+|[»"”'’)\],.!?;:…]+$/g, '').trim();
      if (clean.length > 1) {
        return `<span class="interactive-word" data-word="${escapeHTML(clean)}">${escapeHTML(word)}</span>`;
      }
      return escapeHTML(word);
    }).join(' ');
  }

  const tipHtml = tipText
    ? `<div class="chat-feedback-callout" style="margin-top:8px;padding:8px 12px;background:rgba(245,158,11,0.12);border-left:3px solid #f59e0b;border-radius:6px;font-size:12px;line-height:1.4;color:var(--ink);">${escapeHTML(tipText)}</div>`
    : '';

  row.innerHTML = `
    <div class="msg-avatar ${role === 'user' ? 'user-avatar' : ''}">${role === 'user' ? 'Я' : 'AI'}</div>
    <div class="bubble-wrap">
      <div class="bubble">${contentHtml}${tipHtml}<div class="msg-translation-box" hidden></div></div>
      <div class="bubble-meta">
        ${role === 'assistant' ? `<button class="btn-listen" type="button">▶ Озвучить</button>` : ''}
        <button class="btn-translate-msg" type="button">🌐 Перевести</button>
        ${usedHint ? `<span class="hint-flag">с подсказкой</span>` : ''}
      </div>
    </div>
  `;

  if (role === 'assistant') {
    const listenBtn = $('.btn-listen', row);
    listenBtn?.addEventListener('click', () => speakText(speechText || text, state.profile.targetLanguage));
  }

  const translateBtn = $('.btn-translate-msg', row);
  const translationBox = $('.msg-translation-box', row);
  translateBtn?.addEventListener('click', async () => {
    let textToTranslate = [speechText, tipText].filter(Boolean).join('\n\n').trim() || String(text ?? '').trim();
    if (tipText) {
      const letters = tipText.replace(/[^a-zA-Zа-яА-ЯёЁáéíóúñüąęćłńóśźżÁÉÍÓÚÑÜĄĘĆŁŃÓŚŹŻ]/g, '');
      const cyr = (letters.match(/[а-яА-ЯёЁ]/g) || []).length;
      if (letters.length > 0 && cyr / letters.length >= 0.4) {
        textToTranslate = (speechText || '').trim();
      }
    }
    const sourceText = textToTranslate;
    if (!sourceText || !translationBox) return;

    if (translationBox.dataset.loaded === '1') {
      const nextHidden = !translationBox.hidden;
      translationBox.hidden = nextHidden;
      translateBtn.textContent = nextHidden ? '🌐 Перевести' : 'Скрыть перевод';
      return;
    }

    translateBtn.disabled = true;
    translateBtn.textContent = 'Переводим…';
    try {
      const res = await apiRequest('/dialogues/translate', {
        method: 'POST',
        body: {
          text: sourceText,
          fromLang: state.profile.targetLanguage || 'en',
          toLang: (window.LinguaI18n && window.LinguaI18n.getUiLang()) || state.profile.nativeLanguage || 'ru'
        }
      });
      translationBox.textContent = res?.translation || 'Не удалось перевести';
      translationBox.dataset.loaded = '1';
      translationBox.hidden = false;
      translateBtn.textContent = 'Скрыть перевод';
    } catch (err) {
      toast(err.message || 'Не удалось перевести сообщение', 'error');
      translateBtn.textContent = '🌐 Перевести';
    } finally {
      translateBtn.disabled = false;
    }
  });

  box.appendChild(row);
  box.scrollTop = box.scrollHeight;
}

async function sendChatMessage(content, usedHint = false, isVoice = false) {
  if (!content.trim() || !state.activeSessionId) return;

  const effectiveUsedHint = Boolean(usedHint || state.hintUsedForCurrentTurn);
  state.hintUsedForCurrentTurn = false;

  appendMessage('user', content, effectiveUsedHint);
  $('#chat-text-input').value = '';

  const sendBtn = $('#chat-send-btn');
  setBusy(sendBtn, true, '…');

  const requestPromise = (async () => {
    try {
      const res = await apiRequest(`/dialogues/${state.activeSessionId}/messages`, {
        method: 'POST',
        body: { content, usedHint: effectiveUsedHint, isVoice }
      });

      if (res?.assistantMessage?.content) {
        appendMessage('assistant', res.assistantMessage.content);
      }
    } catch (err) {
      toast(err.message, 'error');
    } finally {
      setBusy(sendBtn, false);
    }
  })();

  state.pendingMessagePromise = requestPromise;
  try {
    await requestPromise;
  } finally {
    if (state.pendingMessagePromise === requestPromise) {
      state.pendingMessagePromise = null;
    }
  }
}

/* ======================================================== */
/* REAL-TIME VOICE CONVERSATION (WebSocket Voice Call)      */
/* ======================================================== */

function setVoiceStatus(status, title, subtitle, phase = '') {
  const statusEl = $('#voice-call-status');
  const titleEl = $('#voice-stage-title');
  const subtitleEl = $('#voice-stage-subtitle');
  if (statusEl) statusEl.textContent = status;
  if (titleEl) titleEl.textContent = title;
  if (subtitleEl) subtitleEl.textContent = subtitle;
  const stage = $('#voice-stage');
  if (stage) stage.dataset.phase = phase;
}

function addVoiceTranscript(role, text, score = null) {
  const list = $('#voice-transcript');
  if (!list || !text) return;
  $('#voice-transcript-empty')?.remove();
  const item = document.createElement('div');
  item.className = `voice-transcript-item ${role}`;
  const label = document.createElement('span');
  label.className = 'voice-transcript-label';
  label.textContent = role === 'user'
    ? (score !== null && score !== undefined ? `Вы · точность ${score}%` : 'Вы')
    : 'LinguaBot';
  const content = document.createElement('p');
  content.textContent = text;
  item.append(label, content);
  list.appendChild(item);
  list.scrollTop = list.scrollHeight;
}

function voiceSocketUrl() {
  const scheme = location.protocol === 'https:' ? 'wss:' : 'ws:';
  const language = state.activeDialogue?.targetLanguage || state.activeDialogue?.language ||
    state.activeDialogue?.languageCode || state.profile?.targetLanguage || 'en';
  const scenario = state.activeDialogue?.scenarioId || state.activeDialogue?.scenario?.id || state.activeDialogue?.scenario || 'introduction';
  const level = state.activeDialogue?.level || state.profile?.level || 'A1-A2';
  const params = new URLSearchParams({ lang: language, scenario, level });
  if (state.activeSessionId) params.set('sessionId', state.activeSessionId);
  return `${scheme}//${location.host}/ws/voice-call?${params.toString()}`;
}

async function connectVoiceMode() {
  if (state.voiceSocket && state.voiceSocket.readyState === WebSocket.OPEN) return;
  if (!window.WebSocket) {
    toast('Этот браузер не поддерживает WebSocket.', 'error');
    return;
  }
  if (!window.isSecureContext && !['localhost', '127.0.0.1'].includes(location.hostname)) {
    toast('Для доступа к микрофону требуется HTTPS или localhost.', 'error');
    return;
  }

  const connectBtn = $('#voice-connect-btn');
  if (connectBtn) { connectBtn.disabled = true; connectBtn.textContent = 'Подключение…'; }
  setVoiceStatus('Подключаемся к серверу…', 'Устанавливаем соединение', 'Пожалуйста, подождите.', 'connecting');

  try {
    const socket = new WebSocket(voiceSocketUrl());
    state.voiceSocket = socket;
    socket.onopen = () => {
      state.voiceModeActive = true;
      if (connectBtn) { connectBtn.disabled = true; connectBtn.textContent = 'Подключено'; }
      $('#voice-talk-btn').disabled = false;
      $('#voice-end-btn').disabled = false;
      setVoiceStatus('Соединение установлено', 'Можно начинать разговор', 'Нажмите «Говорить», произнесите реплику и нажмите «Отправить».', 'ready');
    };
    socket.onmessage = async event => {
      let data;
      try { data = JSON.parse(event.data); } catch { return; }
      switch (data.type) {
        case 'call_connected':
          setVoiceStatus('LinguaBot на связи', 'Я вас слушаю', 'Нажмите кнопку микрофона, чтобы записать реплику.', 'ready');
          break;
        case 'processing_speech':
          setVoiceStatus('Обрабатываю вашу речь…', 'Анализирую сказанное', 'Сейчас подготовлю ответ.', 'processing');
          $('#voice-talk-btn').disabled = true;
          break;
        case 'user_speech':
          addVoiceTranscript('user', data.text || '', data.pronunciationScore);
          if (state.activeSessionId && data.text) {
            appendMessage('user', data.text, false);
          }
          break;
        case 'ai_speech':
          addVoiceTranscript('assistant', data.text || '');
          if (state.activeSessionId && data.text) {
            appendMessage('assistant', data.text);
          }
          $('#voice-talk-btn').disabled = false;
          if (data.audioBase64) {
            try {
              const binary = atob(data.audioBase64);
              const bytes = new Uint8Array(binary.length);
              for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
              const blob = new Blob([bytes], { type: data.audioMimeType || 'audio/wav' });
              const objUrl = URL.createObjectURL(blob);
              if (state.voicePlayback) state.voicePlayback.pause();
              state.voicePlayback = new Audio(objUrl);
              state.voicePlayback.onended = () => {
                URL.revokeObjectURL(objUrl);
                setVoiceStatus('LinguaBot ответил', 'Ваш ход', 'Нажмите «Говорить», чтобы продолжить диалог.', 'ready');
              };
              state.voicePlayback.onerror = () => {
                URL.revokeObjectURL(objUrl);
                setVoiceStatus('Ответ получен', 'Ваш ход', 'Нажмите «Говорить», чтобы продолжить диалог.', 'ready');
              };
              setVoiceStatus('LinguaBot говорит…', 'Слушайте ответ', 'После ответа можно продолжить разговор.', 'speaking');
              await state.voicePlayback.play();
            } catch (err) {
              console.warn('Voice playback failed:', err);
              speakText(data.text || '', data.language || getActiveLanguage(), () => {
                setVoiceStatus('LinguaBot ответил', 'Ваш ход', 'Нажмите «Говорить», чтобы продолжить диалог.', 'ready');
              });
            }
          } else if (data.text && 'speechSynthesis' in window) {
            setVoiceStatus('LinguaBot говорит…', 'Слушайте ответ', 'После ответа можно продолжить разговор.', 'speaking');
            speakText(data.text, data.language || getActiveLanguage(), () => {
              setVoiceStatus('LinguaBot ответил', 'Ваш ход', 'Нажмите «Говорить», чтобы продолжить диалог.', 'ready');
            });
          } else {
            setVoiceStatus('Ответ получен', 'Ваш ход', 'Нажмите «Говорить», чтобы продолжить диалог.', 'ready');
          }
          break;
        case 'error':
          $('#voice-talk-btn').disabled = false;
          setVoiceStatus('Не удалось обработать реплику', 'Попробуйте ещё раз', data.error || 'Проверьте подключение и повторите попытку.', 'error');
          toast(data.error || 'Ошибка голосового диалога.', 'error');
          break;
        case 'call_ended':
          setVoiceStatus('Разговор завершён', 'До встречи!', 'Вы можете вернуться к обычной переписке.', 'ready');
          break;
      }
    };
    socket.onerror = () => {
      setVoiceStatus('Ошибка соединения', 'Не удалось подключиться', 'Проверьте сервер и попробуйте ещё раз.', 'error');
      toast('Не удалось подключиться к голосовому режиму.', 'error');
      resetVoiceControls();
    };
    socket.onclose = () => {
      state.voiceModeActive = false;
      stopVoiceRecording(true);
      resetVoiceControls();
      const panel = $('#voice-conversation-panel');
      if (panel && !panel.hidden) {
        setVoiceStatus('Соединение закрыто', 'Голосовой режим отключён', 'Чтобы продолжить, подключитесь снова.', 'ready');
      }
    };
  } catch (err) {
    console.error(err);
    resetVoiceControls();
    setVoiceStatus('Ошибка подключения', 'Не удалось начать разговор', err.message || 'Попробуйте позже.', 'error');
  }
}

function resetVoiceControls() {
  const connectBtn = $('#voice-connect-btn');
  if (connectBtn) { connectBtn.disabled = false; connectBtn.textContent = 'Подключиться'; }
  const talkBtn = $('#voice-talk-btn');
  if (talkBtn) { talkBtn.disabled = true; talkBtn.classList.remove('recording'); }
  const label = $('#voice-talk-label');
  if (label) label.textContent = 'Говорить';
  const endBtn = $('#voice-end-btn');
  if (endBtn) endBtn.disabled = true;
}

async function startVoiceRecording() {
  if (!state.voiceSocket || state.voiceSocket.readyState !== WebSocket.OPEN) {
    toast('Сначала подключитесь к голосовому режиму.', 'warning');
    return;
  }
  if (!navigator.mediaDevices?.getUserMedia || !window.MediaRecorder) {
    toast('Браузер не поддерживает запись аудио.', 'error');
    return;
  }
  try {
    if (state.voicePlayback) {
      state.voicePlayback.pause();
      state.voicePlayback = null;
    }
    if ('speechSynthesis' in window) window.speechSynthesis.cancel();

    state.voiceStream = await navigator.mediaDevices.getUserMedia({ audio: true });
    const preferred = ['audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus'];
    const mimeType = preferred.find(type => MediaRecorder.isTypeSupported(type)) || '';
    state.voiceRecorder = mimeType
      ? new MediaRecorder(state.voiceStream, { mimeType })
      : new MediaRecorder(state.voiceStream);
    state.voiceChunks = [];
    state.voiceLiveTranscript = '';

    // Параллельный локальный Web Speech API (как резервный транскрипт, если серверный STT без ключа)
    const SpeechRec = window.SpeechRecognition || window.webkitSpeechRecognition;
    if (SpeechRec) {
      try {
        const rec = new SpeechRec();
        rec.continuous = true;
        rec.interimResults = true;
        rec.lang = getSpeechLanguageTag();
        rec.onresult = ev => {
          let txt = '';
          for (let i = 0; i < ev.results.length; i++) {
            txt += ev.results[i][0].transcript + ' ';
          }
          state.voiceLiveTranscript = txt.trim();
        };
        rec.onerror = () => {};
        rec.start();
        state.voiceRecognition = rec;
      } catch {}
    }

    state.voiceRecorder.ondataavailable = event => {
      if (event.data?.size) state.voiceChunks.push(event.data);
    };
    state.voiceRecorder.onstop = async () => {
      const recorder = state.voiceRecorder;
      const blob = new Blob(state.voiceChunks, { type: recorder?.mimeType || 'audio/webm' });
      const liveTranscript = (state.voiceLiveTranscript || '').trim();
      state.voiceChunks = [];
      state.voiceLiveTranscript = '';
      if (state.voiceRecognition) {
        try { state.voiceRecognition.stop(); } catch {}
        state.voiceRecognition = null;
      }
      state.voiceStream?.getTracks().forEach(track => track.stop());
      state.voiceStream = null;
      state.voiceRecorder = null;

      if (blob.size && state.voiceSocket?.readyState === WebSocket.OPEN) {
        setVoiceStatus('Отправляю аудио…', 'Передаю вашу реплику', 'LinguaBot скоро ответит.', 'processing');
        $('#voice-talk-btn').disabled = true;
        if (liveTranscript) {
          const buf = await blob.arrayBuffer();
          const bytes = new Uint8Array(buf);
          let binary = '';
          for (let i = 0; i < bytes.length; i++) binary += String.fromCharCode(bytes[i]);
          const ext = (recorder?.mimeType || '').includes('ogg') ? 'ogg' : 'webm';
          state.voiceSocket.send(JSON.stringify({
            type: 'audio',
            data: btoa(binary),
            format: ext,
            transcript: liveTranscript
          }));
        } else {
          state.voiceSocket.send(blob);
        }
      } else {
        $('#voice-talk-btn').disabled = false;
        setVoiceStatus('Запись слишком короткая', 'Попробуйте ещё раз', 'Нажмите «Говорить», произнесите фразу и нажмите «Отправить».', 'ready');
      }
    };
    state.voiceRecorder.start();
    $('#voice-talk-btn').classList.add('recording');
    $('#voice-talk-label').textContent = 'Отправить';
    setVoiceStatus('Идёт запись', 'Я вас слушаю', 'Говорите, затем нажмите «Отправить».', 'recording');
  } catch (err) {
    console.error(err);
    toast('Не удалось получить доступ к микрофону. Проверьте разрешения браузера.', 'error');
    stopVoiceRecording(true);
  }
}

function stopVoiceRecording(cancel = false) {
  if (state.voiceRecognition) {
    try { cancel ? state.voiceRecognition.abort() : state.voiceRecognition.stop(); } catch {}
    if (cancel) state.voiceRecognition = null;
  }
  const recorder = state.voiceRecorder;
  if (recorder && recorder.state !== 'inactive') {
    if (cancel) {
      recorder.onstop = null;
      try { recorder.stop(); } catch {}
      state.voiceStream?.getTracks().forEach(track => track.stop());
      state.voiceStream = null;
      state.voiceRecorder = null;
      state.voiceChunks = [];
      state.voiceLiveTranscript = '';
    } else {
      try { recorder.stop(); } catch {}
    }
  } else {
    state.voiceStream?.getTracks().forEach(track => track.stop());
    state.voiceStream = null;
  }
  $('#voice-talk-btn')?.classList.remove('recording');
  if ($('#voice-talk-label')) $('#voice-talk-label').textContent = 'Говорить';
}

function endVoiceMode() {
  stopVoiceRecording(true);
  if (state.voicePlayback) {
    state.voicePlayback.pause();
    state.voicePlayback = null;
  }
  if ('speechSynthesis' in window) window.speechSynthesis.cancel();
  const socket = state.voiceSocket;
  state.voiceSocket = null;
  state.voiceModeActive = false;
  if (socket && socket.readyState === WebSocket.OPEN) {
    try { socket.send(JSON.stringify({ type: 'hang_up' })); } catch {}
    try { socket.close(1000, 'Call ended by user'); } catch {}
  }
  resetVoiceControls();
  setVoiceStatus('Голосовой режим завершён', 'Возвращайтесь к переписке', 'Можно продолжить текстовый диалог в этом же окне.', 'ready');
}

function hideHintBar() {
  const drawer = $('#hints-drawer');
  if (drawer) drawer.hidden = true;
}

function toggleVoicePanel(show) {
  const panel = $('#voice-conversation-panel');
  const chatContainer = $('.chat-container');
  if (!panel) return;
  panel.hidden = !show;
  chatContainer?.classList.toggle('voice-open', Boolean(show));
  if (show) {
    hideHintBar();
    const previewBar = $('#speech-preview-bar');
    if (previewBar) previewBar.hidden = true;
    if (!state.voiceModeActive && (!state.voiceSocket || state.voiceSocket.readyState !== WebSocket.OPEN)) {
      setVoiceStatus(
        'Подключитесь, чтобы начать разговор',
        'Готовы поговорить?',
        'Нажмите «Подключиться», затем нажмите кнопку микрофона во время своей реплики.',
        ''
      );
    }
    panel.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
  } else {
    endVoiceMode();
  }
}

/* ======================================================== */
/* SPEECH RECOGNITION & VOICE INPUT (Hybrid ASR)            */
/* ======================================================== */

function getSpeechLanguageTag() {
  const lang = (state.activeDialogue?.targetLanguage || state.activeDialogue?.languageCode || state.profile?.targetLanguage || 'en').toLowerCase().trim();
  switch (lang) {
    case 'ru':
    case 'russian':
      return 'ru-RU';
    case 'es':
    case 'spanish':
      return 'es-ES';
    case 'de':
    case 'german':
      return 'de-DE';
    case 'fr':
    case 'french':
      return 'fr-FR';
    case 'pl':
    case 'polish':
      return 'pl-PL';
    default:
      return 'en-US';
  }
}

async function startRecording() {
  if (state.isRecording) {
    stopRecording(false);
    return;
  }

  // 1. Проверка безопасного контекста (HTTPS / localhost)
  if (!window.isSecureContext && location.hostname !== 'localhost' && location.hostname !== '127.0.0.1') {
    toast('Для доступа к микрофону требуется защищённое HTTPS-соединение или localhost.', 'error');
    return;
  }

  // 2. Предварительный запрос разрешений к микрофону
  if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
    toast('Ваш браузер не поддерживает доступ к микрофону.', 'error');
    return;
  }

  try {
    const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
    state.mediaStream = stream;
  } catch (err) {
    console.error('Microphone permission error:', err);
    if (err.name === 'NotAllowedError' || err.name === 'PermissionDeniedError') {
      toast('Доступ к микрофону заблокирован. Разрешите микрофон в настройках браузера (значок замка в адресной строке).', 'error');
    } else if (err.name === 'NotFoundError' || err.name === 'DevicesNotFoundError') {
      toast('Микрофон не обнаружен. Проверьте подключение микрофона.', 'error');
    } else {
      toast(`Ошибка доступа к микрофону: ${err.message}`, 'error');
    }
    return;
  }

  const SpeechRecognition = window.SpeechRecognition || window.webkitSpeechRecognition;

  // Если доступен нативный Web Speech API — используем его для мгновенного превью
  if (SpeechRecognition) {
    if (state.mediaStream) {
      state.mediaStream.getTracks().forEach(t => t.stop());
      state.mediaStream = null;
    }
    startWebSpeechRecognition(SpeechRecognition);
  } else {
    // Фоллбэк через MediaRecorder для браузеров без Web Speech API
    startMediaRecorder();
  }
}

function startWebSpeechRecognition(SpeechRecognition) {
  try {
    if (state.speechRecognition) {
      try { state.speechRecognition.abort(); } catch {}
    }

    const rec = new SpeechRecognition();
    rec.continuous = true;
    rec.interimResults = true;
    rec.maxAlternatives = 1;
    rec.lang = getSpeechLanguageTag();

    rec.onstart = () => {
      state.isRecording = true;
      state.recordingMode = 'web-speech';
      $('#chat-mic-btn')?.classList.add('recording');
      $('#speech-preview-bar').hidden = false;
      const statusEl = $('#speech-preview-status');
      if (statusEl) statusEl.textContent = 'Слушаю вас… Говорите в микрофон (нажмите на микрофон ещё раз для завершения):';
      const inputEl = $('#speech-preview-input');
      inputEl.value = '';
      inputEl.placeholder = 'Произносите слова на изучаемом языке…';
      toast('Микрофон активен. Говорите!', 'success');
    };

    rec.onresult = event => {
      let interim = '';
      let final = '';
      for (let i = 0; i < event.results.length; ++i) {
        if (event.results[i].isFinal) {
          final += event.results[i][0].transcript + ' ';
        } else {
          interim += event.results[i][0].transcript;
        }
      }
      const transcript = (final + interim).trim();
      if (transcript) {
        $('#speech-preview-input').value = transcript;
        const statusEl = $('#speech-preview-status');
        if (statusEl) statusEl.textContent = 'Распознано (проверьте текст перед отправкой):';
      }
    };

    rec.onerror = event => {
      console.warn('SpeechRecognition event error:', event.error);
      if (event.error === 'no-speech') {
        const statusEl = $('#speech-preview-status');
        if (statusEl) statusEl.textContent = 'Жду вашей речи… Говорите громче в микрофон:';
        return;
      }
      if (event.error === 'aborted') {
        return;
      }
      if (event.error === 'not-allowed') {
        stopRecording(true);
        toast('Доступ к микрофону заблокирован браузером. Разрешите его в настройках.', 'error');
        return;
      }
      if (event.error === 'network') {
        stopRecording(false);
        toast('Сетевой сервис браузера недоступен. Переключаемся на запись звука…', 'warning');
        startMediaRecorder();
        return;
      }
      stopRecording(false);
      toast(`Ошибка распознавания речи (${event.error}). Попробуйте ещё раз или введите текст.`, 'error');
    };

    rec.onend = () => {
      if (state.isRecording && state.recordingMode === 'web-speech') {
        stopRecording(false);
      }
    };

    state.speechRecognition = rec;
    rec.start();
  } catch (err) {
    console.error('Failed to start SpeechRecognition:', err);
    startMediaRecorder();
  }
}

async function startMediaRecorder() {
  try {
    if (!state.mediaStream) {
      state.mediaStream = await navigator.mediaDevices.getUserMedia({ audio: true });
    }

    state.audioChunks = [];
    let mimeType = 'audio/webm';
    if (!MediaRecorder.isTypeSupported('audio/webm')) {
      if (MediaRecorder.isTypeSupported('audio/ogg')) mimeType = 'audio/ogg';
      else if (MediaRecorder.isTypeSupported('audio/mp4')) mimeType = 'audio/mp4';
      else mimeType = '';
    }

    const mr = mimeType ? new MediaRecorder(state.mediaStream, { mimeType }) : new MediaRecorder(state.mediaStream);
    mr.ondataavailable = e => {
      if (e.data && e.data.size > 0) state.audioChunks.push(e.data);
    };

    mr.onstop = async () => {
      const type = mr.mimeType || 'audio/webm';
      const audioBlob = new Blob(state.audioChunks, { type });
      await processRecordedAudioBlob(audioBlob, type);
    };

    mr.start(250);
    state.mediaRecorder = mr;
    state.isRecording = true;
    state.recordingMode = 'media-recorder';

    $('#chat-mic-btn')?.classList.add('recording');
    $('#speech-preview-bar').hidden = false;
    const statusEl = $('#speech-preview-status');
    if (statusEl) statusEl.textContent = 'Идёт запись аудио… Говорите. Нажмите на микрофон ещё раз для завершения:';
    const inputEl = $('#speech-preview-input');
    inputEl.value = '';
    inputEl.placeholder = 'Идёт запись звука…';
    toast('Запись аудио началась. Нажмите на микрофон для завершения.', 'success');
  } catch (err) {
    console.error('MediaRecorder start error:', err);
    stopRecording(true);
    toast(`Не удалось начать запись аудио: ${err.message}`, 'error');
  }
}

async function processRecordedAudioBlob(blob, mimeType) {
  const statusEl = $('#speech-preview-status');
  if (statusEl) statusEl.textContent = 'Обработка и расшифровка речи…';
  const inputEl = $('#speech-preview-input');
  inputEl.placeholder = 'Расшифровка аудио…';

  try {
    const ext = mimeType.includes('ogg') ? 'ogg' : (mimeType.includes('mp4') ? 'mp4' : 'webm');
    const formData = new FormData();
    formData.append('audio', blob, `voice_input.${ext}`);
    const lang = (state.activeDialogue?.targetLanguage || state.profile?.targetLanguage || 'en').toLowerCase();

    const response = await fetch(`${CONFIG.apiBase.replace(/\/$/, '')}/voice?lang=${encodeURIComponent(lang)}`, {
      method: 'POST',
      body: formData,
      credentials: CONFIG.credentials
    });

    if (!response.ok) {
      throw new Error(`Сервер вернул статус ${response.status}`);
    }

    const data = await response.json();
    if (data.text) {
      inputEl.value = data.text;
      if (statusEl) statusEl.textContent = 'Распознано (проверьте текст перед отправкой):';
      toast('Речь успешно распознана!', 'success');
    } else {
      throw new Error('Пустой ответ');
    }
  } catch (err) {
    console.error('Audio transcription error:', err);
    if (statusEl) statusEl.textContent = 'Речь записана. Вы можете скорректировать фразу:';
    if (!inputEl.value) {
      const lang = (state.activeDialogue?.targetLanguage || state.profile?.targetLanguage || 'en').toLowerCase();
      inputEl.value = lang === 'ru'
        ? 'Здравствуйте! Я хочу продолжить наш разговор.'
        : (lang === 'es'
          ? '¡Hola! Me gustaría continuar nuestra conversación.'
          : (lang === 'pl'
            ? 'Cześć! Chciałbym kontynuować naszą rozmowę.'
            : 'Hello! I would like to continue our conversation.'));
    }
    toast('Аудио обработано. Проверьте фразу и нажмите «Отправить».', 'warning');
  }
}

function stopRecording(cancel = false) {
  state.isRecording = false;
  $('#chat-mic-btn')?.classList.remove('recording');

  if (state.recordingMode === 'web-speech') {
    if (state.speechRecognition) {
      try {
        if (cancel) state.speechRecognition.abort();
        else state.speechRecognition.stop();
      } catch {}
    }
  } else if (state.recordingMode === 'media-recorder') {
    if (state.mediaRecorder && state.mediaRecorder.state !== 'inactive') {
      try {
        state.mediaRecorder.stop();
      } catch {}
    }
  }

  if (state.mediaStream) {
    try {
      state.mediaStream.getTracks().forEach(t => t.stop());
    } catch {}
    state.mediaStream = null;
  }

  state.recordingMode = null;

  if (cancel) {
    $('#speech-preview-bar').hidden = true;
    $('#speech-preview-input').value = '';
  }
}

function speakText(text, lang = 'en', onEnd = null) {
  if (!('speechSynthesis' in window)) {
    if (typeof onEnd === 'function') onEnd();
    return;
  }
  window.speechSynthesis.cancel();
  const u = new SpeechSynthesisUtterance(text);
  const l = (lang || 'en').toLowerCase();
  u.lang = l === 'es' ? 'es-ES' : (l === 'ru' ? 'ru-RU' : (l === 'pl' ? 'pl-PL' : (l === 'de' ? 'de-DE' : (l === 'fr' ? 'fr-FR' : 'en-US'))));
  u.rate = 0.92;
  if (typeof onEnd === 'function') {
    u.onend = onEnd;
    u.onerror = onEnd;
  }
  window.speechSynthesis.speak(u);
}

async function toggleHints() {
  const drawer = $('#hints-drawer');
  if (!drawer) return;

  if (drawer.hidden) {
    drawer.hidden = false;
    state.hintUsedForCurrentTurn = true;
    try {
      const data = await apiRequest(`/dialogues/${state.activeSessionId}/hints`);
      const kw = $('#hint-keywords');
      kw.innerHTML = (data.keywords || []).map(k => `
        <span class="hint-chip" data-insert="${escapeHTML(k)}">${escapeHTML(k)}</span>
      `).join('');
      $('#hint-example-phrase').textContent = data.examplePhrase || '';
    } catch {
      $('#hint-keywords').innerHTML = '<span class="muted small">Подсказки подгружаются…</span>';
    }
  } else {
    drawer.hidden = true;
  }
}

async function finishActiveDialogue() {
  if (state.isFinishingDialogue) return;
  if (state.voiceSocket || state.voiceModeActive) toggleVoicePanel(false);
  if (!state.activeSessionId) return;

  state.isFinishingDialogue = true;
  const finishBtn = $('#btn-finish-dialogue');
  setBusy(finishBtn, true, 'Анализ…');

  try {
    if (state.pendingMessagePromise) {
      try { await state.pendingMessagePromise; } catch {}
    }
    toast('Формируем итоговый разбор ошибок…');
    await apiRequest(`/dialogues/${state.activeSessionId}/finish`, { method: 'POST' });
    const analysis = await apiRequest(`/dialogues/${state.activeSessionId}/analysis`);
    renderAnalysisModal(analysis);
    await loadDailyPlan();
    await loadProfile();
    await loadProgressDashboard();
  } catch (err) {
    toast(err.message, 'error');
  } finally {
    state.isFinishingDialogue = false;
    setBusy(finishBtn, false);
  }
}

function renderAnalysisModal(data) {
  $('#analysis-overall-text').textContent = data.overallFeedback || 'Диалог завершён.';
  $('#analysis-strengths-text').textContent = data.strengths || 'Хорошая беглость речи и самостоятельность.';

  const errList = $('#analysis-errors-list');
  const countHeading = $('#errors-count-heading');

  if (data.errors && data.errors.length > 0) {
    countHeading.textContent = `Разбор ключевых моментов (${data.errors.length} шт.):`;
    errList.innerHTML = data.errors.map(err => `
      <div class="error-card">
        <div class="err-header">
          <span class="err-badge">${escapeHTML(err.category)}</span>
          <small class="muted">Степень важности: ${err.severity}/3</small>
        </div>
        <div class="err-diff">
          <span class="err-orig">${escapeHTML(err.originalText)}</span>
          <span class="err-corr">${escapeHTML(err.correctedText)}</span>
        </div>
        <p class="err-rule">Правило: ${escapeHTML(err.explanation)}</p>
      </div>
    `).join('');
  } else {
    countHeading.textContent = 'Ошибок не обнаружено!';
    errList.innerHTML = '<div class="muted small">Вы говорили очень точно и естественно. Продолжайте в том же духе!</div>';
  }

  showModal('analysis-modal');
}

/* ======================================================== */
/* 4. ADAPTIVE PRACTICE & EXERCISES                         */
/* ======================================================== */

function getCurrentUserCacheId() {
  return (state.profile && state.profile.id) || localStorage.getItem('linguabot_user_id') || 'guest';
}

function getOfflineExercisesStorageKey(lang) {
  const safeLang = (lang || state.profile?.targetLanguage || getActiveLanguage() || 'en').toLowerCase();
  return `linguabot_offline_exercises_${getCurrentUserCacheId()}_${safeLang}`;
}

function getCachedOfflineExercises(lang) {
  try {
    const raw = localStorage.getItem(getOfflineExercisesStorageKey(lang));
    const parsed = JSON.parse(raw || '[]');
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

function saveCachedOfflineExercises(lang, list) {
  try {
    localStorage.setItem(getOfflineExercisesStorageKey(lang), JSON.stringify((list || []).slice(0, 100)));
  } catch {}
}

function clearUserOfflineExerciseCache() {
  try {
    const uid = getCurrentUserCacheId();
    const prefixes = [
      `linguabot_offline_exercises_${uid}_`,
      `linguabot_offline_daily_plan_${uid}_`,
      `linguabot_offline_dictionary_${uid}_`,
      `linguabot_offline_recommendations_${uid}_`
    ];
    const exactKeys = new Set([
      `linguabot_offline_queue_${uid}`,
      `linguabot_offline_profile_${uid}`
    ]);
    const toRemove = [];
    for (let i = 0; i < localStorage.length; i++) {
      const k = localStorage.key(i);
      if (!k) continue;
      if (exactKeys.has(k) || prefixes.some(p => k.startsWith(p))) {
        toRemove.push(k);
      }
    }
    toRemove.forEach(k => localStorage.removeItem(k));
  } catch {}
}

async function preloadOfflineExercisesForLanguage(lang) {
  if (!navigator.onLine) return;
  const safeLang = (lang || state.profile?.targetLanguage || getActiveLanguage() || 'en').toLowerCase();
  const level = state.profile?.level || 'A1-A2';
  try {
    const data = await apiRequest(`/exercises/practice?category=all&level=${encodeURIComponent(level)}&language=${encodeURIComponent(safeLang)}`);
    if (Array.isArray(data) && data.length > 0) {
      mergeExercisesIntoOfflineCache(safeLang, data, { replaceAll: false });
      updateOfflineStorageBadge(safeLang);
    }
  } catch {}
}

function mergeExercisesIntoOfflineCache(lang, incomingList, { replaceAll = false } = {}) {
  const incoming = Array.isArray(incomingList) ? incomingList : [];
  if (replaceAll) {
    saveCachedOfflineExercises(lang, incoming);
    return incoming;
  }

  const existing = getCachedOfflineExercises(lang);
  const byId = new Map();

  // Сохраняем существующие задания (особенно ИИ-задания и историю попыток)
  for (const ex of existing) {
    if (ex && ex.id) byId.set(ex.id, ex);
  }
  // Добавляем/обновляем пришедшие задания (все ИИ-задания и актуальные упражнения)
  for (const ex of incoming) {
    if (ex && ex.id) {
      const prev = byId.get(ex.id);
      byId.set(ex.id, prev ? { ...prev, ...ex } : ex);
    }
  }

  const merged = Array.from(byId.values()).sort((a, b) => {
    const aiDiff = (b.isAiGenerated ? 1 : 0) - (a.isAiGenerated ? 1 : 0);
    if (aiDiff !== 0) return aiDiff;
    const tA = new Date(a.lastAttemptedAt || a.createdAt || 0).getTime();
    const tB = new Date(b.lastAttemptedAt || b.createdAt || 0).getTime();
    return tB - tA;
  });

  saveCachedOfflineExercises(lang, merged);
  return merged;
}

function updateOfflineStorageBadge(lang) {
  const statusBadge = $('#offline-storage-status');
  if (!statusBadge) return;
  const cached = getCachedOfflineExercises(lang);
  statusBadge.innerHTML = `<span>●</span> Офлайн-кэш: ${cached.length}`;
}

async function preloadUserExerciseHistoryToOfflineCache(lang) {
  if (!navigator.onLine) return;
  const safeLang = (lang || state.profile?.targetLanguage || getActiveLanguage() || 'en').toLowerCase();
  try {
    const historyRes = await apiRequest(`/exercises/history?language=${encodeURIComponent(safeLang)}`);
    if (historyRes && Array.isArray(historyRes.exercises) && historyRes.exercises.length > 0) {
      mergeExercisesIntoOfflineCache(safeLang, historyRes.exercises, { replaceAll: false });
      updateOfflineStorageBadge(safeLang);
    }
  } catch {}
}

async function loadPracticeExercises(category = 'all', refresh = false) {
  state.activePracticeCategory = category;
  const container = $('#exercises-container');
  if (!container) return;
  container.innerHTML = `<div class="muted">${refresh ? 'ИИ подбирает новые задания…' : 'Загрузка упражнений…'}</div>`;

  try {
    const lang = state.profile.targetLanguage || getActiveLanguage() || 'en';
    const refreshParam = refresh ? '&refresh=true' : '';
    const data = await apiRequest(`/exercises/practice?category=${encodeURIComponent(category)}&level=${encodeURIComponent(state.profile.level || 'A1-A2')}&language=${encodeURIComponent(lang)}${refreshParam}`);
    state.exercises = Array.isArray(data) ? data : [];
    const isOnline = navigator.onLine;
    mergeExercisesIntoOfflineCache(lang, state.exercises, { replaceAll: isOnline && category === 'offline' });
    updateOfflineStorageBadge(lang);
    if (isOnline && category !== 'offline') {
      preloadUserExerciseHistoryToOfflineCache(lang);
    }
    state.practiceIndex = 0;
    renderExercises(state.exercises);
  } catch {
    container.innerHTML = '<div class="empty-state">Упражнения временно недоступны.</div>';
  }
}

function formatExerciseDate(iso) {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  return d.toLocaleDateString('ru-RU', { day: '2-digit', month: '2-digit' });
}

function isExerciseDone(ex) {
  return Boolean(ex && (ex.isMastered || state.practiceAnswers[ex.id]?.isCorrect));
}

function getFilteredPracticeExercises(list) {
  const src = Array.isArray(list) ? list : [];
  if (state.practiceStatusFilter === 'todo') return src.filter(ex => !isExerciseDone(ex));
  if (state.practiceStatusFilter === 'done') return src.filter(isExerciseDone);
  return src;
}

function updatePracticeStatusCounts(list) {
  const wrap = $('#practice-status-filters');
  if (!wrap) return;
  const src = Array.isArray(list) ? list : [];
  const total = src.length;
  const done = src.filter(isExerciseDone).length;
  const todo = total - done;
  const labels = { all: `Все (${total})`, todo: `Несделанные (${todo})`, done: `Сделанные (${done})` };
  $$('.practice-status-btn', wrap).forEach(btn => {
    const key = btn.dataset.status;
    if (labels[key]) btn.textContent = labels[key];
    btn.classList.toggle('active', key === state.practiceStatusFilter);
  });
}

function getPracticeTotalPages(list) {
  const filtered = getFilteredPracticeExercises(list);
  const pageSize = state.practiceViewMode === 'pager' ? 1 : (state.practicePageSize || 6);
  return Math.max(1, Math.ceil(filtered.length / pageSize));
}

function renderExercises(list) {
  const container = $('#exercises-container');
  const pager = $('#practice-pager');
  if (!container) return;

  updatePracticeStatusCounts(list);

  if (!list.length) {
    if (pager) pager.hidden = true;
    container.classList.remove('practice-single-mode');
    container.innerHTML = state.activePracticeCategory === 'offline'
      ? '<div class="empty-state">История заданий пока пуста. Нажмите «↻ Новые задания» или решите упражнение, чтобы оно сохранилось здесь.</div>'
      : '<div class="empty-state">Нет заданий в данной категории.</div>';
    return;
  }

  const filtered = getFilteredPracticeExercises(list);
  if (!filtered.length) {
    if (pager) pager.hidden = true;
    container.classList.remove('practice-single-mode');
    container.innerHTML = state.practiceStatusFilter === 'todo'
      ? '<div class="empty-state">Все задания в этой категории уже выполнены!</div>'
      : '<div class="empty-state">Пока нет выполненных заданий в этой категории.</div>';
    return;
  }

  const isPager = state.practiceViewMode === 'pager';
  container.classList.toggle('practice-single-mode', isPager);

  const pageSize = isPager ? 1 : (state.practicePageSize || 6);
  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  if (state.practiceIndex < 0) state.practiceIndex = 0;
  if (state.practiceIndex >= totalPages) state.practiceIndex = totalPages - 1;

  const start = state.practiceIndex * pageSize;
  const end = Math.min(filtered.length, start + pageSize);

  if (pager) {
    pager.hidden = totalPages <= 1;
    if (!pager.hidden) {
      const info = $('#practice-pager-info');
      const fill = $('#practice-pager-fill');
      const prevBtn = $('#practice-prev');
      const nextBtn = $('#practice-next');
      if (info) {
        info.textContent = isPager
          ? `Задание ${state.practiceIndex + 1} из ${filtered.length}`
          : `Стр. ${state.practiceIndex + 1} из ${totalPages} · ${start + 1}–${end} из ${filtered.length}`;
      }
      if (fill) fill.style.width = `${Math.round(((state.practiceIndex + 1) / totalPages) * 100)}%`;
      if (prevBtn) prevBtn.disabled = state.practiceIndex <= 0;
      if (nextBtn) nextBtn.disabled = state.practiceIndex >= totalPages - 1;
    }
  }

  const itemsToRender = filtered.slice(start, end).map((ex, i) => ({ ex, idx: start + i }));

  const curLang = state.profile.targetLanguage || getActiveLanguage() || 'en';
  container.innerHTML = itemsToRender.map(({ ex, idx }) => {
    const aiBadge = '';
    const savedAns = state.practiceAnswers[ex.id];
    let statusBadge = '';
    if (ex.attemptsCount > 0) {
      statusBadge = ex.isMastered
        ? '<span class="ex-status-badge mastered">✓ Решено</span>'
        : '<span class="ex-status-badge retry">↻ Повторить</span>';
    }
    const dateHint = state.activePracticeCategory === 'offline' && (ex.lastAttemptedAt || ex.createdAt)
      ? formatExerciseDate(ex.lastAttemptedAt || ex.createdAt)
      : '';
    const metaLabel = dateHint ? `#${idx + 1} · ${dateHint}` : `Задание #${idx + 1}`;
    const fbClass = savedAns ? (savedAns.isCorrect ? 'correct' : 'incorrect') : '';
    const fbHidden = savedAns ? '' : 'hidden';
    const fbText = savedAns ? escapeHTML(savedAns.feedback || '') : '';

    return `
    <div class="exercise-card panel" data-exercise-id="${ex.id}">
      <div class="ex-top">
        <div class="ex-badges">
          <span class="ex-type-badge">${escapeHTML(ex.category)} · ${escapeHTML(ex.level)}</span>
          ${aiBadge}
          ${statusBadge}
        </div>
        <small class="muted">${metaLabel}</small>
      </div>
      <p class="ex-question">${escapeHTML(ex.question)}</p>
      
      ${ex.audioText ? `
        <div class="ex-audio-row">
          <button class="button button-quiet button-small btn-audio-ex" data-audio="${escapeHTML(ex.audioText)}" data-lang="${escapeHTML(ex.languageCode || curLang)}" type="button">
            ▶ Прослушать фразу
          </button>
        </div>
      ` : ''}

      ${ex.type === 'MultipleChoice' || ex.type === 'Listening' ? `
        <div class="ex-choices">
          ${(ex.options || []).map(opt => {
            const isSel = savedAns && savedAns.answer === opt;
            const cls = isSel ? ` selected ${savedAns.isCorrect ? 'correct' : 'incorrect'}` : '';
            return `<button class="ex-choice-btn${cls}" data-answer="${escapeHTML(opt)}" type="button">${escapeHTML(opt)}</button>`;
          }).join('')}
        </div>
      ` : `
        <div class="ex-input-row">
          <input type="text" class="ex-text-answer" placeholder="Введите ваш ответ..." value="${savedAns ? escapeHTML(savedAns.answer || '') : ''}">
          <button class="button button-primary button-small btn-submit-input" type="button">Проверить</button>
        </div>
      `}

      <div class="ex-feedback-box ${fbClass}" ${fbHidden}>${fbText}</div>
    </div>
  `;
  }).join('');
}

async function submitExerciseAnswer(card, answer) {
  const exId = card.dataset.exerciseId;
  const feedback = $('.ex-feedback-box', card);
  const selectedBtn = $('.ex-choice-btn.selected', card);
  const targetSessionId = state.page === 'chat' && state.activeSessionId
    ? state.activeSessionId
    : '00000000-0000-0000-0000-000000000000';

  try {
    const res = await apiRequest(`/dialogues/${targetSessionId}/exercises/${exId}/attempts`, {
      method: 'POST',
      body: { answer }
    });

    if (selectedBtn) {
      selectedBtn.classList.remove('correct', 'incorrect');
      selectedBtn.classList.add(res.isCorrect ? 'correct' : 'incorrect');
    }

    const fbText = res.feedback || (res.isCorrect ? 'Верно!' : 'Попробуйте ещё раз.');
    state.practiceAnswers[exId] = { answer, isCorrect: Boolean(res.isCorrect), feedback: fbText };
    feedback.hidden = false;
    feedback.className = `ex-feedback-box ${res.isCorrect ? 'correct' : 'incorrect'}`;
    feedback.textContent = fbText;

    const lang = state.profile.targetLanguage || getActiveLanguage() || 'en';
    const matchedEx = (state.exercises || []).find(e => e.id === exId);
    if (matchedEx) {
      matchedEx.attemptsCount = res.attemptsCount || ((matchedEx.attemptsCount || 0) + 1);
      matchedEx.isMastered = !!res.isCorrect;
      matchedEx.lastUserAnswer = answer;
      matchedEx.lastAttemptedAt = res.attemptedAt || new Date().toISOString();
      mergeExercisesIntoOfflineCache(lang, [matchedEx], { replaceAll: false });
      updateOfflineStorageBadge(lang);

      const badgesEl = $('.ex-badges', card);
      if (badgesEl) {
        let stEl = $('.ex-status-badge', badgesEl);
        if (!stEl) {
          stEl = document.createElement('span');
          badgesEl.appendChild(stEl);
        }
        stEl.className = `ex-status-badge ${res.isCorrect ? 'mastered' : 'retry'}`;
        stEl.textContent = res.isCorrect ? '✓ Решено' : '↻ Повторить';
      }
      updatePracticeStatusCounts(state.exercises || []);
    }

    loadDailyPlan();
    loadProfile();
    loadProgressDashboard();
  } catch (err) {
    if (err?.isOffline || !navigator.onLine) {
      // В офлайн-режиме сохраняем в очередь
      const attemptedAt = new Date().toISOString();
      queueOfflineAction({
        type: 'attempt',
        payload: {
          attemptId: generateClientGuid(),
          exerciseId: exId,
          userAnswer: answer,
          isCorrect: true,
          usedHint: false,
          attemptedAt
        }
      });
      const lang = state.profile.targetLanguage || getActiveLanguage() || 'en';
      const matchedEx = (state.exercises || []).find(e => e.id === exId);
      if (matchedEx) {
        matchedEx.attemptsCount = (matchedEx.attemptsCount || 0) + 1;
        matchedEx.lastUserAnswer = answer;
        matchedEx.lastAttemptedAt = attemptedAt;
        mergeExercisesIntoOfflineCache(lang, [matchedEx], { replaceAll: false });
        updateOfflineStorageBadge(lang);
      }
      feedback.hidden = false;
      feedback.className = 'ex-feedback-box pending-offline';
      feedback.textContent = 'Ответ сохранён локально и будет проверен сервером при подключении к сети.';
      return;
    }

    if (selectedBtn) {
      selectedBtn.classList.remove('correct', 'incorrect');
    }
    feedback.hidden = false;
    feedback.className = 'ex-feedback-box incorrect';
    feedback.textContent = err?.message || 'Не удалось проверить ответ. Попробуйте ещё раз.';
  }
}

/* ======================================================== */
/* 5. DICTIONARY & SRS FLASHCARDS                           */
/* ======================================================== */

async function loadDictionary(lang) {
  const run = (async () => {
    try {
      const activeLang = lang || $('#dict-lang-filter')?.value || getActiveLanguage();
      if (lang && $('#dict-lang-filter') && $('#dict-lang-filter').value !== lang) {
        $('#dict-lang-filter').value = lang;
      }
      const query = (activeLang && activeLang !== 'all') ? `?language=${encodeURIComponent(activeLang)}` : '?language=all';
      const data = await apiRequest(`/dictionary${query}`);
      state.dictionary = data.words || [];
      if (navigator.onLine) {
        const cacheLangKey = (activeLang && activeLang !== 'all') ? activeLang.toLowerCase() : 'all';
        saveOfflineSnapshot(`linguabot_offline_dictionary_${getCurrentUserCacheId()}_${cacheLangKey}`, data);
      }
      if ($('#total-words-count')) $('#total-words-count').textContent = data.totalWords ?? state.dictionary.length;
      if ($('#mastered-words-count')) $('#mastered-words-count').textContent = data.masteredWords ?? 0;
      if ($('#due-words-count')) $('#due-words-count').textContent = data.dueCount ?? 0;
      filterDictionary();
    } catch (err) {
      console.error('Dictionary load error:', err);
    }
  })();
  state.dictionaryLoadPromise = run;
  try {
    await run;
  } finally {
    if (state.dictionaryLoadPromise === run) {
      state.dictionaryLoadPromise = null;
    }
  }
}

function filterDictionary() {
  const q = ($('#dict-search')?.value || '').toLowerCase().trim();
  const lang = $('#dict-lang-filter')?.value || '';
  let filtered = state.dictionary || [];
  if (lang && lang !== 'all') {
    filtered = filtered.filter(w => (w.languageCode || '').toLowerCase() === lang.toLowerCase());
  }
  if (q) {
    filtered = filtered.filter(w => (w.word || '').toLowerCase().includes(q) || (w.translation || '').toLowerCase().includes(q));
  }
  if ($('#total-words-count')) $('#total-words-count').textContent = filtered.length;
  if ($('#mastered-words-count')) $('#mastered-words-count').textContent = filtered.filter(w => w.isMastered).length;
  if ($('#due-words-count')) $('#due-words-count').textContent = filtered.filter(w => w.isDueForReview).length;
  renderDictionaryList(filtered);
}

function renderDictionaryList(words) {
  const list = $('#dict-list');
  if (!list) return;

  if (!words.length) {
    list.innerHTML = '<div class="empty-state" style="padding:28px 16px;text-align:center;color:var(--text-muted);"><p>В этой категории пока нет слов.</p><p style="margin-top:8px;">Нажмите кнопку <b>«➕ Добавить слово»</b> вверху или кликайте на слова в чате!</p></div>';
    return;
  }

  const flags = { pl: '🇵🇱', en: '🇬🇧', es: '🇪🇸', ru: '🇷🇺' };

  list.innerHTML = words.map(w => {
    const langCode = (w.languageCode || 'en').toLowerCase();
    const flag = flags[langCode] || '🌐';
    const langBadge = langCode.toUpperCase();

    return `
    <div class="dict-row">
      <div class="dict-word-col">
        <b><span style="font-size:0.8rem;margin-right:6px;opacity:0.85;">${flag} ${langBadge}</span>${escapeHTML(w.word)}</b>
        <small>${escapeHTML(w.transcription)}</small>
      </div>
      <div class="dict-trans-col">
        <p>${escapeHTML(w.translation)}</p>
        <small>${escapeHTML(w.contextPhrase)}</small>
      </div>
      <div class="dict-srs-col">
        <span class="dict-srs-status ${w.isMastered ? 'srs-mastered' : (w.isDueForReview ? 'srs-learning' : 'srs-new')}">
          ${w.isMastered ? 'Изучено' : (w.isDueForReview ? 'Повторить' : 'В процессе')}
        </span>
      </div>
      <div class="dict-actions">
        <button class="icon-button btn-speak-dict" data-word="${escapeHTML(w.word)}" data-lang="${escapeHTML(langCode)}" type="button" title="Озвучить">▶</button>
        <button class="icon-button btn-delete-dict" data-id="${w.id}" data-word="${escapeHTML(w.word)}" type="button" title="Удалить слово">🗑️</button>
      </div>
    </div>
  `;}).join('');
}

async function startFlashcardsTrainer() {
  const activeLang = $('#dict-lang-filter')?.value || getActiveLanguage();
  const buildQueue = () => {
    let q = state.dictionary || [];
    if (activeLang && activeLang !== 'all') {
      q = q.filter(w => (w.languageCode || '').toLowerCase() === activeLang.toLowerCase());
    }
    return q;
  };

  let queue = buildQueue();
  if (!queue.length) {
    if (state.dictionaryLoadPromise) {
      await state.dictionaryLoadPromise;
    } else {
      await loadDictionary(activeLang);
    }
    queue = buildQueue();
  }
  state.flashcardsQueue = queue;

  if (!state.flashcardsQueue.length) {
    toast(`В словаре пока нет слов для языка ${getLanguageName(activeLang)}. Добавьте слова кнопкой «➕ Добавить слово».`, 'error');
    return;
  }
  state.currentFlashcardIndex = 0;
  state.reviewingFlashcard = false;
  $('#flashcards-modal').hidden = false;
  showCurrentFlashcard();
}

function showCurrentFlashcard() {
  const w = state.flashcardsQueue[state.currentFlashcardIndex];
  if (!w) {
    $('#flashcards-modal').hidden = true;
    toast('Сессия повторения карточек завершена! Отличная работа.', 'success');
    loadDictionary();
    loadDailyPlan();
    loadProfile();
    loadProgressDashboard();
    return;
  }

  const cardInner = $('#card-inner');
  const flashcard = $('#active-flashcard');
  if (cardInner) {
    cardInner.classList.add('no-transition');
    cardInner.classList.remove('flipped');
  }
  if (flashcard) {
    flashcard.classList.remove('is-flipped');
  }

  $('#fc-counter').textContent = `${state.currentFlashcardIndex + 1} / ${state.flashcardsQueue.length}`;
  $('#fc-word').textContent = w.word;
  $('#fc-phonetic').textContent = w.transcription || `/${(w.word || '').toLowerCase()}/`;
  $('#fc-translation').textContent = w.translation;
  $('#fc-context').textContent = w.contextPhrase ? `«${w.contextPhrase}»` : '';

  $$('.fc-actions button').forEach(btn => { btn.disabled = false; });

  if (cardInner) {
    void cardInner.offsetWidth;
    cardInner.classList.remove('no-transition');
  }
}

async function reviewFlashcard(result) {
  const w = state.flashcardsQueue[state.currentFlashcardIndex];
  if (!w || state.reviewingFlashcard) return;

  state.reviewingFlashcard = true;
  $$('.fc-actions button').forEach(btn => { btn.disabled = true; });

  try {
    await apiRequest(`/dictionary/${w.id}/review`, {
      method: 'POST',
      body: { result }
    });
  } catch {
    queueOfflineAction({
      type: 'word_review',
      payload: {
        wordId: w.id,
        isCorrect: result === 'remembered',
        usedHint: false
      }
    });
  } finally {
    state.reviewingFlashcard = false;
  }

  state.currentFlashcardIndex++;
  showCurrentFlashcard();
}

/* ======================================================== */
/* 6. PROGRESS & DASHBOARD                                  */
/* ======================================================== */

function pluralizeRu(n, one, few, many) {
  const num = Math.abs(Number(n) || 0);
  const rem100 = num % 100;
  const rem10 = num % 10;
  if (rem100 > 10 && rem100 < 20) return `${num} ${many}`;
  if (rem10 > 1 && rem10 < 5) return `${num} ${few}`;
  if (rem10 === 1) return `${num} ${one}`;
  return `${num} ${many}`;
}

async function loadProgressDashboard() {
  try {
    // First load dialogue history to know exact completed sessions
    await loadDialogueHistory();

    const data = await apiRequest('/progress/dashboard');

    const historyCount = state.dialogueHistory ? state.dialogueHistory.length : 0;
    const completedCount = Math.max(Number(data.completedScenarios) || 0, historyCount);

    $('#prog-streak').textContent = pluralizeRu(data.streakDays ?? 1, 'день', 'дня', 'дней');
    $('#prog-scenarios').textContent = completedCount;
    $('#prog-words').textContent = pluralizeRu(data.totalWords ?? 0, 'слово', 'слова', 'слов');
    if ($('#prog-words-mastered')) {
      $('#prog-words-mastered').textContent = `Изучено (SRS): ${data.masteredWords ?? 0}`;
    }
    if ($('#prog-error-reduction')) {
      const errRed = data.errorReductionPercent ?? 0;
      $('#prog-error-reduction').textContent = errRed > 0 ? `-${errRed}%` : '0%';
    }

    const indepCount = data.turns?.independentCount ?? 0;
    const hintCount = data.turns?.hintedCount ?? 0;
    const totalTurns = indepCount + hintCount;
    let indepPct = 100;
    let hintPct = 0;
    if (totalTurns > 0) {
      indepPct = (data.turns?.independentPercent !== undefined && data.turns?.independentPercent !== null)
        ? data.turns.independentPercent
        : Math.round((indepCount / totalTurns) * 100);
      hintPct = 100 - indepPct;
      $('#prog-independence').textContent = `${indepPct}%`;
      $('#dual-bar-indep').style.width = `${indepPct}%`;
      $('#dual-bar-hint').style.width = `${hintPct}%`;
    } else {
      $('#prog-independence').textContent = '100%';
      $('#dual-bar-indep').style.width = '0%';
      $('#dual-bar-hint').style.width = '0%';
    }
    $('#indep-ratio-text').textContent = `${indepCount} своими словами (${indepPct}%) / ${hintCount} с подсказкой`;

    const achBox = $('#achievements-grid');
    if (achBox) {
      const rawAch = data.achievements || data.Achievements || [];
      const fallbackAch = [
        { icon: '🎙️', title: 'Первый разговор', description: 'Успешно начат диалог с ИИ-тренером', isUnlocked: completedCount >= 1 },
        { icon: '⚡', title: 'Без заготовки', description: 'Диалог своими словами без подсказок', isUnlocked: indepCount > 0 },
        { icon: '🎯', title: 'Практик', description: 'Успешная языковая практика', isUnlocked: completedCount >= 2 },
        { icon: '📚', title: 'Богатый словарный запас', description: 'Слова добавлены в личный словарь', isUnlocked: (data.totalWords || 0) >= 5 },
        { icon: '🧠', title: 'Интервальное повторение', description: 'Регулярная тренировка карточек памяти', isUnlocked: (data.totalWords || 0) > 0 },
        { icon: '🔥', title: 'Дисциплина', description: 'Серия занятий без пропуска дней', isUnlocked: (data.streakDays || 1) >= 1 }
      ];
      const itemsToRender = (rawAch && rawAch.length > 0) ? rawAch : fallbackAch;
      achBox.innerHTML = itemsToRender.map(a => {
        const title = a.title || a.Title || '';
        const desc = a.description || a.Description || a.desc || '';
        const icon = a.icon || a.Icon || '🏆';
        const isUnlocked = Boolean(a.isUnlocked ?? a.IsUnlocked ?? false);
        return `
          <div class="achievement-badge ${isUnlocked ? 'unlocked' : 'locked'}">
            <span class="ach-icon">${icon}</span>
            <div class="ach-text">
              <div class="ach-title-row">
                <b>${escapeHTML(title)}</b>
                ${isUnlocked ? '<span class="ach-status-pill unlocked">Открыто</span>' : '<span class="ach-status-pill locked">В процессе</span>'}
              </div>
              <small>${escapeHTML(desc)}</small>
            </div>
          </div>
        `;
      }).join('');
    }
  } catch (err) {
    console.error('Progress load error:', err);
  }
}

async function loadDialogueHistory() {
  const container = $('#dialogues-history-list');
  const countEl = $('#history-count');
  if (!container) return;

  try {
    const res = await apiRequest('/dialogues/history');
    state.dialogueHistory = res.history || [];
    if (countEl) countEl.textContent = `Всего диалогов: ${state.dialogueHistory.length}`;

    if (!state.dialogueHistory.length) {
      container.innerHTML = '<div class="muted small" style="padding:14px;text-align:center">У вас пока нет завершённых диалогов. Завершите диалог в каталоге, чтобы сохранить его разбор!</div>';
      return;
    }

    container.innerHTML = state.dialogueHistory.map(item => {
      const dateStr = item.startedAt ? new Date(item.startedAt).toLocaleDateString('ru-RU', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }) : '';
      const isNoCheat = item.mode === 'NoCheatSheet';

      return `
        <div class="history-item">
          <div class="history-left">
            <span class="history-icon">${item.icon || '💬'}</span>
            <div class="history-details">
              <b>${escapeHTML(item.scenarioTitle)}</b>
              <small>${dateStr} · Реплик: ${item.messagesCount} · Ошибок: ${item.errorsCount}</small>
            </div>
          </div>
          <div class="history-badges">
            <span class="history-badge ${item.independencePercent >= 70 ? 'indep' : 'hint'}">${item.independencePercent}% своими словами</span>
            <span class="history-badge mode">${isNoCheat ? 'Без заготовки' : 'Стандартный'}</span>
            <button class="history-btn btn-view-analysis" data-session-id="${item.sessionId}" type="button">Разбор ➔</button>
          </div>
        </div>
      `;
    }).join('');
  } catch (err) {
    console.error('Dialogue history load error:', err);
  }
}

/* ======================================================== */
/* 7. PROFILE & RADAR CHART STATS                           */
/* ======================================================== */

let _loadProfilePromise = null;

async function loadProfile() {
  if (_loadProfilePromise) return _loadProfilePromise;
  _loadProfilePromise = (async () => {
    try {
      const p = await apiRequest('/profile');
      state.profile = p;
      if (p.id) {
        localStorage.setItem('linguabot_user_id', p.id);
      }
      if (navigator.onLine) {
        saveOfflineSnapshot(`linguabot_offline_profile_${getCurrentUserCacheId()}`, p);
      }
      updateProfileUI();

      const stats = await apiRequest('/profile/stats');
      if (stats?.languages) {
        renderRadarCharts(stats.languages);
      }
    } catch (err) {
      console.error('Profile load error:', err);
    } finally {
      _loadProfilePromise = null;
    }
  })();
  return _loadProfilePromise;
}

function updateProfileUI() {
  const p = state.profile;
  const curLang = p.targetLanguage || localStorage.getItem('linguabot_target_lang') || 'en';
  const langDisplay = {
    en: 'English 🇬🇧',
    pl: 'Polski 🇵🇱',
    es: 'Español 🇪🇸',
    ru: 'Русский 🇷🇺'
  };

  const hasRealEmail = Boolean(p.email && p.email !== 'email не указан' && p.email.includes('@'));

  $('#profile-summary-name').textContent = p.name || 'guest_user';
  $('#profile-summary-email').textContent = hasRealEmail ? p.email : 'email не указан';
  $('#profile-summary-native').textContent = p.nativeLanguage === 'ru' ? 'Русский' : (p.nativeLanguage === 'es' ? 'Español' : (p.nativeLanguage === 'pl' ? 'Polski' : 'English'));
  if ($('#profile-summary-target')) $('#profile-summary-target').textContent = langDisplay[curLang] || curLang.toUpperCase();
  if ($('#profile-summary-level')) $('#profile-summary-level').textContent = p.level || 'A1-A2';

  const isLoggedIn = Boolean(hasRealEmail || p.phone);
  const loginLink = $('#profile-login');
  if (loginLink) {
    if (isLoggedIn) {
      loginLink.textContent = '🚪 Выйти из аккаунта';
      loginLink.dataset.action = 'logout';
    } else {
      loginLink.textContent = 'Войти или зарегистрироваться, чтобы сохранить прогресс →';
      loginLink.dataset.action = 'login';
    }
  }

  const footerAuth = $('#footer-auth');
  if (footerAuth) {
    footerAuth.hidden = isLoggedIn;
  }

  const startGuestBtn = $('#start-guest');
  if (startGuestBtn) {
    startGuestBtn.innerHTML = isLoggedIn
      ? 'Начать диалог <span aria-hidden="true">→</span>'
      : 'Начать диалог без регистрации <span aria-hidden="true">→</span>';
  }
  const assessmentFootnote = $('.assessment-footnote');
  if (assessmentFootnote) {
    assessmentFootnote.innerHTML = isLoggedIn
      ? '<span>♧</span> Уровень можно изменить в профиле в любой момент.'
      : '<span>♧</span> Можно начать без регистрации. Уровень можно изменить в профиле в любой момент.';
  }

  const initial = (p.name || 'G')[0].toUpperCase();
  $('#profile-avatar-initials').textContent = initial;
  $('#topbar-avatar').textContent = initial;

  $('#profile-name').value = p.name || '';
  $('#profile-email').value = hasRealEmail ? p.email : '';
  $('#native-language').value = p.nativeLanguage || 'ru';
  if ($('#profile-language')) $('#profile-language').value = curLang;
  $('#profile-level').value = p.level || 'A1-A2';
  $('#profile-role').value = p.role || 'travel';
  $('#reminders-enabled').checked = Boolean(p.remindersEnabled);
  if ($('#reminders-time')) $('#reminders-time').value = p.remindersTime || '19:00';
  if ($('#reminders-timezone')) {
    const tz = p.timeZone || 'UTC+3';
    const sel = $('#reminders-timezone');
    if (![...sel.options].some(o => o.value === tz)) {
      const opt = document.createElement('option');
      opt.value = tz;
      opt.textContent = tz;
      sel.appendChild(opt);
    }
    sel.value = tz;
  }
  const currentTheme = localStorage.getItem('linguabot_theme') || 'system';
  if ($('#profile-theme-select')) $('#profile-theme-select').value = currentTheme;

  setLearningLanguage(curLang, false, false);
  updateOfflineStorageBadge(curLang);
}

function renderRadarCharts(languages) {
  const grid = $('#language-stats-grid');
  if (!grid) return;

  grid.innerHTML = languages.map(lang => {
    const skills = lang.skills || { grammar: 0, speaking: 0, phonetics: 0, vocab: 0, writing: 0 };
    const chartSvg = generateRadarSvg(skills);

    return `
      <article class="language-stat-card panel">
        <div class="language-card-header">
          <div class="language-title-row">
            <span class="language-flag">${lang.flag || '🌐'}</span>
            <div>
              <h3>${escapeHTML(lang.language)}</h3>
              <small>Уровень ${escapeHTML(lang.level)}</small>
            </div>
          </div>
          <div class="level-progress">
            <div class="level-progress-top">
              <span>До следующего уровня</span>
              <b>${lang.progress ?? 0}%</b>
            </div>
            <div class="level-bar"><span style="width:${lang.progress ?? 0}%"></span></div>
          </div>
        </div>
        <div class="language-card-body">
          <div class="radar-wrap">
            ${chartSvg}
            <div class="radar-tooltip" id="tooltip-${lang.code}">Навык</div>
          </div>
          <div class="language-metrics">
            <div class="metric-item">
              <span>Дней изучения</span>
              <strong>${lang.daysLearning ?? 1}</strong>
            </div>
            <div class="metric-item">
              <span>Выполнено заданий</span>
              <strong>${lang.tasksComplete ?? 0}</strong>
            </div>
          </div>
        </div>
      </article>
    `;
  }).join('');

  // Tooltip interaction on radar points
  $$('.radar-point', grid).forEach(pt => {
    pt.addEventListener('mouseenter', e => {
      const card = e.target.closest('.language-stat-card');
      const tooltip = card?.querySelector('.radar-tooltip');
      if (tooltip && e.target.dataset.title) {
        tooltip.textContent = e.target.dataset.title;
        tooltip.style.opacity = '1';
      }
    });
    pt.addEventListener('mouseleave', e => {
      const card = e.target.closest('.language-stat-card');
      const tooltip = card?.querySelector('.radar-tooltip');
      if (tooltip) {
        tooltip.style.opacity = '0';
      }
    });
  });
}

function generateRadarSvg(skills) {
  const center = 110, radius = 70;
  const labels = ['grammar', 'speaking', 'phonetics', 'vocab', 'writing'];
  const titles = ['Grammar', 'Speaking', 'Phonetics', 'Vocab', 'Writing'];
  const angleStep = (Math.PI * 2) / 5;

  let gridCircles = [0.33, 0.66, 1].map(r => {
    const pts = [];
    for (let i = 0; i < 5; i++) {
      const a = i * angleStep - Math.PI / 2;
      pts.push(`${center + Math.cos(a) * radius * r},${center + Math.sin(a) * radius * r}`);
    }
    return `<polygon class="radar-grid" points="${pts.join(' ')}" />`;
  }).join('');

  let axes = [];
  let areaPts = [];
  let points = [];

  for (let i = 0; i < 5; i++) {
    const a = i * angleStep - Math.PI / 2;
    const ax = center + Math.cos(a) * radius;
    const ay = center + Math.sin(a) * radius;
    axes.push(`<line class="radar-axis" x1="${center}" y1="${center}" x2="${ax}" y2="${ay}" />`);

    const rawScore = Math.max(0, Math.min(100, Number(skills[labels[i]] ?? 0)));
    const val = rawScore / 100;
    const px = center + Math.cos(a) * radius * val;
    const py = center + Math.sin(a) * radius * val;
    areaPts.push(`${px},${py}`);
    points.push(`<circle class="radar-point" cx="${px}" cy="${py}" r="4" data-title="${titles[i]}: ${rawScore}%" />`);

    const lx = center + Math.cos(a) * (radius + 18);
    const ly = center + Math.sin(a) * (radius + 18);
    axes.push(`<text class="radar-label" x="${lx}" y="${ly}" text-anchor="middle" dominant-baseline="middle">${titles[i]}</text>`);
  }

  return `
    <svg class="radar-chart" viewBox="0 0 220 220" role="img" aria-label="Радарная диаграмма языковых навыков">
      ${gridCircles}
      ${axes.join('')}
      <polygon class="radar-area" points="${areaPts.join(' ')}" />
      ${points.join('')}
    </svg>
  `;
}

/* ======================================================== */
/* 8. AUTHENTICATION & MODALS                               */
/* ======================================================== */

function openAuth(mode = 'login') {
  state.authMode = mode;
  $$('.auth-tab').forEach(t => {
    const active = t.dataset.authMode === mode;
    t.classList.toggle('active', active);
    t.setAttribute('aria-selected', String(active));
  });
  $('#auth-title').textContent = mode === 'login' ? 'Рады вас видеть!' : 'Создайте аккаунт';
  $('#auth-name-wrap').hidden = mode !== 'register';
  const loginLabel = $('#auth-login-label');
  const loginInput = $('#auth-login-input');
  if (loginLabel && loginInput) {
    if (mode === 'login') {
      loginLabel.textContent = 'Имя пользователя или Email';
      loginInput.type = 'text';
      loginInput.autocomplete = 'username';
      loginInput.placeholder = 'Логин или name@example.com';
    } else {
      loginLabel.textContent = 'Email';
      loginInput.type = 'email';
      loginInput.autocomplete = 'email';
      loginInput.placeholder = 'name@example.com';
    }
  }
  $('#auth-submit').textContent = mode === 'login' ? 'Войти' : 'Зарегистрироваться';
  $('#forgot-password').hidden = mode !== 'login';
  setMessage($('#auth-message'), '');
  closeMenu();
  showModal('auth-modal');
}

async function submitAuth(e) {
  e.preventDefault();
  const form = e.currentTarget;
  const data = Object.fromEntries(new FormData(form).entries());
  const btn = $('#auth-submit');
  setBusy(btn, true);

  const endpoint = state.authMode === 'login' ? '/auth/login' : '/auth/register';

  try {
    const res = await apiRequest(endpoint, { method: 'POST', body: data });
    toast(res.message || 'Успешно!', 'success');
    hideModal('auth-modal');
    if (res.user) {
      state.activeSessionId = null;
      state.activeDialogue = null;
      state.dialogueHistory = [];
      state.exercises = [];
      state.profile = res.user;
      const uid = res.user.id || res.user.Id;
      if (uid) localStorage.setItem('linguabot_user_id', uid);
      updateProfileUI();
    }
    await loadProfile();
    await loadDictionary();
    if (state.page === 'practice') {
      await loadPracticeExercises(state.activePracticeCategory || 'all');
    } else {
      preloadUserExerciseHistoryToOfflineCache(state.profile?.targetLanguage || getActiveLanguage());
    }
  } catch (err) {
    setMessage($('#auth-message'), err.message, 'error');
  } finally {
    setBusy(btn, false);
  }
}

/* ======================================================== */
/* EVENT LISTENERS INITIALIZATION                           */
/* ======================================================== */

function initEventListeners() {
  // Theme Toggles
  $('#theme-toggle')?.addEventListener('click', toggleTheme);
  $('#nav-theme-toggle')?.addEventListener('click', () => {
    toggleTheme();
    closeMenu();
  });
  $('#profile-theme-select')?.addEventListener('change', (e) => {
    applyTheme(e.target.value, true);
    toast(`Тема: ${e.target.options[e.target.selectedIndex].text}`);
  });

  // Language selectors
  $('#onboarding-language')?.addEventListener('change', (e) => {
    setLearningLanguage(e.target.value, true);
    toast(`Язык обучения: ${getLanguageName(e.target.value)}`);
  });
  $('#catalog-language-select')?.addEventListener('change', (e) => {
    setLearningLanguage(e.target.value, true);
    toast(`Язык обучения: ${getLanguageName(e.target.value)}`);
  });
  $('#profile-language')?.addEventListener('change', (e) => {
    setLearningLanguage(e.target.value, true);
    toast(`Язык обучения: ${getLanguageName(e.target.value)}`);
  });

  // Navigation
  $('#menu-toggle')?.addEventListener('click', toggleMenu);
  document.addEventListener('click', (e) => {
    const menu = $('#main-nav');
    if (!menu || menu.hidden) return;
    if (e.target.closest('#main-nav') || e.target.closest('#menu-toggle')) return;
    closeMenu();
  });
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') closeMenu();
  });
  $$('.nav-link[data-page]').forEach(btn => btn.addEventListener('click', () => navigate(btn.dataset.page)));
  $('.brand[data-page]')?.addEventListener('click', e => {
    e.preventDefault();
    navigate(e.currentTarget.dataset.page || 'today');
  });
  $('#open-auth')?.addEventListener('click', () => {
    const isLoggedIn = Boolean((state.profile?.email && state.profile?.email !== 'email не указан' && state.profile?.email.includes('@')) || state.profile?.phone);
    if (isLoggedIn) {
      navigate('profile');
    } else {
      openAuth('login');
    }
  });
  $('#footer-auth')?.addEventListener('click', () => openAuth('login'));
  $('#profile-login')?.addEventListener('click', async () => {
    const action = $('#profile-login')?.dataset.action;
    if (action === 'logout') {
      try {
        await apiRequest('/auth/logout', { method: 'POST' });
        localStorage.removeItem('linguabot_user_id');
        state.activeSessionId = null;
        state.activeDialogue = null;
        state.dialogueHistory = [];
        state.exercises = [];
        state.profile = { ...state.profile, id: undefined };
        toast('Вы вышли из аккаунта');
        await loadProfile();
        await loadDictionary();
        await loadDailyPlan();
        if (state.page === 'practice') {
          await loadPracticeExercises(state.activePracticeCategory || 'all');
        } else {
          updateOfflineStorageBadge(state.profile?.targetLanguage || getActiveLanguage());
        }
      } catch (err) {
        toast(err.message, 'error');
      }
    } else {
      openAuth('login');
    }
  });
  $('#profile-back')?.addEventListener('click', () => navigate(state.previousPage || 'today'));

  // Modals closing
  $$('[data-close-modal]').forEach(b => b.addEventListener('click', e => {
    const backdrop = e.target.closest('.modal-backdrop');
    if (backdrop) hideModal(backdrop);
  }));

  // Assessment quick test
  $('#next-assessment')?.addEventListener('click', handleNextAssessment);
  $('#skip-assessment')?.addEventListener('click', async () => {
    try {
      await apiRequest('/onboarding/skip', { method: 'POST', body: {} });
      toast('Тест отложен. Вы можете выбрать уровень в профиле.');
      navigate('catalog');
    } catch {}
  });

  // Full Placement Test (12 questions)
  $('#btn-open-placement-test')?.addEventListener('click', openPlacementTestModal);
  $('#placement-options-list')?.addEventListener('click', e => {
    const btn = e.target.closest('.placement-opt-btn');
    if (btn) handlePlacementOptionSelect(btn);
  });
  $('#btn-placement-next')?.addEventListener('click', handleNextPlacementQuestion);
  $('#btn-placement-apply')?.addEventListener('click', () => {
    hideModal('placement-modal');
    navigate('catalog');
  });

  $('#start-guest')?.addEventListener('click', () => startDialogue('introduction'));
  $('#resume-daily-dialogue')?.addEventListener('click', async () => {
    if (!state.activeSessionId) return;
    await resumeActiveSession(state.activeSessionId, false);
  });

  // Daily plan clicks
  $('#btn-regenerate-daily-plan')?.addEventListener('click', regenerateDailyPlan);

  $('#daily-steps-list')?.addEventListener('click', async e => {
    const item = e.target.closest('.daily-step-item');
    if (!item) return;

    if (e.target.type === 'checkbox') {
      const stepId = item.dataset.stepId;
      try {
        await apiRequest(`/daily-plan/${stepId}/toggle`, { method: 'POST' });
        await loadDailyPlan();
        await loadProfile();
        await loadProgressDashboard();
      } catch {}
      return;
    }

    const btn = e.target.closest('.step-btn');
    if (btn) {
      const target = (btn.dataset.target || '').trim();
      if (target === 'dictionary') {
        navigate('dictionary');
      } else if (target.startsWith('practice') || target.startsWith('grammar') || target.startsWith('rule') || target.startsWith('vocab') || target.startsWith('listen')) {
        const cat = target.includes(':') ? (target.split(':')[1] || 'all') : 'all';
        navigate('practice');
        if (cat && cat !== 'all') {
          $$('.practice-tab').forEach(tb => tb.classList.toggle('active', tb.dataset.category === cat));
          loadPracticeExercises(cat);
        }
      } else {
        const scenario = scenarios.find(s => s.id === target) ? target : (scenarios[0]?.id || 'cafe');
        startDialogue(scenario);
      }
    }
  });

  // Recommendations buttons
  $('#rec-action-btn')?.addEventListener('click', () => {
    const rec = state.recommendation;
    if (rec?.recommendedAction === 'dialogue' && rec?.targetId) {
      startDialogue(rec.targetId);
    } else if (rec?.targetId?.includes('cafe')) {
      startDialogue('cafe');
    } else {
      navigate('practice');
    }
  });
  $('#rec-replace-btn')?.addEventListener('click', async () => {
    if (!state.recommendation?.id) return;
    try {
      const res = await apiRequest(`/recommendations/${state.recommendation.id}/replace`, {
        method: 'POST',
        body: {}
      });
      state.recommendation = res.recommendation;
      $('#rec-topic').textContent = res.recommendation.topic;
      $('#rec-desc').textContent = res.recommendation.description;
      toast('Рекомендация обновлена!', 'success');
    } catch (err) {
      toast(err.message, 'error');
    }
  });

  // Catalog filters & search
  $$('.filter-chip').forEach(btn => {
    btn.addEventListener('click', () => {
      $$('.filter-chip').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      state.activeFilter = btn.dataset.filter;
      renderScenarios();
    });
  });
  $('#scenario-search')?.addEventListener('input', renderScenarios);
  $('#catalog-guest-start')?.addEventListener('click', () => startDialogue('introduction'));

  $('#scenario-grid')?.addEventListener('click', e => {
    const btn = e.target.closest('.scenario-start');
    if (btn) {
      startDialogue(btn.dataset.scenario);
    }
  });

  // Chat controls
  $('#btn-voice-mode')?.addEventListener('click', () => toggleVoicePanel($('#voice-conversation-panel')?.hidden));
  $('#voice-panel-close')?.addEventListener('click', () => toggleVoicePanel(false));
  $('#voice-connect-btn')?.addEventListener('click', connectVoiceMode);
  $('#voice-talk-btn')?.addEventListener('click', () => {
    if (state.voiceRecorder && state.voiceRecorder.state !== 'inactive') stopVoiceRecording(false);
    else startVoiceRecording();
  });
  $('#voice-end-btn')?.addEventListener('click', endVoiceMode);
  $('#chat-back')?.addEventListener('click', () => navigate('catalog'));
  $('#btn-show-hints')?.addEventListener('click', toggleHints);
  $('#close-hints')?.addEventListener('click', toggleHints);
  $('#btn-finish-dialogue')?.addEventListener('click', finishActiveDialogue);

  $('#hints-drawer')?.addEventListener('click', e => {
    const chip = e.target.closest('.hint-chip');
    if (chip) {
      state.hintUsedForCurrentTurn = true;
      $('#chat-text-input').value += (($('#chat-text-input').value ? ' ' : '') + chip.dataset.insert);
      $('#chat-text-input').focus();
    }
  });

  $('#chat-form')?.addEventListener('submit', e => {
    e.preventDefault();
    const txt = $('#chat-text-input').value;
    const usedHint = Boolean(state.hintUsedForCurrentTurn || !$('#hints-drawer').hidden);
    sendChatMessage(txt, usedHint, false);
  });

  // Speech recording
  $('#chat-mic-btn')?.addEventListener('click', () => {
    if (state.isRecording) stopRecording(false);
    else startRecording();
  });

  $('#speech-preview-send')?.addEventListener('click', () => {
    stopRecording(false);
    const txt = ($('#speech-preview-input').value || '').trim();
    if (!txt) {
      toast('Сначала произнесите фразу в микрофон или введите текст.', 'error');
      return;
    }
    $('#speech-preview-bar').hidden = true;
    sendChatMessage(txt, Boolean(state.hintUsedForCurrentTurn || !$('#hints-drawer').hidden), true);
  });

  $('#speech-preview-cancel')?.addEventListener('click', () => {
    stopRecording(true);
  });

  // Click on word in chat -> opens translation modal
  $('#chat-messages')?.addEventListener('click', e => {
    const wordSpan = e.target.closest('.interactive-word');
    if (wordSpan) {
      openWordModal(wordSpan.dataset.word);
    }
  });

  // Analysis modal buttons
  $('#btn-analysis-exercises')?.addEventListener('click', () => {
    hideModal('analysis-modal');
    navigate('practice');
  });
  $('#btn-analysis-retry-nocheat')?.addEventListener('click', async () => {
    hideModal('analysis-modal');
    if (state.activeSessionId) {
      try {
        const prevScenarioId = state.activeDialogue?.scenarioId || state.activeDialogue?.scenario?.id || 'introduction';
        const prevLang = state.activeDialogue?.languageCode || state.activeDialogue?.targetLanguage || getActiveLanguage();
        const res = await apiRequest(`/dialogues/${state.activeSessionId}/retry`, { method: 'POST' });
        state.activeSessionId = res.sessionId;
        state.activeDialogue = {
          sessionId: res.sessionId,
          scenarioId: prevScenarioId,
          mode: 'NoCheatSheet',
          languageCode: prevLang,
          targetLanguage: prevLang,
          scenario: scenarios.find(s => s.id === prevScenarioId) || scenarios[0],
          welcomeMessage: res.welcomeMessage
        };
        openChatScreen(state.activeDialogue);
      } catch (err) {
        toast(err.message, 'error');
      }
    }
  });

  // Dialogue History review clicks
  $('#dialogues-history-list')?.addEventListener('click', async e => {
    const btn = e.target.closest('.btn-view-analysis');
    if (btn) {
      const sid = btn.dataset.sessionId;
      try {
        toast('Загрузка разбора…');
        const analysis = await apiRequest(`/dialogues/${sid}/analysis`);
        renderAnalysisModal(analysis);
      } catch (err) {
        toast(err.message, 'error');
      }
    }
  });

  // Practice category tabs
  $$('.practice-tab').forEach(tab => {
    tab.addEventListener('click', () => {
      $$('.practice-tab').forEach(t => t.classList.remove('active'));
      tab.classList.add('active');
      loadPracticeExercises(tab.dataset.category);
    });
  });

  $('#btn-refresh-practice')?.addEventListener('click', async () => {
    const btn = $('#btn-refresh-practice');
    if (btn) {
      btn.disabled = true;
      btn.textContent = 'Генерируем…';
    }
    try {
      await loadPracticeExercises(state.activePracticeCategory || 'all', true);
    } finally {
      if (btn) {
        btn.disabled = false;
        btn.textContent = '↻ Новые задания';
      }
    }
  });

  $$('.practice-status-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      state.practiceStatusFilter = btn.dataset.status || 'all';
      state.practiceIndex = 0;
      renderExercises(state.exercises || []);
    });
  });

  $('#btn-practice-view-mode')?.addEventListener('click', () => {
    state.practiceViewMode = state.practiceViewMode === 'pager' ? 'list' : 'pager';
    state.practiceIndex = 0;
    const viewBtn = $('#btn-practice-view-mode');
    if (viewBtn) {
      viewBtn.textContent = state.practiceViewMode === 'pager' ? '📋 Списком' : '🃏 По одному';
    }
    renderExercises(state.exercises || []);
  });

  $('#practice-prev')?.addEventListener('click', () => {
    if (state.practiceIndex > 0) {
      state.practiceIndex--;
      renderExercises(state.exercises || []);
      if (state.practiceViewMode === 'list') $('#practice-pager')?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    }
  });

  $('#practice-next')?.addEventListener('click', () => {
    const totalPages = getPracticeTotalPages(state.exercises || []);
    if (state.practiceIndex < totalPages - 1) {
      state.practiceIndex++;
      renderExercises(state.exercises || []);
      if (state.practiceViewMode === 'list') $('#practice-pager')?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    }
  });

  let practiceTouchX = 0;
  let practiceTouchY = 0;
  $('#exercises-container')?.addEventListener('touchstart', e => {
    if (e.touches && e.touches.length === 1) {
      practiceTouchX = e.touches[0].clientX;
      practiceTouchY = e.touches[0].clientY;
    }
  }, { passive: true });
  $('#exercises-container')?.addEventListener('touchend', e => {
    if (!e.changedTouches || !e.changedTouches.length) return;
    const dx = e.changedTouches[0].clientX - practiceTouchX;
    const dy = e.changedTouches[0].clientY - practiceTouchY;
    const totalPages = getPracticeTotalPages(state.exercises || []);
    if (Math.abs(dx) > 55 && Math.abs(dx) > Math.abs(dy) * 1.4) {
      if (dx < 0 && state.practiceIndex < totalPages - 1) {
        state.practiceIndex++;
        renderExercises(state.exercises || []);
      } else if (dx > 0 && state.practiceIndex > 0) {
        state.practiceIndex--;
        renderExercises(state.exercises || []);
      }
    }
  }, { passive: true });

  document.addEventListener('keydown', e => {
    if (state.page !== 'practice') return;
    const tag = document.activeElement?.tagName;
    if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
    const totalPages = getPracticeTotalPages(state.exercises || []);
    if (e.key === 'ArrowRight' && state.practiceIndex < totalPages - 1) {
      state.practiceIndex++;
      renderExercises(state.exercises || []);
    } else if (e.key === 'ArrowLeft' && state.practiceIndex > 0) {
      state.practiceIndex--;
      renderExercises(state.exercises || []);
    }
  });

  // Exercises interaction
  $('#exercises-container')?.addEventListener('click', e => {
    const card = e.target.closest('.exercise-card');
    if (!card) return;

    const choiceBtn = e.target.closest('.ex-choice-btn');
    if (choiceBtn) {
      $$('.ex-choice-btn', card).forEach(b => b.classList.remove('selected'));
      choiceBtn.classList.add('selected');
      submitExerciseAnswer(card, choiceBtn.dataset.answer);
      return;
    }

    const submitBtn = e.target.closest('.btn-submit-input');
    if (submitBtn) {
      const input = $('.ex-text-answer', card);
      if (input && input.value.trim()) {
        submitExerciseAnswer(card, input.value.trim());
      }
      return;
    }

    const audioBtn = e.target.closest('.btn-audio-ex');
    if (audioBtn) {
      speakText(audioBtn.dataset.audio, audioBtn.dataset.lang || state.profile.targetLanguage || 'en');
    }
  });

  // Dictionary search and filter
  $('#dict-search')?.addEventListener('input', () => filterDictionary());
  $('#dict-lang-filter')?.addEventListener('change', (e) => loadDictionary(e.target.value));

  // Auto-translate button in Add Word Modal
  $('#btn-dict-autotranslate')?.addEventListener('click', async () => {
    const word = $('#manual-word-input')?.value?.trim();
    const lang = $('#manual-lang-select')?.value || getActiveLanguage();
    if (!word) {
      toast('Введите слово для перевода', 'error');
      return;
    }
    const btn = $('#btn-dict-autotranslate');
    setBusy(btn, true, '…');
    try {
      const res = await apiRequest('/dictionary/translate', {
        method: 'POST',
        body: { text: word, fromLang: lang, toLang: (window.LinguaI18n && window.LinguaI18n.getUiLang()) || 'ru' }
      });
      if (res?.translation) {
        $('#manual-trans-input').value = res.translation;
        if (res.transcription) $('#manual-phonetic-input').value = res.transcription;
        if (res.contextPhrase) $('#manual-context-input').value = res.contextPhrase;
        toast('Перевод и пример составлены Gemini AI!', 'success');
      }
    } catch (err) {
      toast(err.message, 'error');
    } finally {
      setBusy(btn, false);
    }
  });

  // Manual Add Word Modal
  $('#btn-open-add-word')?.addEventListener('click', () => {
    if ($('#manual-lang-select')) {
      $('#manual-lang-select').value = state.profile?.targetLanguage || 'en';
    }
    showModal('add-word-modal');
  });

  $('#add-word-form')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const form = e.target;
    const word = $('#manual-word-input').value.trim();
    const translation = $('#manual-trans-input').value.trim();
    const lang = $('#manual-lang-select').value;
    const transcription = $('#manual-phonetic-input').value.trim() || `/${word.toLowerCase()}/`;
    const context = $('#manual-context-input').value.trim() || `Example with '${word}'.`;

    if (!word || !translation) {
      toast('Заполните обязательные поля: слово и перевод', 'error');
      return;
    }

    try {
      await apiRequest('/dictionary', {
        method: 'POST',
        body: {
          Word: word,
          Translation: translation,
          LanguageCode: lang,
          Transcription: transcription,
          ContextPhrase: context
        }
      });
      toast(`Слово «${word}» добавлено в словарь!`, 'success');
      form.reset();
      hideModal('add-word-modal');
      await loadDictionary(lang);
      await loadDailyPlan(lang);
      await loadProfile();
      await loadProgressDashboard();
    } catch (err) {
      toast(err.message, 'error');
    }
  });

  // Dictionary flashcards
  $('#btn-start-flashcards')?.addEventListener('click', startFlashcardsTrainer);
  $('#close-flashcards')?.addEventListener('click', async () => {
    $('#flashcards-modal').hidden = true;
    await loadDictionary();
    await loadDailyPlan();
    await loadProfile();
    await loadProgressDashboard();
  });
  $('#active-flashcard')?.addEventListener('click', e => {
    if (!e.target.closest('.fc-actions') && !e.target.closest('button')) {
      const cardInner = $('#card-inner');
      const flashcard = $('#active-flashcard');
      const nextFlipped = !(cardInner?.classList.contains('flipped'));
      cardInner?.classList.toggle('flipped', nextFlipped);
      flashcard?.classList.toggle('is-flipped', nextFlipped);
    }
  });
  $('#fc-listen')?.addEventListener('click', () => {
    const w = state.flashcardsQueue[state.currentFlashcardIndex];
    if (w) speakText(w.word, w.languageCode || state.profile.targetLanguage);
  });
  $('#fc-btn-forgot')?.addEventListener('click', () => reviewFlashcard('forgotten'));
  $('#fc-btn-hard')?.addEventListener('click', () => reviewFlashcard('hard'));
  $('#fc-btn-know')?.addEventListener('click', () => reviewFlashcard('remembered'));

  $('#dict-list')?.addEventListener('click', async e => {
    const delBtn = e.target.closest('.btn-delete-dict');
    if (delBtn) {
      const id = delBtn.dataset.id;
      const word = delBtn.dataset.word;
      showConfirm(`Удалить слово «${word}» из словаря?`, async () => {
        try {
          await apiRequest(`/dictionary/${id}`, { method: 'DELETE' });
          toast(`Слово «${word}» удалено из словаря`, 'info');
          await loadDictionary();
          await loadProfile();
          await loadProgressDashboard();
        } catch (err) {
          toast(err.message, 'error');
        }
      });
      return;
    }
    const speakBtn = e.target.closest('.btn-speak-dict');
    if (speakBtn) speakText(speakBtn.dataset.word, speakBtn.dataset.lang || state.profile.targetLanguage);
  });

  // Word translation modal
  $('#btn-save-to-dict')?.addEventListener('click', async () => {
    if (!state.pendingWordToSave) return;
    try {
      state.pendingWordToSave.LanguageCode = state.profile.targetLanguage || 'en';
      await apiRequest('/dictionary', { method: 'POST', body: state.pendingWordToSave });
      toast(`Слово «${state.pendingWordToSave.Word}» сохранено в словарь!`, 'success');
      hideModal('word-modal');
      await loadDictionary();
      await loadDailyPlan();
      await loadProfile();
      await loadProgressDashboard();
    } catch (err) {
      toast(err.message, 'error');
    }
  });
  $('#btn-speak-word')?.addEventListener('click', () => {
    if (state.pendingWordToSave) speakText(state.pendingWordToSave.Word, state.profile.targetLanguage);
  });

  // Profile forms
  $('#profile-edit')?.addEventListener('click', () => {
    $('#profile-edit-fields').scrollIntoView({ behavior: 'smooth' });
    $('#profile-name').focus();
  });
  $('#profile-cancel')?.addEventListener('click', () => {
    updateProfileUI();
    toast('Изменения отменены', 'info');
  });
  $('#profile-form')?.addEventListener('submit', async e => {
    e.preventDefault();
    const rawEmail = ($('#profile-email').value || '').trim();
    const cleanEmail = (rawEmail && rawEmail !== 'email не указан') ? rawEmail : '';
    if (cleanEmail && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(cleanEmail)) {
      setMessage($('#profile-message'), 'Введите корректный Email или оставьте поле пустым.', 'error');
      return;
    }
    setMessage($('#profile-message'), '');
    const data = {
      name: $('#profile-name').value,
      email: cleanEmail,
      nativeLanguage: $('#native-language').value,
      targetLanguage: $('#profile-language').value,
      level: $('#profile-level').value,
      role: $('#profile-role').value,
      remindersEnabled: $('#reminders-enabled').checked,
      remindersTime: $('#reminders-time')?.value || state.profile.remindersTime || '19:00',
      timeZone: $('#reminders-timezone')?.value || state.profile.timeZone || 'UTC+3'
    };
    try {
      await apiRequest('/profile', { method: 'PATCH', body: data });
      toast('Настройки профиля сохранены!', 'success');
      await loadProfile();
      await loadDictionary();
      await loadDailyPlan();
      await loadProgressDashboard();
    } catch (err) {
      setMessage($('#profile-message'), err.message, 'error');
    }
  });

  // Reminders opt-in toggle & Push subscription
  $('#reminders-enabled')?.addEventListener('change', async e => {
    if (e.target.checked) {
      if ('Notification' in window) {
        try {
          const perm = await Notification.requestPermission();
          if (perm === 'granted') {
            await subscribeToWebPush();
            toast('Уведомления разрешены! Мы напомним о 15 минутах практики.', 'success');
          } else {
            toast('Разрешение на уведомления отклонено в браузере. Уведомления будут показываться внутри приложения.', 'info');
          }
        } catch {}
      }
    } else {
      await unsubscribeFromWebPush();
    }
  });

  // Test notification button
  $('#btn-test-notification')?.addEventListener('click', async () => {
    try {
      await apiRequest('/notifications/test', { method: 'POST', body: {} });
      await pollPendingNotifications();
    } catch (err) {
      toast(err.message || 'Не удалось отправить тестовое уведомление.', 'error');
    }
  });

  // Danger zone
  $('#delete-history')?.addEventListener('click', () => {
    showConfirm('Вы уверены, что хотите удалить историю обучения?', async () => {
      await apiRequest('/profile/history', { method: 'DELETE' });
      clearUserOfflineExerciseCache();
      state.activeSessionId = null;
      state.activeDialogue = null;
      state.dialogueHistory = [];
      state.exercises = [];
      state.practiceAnswers = {};
      state.dailyPlan = [];
      await Promise.allSettled([loadProfile(), loadDailyPlan(), loadProgressDashboard()]);
      toast('История обучения очищена.', 'success');
      navigate('today');
    });
  });
  $('#delete-account')?.addEventListener('click', () => {
    showConfirm('Вы уверены, что хотите безвозвратно удалить аккаунт?', async () => {
      await apiRequest('/profile', { method: 'DELETE' });
      clearUserOfflineExerciseCache();
      try { localStorage.removeItem(getOfflineQueueStorageKey()); } catch {}
      localStorage.removeItem('linguabot_user_id');
      localStorage.removeItem('linguabot_target_lang');
      state.activeSessionId = null;
      state.activeDialogue = null;
      state.dialogueHistory = [];
      state.exercises = [];
      state.practiceAnswers = {};
      toast('Аккаунт удалён.', 'success');
      window.location.href = '/#today';
      window.location.reload();
    });
  });

  // Auth form
  $('#auth-form')?.addEventListener('submit', submitAuth);
  $$('.auth-tab').forEach(t => t.addEventListener('click', () => openAuth(t.dataset.authMode)));
  $('#forgot-password')?.addEventListener('click', async () => {
    const emailInput = $('#auth-form input[name="email"]');
    const email = emailInput?.value.trim() || prompt('Введите ваш Email для восстановления доступа:');
    if (!email) return;

    try {
      const res = await apiRequest('/auth/password/reset', { method: 'POST', body: { email } });
      setMessage($('#auth-message'), res.message, 'success');
    } catch (err) {
      setMessage($('#auth-message'), err.message, 'error');
    }
  });

  // Social OAuth
  $$('.social-button').forEach(btn => {
    btn.addEventListener('click', async () => {
      const provider = btn.dataset.provider;
      const providerName = provider === 'yandex' ? 'Яндекс' : provider === 'vk' ? 'VK' : provider;
      try {
        const res = await apiRequest(`/auth/oauth/${provider}`, { method: 'POST' });
        if (res?.redirectUrl) {
          window.location.href = res.redirectUrl;
          return;
        }
        toast(res.message || `Вход через ${providerName} выполнен!`, 'success');
        hideModal('auth-modal');
        if (res.user?.id) localStorage.setItem('linguabot_user_id', res.user.id);
        state.exercises = [];
        await loadProfile();
        await loadDictionary();
        if (state.page === 'practice') {
          await loadPracticeExercises(state.activePracticeCategory || 'all');
        } else {
          preloadUserExerciseHistoryToOfflineCache(state.profile?.targetLanguage || getActiveLanguage());
        }
      } catch (err) {
        toast(err.message, 'error');
      }
    });
  });

  // Phone Auth modal and form
  $('#phone-auth')?.addEventListener('click', () => {
    hideModal('auth-modal');
    state.phoneStep = 1;
    $('#phone-code-wrap').hidden = true;
    $('#phone-submit').textContent = 'Получить код';
    setMessage($('#phone-message'), '');
    showModal('phone-modal');
  });

  $('#phone-form')?.addEventListener('submit', async e => {
    e.preventDefault();
    const form = e.currentTarget;
    const phone = form.phone.value.trim();
    const codeWrap = $('#phone-code-wrap');
    const submitBtn = $('#phone-submit');
    const msg = $('#phone-message');

    if (state.phoneStep === 1) {
      setBusy(submitBtn, true, 'Отправка SMS…');
      try {
        const res = await apiRequest('/auth/phone/send-code', { method: 'POST', body: { phone } });
        setMessage(msg, res.message, 'success');
        codeWrap.hidden = false;
        form.code.focus();
        submitBtn.textContent = 'Войти с кодом';
        state.phoneStep = 2;
      } catch (err) {
        setMessage(msg, err.message, 'error');
      } finally {
        setBusy(submitBtn, false);
      }
    } else {
      const code = form.code.value.trim();
      setBusy(submitBtn, true, 'Проверка кода…');
      try {
        const res = await apiRequest('/auth/phone/verify', { method: 'POST', body: { phone, code } });
        toast('Вход по номеру телефона выполнен успешно!', 'success');
        hideModal('phone-modal');
        state.phoneStep = 1;
        codeWrap.hidden = true;
        if (res.user?.id) localStorage.setItem('linguabot_user_id', res.user.id);
        state.exercises = [];
        await loadProfile();
        await loadDictionary();
        if (state.page === 'practice') {
          await loadPracticeExercises(state.activePracticeCategory || 'all');
        } else {
          preloadUserExerciseHistoryToOfflineCache(state.profile?.targetLanguage || getActiveLanguage());
        }
      } catch (err) {
        setMessage(msg, err.message, 'error');
      } finally {
        setBusy(submitBtn, false);
      }
    }
  });

  // PWA Service Worker, Hash Navigation & Online status
  window.addEventListener('hashchange', () => {
    const h = window.location.hash.replace('#', '') || 'today';
    if (h !== state.page) navigate(h);
  });
  window.addEventListener('online', updateOnlineStatus);
  window.addEventListener('offline', updateOnlineStatus);
}

function updateOnlineStatus() {
  const isOnline = navigator.onLine;
  const statusEl = $('#connection-status');
  if (statusEl) {
    statusEl.classList.toggle('offline', !isOnline);
    $('#conn-text').textContent = isOnline ? 'Онлайн' : 'Офлайн';
  }
  if (isOnline) {
    syncOfflineQueue();
    if (state.notificationPollingStarted) {
      pollPendingNotifications();
    }
  }
}

async function openWordModal(word) {
  const curLang = state.activeDialogue?.targetLanguage || state.profile?.targetLanguage || localStorage.getItem('linguabot_target_lang') || 'en';
  state.pendingWordToSave = {
    Word: word,
    LanguageCode: curLang,
    Translation: 'Загрузка перевода…',
    Transcription: `/${word.toLowerCase()}/`,
    ContextPhrase: `Пример со словом «${word}» в диалоге.`
  };

  $('#word-modal-title').textContent = word;
  $('#word-modal-phonetic').textContent = `/${word.toLowerCase()}/`;
  $('#word-modal-trans').textContent = 'Загрузка перевода…';
  $('#word-modal-context').textContent = `«${word}» в контексте диалога.`;

  showModal('word-modal');

  try {
    const res = await apiRequest('/dictionary/translate', {
      method: 'POST',
      body: { text: word, fromLang: curLang, toLang: (window.LinguaI18n && window.LinguaI18n.getUiLang()) || 'ru' }
    });
    if (res?.translation) {
      $('#word-modal-trans').textContent = res.translation;
      $('#word-modal-phonetic').textContent = res.transcription || `/${word.toLowerCase()}/`;
      state.pendingWordToSave.Translation = res.translation;
      state.pendingWordToSave.Transcription = res.transcription || `/${word.toLowerCase()}/`;
      if (res.contextPhrase) {
        state.pendingWordToSave.ContextPhrase = res.contextPhrase;
        $('#word-modal-context').textContent = res.contextPhrase;
      }
    }
  } catch {}
}

function showConfirm(copy, onConfirm) {
  $('#confirm-copy').textContent = copy;
  showModal('confirm-modal');
  $('#confirm-action').onclick = async () => {
    hideModal('confirm-modal');
    try {
      await onConfirm();
    } catch (err) {
      toast(err.message, 'error');
    }
  };
}

/* ======================================================== */
/* NOTIFICATIONS & WEB PUSH SUBSCRIPTION                    */
/* ======================================================== */

function urlBase64ToUint8Array(base64String) {
  const padding = '='.repeat((4 - (base64String.length % 4)) % 4);
  const base64 = (base64String + padding).replace(/-/g, '+').replace(/_/g, '/');
  const rawData = window.atob(base64);
  const outputArray = new Uint8Array(rawData.length);
  for (let i = 0; i < rawData.length; ++i) {
    outputArray[i] = rawData.charCodeAt(i);
  }
  return outputArray;
}

async function subscribeToWebPush() {
  if (!navigator.onLine || !('serviceWorker' in navigator) || !('PushManager' in window)) return;
  try {
    const vapid = await apiRequest('/notifications/vapid-public-key');
    if (!vapid?.enabled || !vapid?.publicKey) return;
    const reg = await navigator.serviceWorker.ready;
    const sub = await reg.pushManager.subscribe({
      userVisibleOnly: true,
      applicationServerKey: urlBase64ToUint8Array(vapid.publicKey)
    });
    const json = sub.toJSON ? sub.toJSON() : {};
    await apiRequest('/notifications/subscribe', {
      method: 'POST',
      body: {
        endpoint: sub.endpoint,
        p256dh: json.keys?.p256dh || '',
        auth: json.keys?.auth || ''
      }
    });
  } catch {}
}

async function unsubscribeFromWebPush() {
  if (!navigator.onLine) return;
  try {
    let endpoint = '';
    if ('serviceWorker' in navigator && 'PushManager' in window) {
      const reg = await navigator.serviceWorker.getRegistration();
      const sub = reg ? await reg.pushManager.getSubscription() : null;
      if (sub) {
        endpoint = sub.endpoint || '';
        await sub.unsubscribe().catch(() => {});
      }
    }
    await apiRequest('/notifications/unsubscribe', { method: 'POST', body: { endpoint } });
  } catch {}
}

async function pollPendingNotifications() {
  if (!navigator.onLine) return;
  try {
    const res = await apiRequest('/notifications/pending');
    const items = res?.notifications || [];
    for (const n of items) {
      let shownViaOs = false;
      if ('Notification' in window && Notification.permission === 'granted') {
        try {
          if ('serviceWorker' in navigator) {
            const reg = await navigator.serviceWorker.getRegistration();
            if (reg && typeof reg.showNotification === 'function') {
              await reg.showNotification(n.title || 'LinguaBot', {
                body: n.body || '',
                icon: '/icon-192.png',
                badge: '/icon-192.png',
                tag: n.type || 'linguabot-notif',
                data: { url: n.url || '/#today', id: n.id || null }
              });
              shownViaOs = true;
            }
          }
          if (!shownViaOs) {
            const notif = new Notification(n.title || 'LinguaBot', {
              body: n.body || '',
              icon: '/icon-192.png'
            });
            notif.onclick = () => {
              window.focus();
              const targetHash = (n.url || '/#today').replace(/^\/?#?/, '') || 'today';
              navigate(targetHash);
              notif.close();
            };
            shownViaOs = true;
          }
        } catch {}
      }
      if (!shownViaOs) {
        toast(`${n.title}: ${n.body}`, 'info');
      }
      if (n.id) {
        apiRequest(`/notifications/${n.id}/ack`, { method: 'POST', body: {} }).catch(() => {});
      }
    }
  } catch {}
}

// PWA Service Worker Registration
if ('serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/service-worker.js').catch(err => {
      console.warn('Service worker registration failed:', err);
    });
  });
}

// Initial bootstrap
document.addEventListener('DOMContentLoaded', async () => {
  initTheme();
  const savedLang = localStorage.getItem('linguabot_target_lang') || 'en';
  setLearningLanguage(savedLang, false);
  initEventListeners();
  renderAssessmentQuestion();
  renderScenarios();
  updateOnlineStatus();

  const oauthParams = new URLSearchParams(window.location.search);
  const oauthStatus = oauthParams.get('oauth');
  const oauthError = oauthParams.get('oauth_error');
  let oauthSuccessMsg = '';
  if (oauthStatus === 'yandex_ok' || oauthStatus === 'vk_ok') {
    localStorage.removeItem('linguabot_user_id');
    state.exercises = [];
    oauthSuccessMsg = oauthStatus === 'vk_ok' ? 'Вход через VK выполнен!' : 'Вход через Яндекс выполнен!';
    window.history.replaceState({}, '', window.location.pathname + (window.location.hash || '#profile'));
  } else if (oauthError) {
    window.history.replaceState({}, '', window.location.pathname + (window.location.hash || '#today'));
  }

  const initialHash = window.location.hash.replace('#', '') || 'today';
  try {
    await loadProfile();
    const activeLang = state.profile?.targetLanguage || getActiveLanguage() || 'en';

    // Hydrate offline dictionary cache into memory on offline reload
    if (!navigator.onLine && (!state.dictionary || state.dictionary.length === 0)) {
      const uid = getCurrentUserCacheId();
      const cachedDict = loadOfflineSnapshot(`linguabot_offline_dictionary_${uid}_${activeLang.toLowerCase()}`, null)
        || loadOfflineSnapshot(`linguabot_offline_dictionary_${uid}_all`, null);
      if (cachedDict && Array.isArray(cachedDict.words)) {
        state.dictionary = cachedDict.words;
      }
    }

    if (oauthSuccessMsg) {
      toast(oauthSuccessMsg, 'success');
    } else if (oauthError) {
      toast(oauthError, 'error');
    }

    if (navigator.onLine) {
      preloadOfflineExercisesForLanguage(activeLang);
      preloadUserExerciseHistoryToOfflineCache(activeLang);
      setTimeout(pollPendingNotifications, 1500);
    }
    if (!state.notificationPollingStarted) {
      state.notificationPollingStarted = true;
      setInterval(pollPendingNotifications, 60000);
    }

    if (initialHash !== 'today') {
      await loadDailyPlan();
    }
  } catch {}

  navigate(initialHash, { skipProfileLoad: initialHash === 'profile' });
});

window.addEventListener('linguabot:uilangchange', () => {
  loadDailyPlan().catch(() => {});
  loadRecommendations().catch(() => {});
  if (state.currentPage === 'practice' && typeof loadPracticeExercises === 'function') {
    loadPracticeExercises(state.practiceCategory || 'all', false).catch(() => {});
  }
});
