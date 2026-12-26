using RunX.Identity.Domain;

namespace RunX.Admin;

/// <summary>
/// Коды и тексты ошибок публичных маршрутов. Коды стабильны для сценария сайта, тексты
/// по-русски пригодны для показа на странице. В коде и тексте нет ни значений полей запроса,
/// ни адреса клиента.
/// </summary>
public static class PublicApiErrors
{
    /// <summary>Тело запроса не разобралось или в нём нет обязательных строковых полей.</summary>
    public const string InvalidRequest = "invalid_request";

    /// <summary>Ник не проходит правила: длина или допустимые знаки.</summary>
    public const string NicknameInvalid = "nickname_invalid";

    /// <summary>Ник уже занят другим аккаунтом (без учёта регистра).</summary>
    public const string NicknameTaken = "nickname_taken";

    /// <summary>Пароль не проходит политику.</summary>
    public const string WeakPassword = "weak_password";

    /// <summary>Адрес электронной почты отсутствует или не проходит проверку.</summary>
    public const string EmailInvalid = "email_invalid";

    /// <summary>Превышен предел частоты с одного адреса.</summary>
    public const string RateLimited = "rate_limited";

    /// <summary>Текст ошибки <see cref="InvalidRequest"/>.</summary>
    public const string InvalidRequestMessage =
        "Запрос некорректен. Обновите страницу и попробуйте снова.";

    /// <summary>Текст ошибки <see cref="NicknameInvalid"/>.</summary>
    public const string NicknameInvalidMessage =
        "Ник не подходит: нужно от 3 до 16 латинских букв, цифр или знаков подчёркивания.";

    /// <summary>Текст ошибки <see cref="NicknameTaken"/>.</summary>
    public const string NicknameTakenMessage = "Этот ник уже занят.";

    /// <summary>Текст ошибки <see cref="WeakPassword"/>.</summary>
    public const string WeakPasswordMessage =
        "Пароль не подходит: нужно от 10 до 128 символов, пароль не должен совпадать с ником "
        + "и не должен состоять из одного повторённого символа.";

    /// <summary>Текст ошибки <see cref="EmailInvalid"/>.</summary>
    public const string EmailInvalidMessage =
        "Укажите настоящий адрес электронной почты: он нужен для восстановления пароля.";

    /// <summary>Текст ошибки <see cref="RateLimited"/>.</summary>
    public const string RateLimitedMessage =
        "Слишком много запросов. Подождите минуту и попробуйте снова.";

    /// <summary>Собирает ответ об ошибке по коду.</summary>
    public static PublicApiReply Failure(string code) => new(false, code, Message(code));

    /// <summary>Код публичного маршрута по ошибке Identity. Незнакомая ошибка останавливает запрос.</summary>
    public static string Code(IdentityError error) =>
        error switch
        {
            IdentityError.InvalidNickname => NicknameInvalid,
            IdentityError.NicknameTaken => NicknameTaken,
            IdentityError.WeakPassword => WeakPassword,
            IdentityError.InvalidEmail => EmailInvalid,
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, "Регистрация вернула ошибку без кода публичного маршрута."),
        };

    private static string Message(string code) =>
        code switch
        {
            InvalidRequest => InvalidRequestMessage,
            NicknameInvalid => NicknameInvalidMessage,
            NicknameTaken => NicknameTakenMessage,
            WeakPassword => WeakPasswordMessage,
            EmailInvalid => EmailInvalidMessage,
            RateLimited => RateLimitedMessage,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Неизвестный код ошибки публичного маршрута."),
        };
}
