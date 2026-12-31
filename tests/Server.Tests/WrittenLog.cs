using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using YPool.Server.Http;
using YPool.Server.Rooms;
using YPool.Server.Upnp;

namespace YPool.Server.Tests;

/// <summary>A log that keeps what is written in it.</summary>
internal sealed class WrittenLog : ILogger<Lobby>, ILogger<UpnpPortForwarding>, ILogger<AccountGuard>
{
    private readonly ConcurrentQueue<string> _entries = new();

    public IReadOnlyList<string> Entries => [.. _entries];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        _entries.Enqueue(formatter(state, exception));
}
