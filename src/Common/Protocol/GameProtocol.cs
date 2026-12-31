using System;

namespace YPool.Common.Protocol;

/// <summary>
/// The game protocol's transport layer, over TCP (optionally TLS) or a WebSocket's binary messages, which carry the
/// same byte stream (message boundaries mean nothing).
/// <para><b>Handshake.</b> The client sends <see cref="Magic"/> and its <see cref="Version"/> (one byte); the
/// server answers <see cref="Magic"/>, its version and a status byte: <see cref="Accepted"/>, or
/// <see cref="UnsupportedVersion"/>, after which it closes the connection.</para>
/// <para><b>Frames.</b> Then each side sends frames: the frame's length (a variable-length integer, see
/// <see cref="Wire.WireWriter.WriteVarUInt"/>), then its channel (another), then the payload. Channel
/// <see cref="ControlChannel"/> carries <see cref="ControlMessageId"/>s; channel <c>port + 1</c> carries the
/// messages of the room the server opened as <c>port</c> (<see cref="Messages.ClientMessage"/> one way,
/// <see cref="Messages.ServerMessageId"/> the other). A connection may have several rooms open.</para>
/// <para>There is no encryption of its own: the bytes are as they are, so a broadcast is encoded once for everyone.
/// Use TLS (a certificate on the server) for privacy.</para>
/// </summary>
public static class GameProtocol
{
    /// <summary>How often the server says that the line is alive (<see cref="ControlMessageId.Alive"/>).</summary>
    public static readonly TimeSpan SignOfLife = TimeSpan.FromSeconds(10);

    /// <summary>The first bytes each side sends.</summary>
    public static ReadOnlySpan<byte> Magic => "YPNET"u8;

    /// <summary>This protocol's version.</summary>
    public const byte Version = 4;

    /// <summary>The handshake's length each way: client <c>magic version</c>, server <c>magic version status</c>.</summary>
    public const int ClientHelloLength = 6;

    public const int ServerHelloLength = 7;

    public const byte Accepted = 0;

    public const byte UnsupportedVersion = 1;

    public const int ControlChannel = 0;

    /// <summary>How many pictures there are to choose from.</summary>
    public const int Avatars = 45;

    /// <summary>The longest frame a client may send (its length field excluded); a longer one ends the connection.</summary>
    public const int MaxClientFrameLength = 1024 * 1024;

    /// <summary>The longest frame the server may send.</summary>
    public const int MaxServerFrameLength = 16 * 1024 * 1024;

    /// <summary>The client's hello.</summary>
    public static byte[] ClientHello(byte version = Version) => [.. Magic, version];

    /// <summary>The server's answer.</summary>
    public static byte[] ServerHello(byte status) => [.. Magic, Version, status];

    /// <summary>The channel of the room the server opened as <paramref name="port"/>.</summary>
    public static int ChannelOf(int port) => port + 1;

    /// <summary>The room port of <paramref name="channel"/> (not the control channel).</summary>
    public static int PortOf(int channel) => channel - 1;
}
