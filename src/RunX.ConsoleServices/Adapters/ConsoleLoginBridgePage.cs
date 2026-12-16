using System.Text.Json;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Страница входа для моста с браузером консоли. Форм на странице нет: пароль нельзя отправлять
/// формой, потому что страница открыта по обычному HTTP. Встроенный сценарий отправляет учётные
/// данные на сервер RunX по HTTPS, получает адрес возврата консоли с кодом и переходит по нему.
/// Страница целиком собирается сервером и ничего из запроса не отражает как разметку, поэтому
/// встроенный сценарий разрешён политикой содержания ответа.
/// </summary>
internal static class ConsoleLoginBridgePage
{
    /// <summary>Тип содержимого страницы.</summary>
    public const string ContentType = "text/html; charset=utf-8";

    private const string Style = """
        body{margin:0;padding:24px;background:#12161f;color:#e8ecf3;font-family:system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;font-size:20px;line-height:1.45}
        main{max-width:640px;margin:0 auto}
        h1{font-size:30px;margin:0 0 8px}
        h2{font-size:22px;margin:0 0 12px}
        p{margin:0 0 12px}
        .note{color:#aab4c5}
        .card{background:#1c2230;border:1px solid #2c3447;border-radius:12px;padding:20px;margin:0 0 20px}
        label{display:block;margin:0 0 6px;font-weight:600}
        input{display:block;width:100%;box-sizing:border-box;margin:0 0 14px;padding:12px;border:1px solid #3a4459;border-radius:8px;background:#12161f;color:#e8ecf3;font-size:20px}
        button{padding:12px 24px;border:0;border-radius:8px;background:#2f7cf6;color:#fff;font-size:20px;font-weight:600}
        .error{background:#3a1c22;border:1px solid #a33;color:#ffd9dd;border-radius:8px;padding:12px;margin:0 0 14px}
        """;

    private const string Script = """
        (function () {
            "use strict";
            var endpoint = __ENDPOINT__;
            var parameters = JSON.parse(document.getElementById("runx-parameters").textContent);
            document.getElementById("fallback-link").href = "/search" + location.search;
            var status = document.getElementById("status");

            function showError(intent, message) {
                var box = document.getElementById(intent + "-error");
                box.textContent = message;
                box.hidden = false;
            }

            function clearError(intent) {
                document.getElementById(intent + "-error").hidden = true;
            }

            function value(id) {
                return document.getElementById(id).value;
            }

            function submit(intent, event) {
                event.preventDefault();
                clearError(intent);
                status.textContent = "";
                var body = {
                    intent: intent,
                    nickname: value(intent + "-nickname"),
                    password: value(intent + "-password"),
                    parameters: parameters
                };
                if (intent === "register") {
                    body.passwordRepeat = value("register-repeat");
                }
                var request = new XMLHttpRequest();
                request.open("POST", endpoint, true);
                request.setRequestHeader("Content-Type", "application/json");
                request.setRequestHeader("Accept", "application/json");
                request.onreadystatechange = function () {
                    if (request.readyState !== 4) {
                        return;
                    }
                    if (request.status === 0) {
                        // Соединение не установилось: браузер не доверяет сертификату сервера или сеть недоступна.
                        // Предлагается запасная страница с формами по обычному соединению.
                        showError(intent, "Защищённое соединение с сервером RunX не удалось.");
                        document.getElementById("fallback").hidden = false;
                        return;
                    }
                    if (request.status !== 200) {
                        showError(intent, "Сервер RunX не ответил. Проверьте соединение и повторите.");
                        return;
                    }
                    var reply;
                    try {
                        reply = JSON.parse(request.responseText);
                    } catch (error) {
                        showError(intent, "Сервер RunX ответил неожиданно.");
                        return;
                    }
                    if (reply.callback) {
                        status.textContent = "Готово. Можно вернуться к консоли.";
                        location.href = reply.callback;
                        return;
                    }
                    showError(intent, reply.error || "Вход не выполнен.");
                };
                request.send(JSON.stringify(body));
            }

            document.getElementById("login-form").addEventListener("submit", function (event) { submit("login", event); });
            document.getElementById("register-form").addEventListener("submit", function (event) { submit("register", event); });
        })();
        """;

    /// <summary>
    /// Собирает страницу. Параметры запроса авторизации уходят в сценарий как данные, а не как
    /// разметка: сериализация JSON экранирует знаки разметки, поэтому параметр запроса не может
    /// добавить элемент или закрыть сценарий.
    /// </summary>
    public static string Render(string endpoint, IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentException.ThrowIfNullOrEmpty(endpoint);
        ArgumentNullException.ThrowIfNull(parameters);

        var script = Script.Replace("__ENDPOINT__", JsonSerializer.Serialize(endpoint), StringComparison.Ordinal);
        return "<!DOCTYPE html>\n<html lang=\"ru\">\n<head>\n<meta charset=\"utf-8\">\n"
            + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n"
            + "<title>Вход в аккаунт RunX</title>\n<style>" + Style + "</style>\n</head>\n<body>\n<main>\n"
            + "<h1>Вход в аккаунт RunX</h1>\n"
            + "<p class=\"note\">Пароль отправляется на сервер RunX по защищённому соединению.</p>\n"
            + "<section class=\"card\"><h2>Вход</h2><div id=\"login-error\" class=\"error\" role=\"alert\" hidden></div>"
            + "<form id=\"login-form\">"
            + "<label for=\"login-nickname\">Ник</label>"
            + "<input id=\"login-nickname\" maxlength=\"16\" autocomplete=\"username\" required>"
            + "<label for=\"login-password\">Пароль</label>"
            + "<input id=\"login-password\" type=\"password\" maxlength=\"256\" autocomplete=\"current-password\" required>"
            + "<button type=\"submit\">Войти</button>"
            + "</form></section>\n"
            + "<section class=\"card\"><h2>Регистрация</h2><div id=\"register-error\" class=\"error\" role=\"alert\" hidden></div>"
            + "<form id=\"register-form\">"
            + "<label for=\"register-nickname\">Ник</label>"
            + "<input id=\"register-nickname\" maxlength=\"16\" autocomplete=\"username\" required>"
            + "<label for=\"register-password\">Пароль</label>"
            + "<input id=\"register-password\" type=\"password\" maxlength=\"256\" autocomplete=\"new-password\" required>"
            + "<label for=\"register-repeat\">Повтор пароля</label>"
            + "<input id=\"register-repeat\" type=\"password\" maxlength=\"256\" autocomplete=\"new-password\" required>"
            + "<button type=\"submit\">Создать аккаунт</button>"
            + "</form></section>\n"
            + "<p class=\"note\" id=\"status\" role=\"status\"></p>\n"
            // Запасной вариант показывается, только если защищённое соединение не удалось: адрес открывается
            // с той же строкой запроса, параметры запроса авторизации сохраняются.
            + "<p class=\"note\" id=\"fallback\" hidden>Защищённое соединение недоступно. "
            + "<a id=\"fallback-link\" href=\"/search\">Войти по обычному соединению</a>: пароль уйдёт без шифрования.</p>\n"
            + "</main>\n"
            + "<script type=\"application/json\" id=\"runx-parameters\">"
            + JsonSerializer.Serialize(parameters, JsonOptions)
            + "</script>\n<script>" + script + "</script>\n</body>\n</html>\n";
    }

    // Кодировщик по умолчанию экранирует знаки разметки и кавычки как последовательности Unicode:
    // значение параметра не может закрыть элемент script.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
