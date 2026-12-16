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
using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>Расписание повторов долговременного соединения для одного режима консоли.</summary>
/// <param name="Count">Число повторов.</param>
/// <param name="Idle">Пауза перед повтором в секундах.</param>
/// <param name="Interval">Интервал между повторами в секундах.</param>
/// <param name="Disable">Повторы в этом режиме отключены.</param>
public sealed record PenneConnectionSchedule(
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("idle")] int Idle,
    [property: JsonPropertyName("interval")] int Interval,
    [property: JsonPropertyName("disable")] bool Disable);
