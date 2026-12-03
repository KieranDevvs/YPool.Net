using System;

namespace YPool.Server.Rooms;

/// <summary>Runs work on the game thread. All room, table and session state is only touched from there.</summary>
public interface IGameScheduler
{
    void Post(Action work);

    /// <summary>
    /// Runs <c>work.Run(argument, state)</c> on the game thread: the same as posting a closure, without allocating one
    /// (for what arrives with every message).
    /// </summary>
    void Post(IGameWork work, int argument, object? state) => Post(() => work.Run(argument, state));
}
