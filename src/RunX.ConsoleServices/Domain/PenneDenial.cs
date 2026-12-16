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

/// <summary>Отказ канала уведомлений: в запросе нет идентификатора или пароля. В теле только код состояния.</summary>
public sealed record PenneDenial(int Status)
{
    /// <summary>Отказ с кодом 401.</summary>
    public static PenneDenial Unauthorized { get; } = new(401);
}
