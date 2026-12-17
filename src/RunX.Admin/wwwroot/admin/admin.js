// Сценарий панели RunX. Загружается отдельным файлом с того же источника: политика
// Content-Security-Policy запрещает inline-скрипты. Без JavaScript панель работает,
// но подтверждение опасных действий диалогом не показывается.
(function () {
    "use strict";

    // Кнопка с атрибутом data-copy-target копирует значение поля по его селектору.
    document.addEventListener("click", function (event) {
        var button = event.target.closest("[data-copy-target]");
        if (!button) {
            return;
        }

        var field = document.querySelector(button.getAttribute("data-copy-target"));
        if (field) {
            navigator.clipboard.writeText(field.value);
        }
    });

    // Формы с атрибутом data-confirm отправляются только после согласия администратора.
    document.addEventListener("submit", function (event) {
        var form = event.target;
        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        var message = form.getAttribute("data-confirm");
        if (message && !window.confirm(message)) {
            event.preventDefault();
        }
    });
})();
