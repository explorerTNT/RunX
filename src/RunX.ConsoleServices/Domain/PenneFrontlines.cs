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

/// <summary>Адрес сервера долговременного соединения с параметрами подключения.</summary>
/// <remarks>Время сервера выражено в секундах Unix: консоль ожидает число, а не строку.</remarks>
public sealed record PenneFrontlines(
    long CurrentTime,
    string FrontlineFqdn,
    PenneConnectionParams PersistentConnectionParamsSimple);
