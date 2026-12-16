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
using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Канал уведомлений: пара и токены имеют нужную длину, параметры соединения содержат все семь полей,
/// идентификатор аккаунта читается из токена, билет живёт четверо суток.
/// </summary>
public sealed class ConsoleServicesPenneTests
{
    [Fact]
    public void ConnectionParams_SerializeAllSevenFields()
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(PenneConnectionParams.Default, ConsoleJson.Options));

        var root = document.RootElement;
        Assert.Equal(["awake", "ignore_rst", "retry_count", "rtt_max", "sleep", "wait_sec", "wowl_timeout"], root.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
        Assert.Equal(2, root.GetProperty("retry_count").GetInt32());
        Assert.Equal(3600, root.GetProperty("wait_sec").GetInt32());
        Assert.Equal(410, root.GetProperty("wowl_timeout").GetInt32());
        Assert.Equal(300, root.GetProperty("rtt_max").GetInt32());
        Assert.True(root.GetProperty("ignore_rst").GetBoolean());
        Assert.Equal(2, root.GetProperty("awake").GetProperty("count").GetInt32());
        Assert.False(root.GetProperty("awake").GetProperty("disable").GetBoolean());
        Assert.Equal(1440, root.GetProperty("sleep").GetProperty("count").GetInt32());
        Assert.True(root.GetProperty("sleep").GetProperty("disable").GetBoolean());
    }

    [Fact]
    public void NewPair_HasPrefixedIdAndSecrets()
    {
        var service = new PenneRegistrationService(new SequentialConsoleRandom(), new ManualTimeProvider());

        var pair = service.NewPair();

        Assert.StartsWith("p", pair.Id, StringComparison.Ordinal);
        Assert.Equal(33, pair.Id.Length);
        Assert.Equal(40, pair.Password.Length);
        Assert.Matches("^[A-Za-z0-9]+$", pair.Id[1..]);
        Assert.Matches("^[A-Za-z0-9]+$", pair.Password);
    }

    [Fact]
    public void IssuedPair_IsTheOnlyAcceptedOne()
    {
        var service = new PenneRegistrationService(new SequentialConsoleRandom(), new ManualTimeProvider());

        var pair = service.NewPair();

        Assert.True(service.IsIssued(pair.Id));
        Assert.True(service.Verify(pair.Id, pair.Password));
        Assert.False(service.IsIssued("p0123456789abcdef0123456789abcdef"));
        Assert.False(service.IsIssued(null));
        Assert.False(service.Verify(pair.Id, "another-password"));
        Assert.False(service.Verify("p0123456789abcdef0123456789abcdef", pair.Password));
    }

    [Fact]
    public void NewToken_Is36LowercaseHexDigits()
    {
        var service = new PenneRegistrationService(new SequentialConsoleRandom(), new ManualTimeProvider());

        var token = service.NewToken().NotificationToken;

        Assert.Equal(36, token.Length);
        Assert.Matches("^[0-9a-f]+$", token);
    }

    [Fact]
    public void LinkFor_ReadsSubjectFromAccountToken()
    {
        var service = new PenneRegistrationService(new SequentialConsoleRandom(), new ManualTimeProvider());
        var payload = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { sub = "0123456789abcdef" }));

        var link = service.LinkFor("header." + payload + ".signature");

        Assert.Equal("0123456789abcdef", link.NsaId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("a.###.c")]
    public void LinkFor_WithoutReadableSubject_IssuesNewIdentifier(string? token)
    {
        var service = new PenneRegistrationService(new SequentialConsoleRandom(), new ManualTimeProvider());

        var link = service.LinkFor(token);

        Assert.Equal(16, link.NsaId.Length);
        Assert.Matches("^[A-Za-z0-9]+$", link.NsaId);
    }

    [Fact]
    public void NewTicket_LivesFourDays()
    {
        var clock = new ManualTimeProvider();
        var service = new PenneRegistrationService(new SequentialConsoleRandom(), clock);

        var ticket = service.NewTicket();

        Assert.Equal(clock.UtcNow.ToUnixTimeSeconds(), ticket.IssuedAt);
        Assert.Equal(clock.UtcNow.AddDays(4).ToUnixTimeSeconds(), ticket.ExpiresAt);
        Assert.Equal(PenneRegistrationService.FrontlineHost, ticket.FrontlineFqdn);
        Assert.Equal(40, ticket.Ticket.Length);
        Assert.Equal(PenneConnectionParams.Default, ticket.PersistentConnectionParamsSimple);
    }
}
