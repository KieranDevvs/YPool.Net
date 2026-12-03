using System.IO;
using System.IO.Pipelines;

namespace YPool.Server.Net;

/// <summary>A stream's bytes as a pair of pipes (the browser client's WebSocket). The stream is left open.</summary>
internal sealed class StreamTransport(Stream stream) : IDuplexPipe
{
    public PipeReader Input { get; } = PipeReader.Create(stream, new StreamPipeReaderOptions(leaveOpen: true));

    public PipeWriter Output { get; } = PipeWriter.Create(stream, new StreamPipeWriterOptions(leaveOpen: true));
}
