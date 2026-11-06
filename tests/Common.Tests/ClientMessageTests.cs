using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Tests;

/// <summary>Every client message survives the trip, and nothing malformed gets through <see cref="ClientMessage.Read"/>.</summary>
public class ClientMessageTests
{
    public static IEnumerable<object[]> Samples() => SampleMessages().Select(message => new object[] { message });

    private static IEnumerable<ClientMessage> SampleMessages()
    {
        yield return new ClientMessage.Login("id=alice", "token é", "agent|rph-client-hash=abc", "us");
        yield return new ClientMessage.Chat("");
        yield return new ClientMessage.Chat("café 🎱 \ud800 nul\0");
        yield return new ClientMessage.PrivateChat("bob", "hi");
        yield return new ClientMessage.ErrorReport("trace\nline 2");
        yield return new ClientMessage.SetAvatar(0);
        yield return new ClientMessage.SetAvatar(255);
        yield return new ClientMessage.Ping("bob");
        yield return new ClientMessage.Pong("bob");
        yield return new ClientMessage.Information("zed");
        yield return new ClientMessage.JoinTable(0);
        yield return new ClientMessage.JoinTable(255);
        yield return new ClientMessage.LeaveTable(17);
        yield return new ClientMessage.NewTable([]);
        yield return new ClientMessage.NewTable([KeyValuePair.Create("rd", ""), KeyValuePair.Create("dc", "my é table"), KeyValuePair.Create("rd", "dup")]);
        yield return new ClientMessage.Watch("bob");
        yield return new ClientMessage.PlayNow();
        yield return new ClientMessage.DeclineInvitation("alice", "busy");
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
        yield return new ClientMessage.Robot(3);
        yield return new ClientMessage.StartGame(3);
        yield return new ClientMessage.TableChat(3, "gg");
        yield return new ClientMessage.Stand(3);
        yield return new ClientMessage.Boot(3, "carol");
        yield return new ClientMessage.Sit(3, -1);
        yield return new ClientMessage.Sit(3, 127);
        yield return new ClientMessage.CancelResponse(3, true, false);
        yield return new ClientMessage.Invite(3, "dave");
        yield return new ClientMessage.Resign(3, 1);
        yield return new ClientMessage.Privacy(3, -128);
        yield return new ClientMessage.CancelRequest(3, true);
        yield return new ClientMessage.Cue(3, 300 << 16, -(5 << 16), int.MinValue, int.MaxValue, 120);
        yield return new ClientMessage.English(3, -1, 1);
        yield return new ClientMessage.Strike(3, 0, -1, 1, 2, 3, 4, 5, 6);
        yield return new ClientMessage.Strike(3, 15, 9, int.MinValue, int.MaxValue, 0, 0, -(80 << 16), 900 << 16);
        yield return new ClientMessage.Reset(3);
        yield return new ClientMessage.CallPocket(3, 5);
        yield return new ClientMessage.TimeExpired(3);
        yield return new ClientMessage.SelectGroup(3, 2);
        yield return new ClientMessage.PlaceBall(3, 0, -(3 << 16), 900 << 16);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void RoundTrips(ClientMessage message)
    {
        var bytes = message.ToArray();
        var read = ClientMessage.Read(bytes);
        Assert.Equal(message.GetType(), read.GetType());
        Assert.Equal(message.Id, read.Id);
        // Properties are a list, so compare what they encode to.
        Assert.Equal(bytes, read.ToArray());

        if (message is not ClientMessage.NewTable)
        {
            Assert.Equal(message, read);
        }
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
        // More table properties than allowed, refused before anything is allocated for them.
        var writer = new WireWriter();
        writer.WriteByte((byte)ClientMessageId.NewTable);
        writer.WriteCount(ClientMessage.MaxTableProperties + 1);
        Assert.Throws<FormatException>(() => ClientMessage.Read(writer.ToArray()));
        // An empty message.
        Assert.Throws<EndOfStreamException>(() => ClientMessage.Read(Array.Empty<byte>()));
    }

    [Fact]
    public void OutOfRangeFieldsCantBeWritten()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClientMessage.JoinTable(256).ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClientMessage.Stand(-1).ToArray());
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
    public void LoginsDontPrintTheirToken() => Assert.DoesNotContain("secret", new ClientMessage.Login("id=a", "secret", "agent", "us").ToString(), StringComparison.Ordinal);
}
