using System;
using System.IO;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Protocol;

/// <summary>A message on the control channel: which, and its room name or reason and port where it has them.</summary>
/// <param name="Id">What it is.</param>
/// <param name="Text">The room's name (<see cref="ControlMessageId.Open"/>, <see cref="ControlMessageId.Opened"/>) or the reason (<see cref="ControlMessageId.Failed"/>).</param>
/// <param name="Port">The room's port (<see cref="ControlMessageId.Opened"/>, <see cref="ControlMessageId.Close"/>), else -1.</param>
public readonly record struct ControlMessage(ControlMessageId Id, string? Text, int Port)
{
    public static ControlMessage Open(string yport) => new(ControlMessageId.Open, yport, -1);

    public static ControlMessage Opened(string yport, int port) => new(ControlMessageId.Opened, yport, port);

    public static ControlMessage Close(int port) => new(ControlMessageId.Close, null, port);

    public static ControlMessage Failed(string reason) => new(ControlMessageId.Failed, reason, -1);

    public static ControlMessage Exit() => new(ControlMessageId.Exit, null, -1);

    public static ControlMessage Alive() => new(ControlMessageId.Alive, null, -1);

    /// <summary>Writes this message as a frame on the control channel.</summary>
    public void WriteFrame(WireWriter output)
    {
        var body = new WireWriter(16 + (Text?.Length ?? 0));
        body.WriteByte((byte)Id);

        switch (Id)
        {
            case ControlMessageId.Open:
            case ControlMessageId.Failed:
                body.WriteString(Text ?? "");
                break;
            case ControlMessageId.Opened:
                body.WriteString(Text ?? "");
                body.WriteCount(Port);
                break;
            case ControlMessageId.Close:
                body.WriteCount(Port);
                break;
        }

        FrameCodec.Write(output, GameProtocol.ControlChannel, body.WrittenSpan);
    }

    /// <summary>Decodes a control channel payload; throws <see cref="InvalidDataException"/> if it isn't one.</summary>
    public static ControlMessage Read(ReadOnlySpan<byte> payload)
    {
        try
        {
            var input = new WireReader(payload.ToArray());
            var id = (ControlMessageId)input.ReadUnsignedByte();
            var message = id switch
            {
                ControlMessageId.Open => Open(input.ReadString()),
                ControlMessageId.Failed => Failed(input.ReadString()),
                ControlMessageId.Opened => Opened(input.ReadString(), input.ReadCount(int.MaxValue - 1)),
                ControlMessageId.Close => Close(input.ReadCount(int.MaxValue - 1)),
                ControlMessageId.Exit => Exit(),
                ControlMessageId.Alive => Alive(),
                _ => throw new FormatException($"unknown control message {(byte)id}"),
            };
            input.EnsureFinished();

            return message;
        }
        catch (Exception exception) when (exception is FormatException or EndOfStreamException)
        {
            throw new InvalidDataException($"malformed control message: {exception.Message}", exception);
        }
    }

    public override string ToString() => Id switch
    {
        ControlMessageId.Opened => $"opened '{Text}' as port {Port}",
        ControlMessageId.Open => $"open '{Text}'",
        ControlMessageId.Failed => $"failed '{Text}'",
        ControlMessageId.Close => $"close port {Port}",
        ControlMessageId.Alive => "alive",
        _ => "exit",
    };
}
