using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;

namespace YPool.Common.Tests;

/// <summary>Every client message survives the trip, and nothing malformed gets through <see cref="ClientMessage.Read"/>.</summary>
public class ClientMessageTests
{
    public static IEnumerable<object[]> Samples() => SampleMessages().Select(message => new object[] { message });

    private static IEnumerable<ClientMessage> SampleMessages()
    {
        yield return new ClientMessage.Login("id=alice", "token é", "agent|rph-client-hash=abc", "us", 7, long.MaxValue);
        yield return new ClientMessage.Chat("");
        yield return new ClientMessage.Chat("café 🎱 \ud800 nul\0");
        yield return new ClientMessage.PrivateChat("bob", "hi");
        yield return new ClientMessage.ErrorReport("trace\nline 2");
        yield return new ClientMessage.SetAvatar(0);
        yield return new ClientMessage.SetAvatar(255);
        yield return new ClientMessage.Ping("bob");
        yield return new ClientMessage.Pong("bob");
        yield return new ClientMessage.Information("zed");
        yield return new ClientMessage.NewTable(new TableSettings(GameKind.EightBall, false, true, 0, true), "");
        yield return new ClientMessage.NewTable(new TableSettings(GameKind.NineBall, true, false, -5, false), "my é table");
        yield return new ClientMessage.Watch("bob");
        yield return new ClientMessage.PlayNow();
        yield return new ClientMessage.Exit();
        yield return new ClientMessage.Ban("bob", -1, "forever");
        yield return new ClientMessage.Ban("bob", int.MaxValue, "");
        yield return new ClientMessage.Mute("bob", int.MinValue, "x");
        yield return new ClientMessage.DeclineAllInvitations(true);
        yield return new ClientMessage.Ignore("bob");
        yield return new ClientMessage.Unignore("bob");
        yield return new ClientMessage.FriendsOnly(false);
        yield return new ClientMessage.SetPreference("pool_table_color", "Classic");
        yield return new ClientMessage.Focus(3, true);
        yield return new ClientMessage.TableChat(3, "gg");
        yield return new ClientMessage.Cue(255, new CueView(7, 0, new Vec(-(150 << 16), 3), 120 << 16, new Vec(-26, 26)));
        yield return new ClientMessage.Cue(3, new CueView(int.MaxValue, -1, new Vec(int.MinValue, int.MaxValue), int.MinValue, new Vec(0, 0)));
        yield return new ClientMessage.ResultHeard(1L << 60);

        foreach (var kind in Enum.GetValues<TableCommandKind>())
        {
            if (kind != TableCommandKind.LeaveRoom)
            {
                yield return new ClientMessage.Ask(3, kind, 12, 4, 90, "bob", -1, true) with
                {
                    Aim = kind switch
                    {
                        TableCommandKind.Strike => new Aim(new Vec(int.MinValue, int.MaxValue), new Vec(-(80 << 16), 900 << 16), -1, default),
                        TableCommandKind.PlaceBall => new Aim(default, default, Controls.NoBall, new Vec(-(3 << 16), 900 << 16)),
                        _ => default,
                    },
                    Reason = kind == TableCommandKind.Decline ? "busy" : "",
                };
            }
        }
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void RoundTrips(ClientMessage message)
    {
        var bytes = message.ToArray();
        var read = ClientMessage.Read(bytes);
        Assert.Equal(message.GetType(), read.GetType());
        Assert.Equal(message.Id, read.Id);
        Assert.Equal(bytes, read.ToArray());
        Assert.Equal(message, read);
    }

    [Fact]
    public void EveryIdHasASample() =>
        Assert.Equal(Enum.GetValues<ClientMessageId>().Order(), SampleMessages().Select(message => message.Id).Distinct().Order());

    [Theory]
    [MemberData(nameof(Samples))]
    public void TruncatedMessagesAreRefused(ClientMessage message)
    {
        var bytes = message.ToArray();

        for (var length = 0; length < bytes.Length; length++)
        {
            var exception = Record.Exception(() => ClientMessage.Read(bytes.AsMemory(0, length)));
            Assert.True(exception is EndOfStreamException or FormatException, $"{message} cut to {length} bytes: {exception?.GetType().Name ?? "accepted"}");
        }
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void TrailingBytesAreRefused(ClientMessage message) =>
        Assert.Throws<FormatException>(() => ClientMessage.Read(message.ToArray().Append((byte)0).ToArray()));

    [Theory]
    [InlineData(0)]
    [InlineData(23)]
    [InlineData(31)]
    [InlineData(44)]
    [InlineData(56)]
    [InlineData(255)]
    public void UnknownIdsAreRefused(byte id) => Assert.Throws<FormatException>(() => ClientMessage.Read(new byte[] { id }));

    [Fact]
    public void FieldsAreCheckedOnTheWayIn()
    {
        // A boolean that's neither 0 nor 1.
        Assert.Throws<FormatException>(() => ClientMessage.Read(new byte[] { (byte)ClientMessageId.FriendsOnly, 2 }));
        // A game there isn't, a command there isn't, and leaving the room, which isn't asked for this way.
        Assert.Throws<FormatException>(() => ClientMessage.Read(new byte[] { (byte)ClientMessageId.NewTable, 2, 0, 0, 0, 0, 0 }));

        foreach (var kind in new[] { TableCommandKind.Boot + 1, TableCommandKind.LeaveRoom })
        {
            Assert.Throws<FormatException>(() => ClientMessage.Read(new ClientMessage.Ask(3, kind, 1, 0, 0, "", 0, false).ToArray()));
        }

        // An empty message.
        Assert.Throws<EndOfStreamException>(() => ClientMessage.Read(Array.Empty<byte>()));
    }

    [Fact]
    public void OutOfRangeFieldsCantBeWritten()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClientMessage.Focus(256, true).ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClientMessage.TableChat(-1, "").ToArray());
        Assert.Throws<FormatException>(() => new ClientMessage.Chat(new string('x', 70_000)).ToArray());
    }

    [Fact]
    public void RandomBytesNeverDecodeIntoSomethingThatEncodesDifferently()
    {
        var random = new Random(5);
        var accepted = 0;

        for (var i = 0; i < 100_000; i++)
        {
            var bytes = new byte[random.Next(1, 24)];
            random.NextBytes(bytes);
            bytes[0] = (byte)random.Next(0, 60);
            ClientMessage message;

            try
            {
                message = ClientMessage.Read(bytes);
            }
            catch (Exception exception) when (exception is FormatException or EndOfStreamException)
            {
                continue;
            }

            accepted++;
            Assert.Equal(bytes, message.ToArray());
        }

        Assert.True(accepted > 100, $"only {accepted} random messages decoded: the test isn't exercising much");
    }

    [Fact]
    public void LoginsDontPrintTheirToken() => Assert.DoesNotContain("secret", new ClientMessage.Login("id=a", "secret", "agent", "us", 0, 0).ToString(), StringComparison.Ordinal);
}
