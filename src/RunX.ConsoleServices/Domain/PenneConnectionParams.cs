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

/// <summary>Параметры долговременного соединения уведомлений. Прошивка проверяет все семь полей.</summary>
public sealed record PenneConnectionParams(
    [property: JsonPropertyName("awake")] PenneConnectionSchedule Awake,
    [property: JsonPropertyName("sleep")] PenneConnectionSchedule Sleep,
    [property: JsonPropertyName("ignore_rst")] bool IgnoreRst,
    [property: JsonPropertyName("retry_count")] int RetryCount,
    [property: JsonPropertyName("wait_sec")] int WaitSec,
    [property: JsonPropertyName("wowl_timeout")] int WowlTimeout,
    [property: JsonPropertyName("rtt_max")] int RttMax)
{
    /// <summary>Параметры по умолчанию: редкие повторы, долгое ожидание, чтобы консоль не перегружалась.</summary>
    public static PenneConnectionParams Default { get; } = new(
        new PenneConnectionSchedule(Count: 2, Idle: 60, Interval: 10, Disable: false),
        new PenneConnectionSchedule(Count: 1440, Idle: 60, Interval: 10, Disable: true),
        IgnoreRst: true,
        RetryCount: 2,
        WaitSec: 3600,
        WowlTimeout: 410,
        RttMax: 300);
}
