/*
 * RunX Network: главный скрипт сайта.
 *
 * Что делает:
 * 1. Загружает progress.json из того же каталога. Внешних запросов нет.
 * 2. Считает готовность к релизу и к альфа-тесту, заполняет шкалу загрузки.
 * 3. Строит плитки «Что уже работает» и карточки дорожной карты.
 * 4. Появление блоков при прокрутке, подсветка раздела в меню, частицы фона.
 *
 * Стиль: без сборки и модулей, скрипт читается браузером напрямую.
 * При prefers-reduced-motion: reduce все анимации отключаются.
 */
(function () {
  "use strict";

  var DATA_URL = "progress.json";
  var SVG_NS = "http://www.w3.org/2000/svg";
  var XLINK_NS = "http://www.w3.org/1999/xlink";
  var FEATURE_STATUS = { works: "Работает", progress: "В работе", planned: "Запланировано" };
  var FEATURE_ICON = { works: "i-check", progress: "i-progress", planned: "i-planned" };
  var STAGE_STATUS = { done: "Готово", progress: "В работе", planned: "Запланировано" };
  var MONTHS = ["января", "февраля", "марта", "апреля", "мая", "июня",
    "июля", "августа", "сентября", "октября", "ноября", "декабря"];
  var motionQuery = window.matchMedia("(prefers-reduced-motion: reduce)");
  var revealHooks = [];
  var revealObserver = null;

  /* ---------- Утилиты ---------- */

  // Элемент с классом и текстом. Текст всегда идёт через createTextNode, разметка из JSON не вставляется.
  function el(tag, className, text) {
    var node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined && text !== null) node.appendChild(document.createTextNode(text));
    return node;
  }

  // Inline-иконка из спрайта в index.html.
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
  function plural(count, forms) {
    var mod10 = count % 10;
    var mod100 = count % 100;
    if (mod10 === 1 && mod100 !== 11) return forms[0];
    if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return forms[1];
    return forms[2];
  }

  // Своё ли поле у объекта: защита от ключей вроде toString в статусах.
  function has(object, key) {
    return Object.prototype.hasOwnProperty.call(object, key);
  }

  // "2026-12-26" -> "26 декабря 2026". Дата разбирается вручную, чтобы вид не зависел от браузера.
  function formatDate(iso) {
    var match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso || "");
    if (!match) return iso || "";
    var month = MONTHS[parseInt(match[2], 10) - 1];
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

  /* ---------- Модель прогресса ---------- */

  // Проверка формы progress.json. Ошибка описывается по-русски и показывается на странице.
  function validate(data) {
    if (!data || typeof data !== "object") throw new Error("Файл progress.json пуст или это не объект.");
    if (!Array.isArray(data.stages) || data.stages.length === 0) throw new Error("В progress.json нет массива stages.");
    if (!Array.isArray(data.features)) throw new Error("В progress.json нет массива features.");
    data.stages.forEach(function (stage, index) {
      var where = "Этап " + (index + 1);
      if (!stage || typeof stage !== "object") throw new Error(where + ": этап должен быть объектом.");
      if (typeof stage.title !== "string" || !stage.title) throw new Error(where + ": нет поля title.");
      if (!has(STAGE_STATUS, stage.status)) throw new Error(where + ": статус должен быть done, progress или planned.");
      if (typeof stage.weight !== "number" || stage.weight <= 0) throw new Error(where + ": вес должен быть положительным числом.");
      if (typeof stage.done !== "number" || stage.done < 0 || stage.done > 100) throw new Error(where + ": done должен быть числом от 0 до 100.");
      if (typeof stage.alpha !== "boolean") throw new Error(where + ": поле alpha должно быть true или false.");
      if (stage.features !== undefined) checkFeatures(stage.features, where);
    });
    checkFeatures(data.features, "Список «Что уже работает»");
    return data;
  }

  function checkFeatures(features, where) {
    if (!Array.isArray(features)) throw new Error(where + ": features должен быть массивом.");
    features.forEach(function (feature, index) {
      var place = where + ", пункт " + (index + 1);
      if (!feature || typeof feature.title !== "string" || !feature.title) throw new Error(place + ": нет поля title.");
      if (!has(FEATURE_STATUS, feature.status)) throw new Error(place + ": статус должен быть works, progress или planned.");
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

  /* ---------- Шкала загрузки ---------- */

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

  // «н/д» (нет данных): пока файл не загрузился или загрузился с ошибкой, нуль показывать нельзя.
  function setMetersUnknown() {
    ["release", "alpha"].forEach(function (name) {
      getById(name + "-value").textContent = "н/д";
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
    var loader = getById("loader");
    var visibleNow = loader.classList.contains("is-visible");
    var working = workingShare(data.features);
    var release = readiness(data.stages, function () { return true; });
    var alpha = readiness(data.stages, function (stage) { return stage.alpha; });
    setupMeter("release", working, visibleNow);
    setupMeter("alpha", release, visibleNow);

    var total = data.stages.length;
    var alphaTotal = data.stages.filter(function (stage) { return stage.alpha; }).length;
    var works = countBy(data.features, "works");
    var inProgress = countBy(data.features, "progress");
    getById("loader-updated").textContent = "Обновлено: " + formatDate(data.updated);
    getById("loader-note").textContent = data.note || "";
    getById("loader-meta").textContent = works + " из " + data.features.length + " функций работают, ещё " + inProgress + " в работе. " +
      "До публичной альфа-теста: " + alphaTotal + " " + plural(alphaTotal, ["этап", "этапа", "этапов"]) +
      " из " + total + ", их прогресс " + alpha + "%.";
    getById("loader-foot").hidden = false;
  }

  // «Уже работает»: доля функций проекта со статусом works от общего числа функций, целыми процентами.
  function workingShare(features) {
    return features.length > 0 ? Math.round(countBy(features, "works") * 100 / features.length) : 0;
  }

  function countBy(features, status) {
    return features.filter(function (feature) { return feature.status === status; }).length;
  }

  function totalWeight(stages) {
    return stages.reduce(function (sum, stage) { return sum + stage.weight; }, 0);
  }

  /* ---------- Что уже работает ---------- */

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
      head.appendChild(el("span", "tile__status", FEATURE_STATUS[feature.status]));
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

  /* ---------- Дорожная карта ---------- */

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
      meta.appendChild(chip("chip--" + stage.status, STAGE_STATUS[stage.status]));
      if (stage.alpha) meta.appendChild(chip("chip--alpha", "Нужен для альфы"));
      meta.appendChild(chip("chip--plain", "вес " + stage.weight));
      head.appendChild(meta);

      var barRow = el("div", "stage__bar-row");
      var bar = el("div", "stage__bar");
      bar.setAttribute("role", "progressbar");
      bar.setAttribute("aria-label", "Доля сделанного внутри этапа");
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
        text.appendChild(el("strong", null, "Что проверено: "));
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
          line.appendChild(el("span", "visually-hidden", ": " + FEATURE_STATUS[feature.status].toLowerCase()));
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

  /* ---------- Загрузка данных ---------- */

  function setEmptyMessages(visible) {
    getById("features-empty").hidden = !visible;
    getById("stages-empty").hidden = !visible;
  }

  function resetStatus() {
    var status = getById("data-status");
    status.textContent = "";
    status.appendChild(el("p", "loader__pending", "Загружаем данные о прогрессе…"));
    getById("loader-foot").hidden = true;
    clearRevealHooks(getById("loader"));
    setMetersUnknown();
    setEmptyMessages(false);
  }

  function showError(message) {
    var status = getById("data-status");
    status.textContent = "";
    var box = el("div", "notice notice--error");
    box.appendChild(icon("i-alert"));
    var text = el("div");
    text.appendChild(el("p", "notice__title", "Данные о прогрессе не загрузились."));
    text.appendChild(el("p", null, message));
    var retry = el("button", "btn btn--ghost btn--small", "Повторить");
    retry.type = "button";
    retry.addEventListener("click", load);
    text.appendChild(retry);
    box.appendChild(text);
    status.appendChild(box);
    setEmptyMessages(true);
  }

  function load() {
    resetStatus();
    if (!window.fetch) {
      showError("Браузер не поддерживает fetch. Откройте файл progress.json в репозитории: в нём те же этапы и статусы.");
      return;
    }
    fetch(DATA_URL, { cache: "no-cache" })
      .then(function (response) {
        if (!response.ok) throw new Error("Сервер вернул код " + response.status + " для файла progress.json.");
        return response.json().catch(function () {
          throw new Error("Файл progress.json не разбирается как JSON.");
        });
      })
      .then(validate)
      .then(function (data) {
        getById("data-status").textContent = "";
        renderMeters(data);
        renderFeatures(data);
        renderStages(data);
      })
      .catch(function (error) {
        var reason = error && error.message ? error.message : "Неизвестная ошибка.";
        if (window.location.protocol === "file:") {
          reason = "Страница открыта как файл, а браузер не даёт скрипту читать соседние файлы. Запустите локальный сервер: python3 -m http.server -d site";
        }
        showError(reason);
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
    load();
  }

  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", init);
  else init();
})();
