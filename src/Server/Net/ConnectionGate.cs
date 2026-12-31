using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.Logging;

namespace YPool.Server.Net;

/// <summary>
/// How many connections a port takes: so many at once, so many of them from one address, and as many new ones from it within a minute.
/// Programs on this computer have no limit of their own: a reverse proxy here brings everybody's connections.
/// </summary>
/// <param name="port">The port's name, for the log.</param>
/// <param name="most">How many at once, from everywhere; 0 for no limit.</param>
/// <param name="mostPerAddress">How many at once from one address, and how many new ones a minute; 0 for no limit.</param>
/// <param name="clock">The time.</param>
/// <param name="log">Where it says that it turns connections away, once a minute at most.</param>
public sealed class ConnectionGate(string port, int most, int mostPerAddress, TimeProvider clock, ILogger log)
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    private readonly Lock _lock = new();
    private readonly Dictionary<IPAddress, Visitor> _visitors = [];
    private readonly long _start = clock.GetTimestamp();
    private int _open;
    private TimeSpan _forgetAt = Minute;
    private TimeSpan _logAt;

    /// <summary>How many addresses are remembered.</summary>
    internal int Remembered
    {
        get
        {
            lock (_lock)
            {
                return _visitors.Count;
            }
        }
    }

    /// <summary>One connection comes in. Null if it can't; otherwise its place, to be disposed when it ends.</summary>
    /// <param name="address">Where it is from; null if that isn't known.</param>
    public IDisposable? Enter(IPAddress? address)
    {
        string trouble;

        lock (_lock)
        {
            var now = clock.GetElapsedTime(_start);
            Forget(now);

            if (Admit(address, now, out trouble) is { } place)
            {
                return place;
            }

            if (now < _logAt)
            {
                return null;
            }

            _logAt = now + Minute;
        }

        log.LogWarning("The {Port} port turns connections away, now one from {Address}: {Trouble}", port, address, trouble);

        return null;
    }

    /// <summary>Lets a connection through to <paramref name="next"/>, or ends it before anything is read from it.</summary>
    public ConnectionDelegate Guard(ConnectionDelegate next) => async connection =>
    {
        using var place = Enter((connection.RemoteEndPoint as IPEndPoint)?.Address);

        if (place is not null)
        {
            await next(connection);
        }
    };

    /// <summary>Under the lock.</summary>
    private Place? Admit(IPAddress? address, TimeSpan now, out string trouble)
    {
        trouble = "";

        if (most > 0 && _open >= most)
        {
            trouble = $"{_open} are open, which is the most there may be (Server:MaxConnections)";

            return null;
        }

        Visitor? visitor = null;

        if (mostPerAddress > 0 && address is not null && NetworkAddress.KeyOf(address) is { } key)
        {
            if (!_visitors.TryGetValue(key, out visitor))
            {
                _visitors[key] = visitor = new Visitor { SeenAt = now };
            }

            visitor.Recent = Math.Max(0, visitor.Recent - (mostPerAddress * (now - visitor.SeenAt).TotalMinutes));
            visitor.SeenAt = now;

            if (visitor.Open >= mostPerAddress)
            {
                trouble = $"it has {visitor.Open} open, which is the most for one address (Server:MaxConnectionsPerAddress)";

                return null;
            }

            if (visitor.Recent > mostPerAddress - 1)
            {
                trouble = $"it opens more than {mostPerAddress} a minute, which is the most for one address (Server:MaxConnectionsPerAddress)";

                return null;
            }

            visitor.Open++;
            visitor.Recent++;
        }

        _open++;

        return new Place(this, visitor);
    }

    /// <summary>Under the lock, once a minute: addresses with nothing open and nothing recent are as good as new.</summary>
    private void Forget(TimeSpan now)
    {
        if (now < _forgetAt)
        {
            return;
        }

        _forgetAt = now + Minute;

        foreach (var (key, _) in _visitors.Where(entry => entry.Value.Open == 0 && now - entry.Value.SeenAt >= Minute).ToList())
        {
            _visitors.Remove(key);
        }
    }

    private void Leave(Visitor? visitor)
    {
        lock (_lock)
        {
            _open--;

            if (visitor is not null)
            {
                visitor.Open--;
            }
        }
    }

    private sealed class Visitor
    {
        public int Open { get; set; }

        /// <summary>The new ones, wearing off over a minute.</summary>
        public double Recent { get; set; }

        public TimeSpan SeenAt { get; set; }
    }

    private sealed class Place(ConnectionGate gate, Visitor? visitor) : IDisposable
    {
        private int _left;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _left, 1) == 0)
            {
                gate.Leave(visitor);
            }
        }
    }
}
