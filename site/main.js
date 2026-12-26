/*
 * RunX Network: скрипт сайта.
 *
 * Что делает:
 * 1. Общее для всех страниц: появление блоков при прокрутке, подсветка раздела в меню, частицы фона.
 * 2. Главная страница: читает файл прогресса (по языку страницы), считает проценты, строит плитки
 *    и карточки, показывает живой статус «Кто онлайн».
 * 3. Страница регистрации: проверяет форму и отправляет её на сервер RunX.
 *
 * Внешние запросы идут только к серверу RunX (RUNX_API): чтение статуса и регистрация.
 * Стиль: без сборки и модулей, скрипт читается браузером напрямую.
 * При prefers-reduced-motion: reduce анимации отключаются.
 */
(function () {
  "use strict";

  // Адрес сервера RunX. Меняется только здесь.
  var RUNX_API = "https://runx.91.199.147.209.sslip.io";

  // Сервер отвечает запросами только этим источникам (заголовки CORS). С другого адреса запрос
  // не отправляется: он всё равно не пройдёт, а браузер записал бы в консоль ошибку.
  var API_ORIGINS = ["https://explorertnt.github.io"];

  // Как часто обновляется статус, в миллисекундах.
  var STATUS_INTERVAL = 30000;

  var SVG_NS = "http://www.w3.org/2000/svg";
  var XLINK_NS = "http://www.w3.org/1999/xlink";
  var FEATURE_ICON = { works: "i-check", progress: "i-progress", planned: "i-planned" };

  /* ---------- Тексты на двух языках ---------- */
  // В фигурных скобках подставляются значения: {file}, {where}, {n}, {time} и другие.

  var TEXT = {
    ru: {
      dataFile: "progress.json",
      months: ["января", "февраля", "марта", "апреля", "мая", "июня",
        "июля", "августа", "сентября", "октября", "ноября", "декабря"],
      updated: "Обновлено:",
      loadingData: "Загружаем данные о прогрессе…",
      dataFailed: "Данные о прогрессе не загрузились.",
      retry: "Повторить",
      noData: "н/д",
      feature: { works: "Работает", progress: "В работе", planned: "Запланировано" },
      stage: { done: "Готово", progress: "В работе", planned: "Запланировано" },
      neededForAlpha: "Нужен для альфы",
      weight: "вес",
      stageBar: "Доля сделанного внутри этапа",
      verified: "Что проверено:",
      stageForms: ["этап", "этапа", "этапов"],
      stageOf: "Этап ",
      worksList: "Список «Что уже работает»",
      item: ", пункт ",
      problems: {
        notObject: "Файл {file} пуст или это не объект.",
        noStages: "В файле {file} нет массива stages.",
        noFeatures: "В файле {file} нет массива features.",
        stageNotObject: "{where}: этап должен быть объектом.",
        stageTitle: "{where}: нет поля title.",
        stageStatus: "{where}: статус должен быть done, progress или planned.",
        stageWeight: "{where}: вес должен быть положительным числом.",
        stageDone: "{where}: done должен быть числом от 0 до 100.",
        stageAlpha: "{where}: поле alpha должно быть true или false.",
        featuresArray: "{where}: features должен быть массивом.",
        featureTitle: "{where}: нет поля title.",
        featureStatus: "{where}: статус должен быть works, progress или planned.",
        badJson: "Файл {file} не разбирается как JSON.",
        badCode: "Сервер вернул код {code} для файла {file}.",
        noFetch: "Браузер не поддерживает fetch. Откройте файл {file} в репозитории: в нём те же этапы и статусы.",
        openedAsFile: "Страница открыта как файл, а браузер не даёт скрипту читать соседние файлы. Запустите локальный сервер: python3 -m http.server -d site",
        unknown: "Неизвестная ошибка."
      },
      loaderMeta: function (m) {
        return m.works + " из " + m.total + " функций " + (m.works === 1 ? "работает" : "работают") +
          ", ещё " + m.inProgress + " в работе. До публичного альфа-теста: " + m.alphaTotal + " " +
          plural(m.alphaTotal, T.stageForms) + " из " + m.total + ", их прогресс " + m.alpha + "%.";
      },

      // Статус «Кто онлайн»
      statusLoading: "Запрашиваем сервер RunX…",
      statusLive: "Сервер RunX на связи",
      statusOff: "Статус сейчас недоступен",
      statusUpdated: "Обновлено {time} UTC",
      of: "из {n}",
      noRooms: "Сейчас открытых комнат нет",
      noSearch: "Никто не ищет матч",
      playerForms: ["игрок", "игрока", "игроков"],
      ticketForms: ["заявка", "заявки", "заявок"],
      configs: {
        private_match_config: "Частный бой",
        regular_match_config: "Обычный бой",
        bankara_match_series_config: "Битва за ранг: серия",
        bankara_match_open_config: "Битва за ранг: открытая",
        x_match_config: "Битва X",
        league_match_config: "Матч лиги",
        fest_match_config: "Сплатфест",
        coop_regular_config: "Кооператив: обычный",
        coop_private_config: "Кооператив: частный",
        bigrun_match_config: "Большой забег",
        coop_bigrun_config: "Большой забег",
        team_contest_config: "Командный конкурс",
        minigame_config: "Настольная игра"
      },

      // Регистрация
      checkFields: "Проверьте поля формы",
      nicknameMissing: "Укажите ник",
      nicknameInvalid: "Ник должен быть от 3 до 16 знаков: латинские буквы, цифры и знак подчёркивания",
      passwordShort: "Пароль должен быть не короче 10 знаков",
      passwordLong: "Пароль должен быть не длиннее 128 знаков",
      passwordSame: "Пароль не должен совпадать с ником",
      passwordRepeated: "Пароль не должен состоять из одного повторённого символа",
      emailInvalid: "Укажите настоящий адрес электронной почты",
      registerFailed: "Не получилось создать аккаунт, попробуйте позже",
      submitting: "Создаём аккаунт…"
    },

    en: {
      dataFile: "progress.en.json",
      months: ["January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"],
      updated: "Updated:",
      loadingData: "Loading progress data…",
      dataFailed: "The progress data did not load.",
      retry: "Retry",
      noData: "n/a",
      feature: { works: "Working", progress: "In progress", planned: "Planned" },
      stage: { done: "Done", progress: "In progress", planned: "Planned" },
      neededForAlpha: "Needed for alpha",
      weight: "weight",
      stageBar: "Share of the stage completed",
      verified: "Verified:",
      stageForms: ["stage", "stages", "stages"],
      stageOf: "Stage ",
      worksList: "The “What works” list",
      item: ", item ",
      problems: {
        notObject: "The file {file} is empty or not an object.",
        noStages: "The file {file} has no stages array.",
        noFeatures: "The file {file} has no features array.",
        stageNotObject: "{where}: the stage must be an object.",
        stageTitle: "{where}: the title field is missing.",
        stageStatus: "{where}: status must be done, progress, or planned.",
        stageWeight: "{where}: weight must be a positive number.",
        stageDone: "{where}: done must be a number from 0 to 100.",
        stageAlpha: "{where}: alpha must be true or false.",
        featuresArray: "{where}: features must be an array.",
        featureTitle: "{where}: the title field is missing.",
        featureStatus: "{where}: status must be works, progress, or planned.",
        badJson: "The file {file} is not valid JSON.",
        badCode: "The server returned code {code} for the file {file}.",
        noFetch: "This browser does not support fetch. Open the file {file} in the repository: it has the same stages and statuses.",
        openedAsFile: "The page is opened as a file, and the browser does not let the script read neighbouring files. Start a local server: python3 -m http.server -d site",
        unknown: "Unknown error."
      },
      loaderMeta: function (m) {
        return m.works + " of " + m.total + (m.works === 1 ? " feature works, " : " features work, ") +
          m.inProgress + " more are in progress. Progress to the public alpha test: " + m.alphaTotal + " of " +
          m.total + " stages, " + m.alpha + "%.";
      },

      // Who is online
      statusLoading: "Querying the RunX server…",
      statusLive: "RunX server reachable",
      statusOff: "Status is unavailable right now",
      statusUpdated: "Updated {time} UTC",
      of: "of {n}",
      noRooms: "No open rooms right now",
      noSearch: "Nobody is searching for a match",
      playerForms: ["player", "players", "players"],
      ticketForms: ["ticket", "tickets", "tickets"],
      configs: {
        private_match_config: "Private Battle",
        regular_match_config: "Regular Battle",
        bankara_match_series_config: "Anarchy Battle (Series)",
        bankara_match_open_config: "Anarchy Battle (Open)",
        x_match_config: "X Battle",
        league_match_config: "League Match",
        fest_match_config: "Splatfest",
        coop_regular_config: "Salmon Run",
        coop_private_config: "Private Salmon Run",
        bigrun_match_config: "Big Run",
        coop_bigrun_config: "Big Run",
        team_contest_config: "Team Contest",
        minigame_config: "Tableturf Battle"
      },

      // Registration. The Russian page shows the server message as is; here codes get their own texts.
      checkFields: "Check the form fields",
      nicknameMissing: "Enter a nickname",
      nicknameInvalid: "The nickname must be 3 to 16 Latin letters, digits or underscores.",
      passwordShort: "The password must be at least 10 characters long",
      passwordLong: "The password must be at most 128 characters long",
      passwordSame: "The password must not be the same as the nickname",
      passwordRepeated: "The password must not be one repeated character",
      emailInvalid: "Enter a valid email address",
      registerFailed: "The account could not be created, please try again later",
      submitting: "Creating the account…",
      serverErrors: {
        nickname_invalid: "The nickname must be 3 to 16 Latin letters, digits or underscores.",
        nickname_taken: "This nickname is already taken.",
        weak_password: "The password must be 10 to 128 characters, different from the nickname and not one repeated character.",
        email_invalid: "Enter a valid email address: it is needed for password recovery.",
        invalid_request: "The request is invalid. Refresh the page and try again.",
        rate_limited: "Too many requests. Wait a minute and try again."
      }
    }
  };

  // Язык страницы взят из атрибута lang корневого элемента: русский оригинал главный,
  // значение en включает перевод. Вид страницы задаёт атрибут data-page у body.
  var LANG = document.documentElement.lang === "en" ? "en" : "ru";
  var T = TEXT[LANG];
  var PAGE = document.body ? document.body.getAttribute("data-page") : null;

  var motionQuery = window.matchMedia("(prefers-reduced-motion: reduce)");
  var revealHooks = [];
  var revealObserver = null;

  /* ---------- Утилиты ---------- */

  // Элемент с классом и текстом. Текст всегда идёт через createTextNode, разметка из данных не вставляется.
  function el(tag, className, text) {
    var node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined && text !== null) node.appendChild(document.createTextNode(text));
    return node;
  }

  // Inline-иконка из спрайта в разметке страницы.
  function icon(id, extraClass) {
    var svg = document.createElementNS(SVG_NS, "svg");
    svg.setAttribute("class", "icon" + (extraClass ? " " + extraClass : ""));
    svg.setAttribute("aria-hidden", "true");
    svg.setAttribute("focusable", "false");
    var use = document.createElementNS(SVG_NS, "use");
    use.setAttribute("href", "#" + id);
    use.setAttributeNS(XLINK_NS, "xlink:href", "#" + id);
    svg.appendChild(use);
    return svg;
  }

  function getById(id) {
    return document.getElementById(id);
  }

  function toArray(list) {
    return Array.prototype.slice.call(list);
  }

  function reducedMotion() {
    return motionQuery.matches;
  }

  function pad2(number) {
    return number < 10 ? "0" + number : String(number);
  }

  // Склонение: plural(3, ["этап", "этапа", "этапов"]) даёт "этапа".
  // Для английского хватает двух форм, третья повторяет вторую: ["player", "players", "players"].
  function plural(count, forms) {
    var mod10 = count % 10;
    var mod100 = count % 100;
    if (mod10 === 1 && mod100 !== 11) return forms[0];
    if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return forms[1];
    return forms[2];
  }

  // Своё ли поле у объекта: защита от ключей вроде toString в статусах и именах конфигураций.
  function has(object, key) {
    return Object.prototype.hasOwnProperty.call(object, key);
  }

  // Подстановка значений в шаблон: fmt("Обновлено {time} UTC", { time: "20:00" }).
  function fmt(template, values) {
    return template.replace(/\{(\w+)\}/g, function (match, key) {
      return values && values[key] !== undefined ? String(values[key]) : match;
    });
  }

  // "2026-12-26" -> "26 декабря 2026". Дата разбирается вручную, чтобы вид не зависел от браузера.
  function formatDate(iso) {
    var match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso || "");
    if (!match) return iso || "";
    var month = T.months[parseInt(match[2], 10) - 1];
    return month ? parseInt(match[3], 10) + " " + month + " " + match[1] : iso;
  }

  function debounce(fn, delay) {
    var timer = null;
    return function () {
      var args = arguments;
      window.clearTimeout(timer);
      timer = window.setTimeout(function () { fn.apply(null, args); }, delay);
    };
  }

  /* ---------- Запросы к серверу RunX ---------- */

  // Сервер отвечает только опубликованному сайту (заголовки CORS). С другого адреса запрос не отправляется.
  function apiAllowedHere() {
    return window.location.protocol !== "file:" && API_ORIGINS.indexOf(window.location.origin) !== -1;
  }

  // Запрос с таймаутом. Отказ сети обрабатывает вызывающий код, скрипт в консоль ничего не пишет.
  function apiRequest(path, options, timeoutMs) {
    var settings = options || {};
    var controller = window.AbortController ? new AbortController() : null;
    var timer = null;
    if (controller) {
      timer = window.setTimeout(function () { controller.abort(); }, timeoutMs || 10000);
    }
    function finish() {
      if (timer) window.clearTimeout(timer);
    }
    return window.fetch(RUNX_API + path, {
      method: settings.method || "GET",
      headers: settings.headers || {},
      body: settings.body,
      cache: settings.cache,
      signal: controller ? controller.signal : undefined
    }).then(function (response) {
      finish();
      return response;
    }, function (error) {
      finish();
      throw error;
    });
  }

  /* ---------- Появление при прокрутке ---------- */

  // Хук выполняется один раз, когда блок впервые показывается на экране.
  function onReveal(node, run) {
    if (node.classList.contains("is-visible")) {
      run();
      return;
    }
    revealHooks.push({ node: node, run: run });
  }

  // Хуки узла сбрасываются перед повторной загрузкой данных.
  function clearRevealHooks(node) {
    revealHooks = revealHooks.filter(function (hook) { return hook.node !== node; });
  }

  // Класс reveal-pending убирается после перехода: иначе он подменяет переходы наведения у плиток.
  function settle(node) {
    var finished = false;
    function finish() {
      if (finished) return;
      finished = true;
      node.classList.remove("reveal-pending");
    }
    node.addEventListener("transitionend", function (event) {
      if (event.target === node) finish();
    });
    // Запасной вариант на случай, когда событие перехода не придёт (например, скрытая вкладка).
    window.setTimeout(finish, 1600);
  }

  function reveal(node) {
    if (node.classList.contains("is-visible")) return;
    node.classList.add("is-visible");
    if (node.classList.contains("reveal-pending")) settle(node);
    for (var i = revealHooks.length - 1; i >= 0; i--) {
      if (revealHooks[i].node !== node) continue;
      var run = revealHooks[i].run;
      revealHooks.splice(i, 1);
      run();
    }
  }

  function getRevealObserver() {
    if (revealObserver) return revealObserver;
    if (!("IntersectionObserver" in window)) return null;
    // Отступ снизу небольшой и фиксированный: при процентном поле блоки у конца страницы
    // могут остаться непоказанными на низком окне.
    revealObserver = new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (!entry.isIntersecting) return;
        revealObserver.unobserve(entry.target);
        reveal(entry.target);
      });
    }, { rootMargin: "0px 0px -40px 0px", threshold: 0.05 });
    return revealObserver;
  }

  // Элементы ниже первого экрана появляются при прокрутке, остальные показываются сразу.
  function prepareReveals(root) {
    var nodes = toArray((root || document).querySelectorAll("[data-reveal]"));
    var observer = getRevealObserver();
    var fold = window.innerHeight || document.documentElement.clientHeight;
    var pending = [];
    nodes.forEach(function (node) {
      if (node.getAttribute("data-reveal-ready")) return;
      node.setAttribute("data-reveal-ready", "true");
      var top = node.getBoundingClientRect().top;
      if (reducedMotion() || !observer || top < fold * 0.92) {
        reveal(node);
        return;
      }
      node.classList.add("reveal-pending");
      pending.push(node);
      observer.observe(node);
    });
    assignStagger(pending);
  }

  // Элементы одного ряда появляются по очереди, с шагом 70 мс. Задержка действует только на появление.
  function assignStagger(nodes) {
    var rows = {};
    nodes.forEach(function (node) {
      var key = Math.round(node.getBoundingClientRect().top / 8);
      var position = rows[key] || 0;
      rows[key] = position + 1;
      node.style.setProperty("--stagger", position * 70 + "ms");
    });
  }

  /* ---------- Главная страница: шкала готовности ---------- */

  // Подстановка имени файла в сообщения об ошибке.
  var FILE = { file: T.dataFile };

  // Ошибка в файле данных: текст показывается на странице с именем файла и номером этапа.
  function dataProblem(key, values) {
    throw new Error(fmt(T.problems[key], values));
  }

  function validate(data) {
    if (!data || typeof data !== "object") dataProblem("notObject", FILE);
    if (!Array.isArray(data.stages) || data.stages.length === 0) dataProblem("noStages", FILE);
    if (!Array.isArray(data.features)) dataProblem("noFeatures", FILE);
    data.stages.forEach(function (stage, index) {
      var place = { where: T.stageOf + (index + 1), file: T.dataFile };
      if (!stage || typeof stage !== "object") dataProblem("stageNotObject", place);
      if (typeof stage.title !== "string" || !stage.title) dataProblem("stageTitle", place);
      if (!has(T.stage, stage.status)) dataProblem("stageStatus", place);
      if (typeof stage.weight !== "number" || stage.weight <= 0) dataProblem("stageWeight", place);
      if (typeof stage.done !== "number" || stage.done < 0 || stage.done > 100) dataProblem("stageDone", place);
      if (typeof stage.alpha !== "boolean") dataProblem("stageAlpha", place);
      if (stage.features !== undefined) checkFeatures(stage.features, T.stageOf + (index + 1));
    });
    checkFeatures(data.features, T.worksList);
    return data;
  }

  function checkFeatures(features, where) {
    if (!Array.isArray(features)) dataProblem("featuresArray", { where: where, file: T.dataFile });
    features.forEach(function (feature, index) {
      var place = { where: where + T.item + (index + 1), file: T.dataFile };
      if (!feature || typeof feature.title !== "string" || !feature.title) dataProblem("featureTitle", place);
      if (!has(T.feature, feature.status)) dataProblem("featureStatus", place);
    });
  }

  // Готовность = сумма(weight × done) / сумма(weight) для этапов, выбранных условием pick. Округление до целого.
  function readiness(stages, pick) {
    var weightSum = 0;
    var weighted = 0;
    stages.forEach(function (stage) {
      if (!pick(stage)) return;
      weightSum += stage.weight;
      weighted += stage.weight * stage.done;
    });
    return weightSum > 0 ? Math.round(weighted / weightSum) : 0;
  }

  // Цифра бежит от нуля до цели синхронно с полосой.
  function animateNumber(node, target) {
    if (reducedMotion()) {
      node.textContent = target + "%";
      return;
    }
    var duration = 1400;
    var start = null;
    function frame(timestamp) {
      if (start === null) start = timestamp;
      var progress = Math.min(1, (timestamp - start) / duration);
      var eased = 1 - Math.pow(1 - progress, 3);
      node.textContent = Math.round(target * eased) + "%";
      if (progress < 1) window.requestAnimationFrame(frame);
    }
    window.requestAnimationFrame(frame);
  }

  // Нет данных: пока файл не загрузился или загрузился с ошибкой, нуль показывать нельзя.
  function setMetersUnknown() {
    ["release", "alpha"].forEach(function (name) {
      getById(name + "-value").textContent = T.noData;
      getById(name + "-bar").removeAttribute("aria-valuenow");
      getById(name + "-bar").removeAttribute("aria-valuetext");
    });
  }

  function setupMeter(name, value, visibleNow) {
    var bar = getById(name + "-bar");
    var valueNode = getById(name + "-value");
    var fill = bar.querySelector(".meter__fill");
    bar.setAttribute("aria-valuenow", String(value));
    bar.setAttribute("aria-valuetext", value + "%");
    valueNode.textContent = value + "%";
    if (visibleNow && !reducedMotion()) {
      // Блок уже на экране: фиксируем нулевую ширину и запускаем переход с нуля.
      fill.style.setProperty("--target", "0");
      void fill.offsetWidth;
      window.requestAnimationFrame(function () {
        fill.style.setProperty("--target", String(value));
      });
      animateNumber(valueNode, value);
    } else {
      fill.style.setProperty("--target", String(value));
      if (!visibleNow) onReveal(getById("loader"), function () { animateNumber(valueNode, value); });
    }
  }

  function renderMeters(data) {
    var visibleNow = getById("loader").classList.contains("is-visible");
    var working = workingShare(data.features);
    var release = readiness(data.stages, function () { return true; });
    var alpha = readiness(data.stages, function (stage) { return stage.alpha; });
    // Полоса «Уже работает» считается по функциям, полоса «Готовность к релизу» по всем этапам.
    setupMeter("release", working, visibleNow);
    setupMeter("alpha", release, visibleNow);

    getById("loader-updated").textContent = T.updated + " " + formatDate(data.updated);
    getById("loader-note").textContent = data.note || "";
    getById("loader-meta").textContent = T.loaderMeta({
      works: countBy(data.features, "works"),
      inProgress: countBy(data.features, "progress"),
      alphaTotal: data.stages.filter(function (stage) { return stage.alpha; }).length,
      total: data.stages.length,
      alpha: alpha
    });
    getById("loader-foot").hidden = false;
  }

  // «Уже работает»: доля функций проекта со статусом works от общего числа функций, целыми процентами.
  function workingShare(features) {
    return features.length > 0 ? Math.round(countBy(features, "works") * 100 / features.length) : 0;
  }

  function countBy(features, status) {
    return features.filter(function (feature) { return feature.status === status; }).length;
  }

  function renderFeatures(data) {
    var grid = getById("features");
    grid.textContent = "";
    data.features.forEach(function (feature) {
      var tile = el("article", "tile tile--" + feature.status);
      tile.setAttribute("data-reveal", "");
      var head = el("div", "tile__head");
      var iconBox = el("span", "tile__icon");
      iconBox.appendChild(icon(FEATURE_ICON[feature.status]));
      head.appendChild(iconBox);
      head.appendChild(el("span", "tile__status", T.feature[feature.status]));
      tile.appendChild(head);
      tile.appendChild(el("h3", "tile__title", feature.title));
      if (feature.verified) {
        var verified = el("p", "tile__verified");
        verified.appendChild(icon("i-shield", "icon--small"));
        verified.appendChild(el("span", null, feature.verified));
        tile.appendChild(verified);
      }
      grid.appendChild(tile);
    });
    prepareReveals(grid);
  }

  function chip(className, text) {
    return el("span", "chip " + className, text);
  }

  function renderStages(data) {
    var list = getById("stages");
    list.textContent = "";
    data.stages.forEach(function (stage, index) {
      var item = el("li", "stage stage--" + stage.status);
      item.setAttribute("data-reveal", "");
      var card = el("div", "stage__card");

      var node = el("span", "stage__node", pad2(index + 1));
      node.setAttribute("aria-hidden", "true");

      var head = el("div", "stage__head");
      head.appendChild(el("h3", "stage__title", stage.title));
      var meta = el("div", "stage__meta");
      meta.appendChild(chip("chip--" + stage.status, T.stage[stage.status]));
      if (stage.alpha) meta.appendChild(chip("chip--alpha", T.neededForAlpha));
      meta.appendChild(chip("chip--plain", T.weight + " " + stage.weight));
      head.appendChild(meta);

      var barRow = el("div", "stage__bar-row");
      var bar = el("div", "stage__bar");
      bar.setAttribute("role", "progressbar");
      bar.setAttribute("aria-label", T.stageBar);
      bar.setAttribute("aria-valuemin", "0");
      bar.setAttribute("aria-valuemax", "100");
      bar.setAttribute("aria-valuenow", String(stage.done));
      bar.setAttribute("aria-valuetext", stage.done + "%");
      var fill = el("div", "stage__fill");
      fill.style.setProperty("--target", String(stage.done));
      bar.appendChild(fill);
      barRow.appendChild(bar);
      barRow.appendChild(el("span", "stage__pct", stage.done + "%"));

      card.appendChild(head);
      card.appendChild(barRow);
      card.appendChild(el("p", "stage__desc", stage.description || ""));
      if (stage.verified) {
        var verified = el("div", "stage__verified");
        verified.appendChild(icon("i-shield", "icon--small"));
        var text = el("p");
        text.appendChild(el("strong", null, T.verified + " "));
        text.appendChild(document.createTextNode(stage.verified));
        verified.appendChild(text);
        card.appendChild(verified);
      }
      if (stage.features && stage.features.length) {
        var subFeatures = el("ul", "stage__features");
        subFeatures.setAttribute("role", "list");
        stage.features.forEach(function (feature) {
          var line = el("li", "feat feat--" + feature.status);
          var dot = el("span", "feat__dot");
          dot.setAttribute("aria-hidden", "true");
          line.appendChild(dot);
          line.appendChild(el("span", null, feature.title));
          line.appendChild(el("span", "visually-hidden", ": " + T.feature[feature.status].toLowerCase()));
          subFeatures.appendChild(line);
        });
        card.appendChild(subFeatures);
      }

      item.appendChild(node);
      item.appendChild(card);
      list.appendChild(item);
    });
    prepareReveals(list);
  }

  function setEmptyMessages(visible) {
    getById("features-empty").hidden = !visible;
    getById("stages-empty").hidden = !visible;
  }

  function resetDataStatus() {
    var status = getById("data-status");
    status.textContent = "";
    status.appendChild(el("p", "loader__pending", T.loadingData));
    getById("loader-foot").hidden = true;
    clearRevealHooks(getById("loader"));
    setMetersUnknown();
    setEmptyMessages(false);
  }

  function showDataError(message) {
    var status = getById("data-status");
    status.textContent = "";
    var box = el("div", "notice notice--error");
    box.appendChild(icon("i-alert"));
    var text = el("div");
    text.appendChild(el("p", "notice__title", T.dataFailed));
    text.appendChild(el("p", null, message));
    var retry = el("button", "btn btn--ghost btn--small", T.retry);
    retry.type = "button";
    retry.addEventListener("click", loadData);
    text.appendChild(retry);
    box.appendChild(text);
    status.appendChild(box);
    setEmptyMessages(true);
  }

  // Файл данных лежит рядом со страницей; какой именно, решает язык страницы (T.dataFile).
  function loadData() {
    resetDataStatus();
    if (!window.fetch) {
      showDataError(fmt(T.problems.noFetch, FILE));
      return;
    }
    window.fetch(T.dataFile, { cache: "no-cache" })
      .then(function (response) {
        if (!response.ok) dataProblem("badCode", { code: response.status, file: T.dataFile });
        return response.json().catch(function () { dataProblem("badJson", FILE); });
      })
      .then(validate)
      .then(function (data) {
        getById("data-status").textContent = "";
        renderMeters(data);
        renderFeatures(data);
        renderStages(data);
      })
      .catch(function (error) {
        var reason = error && error.message ? error.message : T.problems.unknown;
        if (window.location.protocol === "file:") reason = T.problems.openedAsFile;
        showDataError(reason);
      });
  }

  /* ---------- Главная страница: кто онлайн ---------- */

  // Число плавно доходит до цели от прежнего значения. При уменьшенном движении ставится сразу.
  function animateCount(node, from, to) {
    if (reducedMotion() || from === to || !window.requestAnimationFrame) {
      node.textContent = String(to);
      return;
    }
    var duration = 700;
    var start = null;
    function frame(timestamp) {
      if (start === null) start = timestamp;
      var progress = Math.min(1, (timestamp - start) / duration);
      var eased = 1 - Math.pow(1 - progress, 3);
      node.textContent = String(Math.round(from + (to - from) * eased));
      if (progress < 1) window.requestAnimationFrame(frame);
    }
    window.requestAnimationFrame(frame);
  }

  // Название конфигурации понятными словами; неизвестное имя показывается как есть.
  function configName(name) {
    return has(T.configs, name) ? T.configs[name] : name;
  }

  // Целое неотрицательное число из ответа сервера; всё остальное считается нулём.
  function count(value) {
    return typeof value === "number" && isFinite(value) && value > 0 ? Math.floor(value) : 0;
  }

  function initOnlineStatus() {
    var box = getById("online-box");
    if (!box) return;
    var stateNode = getById("online-state");
    var updatedNode = getById("online-updated");
    var consolesOf = getById("stat-consoles-of");
    var lists = getById("online-lists");
    var values = {
      players: getById("stat-players"),
      tickets: getById("stat-tickets"),
      consoles: getById("stat-consoles"),
      accounts: getById("stat-accounts")
    };
    var shown = { players: 0, tickets: 0, consoles: 0, accounts: 0 };
    var requestSeq = 0;   // Поздний ответ на устаревший запрос игнорируется.
    var lastRequestAt = 0;
    var available = false;

    function setState(kind, label) {
      stateNode.className = "online__state online__state--" + kind;
      if (kind === "off") box.classList.add("is-off");
      else box.classList.remove("is-off");
      stateNode.textContent = "";
      stateNode.appendChild(kind === "loading" ? icon("i-spinner", "icon--spin icon--small") : el("span", "online__dot"));
      stateNode.appendChild(el("span", null, label));
    }

    function renderList(listNode, items, countKey, emptyText, forms) {
      listNode.textContent = "";
      if (!items.length) {
        listNode.appendChild(el("li", "online__empty", emptyText));
        return;
      }
      items.forEach(function (item) {
        var name = item && typeof item.config === "string" ? item.config : "";
        var line = el("li", "online__item");
        if (name) line.setAttribute("title", name);
        line.appendChild(el("span", "online__name", configName(name)));
        var n = count(item[countKey]);
        line.appendChild(el("span", "online__count", n + " " + plural(n, forms)));
        listNode.appendChild(line);
      });
    }

    function render(data) {
      var rooms = Array.isArray(data.rooms) ? data.rooms : [];
      var searching = Array.isArray(data.searching) ? data.searching : [];
      var next = {
        players: rooms.reduce(function (sum, room) { return sum + count(room && room.players); }, 0),
        tickets: searching.reduce(function (sum, entry) { return sum + count(entry && entry.tickets); }, 0),
        consoles: count(data.consolesOnline),
        accounts: count(data.accounts)
      };
      Object.keys(next).forEach(function (key) {
        animateCount(values[key], shown[key], next[key]);
        shown[key] = next[key];
      });
      consolesOf.textContent = count(data.consolesTotal) > 0 ? fmt(T.of, { n: count(data.consolesTotal) }) : "";
      renderList(getById("online-rooms"), rooms, "players", T.noRooms, T.playerForms);
      renderList(getById("online-searching"), searching, "tickets", T.noSearch, T.ticketForms);
      lists.hidden = false;
      // Время ответа показывается как есть, в UTC: "2026-12-26T20:00:00Z" даёт "20:00".
      var time = /^\d{4}-\d{2}-\d{2}T(\d{2}:\d{2})/.exec(String(data.updatedAt || ""));
      updatedNode.textContent = time ? fmt(T.statusUpdated, { time: time[1] }) : "";
      available = true;
      setState("live", T.statusLive);
    }

    function setUnavailable() {
      available = false;
      lists.hidden = true;
      updatedNode.textContent = "";
      consolesOf.textContent = "";
      Object.keys(values).forEach(function (key) { values[key].textContent = T.noData; });
      setState("off", T.statusOff);
    }

    function refresh() {
      if (document.hidden) return;
      var seq = ++requestSeq;
      lastRequestAt = Date.now();
      if (!available) setState("loading", T.statusLoading);
      apiRequest("/runx/public/status", { cache: "no-store" }, 10000)
        .then(function (response) {
          // Годится только ответ 200 с JSON, всё остальное значит, что статус недоступен.
          if (response.status !== 200) return null;
          return response.json().catch(function () { return null; });
        })
        .then(function (data) {
          if (seq !== requestSeq) return;
          if (data && typeof data === "object") render(data);
          else setUnavailable();
        })
        .catch(function () {
          if (seq === requestSeq) setUnavailable();
        });
    }

    if (!window.fetch || !apiAllowedHere()) {
      // На локальном просмотре и в браузере без fetch запрос не отправляется, статус показан как недоступный.
      setUnavailable();
      return;
    }
    refresh();
    // Обновление раз в STATUS_INTERVAL и только пока вкладка видима.
    window.setInterval(function () {
      if (!document.hidden) refresh();
    }, STATUS_INTERVAL);
    document.addEventListener("visibilitychange", function () {
      if (!document.hidden && Date.now() - lastRequestAt >= STATUS_INTERVAL) refresh();
    });
  }

  /* ---------- Страница регистрации ---------- */

  // Те же правила, что и на сервере: ник от 3 до 16 знаков (латинские буквы, цифры, подчёркивание),
  // пароль от 10 до 128 знаков, не ник и не один повторённый символ, email с собачкой и доменом.
  var NICKNAME_PATTERN = /^[A-Za-z0-9_]{3,16}$/;
  var EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;
  var PASSWORD_MIN = 10;
  var PASSWORD_MAX = 128;
  var REPEATED_PATTERN = /^(.)\1+$/;

  function initRegister() {
    var form = getById("register-form");
    if (!form) return;
    var fields = { nickname: getById("nickname"), password: getById("password"), email: getById("email") };
    var button = getById("register-submit");
    var buttonLabel = button.textContent;
    var message = getById("register-message");
    var success = getById("register-success");

    function resetField(field) {
      field.removeAttribute("aria-invalid");
      field.setAttribute("aria-describedby", field.id + "-hint");
    }

    // Проверка на стороне страницы: пустое или явно неверное поле не отправляется.
    function validateForm() {
      var nickname = fields.nickname.value.trim();
      var password = fields.password.value;
      var email = fields.email.value.trim();
      var problems = [];
      if (!nickname) problems.push({ field: fields.nickname, text: T.nicknameMissing });
      else if (!NICKNAME_PATTERN.test(nickname)) problems.push({ field: fields.nickname, text: T.nicknameInvalid });
      if (password.length < PASSWORD_MIN) problems.push({ field: fields.password, text: T.passwordShort });
      else if (password.length > PASSWORD_MAX) problems.push({ field: fields.password, text: T.passwordLong });
      else if (nickname && password === nickname) problems.push({ field: fields.password, text: T.passwordSame });
      else if (REPEATED_PATTERN.test(password)) problems.push({ field: fields.password, text: T.passwordRepeated });
      if (!EMAIL_PATTERN.test(email)) problems.push({ field: fields.email, text: T.emailInvalid });
      return problems;
    }

    function hideMessage() {
      message.hidden = true;
      message.textContent = "";
    }

    function showMessage(title, lines) {
      message.textContent = "";
      var box = el("div", "notice");
      box.appendChild(icon("i-alert"));
      var text = el("div");
      text.appendChild(el("p", "notice__title", title));
      lines.forEach(function (line) { text.appendChild(el("p", null, line)); });
      box.appendChild(text);
      message.appendChild(box);
      message.hidden = false;
    }

    function setBusy(busy) {
      button.disabled = busy;
      button.textContent = busy ? T.submitting : buttonLabel;
      if (busy) form.setAttribute("aria-busy", "true");
      else form.removeAttribute("aria-busy");
    }

    // Отказ сервера: 400 или 429 с кодом ошибки. На русской странице текст сервера показывается как есть.
    // На английской код получает свой текст, а invalid_request, неизвестный код и ответ без кода
    // получают текст «запрос неверен». Другие ответы и отказ сети дают общее сообщение.
    function failureText(status, data) {
      var rejected = status === 400 || status === 429;
      if (!rejected) return T.registerFailed;
      if (LANG === "en") {
        var code = data && data.ok === false && typeof data.error === "string" ? data.error : "";
        return has(T.serverErrors, code) ? T.serverErrors[code] : T.serverErrors.invalid_request;
      }
      return data && typeof data.message === "string" && data.message.trim() ? data.message : T.registerFailed;
    }

    function succeed() {
      // Пароль больше не нужен на странице.
      fields.password.value = "";
      hideMessage();
      form.hidden = true;
      success.hidden = false;
      success.focus();
    }

    form.addEventListener("submit", function (event) {
      // Пароль уходит только в теле POST-запроса: не в адресную строку и не в журнал.
      event.preventDefault();
      if (button.disabled) return;
      var problems = validateForm();
      Object.keys(fields).forEach(function (name) { resetField(fields[name]); });
      if (problems.length) {
        problems.forEach(function (problem) {
          problem.field.setAttribute("aria-invalid", "true");
          problem.field.setAttribute("aria-describedby", problem.field.id + "-hint " + message.id);
        });
        showMessage(T.checkFields, problems.map(function (problem) { return problem.text; }));
        problems[0].field.focus();
        return;
      }
      hideMessage();
      if (!window.fetch || !apiAllowedHere()) {
        showMessage(T.registerFailed, []);
        return;
      }
      setBusy(true);
      apiRequest("/runx/public/register", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          nickname: fields.nickname.value.trim(),
          password: fields.password.value,
          email: fields.email.value.trim()
        })
      }, 20000)
        .then(function (response) {
          if (response.status === 201) {
            succeed();
            return;
          }
          return response.json().catch(function () { return null; }).then(function (data) {
            showMessage(failureText(response.status, data), []);
          });
        })
        .catch(function () {
          showMessage(T.registerFailed, []);
        })
        .then(function () {
          setBusy(false);
        });
    });
  }

  /* ---------- Меню: подсветка текущего раздела ---------- */

  function setupNav() {
    var links = toArray(document.querySelectorAll(".nav__link"));
    // Наблюдаются все разделы, включая первый экран и подвал: в них ни один пункт меню не подсвечен.
    var targets = toArray(document.querySelectorAll("main section, .footer"));
    if (!targets.length || !("IntersectionObserver" in window)) return;
    var currentId = null;
    var observer = new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (!entry.isIntersecting) return;
        var id = entry.target.id;
        if (id === currentId) return;
        currentId = id;
        links.forEach(function (link) {
          if (id && link.getAttribute("href") === "#" + id) link.setAttribute("aria-current", "location");
          else link.removeAttribute("aria-current");
        });
      });
    }, { rootMargin: "-45% 0px -50% 0px", threshold: 0 });
    targets.forEach(function (target) { observer.observe(target); });
  }

  /* ---------- Частицы фона ---------- */

  function setupParticles() {
    var canvas = getById("particles");
    if (!canvas || reducedMotion() || !window.requestAnimationFrame) return;
    var context = canvas.getContext && canvas.getContext("2d");
    if (!context) return;

    var COLORS = ["43, 227, 166", "139, 147, 255", "234, 240, 247"];
    var dots = [];
    var width = 0;
    var height = 0;
    var frame = null;
    var last = 0;

    function makeDot(fromBottom) {
      return {
        x: Math.random() * width,
        y: fromBottom ? height + 8 : Math.random() * height,
        radius: 0.8 + Math.random() * 1.6,
        speed: 5 + Math.random() * 12,
        alpha: 0.12 + Math.random() * 0.3,
        color: COLORS[Math.floor(Math.random() * COLORS.length)],
        phase: Math.random() * Math.PI * 2
      };
    }

    function resize() {
      var ratio = Math.min(window.devicePixelRatio || 1, 2);
      width = canvas.clientWidth;
      height = canvas.clientHeight;
      canvas.width = Math.round(width * ratio);
      canvas.height = Math.round(height * ratio);
      context.setTransform(ratio, 0, 0, ratio, 0, 0);
      // Число частиц зависит от площади, сверху оно ограничено.
      var count = Math.min(60, Math.round((width * height) / 26000));
      dots = [];
      for (var i = 0; i < count; i++) dots.push(makeDot(false));
    }

    function draw(timestamp) {
      var delta = Math.min(0.05, (timestamp - last) / 1000 || 0);
      last = timestamp;
      context.clearRect(0, 0, width, height);
      for (var i = 0; i < dots.length; i++) {
        var dot = dots[i];
        dot.y -= dot.speed * delta;
        dot.phase += delta * 0.6;
        if (dot.y < -8) dots[i] = dot = makeDot(true);
        context.beginPath();
        context.arc(dot.x + Math.sin(dot.phase) * 10, dot.y, dot.radius, 0, Math.PI * 2);
        context.fillStyle = "rgba(" + dot.color + "," + dot.alpha + ")";
        context.fill();
      }
      frame = window.requestAnimationFrame(draw);
    }

    function start() {
      if (frame) return;
      last = performance.now();
      frame = window.requestAnimationFrame(draw);
    }

    function stop() {
      if (!frame) return;
      window.cancelAnimationFrame(frame);
      frame = null;
    }

    resize();
    window.addEventListener("resize", debounce(resize, 150));
    // На скрытой вкладке анимация не нужна.
    document.addEventListener("visibilitychange", function () {
      if (document.hidden) stop();
      else start();
    });
    if (motionQuery.addEventListener) {
      motionQuery.addEventListener("change", function (event) {
        if (event.matches) stop();
        else start();
      });
    }
    start();
  }

  /* ---------- Запуск ---------- */

  function init() {
    document.documentElement.className = document.documentElement.className.replace(/\bno-js\b/, "js");
    prepareReveals(document);
    setupNav();
    setupParticles();
    if (PAGE === "register") {
      initRegister();
    } else if (PAGE === "main") {
      loadData();
      initOnlineStatus();
    }
  }

  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", init);
  else init();
})();
