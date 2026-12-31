using System;
using System.IO;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Protocol.Messages;

/// <summary>
/// A message from a client on a room channel: its <see cref="ClientMessageId"/>, then its fields in the game
/// protocol's encoding (<see cref="WireWriter"/>). The client builds these and <see cref="Write"/>s them; the server
/// <see cref="Read"/>s them as they arrive, off the game loop, so the game logic only ever sees a well-formed message.
/// <para>A message that is malformed, truncated, or longer than its fields is refused as a whole.</para>
/// </summary>
public abstract record ClientMessage
{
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
            ClientMessageId.Login => new Login(input.ReadString(), input.ReadString(), input.ReadString(), input.ReadString(), input.ReadLong(), input.ReadLong()),
            ClientMessageId.Chat => new Chat(input.ReadString()),
            ClientMessageId.PrivateChat => new PrivateChat(input.ReadString(), input.ReadString()),
            ClientMessageId.ErrorReport => new ErrorReport(input.ReadString()),
            ClientMessageId.SetAvatar => new SetAvatar((byte)input.ReadUnsignedByte()),
            ClientMessageId.Ping => new Ping(input.ReadString()),
            ClientMessageId.Pong => new Pong(input.ReadString()),
            ClientMessageId.Information => new Information(input.ReadString()),
            ClientMessageId.NewTable => new NewTable(TableWire.ReadSettings(input), input.ReadString()),
            ClientMessageId.Watch => new Watch(input.ReadString()),
            ClientMessageId.PlayNow => new PlayNow(),
            ClientMessageId.Exit => new Exit(),
            ClientMessageId.Ban => new Ban(input.ReadString(), input.ReadInt(), input.ReadString()),
            ClientMessageId.Mute => new Mute(input.ReadString(), input.ReadInt(), input.ReadString()),
            ClientMessageId.DeclineAllInvitations => new DeclineAllInvitations(input.ReadBoolean()),
            ClientMessageId.Ignore => new Ignore(input.ReadString()),
            ClientMessageId.Unignore => new Unignore(input.ReadString()),
            ClientMessageId.FriendsOnly => new FriendsOnly(input.ReadBoolean()),
            ClientMessageId.SetPreference => new SetPreference(input.ReadString(), input.ReadString()),
            ClientMessageId.Focus => new Focus(input.ReadUnsignedByte(), input.ReadBoolean()),
            ClientMessageId.TableChat => new TableChat(input.ReadUnsignedByte(), input.ReadString()),
            ClientMessageId.Cue => new Cue(input.ReadUnsignedByte(), TableWire.ReadCue(input)),
            ClientMessageId.Ask => ReadAsk(input),
            ClientMessageId.ResultHeard => new ResultHeard(input.ReadLong()),
            _ => throw new FormatException($"unknown client message {(byte)id}"),
        };
    }

    private static Ask ReadAsk(WireReader input)
    {
        var table = input.ReadUnsignedByte();
        var kind = (TableCommandKind)input.ReadUnsignedByte();

        // Leaving the room is Exit, or a lost connection.
        if (kind > TableCommandKind.Boot || kind == TableCommandKind.LeaveRoom)
        {
            throw new FormatException($"unknown request {(int)kind}");
        }

        var ask = new Ask(table, kind, input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadString(), input.ReadInt(), input.ReadBoolean());

        return kind switch
        {
            TableCommandKind.Strike => ask with { Aim = new Aim(TableWire.ReadVec(input), TableWire.ReadVec(input), input.ReadByte(), default) },
            TableCommandKind.PlaceBall => ask with { Aim = new Aim(default, default, Controls.NoBall, TableWire.ReadVec(input)) },
            TableCommandKind.Decline => ask with { Reason = input.ReadString() },
            _ => ask,
        };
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
    /// <param name="CarriesOn">
    /// The number of the login that this one carries on from, when a client comes back by itself after its line broke: it is refused if
    /// the player has come into the room on another screen since. 0: the player's own doing. <see cref="ByItself"/>: a client that has never
    /// got in tries again by itself; it is refused if the player is in the room on another screen.
    /// </param>
    /// <param name="Screen">
    /// A number the client has drawn for itself as it started, the same for as long as it runs. By it the server knows a dead connection
    /// of the same client from the player on another screen. 0: none.
    /// </param>
    public sealed record Login(string Cookie, string Token, string Agent, string InternationalCode, long CarriesOn, long Screen) : ClientMessage
    {
        public const long ByItself = -1;

        public override ClientMessageId Id => ClientMessageId.Login;

        private protected override void WriteBody(WireWriter output)
        {
            output.WriteString(Cookie);
            output.WriteString(Token);
            output.WriteString(Agent);
            output.WriteString(InternationalCode);
            output.WriteLong(CarriesOn);
            output.WriteLong(Screen);
        }

        // The token is a secret: not in logs.
        public override string ToString() => $"Login {{ Cookie = {Cookie}, Agent = {Agent}, InternationalCode = {InternationalCode}, CarriesOn = {CarriesOn} }}";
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

    /// <summary>Open a table.</summary>
    /// <param name="Settings">What it is opened with.</param>
    /// <param name="Description">What its maker says of it, or nothing.</param>
    public sealed record NewTable(TableSettings Settings, string Description) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.NewTable;

        private protected override void WriteBody(WireWriter output)
        {
            TableWire.WriteSettings(output, Settings);
            output.WriteString(Description);
        }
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

    // ---- at a table (its number is a byte) ----

    /// <summary>
    /// What a player, or their screen, asks of a table, just as the rules take it (<see cref="TableCommand"/>); the server knows who
    /// sent it. It says which opening of the table, which game and which turn it was made for, so it can't count for another.
    /// </summary>
    /// <param name="Table">The table's number.</param>
    /// <param name="Kind">What is asked.</param>
    /// <param name="Opening">The opening of the table it is for.</param>
    /// <param name="Game">The game it is for.</param>
    /// <param name="Turn">The turn a move is for.</param>
    /// <param name="Other">The player it is about: pressed against, forfeited, invited or booted.</param>
    /// <param name="Choice">The seat, ball, pocket, group, privacy or request it names.</param>
    /// <param name="ToLeave">Asking to cancel: so that they can leave.</param>
    public sealed record Ask(int Table, TableCommandKind Kind, int Opening, int Game, int Turn, string Other, int Choice, bool ToLeave) : ClientMessage
    {
        /// <summary>A strike: the cue's tip, the spin and the ball it leads to. A ball put down: where. Not sent with anything else.</summary>
        public Aim Aim { get; init; }

        /// <summary>Why an invitation is declined, if they said. Not sent with anything else.</summary>
        public string Reason { get; init; } = "";

        public override ClientMessageId Id => ClientMessageId.Ask;

        private protected override void WriteBody(WireWriter output)
        {
            WriteTable(output, Table);
            output.WriteByte((int)Kind);
            output.WriteInt(Opening);
            output.WriteInt(Game);
            output.WriteInt(Turn);
            output.WriteString(Other);
            output.WriteInt(Choice);
            output.WriteBoolean(ToLeave);

            switch (Kind)
            {
                case TableCommandKind.Strike:
                    TableWire.WriteVec(output, Aim.Tip);
                    TableWire.WriteVec(output, Aim.Offset);
                    output.WriteByte(Aim.Hint);
                    break;
                case TableCommandKind.PlaceBall:
                    TableWire.WriteVec(output, Aim.Place);
                    break;
                case TableCommandKind.Decline:
                    output.WriteString(Reason);
                    break;
            }
        }
    }

    /// <summary>The table's window gained or lost the focus.</summary>
    public sealed record Focus(int Table, bool Focused) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Focus;

        private protected override void WriteBody(WireWriter output)
        {
            WriteTable(output, Table);
            output.WriteBoolean(Focused);
        }
    }

    public sealed record TableChat(int Table, string Text) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.TableChat;

        private protected override void WriteBody(WireWriter output)
        {
            WriteTable(output, Table);
            output.WriteString(Text);
        }
    }

    /// <summary>How the shooter's cue and spin mark lie, for the other screens.</summary>
    public sealed record Cue(int Table, CueView View) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.Cue;

        private protected override void WriteBody(WireWriter output)
        {
            WriteTable(output, Table);
            TableWire.WriteCue(output, View);
        }
    }

    /// <summary>The screen has the result of a game (<see cref="ServerMessageId.GameResult"/>), and will show it.</summary>
    /// <param name="Number">The result's number.</param>
    public sealed record ResultHeard(long Number) : ClientMessage
    {
        public override ClientMessageId Id => ClientMessageId.ResultHeard;

        private protected override void WriteBody(WireWriter output) => output.WriteLong(Number);
    }
}
