/*
 * Copyright (c) 2026 RunX Network contributors
 *
 * This program is free software; you can redistribute it and/or modify it
 * under the terms of the GNU General Public License, version 3, as
 * published by the Free Software Foundation.
 *
 * This program is distributed in the hope that it will be useful, but WITHOUT
 * ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or
 * FITNESS FOR A PARTICULAR PURPOSE.  See the GNU General Public License for
 * more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <http://www.gnu.org/licenses/>.
 */
using System.Buffers.Text;
using System.Text.Json;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Выдача регистраций канала уведомлений. Токены и билеты случайные и ни с чем не связаны: серверу
/// не нужно знать консоль по этим данным. Пары идентификатор и пароль запоминаются, пока процесс жив,
/// чтобы отвергать пары, выданные другим сервером. Долговременное соединение пока не обслуживается.
/// </summary>
public sealed class PenneRegistrationService
{
    public const string IdPrefix = "p";
    public const int IdLength = 33;
    public const int SecretLength = 40;
    public const int TokenLength = 36;
    public const string FrontlineHost = "fro-3.hac.lp1.penne.srv.nintendo.net";

    private readonly IConsoleRandom _random;
    private readonly TimeProvider _clock;
    private readonly Dictionary<string, string> _issued = [];

    public PenneRegistrationService(IConsoleRandom random, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(clock);
        _random = random;
        _clock = clock;
    }

    /// <summary>
    /// Новая пара идентификатора и пароля. Незнакомый идентификатор не отказ, а новая пара.
    /// Выданные пары запоминаются в памяти процесса: только с ними консоль получает токен и билет.
    /// </summary>
    public PennePair NewPair()
    {
        var pair = new PennePair(IdPrefix + NewHex(IdLength - IdPrefix.Length), BaasDevicePasswords.New(_random));
        lock (_issued)
        {
            _issued[pair.Id] = pair.Password;
        }

        return pair;
    }

    /// <summary>Новый токен уведомлений: 36 шестнадцатеричных цифр.</summary>
    public PenneNotificationToken NewToken() => new(NewHex(TokenLength));

    /// <summary>
    /// Выдан ли идентификатор этим сервером. Чужой идентификатор не принимается: консоль получает отказ
    /// и заводит новую пару, поэтому идентичность с прежнего сервера не мешает регистрации заново.
    /// </summary>
    public bool IsIssued(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }

        lock (_issued)
        {
            return _issued.ContainsKey(id);
        }
    }

    /// <summary>Совпадает ли пара с выданной этим сервером.</summary>
    public bool Verify(string? id, string? password)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        lock (_issued)
        {
            return _issued.TryGetValue(id, out var secret) && secret == password;
        }
    }

    /// <summary>Идентификатор аккаунта из токена аккаунта, если его удалось разобрать; иначе новый.</summary>
    public PenneLink LinkFor(string? accountToken)
    {
        return new PenneLink(ReadSubject(accountToken) ?? BaasDevicePasswords.New(_random)[..16]);
    }

    /// <summary>Новый билет на долговременное соединение.</summary>
    public PenneLoginTicket NewTicket()
    {
        var issued = _clock.GetUtcNow().ToUnixTimeSeconds();
        return new PenneLoginTicket(
            issued + (long)PenneLoginTicket.Lifetime.TotalSeconds,
            issued,
            FrontlineHost,
            PenneConnectionParams.Default,
            BaasDevicePasswords.New(_random));
    }

    // Чётное число шестнадцатеричных цифр в нижнем регистре из непредсказуемых байтов.
    private string NewHex(int length) => Convert.ToHexStringLower(_random.NextBytes(length / 2));

    // Токен аккаунта издателя: три части через точку, полезная нагрузка в base64url. Нужен только sub.
    private static string? ReadSubject(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }
        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }
        try
        {
            var payload = Base64Url.DecodeFromChars(parts[1].AsSpan());
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.TryGetProperty("sub", out var subject) && subject.ValueKind == JsonValueKind.String
                ? subject.GetString()
                : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }
}
