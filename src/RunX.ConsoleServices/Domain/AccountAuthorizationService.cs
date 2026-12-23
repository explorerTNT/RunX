using System.Buffers.Text;
using System.Text;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Вход и регистрация аккаунта RunX на странице входа консоли и единый вход по токену
/// доступа. Пароль проверяет Identity, сюда пароль не возвращается и в журнал не пишется.
/// После успеха выдаётся одноразовый код авторизации, привязанный к запросу авторизации
/// консоли. Неверный ник и неверный пароль дают одно сообщение: страница не раскрывает,
/// существует ли ник.
/// </summary>
public sealed class AccountAuthorizationService
{
    /// <summary>Сообщение об отказе входа: одно для неизвестного ника и неверного пароля.</summary>
    public const string InvalidCredentialsMessage = "Неверный ник или пароль.";

    /// <summary>Сообщение об отказе отключённому и удалённому аккаунту.</summary>
    public const string UnavailableAccountMessage = "Вход в этот аккаунт невозможен.";

    /// <summary>Наибольшая длина пароля в символах, которая принимается формой.</summary>
    public const int MaxPasswordLength = 256;

    /// <summary>Длина значения кода авторизации в байтах до кодирования.</summary>
    public const int CodeBytes = 32;

    private const int SessionStateBytes = 16;

    private readonly SignInService _signIn;
    private readonly RegistrationService _registration;
    private readonly IAuthorizationCodeStore _codes;
    private readonly IAccountDirectory _accounts;
    private readonly AccountTokenIssuer _tokens;
    private readonly IConsoleRandom _random;
    private readonly IConsoleDigest _digest;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт сценарий входа на странице консоли и единого входа по токену.</summary>
    public AccountAuthorizationService(
        SignInService signIn,
        RegistrationService registration,
        IAuthorizationCodeStore codes,
        IAccountDirectory accounts,
        AccountTokenIssuer tokens,
        IConsoleRandom random,
        IConsoleDigest digest,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentNullException.ThrowIfNull(codes);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(clock);
        _signIn = signIn;
        _registration = registration;
        _codes = codes;
        _accounts = accounts;
        _tokens = tokens;
        _random = random;
        _digest = digest;
        _clock = clock;
    }

    /// <summary>Выполняет вход по нику и паролю и выдаёт код авторизации.</summary>
    public async Task<AccountAuthorizationResult> SignInAsync(
        AccountAuthorizationRequest request,
        string? nickname,
        string? password,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var access = await OpenAsync(nickname, password, cancellationToken);
        return access.Granted
            ? await IssueAsync(request, access.AccountId!.Value, cancellationToken)
            : AccountAuthorizationResult.Failure(access.Error!);
    }

    /// <summary>Регистрирует аккаунт и сразу выдаёт код авторизации: пользователь только что задал пароль.</summary>
    public async Task<AccountAuthorizationResult> RegisterAsync(
        AccountAuthorizationRequest request,
        string? nickname,
        string? password,
        string? passwordRepeat,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var access = await CreateAsync(nickname, password, passwordRepeat, cancellationToken);
        return access.Granted
            ? await IssueAsync(request, access.AccountId!.Value, cancellationToken)
            : AccountAuthorizationResult.Failure(access.Error!);
    }

    /// <summary>
    /// Выдаёт код авторизации по токену доступа (единый вход): системный апплет консоли
    /// получает код для своего клиента без страницы входа. Отключённый и удалённый аккаунт
    /// кода не получает. В гибридном ответе (код и идентификатор) вместе с кодом выдаётся
    /// идентификатор, связанный с токеном доступа: этот же токен вернёт обмен кода.
    /// </summary>
    /// <param name="token">Субъект проверенного токена доступа.</param>
    /// <param name="request">Запрос авторизации апплета: клиент, адрес возврата, состояние.</param>
    public async Task<AccountAuthorizationResult> AuthorizeAsync(
        AccountTokenSubject token,
        AccountAuthorizationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(request);
        if (await _accounts.FindActiveAsync(token.AccountId, cancellationToken) is null)
        {
            return AccountAuthorizationResult.Failure(UnavailableAccountMessage);
        }

        var result = await IssueAsync(request, token.AccountId, cancellationToken);
        if (!result.Granted || !request.ReturnsIdToken)
        {
            return result;
        }

        var issued = result.Code!.WithAccessToken(_tokens.IssueAccessToken(result.Code.Subject).Token);
        await _codes.SaveAsync(issued, cancellationToken);
        return AccountAuthorizationResult.Success(
            issued, result.CodeValue!, _tokens.IssueIdToken(issued.Subject, issued.AccessToken!, result.CodeValue!).Token);
    }

    /// <summary>
    /// Проверяет ник и пароль и возвращает аккаунт, не выдавая код авторизации: так домашняя программа
    /// RunX Link получает право на код привязки. Неверный ник и неверный пароль дают одно сообщение.
    /// </summary>
    public async Task<AccountAccessResult> OpenAsync(string? nickname, string? password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(nickname) || nickname.Length > Nickname.MaxLength
            || string.IsNullOrEmpty(password) || password.Length > MaxPasswordLength)
        {
            return AccountAccessResult.Failure(InvalidCredentialsMessage);
        }

        var result = await _signIn.SignInAsync(nickname, password, cancellationToken);
        if (result.IsError)
        {
            return AccountAccessResult.Failure(
                result.Error is IdentityError.AccountDisabled or IdentityError.AccountDeleted
                    ? UnavailableAccountMessage
                    : InvalidCredentialsMessage);
        }

        return AccountAccessResult.Success(result.Value.Account);
    }

    /// <summary>Регистрирует аккаунт и возвращает его, не выдавая код авторизации.</summary>
    public async Task<AccountAccessResult> CreateAsync(
        string? nickname,
        string? password,
        string? passwordRepeat,
        CancellationToken cancellationToken)
    {
        var check = CheckRegistration(nickname, password, passwordRepeat);
        if (check is not null)
        {
            return AccountAccessResult.Failure(check);
        }

        var result = await _registration.RegisterAsync(nickname!, password!, cancellationToken);
        return result.IsSuccess
            ? AccountAccessResult.Success(result.Value)
            : AccountAccessResult.Failure(RegistrationError(result.Error!.Value));
    }

    private async Task<AccountAuthorizationResult> IssueAsync(AccountAuthorizationRequest request, AccountId accountId, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var subject = new AccountTokenSubject(accountId, ConsoleAccountIds.NintendoAccountId(accountId, _digest), request.ClientId, request.Nonce);
        // Значение кода показывается консоли один раз; в хранилище остаётся его хеш.
        var value = Base64Url.EncodeToString(_random.NextBytes(CodeBytes));
        var code = new AuthorizationCode(
            Convert.ToHexStringLower(_digest.Sha256(Encoding.UTF8.GetBytes(value))),
            subject,
            request.State,
            request.RedirectUri,
            request.Scope,
            Base64Url.EncodeToString(_random.NextBytes(SessionStateBytes)),
            now,
            now + AuthorizationCode.Lifetime,
            null);
        await _codes.SaveAsync(code, cancellationToken);
        return AccountAuthorizationResult.Success(code, value);
    }

    private const string WeakPasswordMessage =
        "Пароль не подходит: нужно не меньше 10 символов, пароль не должен совпадать с ником и не должен состоять из одного повторённого символа.";

    private const string InvalidNicknameMessage =
        "Ник не подходит: нужно от 3 до 16 латинских букв, цифр или знаков подчёркивания.";

    private static string? CheckRegistration(string? nickname, string? password, string? passwordRepeat)
    {
        if (!Nickname.TryCreate(nickname, out var parsed))
        {
            return InvalidNicknameMessage;
        }

        if (!string.Equals(password, passwordRepeat, StringComparison.Ordinal))
        {
            return "Пароли не совпадают.";
        }

        return password is not null
            && password.Length <= MaxPasswordLength
            && PasswordPolicy.Validate(password, parsed) is null ? null : WeakPasswordMessage;
    }

    private static string RegistrationError(IdentityError error) =>
        error switch
        {
            IdentityError.InvalidNickname => InvalidNicknameMessage,
            IdentityError.NicknameTaken => "Этот ник уже занят.",
            IdentityError.WeakPassword => WeakPasswordMessage,
            _ => "Регистрация не удалась. Попробуйте ещё раз.",
        };
}
