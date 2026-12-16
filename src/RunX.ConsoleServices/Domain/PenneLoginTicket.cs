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
namespace RunX.ConsoleServices.Domain;

/// <summary>Билет на долговременное соединение уведомлений. Моменты выдачи и окончания выражены в секундах Unix.</summary>
public sealed record PenneLoginTicket(
    long ExpiresAt,
    long IssuedAt,
    string FrontlineFqdn,
    PenneConnectionParams PersistentConnectionParamsSimple,
    string Ticket)
{
    /// <summary>Заголовок со сроком билета в секундах.</summary>
    public const string TtlHeader = "X-LoginTicket-TTL";

    /// <summary>Срок билета: четверо суток.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(4);
}
