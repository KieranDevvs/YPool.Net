using System;
using System.Collections.Generic;
using System.IO;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Protocol.Messages;

/// <summary>
/// A message from a client on a room channel: its <see cref="ClientMessageId"/>, then its fields in the game
/// protocol's encoding (<see cref="WireWriter"/>). The client builds these and <see cref="Write"/>s them; the server
/// <see cref="Read"/>s them as they arrive, off the game loop, so the game logic only ever sees a well-formed message.
/// <para>A field's range is what the original read: table numbers 0–255, seats and privacy signed bytes, avatars a
/// byte. A message that is malformed, truncated, or longer than its fields is refused as a whole.</para>
/// </summary>
public abstract record ClientMessage
{
    /// <summary>The most properties a new table may have (the original's clients sent at most 7).</summary>
    public const int MaxTableProperties = 1024;

    private protected ClientMessage()
    {
    }

    public abstract ClientMessageId Id { get; }

    public void Write(WireWriter output)
    {
        output.WriteByte((byte)Id);
        WriteBody(output);
    }

    private protected abstract void WriteBody(WireWriter output);

    public byte[] ToArray()
    {
        var writer = new WireWriter(32);
        Write(writer);

        return writer.ToArray();
    }

    /// <summary>
    /// Decodes one message. Throws <see cref="FormatException"/> or <see cref="EndOfStreamException"/> for anything
    /// that isn't exactly one well-formed message.
    /// </summary>
    public static ClientMessage Read(ReadOnlyMemory<byte> payload)
    {
        var input = new WireReader(payload);
        var message = ReadBody(input);
        input.EnsureFinished();

        return message;
    }

    private static ClientMessage ReadBody(WireReader input)
    {
        var id = (ClientMessageId)input.ReadUnsignedByte();

        return id switch
        {
            ClientMessageId.Login => new Login(input.ReadString(), input.ReadString(), input.ReadString(), input.ReadString()),
            ClientMessageId.Chat => new Chat(input.ReadString()),
            ClientMessageId.PrivateChat => new PrivateChat(input.ReadString(), input.ReadString()),
            ClientMessageId.ErrorReport => new ErrorReport(input.ReadString()),
            ClientMessageId.SetAvatar => new SetAvatar((byte)input.ReadUnsignedByte()),
            ClientMessageId.Ping => new Ping(input.ReadString()),
            ClientMessageId.Pong => new Pong(input.ReadString()),
            ClientMessageId.Information => new Information(input.ReadString()),
            ClientMessageId.JoinTable => new JoinTable(input.ReadUnsignedByte()),
            ClientMessageId.LeaveTable => new LeaveTable(input.ReadUnsignedByte()),
            ClientMessageId.NewTable => new NewTable(ReadProperties(input)),
            ClientMessageId.Watch => new Watch(input.ReadString()),
            ClientMessageId.PlayNow => new PlayNow(),
            ClientMessageId.DeclineInvitation => new DeclineInvitation(input.ReadString(), input.ReadString()),
            ClientMessageId.Exit => new Exit(),
            ClientMessageId.Ban => new Ban(input.ReadString(), input.ReadInt(), input.ReadString()),
            ClientMessageId.Mute => new Mute(input.ReadString(), input.ReadInt(), input.ReadString()),
            ClientMessageId.DeclineAllInvitations => new DeclineAllInvitations(input.ReadBoolean()),
            ClientMessageId.Ignore => new Ignore(input.ReadString()),
            ClientMessageId.Unignore => new Unignore(input.ReadString()),
            ClientMessageId.FriendsOnly => new FriendsOnly(input.ReadBoolean()),
            ClientMessageId.SetPreference => new SetPreference(input.ReadString(), input.ReadString()),
            ClientMessageId.Focus => new Focus(input.ReadUnsignedByte(), input.ReadBoolean()),
            ClientMessageId.Robot => new Robot(input.ReadUnsignedByte()),
            ClientMessageId.StartGame => new StartGame(input.ReadUnsignedByte()),
            ClientMessageId.TableChat => new TableChat(input.ReadUnsignedByte(), input.ReadString()),
            ClientMessageId.Stand => new Stand(input.ReadUnsignedByte()),
            ClientMessageId.Boot => new Boot(input.ReadUnsignedByte(), input.ReadString()),
            ClientMessageId.Sit => new Sit(input.ReadUnsignedByte(), input.ReadByte()),
            ClientMessageId.CancelResponse => new CancelResponse(input.ReadUnsignedByte(), input.ReadBoolean(), input.ReadBoolean()),
            ClientMessageId.Invite => new Invite(input.ReadUnsignedByte(), input.ReadString()),
            ClientMessageId.Resign => new Resign(input.ReadUnsignedByte(), input.ReadByte()),
            ClientMessageId.Privacy => new Privacy(input.ReadUnsignedByte(), input.ReadByte()),
            ClientMessageId.CancelRequest => new CancelRequest(input.ReadUnsignedByte(), input.ReadBoolean()),
            ClientMessageId.Cue => new Cue(input.ReadUnsignedByte(), input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadInt()),
            ClientMessageId.English => new English(input.ReadUnsignedByte(), input.ReadInt(), input.ReadInt()),
            ClientMessageId.Strike => new Strike(input.ReadUnsignedByte(), input.ReadInt(), input.ReadByte(), input.ReadInt(), input.ReadInt(),
                input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadInt()),
            ClientMessageId.Reset => new Reset(input.ReadUnsignedByte()),
            ClientMessageId.CallPocket => new CallPocket(input.ReadUnsignedByte(), input.ReadInt()),
            ClientMessageId.TimeExpired => new TimeExpired(input.ReadUnsignedByte()),
            ClientMessageId.SelectGroup => new SelectGroup(input.ReadUnsignedByte(), input.ReadInt()),
            ClientMessageId.PlaceBall => new PlaceBall(input.ReadUnsignedByte(), input.ReadInt(), input.ReadInt(), input.ReadInt()),
            _ => throw new FormatException($"unknown client message {(byte)id}"),
        };
    }

    private static KeyValuePair<string, string>[] ReadProperties(WireReader input)
    {
        var count = input.ReadCount(MaxTableProperties);
        var properties = new KeyValuePair<string, string>[count];

        for (var i = 0; i < count; i++)
        {
            var key = input.ReadString();
            properties[i] = KeyValuePair.Create(key, input.ReadString());
        }

        return properties;
    }

    private static void WriteProperties(WireWriter output, IReadOnlyCollection<KeyValuePair<string, string>> properties)
    {
        if (properties.Count > MaxTableProperties)
        {
            throw new FormatException($"{properties.Count} table properties (at most {MaxTableProperties})");
        }

        output.WriteCount(properties.Count);

        foreach (var (key, value) in properties)
        {
            output.WriteString(key);
            output.WriteString(value);
        }
    }

    private static void WriteTable(WireWriter output, int table)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(table);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(table, 255);
        output.WriteByte(table);
    }

    // ---- room commands ----

    /// <param name="Cookie"><c>id=</c> and the account name.</param>
    /// <param name="Token">The session token the account service issued.</param>
    /// <param name="Agent">The client's description (and its build hash, for servers that check it).</param>
    /// <param name="InternationalCode">The client's language.</param>
    public sealed record Login(string Cookie, string Token, string Agent, string InternationalCode) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Login;

        private protected override void WriteBody(WireWriter output)
        {
            output.WriteString(Cookie);
            output.WriteString(Token);
            output.WriteString(Agent);
            output.WriteString(InternationalCode);
        }

        // The token is a secret: not in logs.
        public override string ToString() => $"Login {{ Cookie = {Cookie}, Agent = {Agent}, InternationalCode = {InternationalCode} }}";
    }

    public sealed record Chat(string Text) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Chat;

        private protected override void WriteBody(WireWriter output) => output.WriteString(Text);
    }

    public sealed record PrivateChat(string Name, string Text) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.PrivateChat;

        private protected override void WriteBody(WireWriter output)
        {
            output.WriteString(Name);
            output.WriteString(Text);
        }
    }

    public sealed record ErrorReport(string Text) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.ErrorReport;

        private protected override void WriteBody(WireWriter output) => output.WriteString(Text);
    }

    public sealed record SetAvatar(byte Avatar) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.SetAvatar;

        private protected override void WriteBody(WireWriter output) => output.WriteByte(Avatar);
    }

    public sealed record Ping(string Name) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Ping;

        private protected override void WriteBody(WireWriter output) => output.WriteString(Name);
    }

    /// <param name="Name">Who pinged us.</param>
    public sealed record Pong(string Name) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Pong;

        private protected override void WriteBody(WireWriter output) => output.WriteString(Name);
    }

    public sealed record Information(string Name) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Information;

        private protected override void WriteBody(WireWriter output) => output.WriteString(Name);
    }

    public sealed record JoinTable(int Table) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.JoinTable;

        private protected override void WriteBody(WireWriter output) => WriteTable(output, Table);
    }

    public sealed record LeaveTable(int Table) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.LeaveTable;

        private protected override void WriteBody(WireWriter output) => WriteTable(output, Table);
    }

    /// <param name="Properties">The table's options, in the order the client sends them.</param>
    public sealed record NewTable(IReadOnlyCollection<KeyValuePair<string, string>> Properties) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.NewTable;

        private protected override void WriteBody(WireWriter output) => WriteProperties(output, Properties);
    }

    public sealed record Watch(string Name) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Watch;

        private protected override void WriteBody(WireWriter output) => output.WriteString(Name);
    }

    public sealed record PlayNow : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.PlayNow;

        private protected override void WriteBody(WireWriter output)
        {
        }
    }

    /// <param name="Name">Who invited us.</param>
    /// <param name="Reason">What to tell them.</param>
    public sealed record DeclineInvitation(string Name, string Reason) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.DeclineInvitation;

        private protected override void WriteBody(WireWriter output)
        {
            output.WriteString(Name);
            output.WriteString(Reason);
        }
    }

    public sealed record Exit : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Exit;

        private protected override void WriteBody(WireWriter output)
        {
        }
    }

    /// <summary>An admin's order; <c>Minutes</c> is how long, -1 for ever.</summary>
    public sealed record Ban(string Name, int Minutes, string Reason) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Ban;

        private protected override void WriteBody(WireWriter output)
        {
            output.WriteString(Name);
            output.WriteInt(Minutes);
            output.WriteString(Reason);
        }
    }

    /// <summary>An admin's order; <c>Minutes</c> is how long, -1 for ever.</summary>
    public sealed record Mute(string Name, int Minutes, string Reason) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Mute;

        private protected override void WriteBody(WireWriter output)
        {
            output.WriteString(Name);
            output.WriteInt(Minutes);
            output.WriteString(Reason);
        }
    }

    public sealed record DeclineAllInvitations(bool Decline) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.DeclineAllInvitations;

        private protected override void WriteBody(WireWriter output) => output.WriteBoolean(Decline);
    }

    public sealed record Ignore(string Name) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Ignore;

        private protected override void WriteBody(WireWriter output) => output.WriteString(Name);
    }

    public sealed record Unignore(string Name) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Unignore;

        private protected override void WriteBody(WireWriter output) => output.WriteString(Name);
    }

    /// <param name="Enabled">Only friends may send private messages.</param>
    public sealed record FriendsOnly(bool Enabled) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.FriendsOnly;

        private protected override void WriteBody(WireWriter output) => output.WriteBoolean(Enabled);
    }

    public sealed record SetPreference(string Key, string Value) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.SetPreference;

        private protected override void WriteBody(WireWriter output)
        {
            output.WriteString(Key);
            output.WriteString(Value);
        }
    }

    // ---- table commands ----

    /// <summary>A command to one table (0–255; table 0 is the room's placeholder).</summary>
    public abstract record TableCommand(int Table) : ClientMessage
    {
        private protected sealed override void WriteBody(WireWriter output)
        {
            WriteTable(output, Table);
            WriteFields(output);
        }

        private protected abstract void WriteFields(WireWriter output);
    }

    public sealed record Focus(int Table, bool Focused) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Focus;

        private protected override void WriteFields(WireWriter output) => output.WriteBoolean(Focused);
    }

    public sealed record Robot(int Table) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Robot;

        private protected override void WriteFields(WireWriter output)
        {
        }
    }

    public sealed record StartGame(int Table) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.StartGame;

        private protected override void WriteFields(WireWriter output)
        {
        }
    }

    public sealed record TableChat(int Table, string Text) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.TableChat;

        private protected override void WriteFields(WireWriter output) => output.WriteString(Text);
    }

    public sealed record Stand(int Table) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Stand;

        private protected override void WriteFields(WireWriter output)
        {
        }
    }

    public sealed record Boot(int Table, string Name) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Boot;

        private protected override void WriteFields(WireWriter output) => output.WriteString(Name);
    }

    public sealed record Sit(int Table, sbyte Seat) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Sit;

        private protected override void WriteFields(WireWriter output) => output.WriteByte(Seat);
    }

    public sealed record CancelResponse(int Table, bool Accept, bool Save) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.CancelResponse;

        private protected override void WriteFields(WireWriter output)
        {
            output.WriteBoolean(Accept);
            output.WriteBoolean(Save);
        }
    }

    public sealed record Invite(int Table, string Name) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Invite;

        private protected override void WriteFields(WireWriter output) => output.WriteString(Name);
    }

    public sealed record Resign(int Table, sbyte Seat) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Resign;

        private protected override void WriteFields(WireWriter output) => output.WriteByte(Seat);
    }

    /// <summary><c>Level</c>: 0 public, 1 protected, 2 private.</summary>
    public sealed record Privacy(int Table, sbyte Level) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Privacy;

        private protected override void WriteFields(WireWriter output) => output.WriteByte(Level);
    }

    public sealed record CancelRequest(int Table, bool Save) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.CancelRequest;

        private protected override void WriteFields(WireWriter output) => output.WriteBoolean(Save);
    }

    // ---- pool table commands (coordinates are 16.16 table pixels) ----

    /// <summary>The shooter's cue tip, the cue's direction and length, and the power (0–120).</summary>
    public sealed record Cue(int Table, int TipX, int TipY, int OffsetX, int OffsetY, int Power) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Cue;

        private protected override void WriteFields(WireWriter output)
        {
            output.WriteInt(TipX);
            output.WriteInt(TipY);
            output.WriteInt(OffsetX);
            output.WriteInt(OffsetY);
            output.WriteInt(Power);
        }
    }

    public sealed record English(int Table, int X, int Y) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.English;

        private protected override void WriteFields(WireWriter output)
        {
            output.WriteInt(X);
            output.WriteInt(Y);
        }
    }

    /// <summary>
    /// A strike: the ball struck, the aimer's predicted first ball hit (or -1), where the cue was pulled back to,
    /// the spin offset and the predicted first contact point.
    /// </summary>
    public sealed record Strike(int Table, int Ball, sbyte HintBall, int CueTipX, int CueTipY, int EnglishX, int EnglishY, int ContactX, int ContactY)
        : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Strike;

        private protected override void WriteFields(WireWriter output)
        {
            output.WriteInt(Ball);
            output.WriteByte(HintBall);
            output.WriteInt(CueTipX);
            output.WriteInt(CueTipY);
            output.WriteInt(EnglishX);
            output.WriteInt(EnglishY);
            output.WriteInt(ContactX);
            output.WriteInt(ContactY);
        }
    }

    public sealed record Reset(int Table) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.Reset;

        private protected override void WriteFields(WireWriter output)
        {
        }
    }

    public sealed record CallPocket(int Table, int Pocket) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.CallPocket;

        private protected override void WriteFields(WireWriter output) => output.WriteInt(Pocket);
    }

    public sealed record TimeExpired(int Table) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.TimeExpired;

        private protected override void WriteFields(WireWriter output)
        {
        }
    }

    /// <summary><c>Group</c> is a <c>BallGroup</c>, as the server sees it (seat 0's).</summary>
    public sealed record SelectGroup(int Table, int Group) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.SelectGroup;

        private protected override void WriteFields(WireWriter output) => output.WriteInt(Group);
    }

    public sealed record PlaceBall(int Table, int Ball, int X, int Y) : TableCommand(Table)
    {
        public override ClientMessageId Id => ClientMessageId.PlaceBall;

        private protected override void WriteFields(WireWriter output)
        {
            output.WriteInt(Ball);
            output.WriteInt(X);
            output.WriteInt(Y);
        }
    }
}
